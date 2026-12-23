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

    internal static void Register(IModContext mod)
    {
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ReplaceRestrictedChestCards);
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            if (Game.MapRunOf(roll.Player) is not { } run || Game.MapModsOf(roll.Player) is not { } mods) return;
            double factor = Factor(mods);
            string area = run.Area.DivinationCardArea ?? roll.Player.Layout.Id;
            Apply(mod, roll, area, factor);
            if (run.Area.SecondaryDivinationCardArea is { } second) Apply(mod, roll, second, factor);
            ApplyRestricted(roll, area, run.Area.SecondaryDivinationCardArea, factor);
        });
    }

    static (string Id, HashSet<string> Areas)[]? restricted;

    static (string Id, HashSet<string> Areas)[] Restricted() => restricted ??= [.. BalanceData.RestrictedCards
            .Select(card => (Type: Program.Items.Find(card.Key), Areas: new HashSet<string>(card.Value.Select(Key), StringComparer.Ordinal)))
            .Where(card => card.Type is { Class: "DivinationCard" })
            .Select(card => (card.Type!.Id, card.Areas))];

    static bool Own(HashSet<string> areas, string area, string? second) =>
        areas.Contains(Key(area)) || second is not null && areas.Contains(Key(second));

    /// <summary><see cref="BalanceData.RestrictedCards"/>: an area card in their own maps, no weight in any other map.</summary>
    static void ApplyRestricted(DropRoll roll, string area, string? second, double factor)
    {
        foreach (var (id, areas) in Restricted())
        {
            roll.Weights.Items[id] = Own(areas, area, second) ? roll.Weights.Item(id) * factor : 0;
        }
    }

    /// <summary>Strongboxes and other chests pick their cards without the kill's weights (December 23: a Diviner's box in
    /// Dunes dropped three Hive of Knowledge): outside its own maps a restricted card becomes another card of the same
    /// chest, at the same stack size, or is removed when the chest has no other card.</summary>
    static void ReplaceRestrictedChestCards(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (drops.Count == 0 || Game.MapRunOf(player) is not { } run) return;
        string area = run.Area.DivinationCardArea ?? player.Layout.Id;
        string? second = run.Area.SecondaryDivinationCardArea;
        var banned = Restricted().Where(card => !Own(card.Areas, area, second)).Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        if (banned.Count == 0) return;
        var others = drops.Where(drop => drop.Type.Class == "DivinationCard" && !banned.Contains(drop.Type.Id)).Select(drop => drop.Type).ToArray();
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (!banned.Contains(drop.Type.Id)) continue;
            if (others.Length == 0) { drops.RemoveAt(i); continue; }
            var type = others[Random.Shared.Next(others.Length)];
            int stack = Math.Clamp((int)drop.Item.StackSize, 1, Math.Max(1, (int)type.MaxStack));
            drops[i] = new ItemDrops.Drop(ItemCatalog.Create(type) with { ItemLevel = drop.Item.ItemLevel, StackSize = (ushort)stack }, type);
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
