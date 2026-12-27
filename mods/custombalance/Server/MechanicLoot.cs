using System;
using System.Collections.Concurrent;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// The map's difficulty quantity (<see cref="MapAffixDifficulty"/>: Risk, deadly affixes) scales a kill's league mechanic
/// rewards too, as it scales the server's own roll: Harvest Lifeforce, Legion splinters, Beyond tainted currency, essences,
/// the Trialmaster's catalysts and other league items a module adds to the kill. Ordinary currency a module adds (the
/// Eldritch altars' Chaos or Divine Orbs, Legion's currency rewards) is left as it is: the altars pay through their own
/// quantity and rarity (owner, December 21). The
/// server never scales those by quantity, so a juiced Harvest map dropped as much Lifeforce as an alch-and-go one while
/// its currency grew about eight times (owner, December 21: every mechanic must be worth investing in). Registered before
/// Custom Balance's other drop handlers, so it only meets what the modules added.
/// </summary>
static class MechanicLoot
{
    static readonly HashSet<string> OrdinaryCurrency = ItemDrops.Currency.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
    /// <summary>Per stack or item id or name: the type's id when it scales, else null (looked up once).</summary>
    static readonly ConcurrentDictionary<string, string?> Scalable = new(StringComparer.Ordinal);

    internal static void Register(IModContext mod, bool difficultyLoot) =>
        GameEvents.Drops.Add(mod.Manifest.Id, roll => Scale(roll, difficultyLoot));

    /// <summary>The map's difficulty quantity (with Map Affix Difficulty), times the reward's mechanic factor
    /// (<see cref="BalanceData.MechanicRewardFactors"/>, or <see cref="BalanceData.MechanicUninvestedFactors"/> when the map
    /// does not focus the mechanic: a focus multiplier of 1 means no scarab and no Atlas passive for it), focus and
    /// mechanic chisels (<see cref="MechanicFocus"/>).</summary>
    static void Scale(DropRoll roll, bool difficultyLoot)
    {
        if (roll.Stacks.Count == 0 && roll.Items.Count == 0) return;
        var player = roll.Player;
        if (player.Instance?.Map is not { } map || map.Area.Hash16 != player.Layout.Hash) return;
        var mods = Game.MapModsOf(player) ?? map.Mods;
        double points = difficultyLoot ? MapAffixDifficulty.Points(map.Mods, mods) : 0;
        double difficulty = difficultyLoot ? BalanceData.MechanicDifficultyFactor(points) : 1;
        // Above a typical T16, a mechanic may take the extra difficulty faster than the square root (Harvest).
        double juice = Math.Max(1, (1 + BalanceData.DifficultyQuantityPerPoint * points) / BalanceData.BreachMonsterDifficultyFloor);
        var focus = MechanicFocus.MultipliersOf(player, mods);
        double legion = LegionSetupFactor(mods);
        var atlas = MechanicFocus.AtlasPointsOf(player, mods);
        double Factor(string id) => difficulty * (MechanicFocus.MechanicOf(id) is var mechanic and >= 0
            ? (focus[mechanic] > 1 ? BalanceData.MechanicRewardFactors : BalanceData.MechanicUninvestedFactors)[mechanic] * focus[mechanic]
                * BalanceData.MechanicItemFactors.GetValueOrDefault(id, 1) * Math.Pow(juice, BalanceData.MechanicJuicePowers[mechanic])
                * (mechanic == LegionMechanic ? legion : 1)
                * Math.Pow(BalanceData.MechanicAtlasDamping[mechanic], Math.Min(atlas[mechanic], BalanceData.MaxFocusPoints)) : 1);
        var rng = Random.Shared;
        // A factor below 1 (Legion's) can round a reward away.
        for (int i = roll.Stacks.Count - 1; i >= 0; i--)
        {
            var (item, count) = roll.Stacks[i];
            if (ScalableId(item) is not { } id || Factor(id) is not (var factor and not 1)) continue;
            if (Capped(id, Scaled(count, factor, rng)) is var scaled and > 0) roll.Stacks[i] = (item, scaled);
            else roll.Stacks.RemoveAt(i);
        }
        // A single stackable reward (an essence, a scarab, a Stacked Deck) becomes a stack of the scaled count; other
        // items (uniques, the Sacred Blossom) stay single.
        for (int i = roll.Items.Count - 1; i >= 0; i--)
        {
            string item = roll.Items[i];
            if (ScalableId(item) is not { } id || Factor(id) is not (var factor and not 1)) continue;
            roll.Items.RemoveAt(i);
            if (Capped(id, Scaled(1, factor, rng)) is var scaled and > 0) roll.Stacks.Add((id, scaled));
        }
    }

    static readonly int LegionMechanic = Array.FindIndex(MechanicFocus.Mechanics, m => m.Name == "Legion");
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MapMods, object> LegionFactors = new();

    /// <summary>The map's Legion scarab setup factor (<see cref="BalanceData.LegionScarabFactors"/>), 1 without one.</summary>
    static double LegionSetupFactor(MapMods mods) => (double)LegionFactors.GetValue(mods, static current =>
    {
        foreach (string flag in current.ContentFlags)
            if (flag.StartsWith(BalanceData.LegionSetupFactorFlag, StringComparison.Ordinal)
                && double.TryParse(flag.AsSpan(BalanceData.LegionSetupFactorFlag.Length), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double factor))
                return factor;
        return 1.0;
    });

    static int Capped(string id, int count) =>
        BalanceData.MechanicStackCaps.TryGetValue(id, out int cap) ? Math.Min(count, cap) : count;

    static string? ScalableId(string item) => Scalable.GetOrAdd(item, static key =>
        Program.Items.Find(key) is { } type && Stackable(type) && !OrdinaryCurrency.Contains(type.Id) ? type.Id : null);

    /// <summary>League currency-like rewards and scarabs; not other fragments (the Sacred Blossom stays a single rare drop).</summary>
    static bool Stackable(ItemCatalog.BaseType type) => type.Class is "StackableCurrency" or "DelveStackableSocketableCurrency"
        || type.Class == "MapFragment" && (type.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal)
            || type.Id.StartsWith("Metadata/Items/MapFragments/CurrencyLegionFragment", StringComparison.Ordinal));

    /// <summary>The count times the factor, the fraction rounded at random so the average is exact.</summary>
    static int Scaled(int count, double factor, Random rng)
    {
        double scaled = count * factor;
        double whole = Math.Floor(scaled);
        return (int)Math.Min(int.MaxValue, whole + (rng.NextDouble() < scaled - whole ? 1 : 0));
    }
}
