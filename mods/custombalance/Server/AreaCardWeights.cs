using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Area divination cards (a map's own cards, or the scried map's) weigh less in a map kill's card pick unless the map
/// invests in cards: <see cref="BalanceData.AreaCardBaseFactor"/> without a divination card bonus, rising with it toward
/// <see cref="BalanceData.AreaCardMaxFactor"/>. Which cards can drop is unchanged; global cards keep their weight. Only
/// the cards of the map's card area(s) get a factor, a handful per kill.
/// </summary>
static class AreaCardWeights
{
    static readonly object Gate = new();
    static object? indexedFrom;
    static Dictionary<string, List<string>> cardsByArea = new(StringComparer.Ordinal);
    static readonly ConcurrentDictionary<string, (string Id, double Extra)[]> ByArea = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, bool> Unresolved = new(StringComparer.OrdinalIgnoreCase);

    internal static void Register(IModContext mod) =>
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            if (Game.MapRunOf(roll.Player) is not { } run || Game.MapModsOf(roll.Player) is not { } mods) return;
            double factor = Factor(mods);
            string area = run.Area.DivinationCardArea ?? roll.Player.Layout.Id;
            Apply(mod, roll, area, factor);
            if (run.Area.SecondaryDivinationCardArea is { } second) Apply(mod, roll, second, factor);
            ApplyRestricted(roll, area, run.Area.SecondaryDivinationCardArea, factor);
        });

    static (string Id, HashSet<string> Areas)[]? restricted;

    /// <summary><see cref="BalanceData.RestrictedCards"/>: an area card in their own maps, no weight in any other map.</summary>
    static void ApplyRestricted(DropRoll roll, string area, string? second, double factor)
    {
        restricted ??= [.. BalanceData.RestrictedCards
            .Select(card => (Type: Program.Items.Find(card.Key), Areas: new HashSet<string>(card.Value.Select(Key), StringComparer.Ordinal)))
            .Where(card => card.Type is { Class: "DivinationCard" })
            .Select(card => (card.Type!.Id, card.Areas))];
        foreach (var (id, areas) in restricted)
        {
            bool own = areas.Contains(Key(area)) || second is not null && areas.Contains(Key(second));
            roll.Weights.Items[id] = own ? roll.Weights.Item(id) * factor : 0;
        }
    }

    /// <summary>The area cards' factor from the map's divination card bonus.</summary>
    static double Factor(MapMods mods)
    {
        double cards = CardFactor(mods, Stat.MapDivinationCardDropChancePlusPct)
            * CardFactor(mods, Stat.MapDivinationCardDropChancePlusPctFinalFromQuality)
            * CardFactor(mods, Stat.MapDivinationCardDropChancePlusPctFinalFromFaridunWish);
        double bonus = Math.Max(0, (cards - 1) * 100);
        return BalanceData.AreaCardBaseFactor
            + (BalanceData.AreaCardMaxFactor - BalanceData.AreaCardBaseFactor) * bonus / (bonus + BalanceData.AreaCardHalfBonus);
    }

    static double CardFactor(MapMods mods, uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);

    static void Apply(IModContext mod, DropRoll roll, string area, double factor)
    {
        foreach (var (id, extra) in CardsOf(mod, area))
            roll.Weights.Items[id] = roll.Weights.Item(id) * factor * extra;
    }

    static (string Id, double Extra)[] CardsOf(IModContext mod, string area)
    {
        var data = DropDataProvider.Default.Current;
        if (!ReferenceEquals(Volatile.Read(ref indexedFrom), data))
            lock (Gate)
                if (!ReferenceEquals(indexedFrom, data))
                {
                    cardsByArea = Index(data);
                    ByArea.Clear();
                    Volatile.Write(ref indexedFrom, data);
                }
        return ByArea.GetOrAdd(area, key =>
        {
            if (!cardsByArea.TryGetValue(Key(key), out var names))
            {
                if (Unresolved.TryAdd(key, true)) mod.Log($"Area card weights: no area cards for {key}.");
                return [];
            }
            (string Id, double Extra)[] cards = [.. names.Select(name => Program.Items.Find(name)).OfType<ItemCatalog.BaseType>()
                .Where(type => type.Class == "DivinationCard").DistinctBy(type => type.Id)
                .Select(type => (type.Id, BalanceData.AreaCardExtraFactors.GetValueOrDefault(type.Name, 1.0)))];
            mod.Log($"Area card weights: {key} has {cards.Length} area card(s) of {names.Count} listed.");
            return cards;
        });
    }

    /// <summary>Map-only area cards by normalised area id and name, as the server's map pools use them.</summary>
    static Dictionary<string, List<string>> Index(DropDataProvider.Snapshot data)
    {
        var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string area, string card)
        {
            if (string.IsNullOrEmpty(area) || string.IsNullOrEmpty(card)) return;
            string key = Key(area);
            if (!index.TryGetValue(key, out var list)) index[key] = list = [];
            if (!list.Contains(card, StringComparer.OrdinalIgnoreCase)) list.Add(card);
        }
        // The rows' types live in GameServer.Storage, which mod scripts do not reference: read them by name.
        foreach (var row in Rows(data, "CardAreas"))
            if (Value(row, "MinMapTier") is int tier && tier > 0 && Value(row, "CardId") is string card)
            {
                Add(Value(row, "AreaId") as string ?? "", card);
                Add(Value(row, "AreaName") as string ?? "", card);
            }
        foreach (var row in Rows(data, "CardSources"))
            if (Value(row, "SourceKind") is string kind && kind.Equals("area", StringComparison.OrdinalIgnoreCase)
                && Value(row, "CardId") is string card)
                Add(Value(row, "SourceId") as string ?? "", card);
        return index;
    }

    static IEnumerable<object> Rows(DropDataProvider.Snapshot data, string table) =>
        Value(data, table) is { } rows && Value(rows, "Values") is System.Collections.IEnumerable values
            ? values.Cast<object>() : [];

    static object? Value(object source, string property) => source.GetType().GetProperty(property)?.GetValue(source);

    /// <summary>MapWorldsVaalPyramid, Vaal Pyramid and "Vaal Pyramid Map" all give vaalpyramid.</summary>
    static string Key(string area)
    {
        if (area.StartsWith("MapWorlds", StringComparison.OrdinalIgnoreCase)) area = area["MapWorlds".Length..];
        if (area.EndsWith(" Map", StringComparison.OrdinalIgnoreCase)) area = area[..^" Map".Length];
        return new string([.. area.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);
    }
}
