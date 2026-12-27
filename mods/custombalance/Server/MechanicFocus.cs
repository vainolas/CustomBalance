using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// How much a map invests in a league mechanic (owner, December 21): its scarabs in the Map Device and the Atlas passives
/// that change it. The focus raises that mechanic's own rewards a little, and decides where the Maven's Chisels of
/// Proliferation (the mechanic chisel) go: their bonus, on the same ladder as the other chisels, is shared between the
/// focused mechanics by their focus. A map without focus gets nothing from them.
/// </summary>
static class MechanicFocus
{
    internal sealed record Mechanic(string Name, string Scarabs, string[] Rewards, string StatWord);

    /// <summary>The mechanics whose rewards drop from kills, where Custom Balance can scale them.</summary>
    internal static readonly Mechanic[] Mechanics =
    [
        new("Harvest", "Metadata/Items/Scarabs/ScarabHarvest", ["Metadata/Items/Currency/HarvestSeed"], "harvest"),
        new("Legion", "Metadata/Items/Scarabs/ScarabLegion",
            ["Metadata/Items/Currency/CurrencyLegion", "Metadata/Items/MapFragments/CurrencyLegionFragment"], "legion"),
        new("Essence", "Metadata/Items/Scarabs/ScarabEssence", ["Metadata/Items/Currency/CurrencyEssence"], "essence"),
        new("Beyond", "Metadata/Items/Scarabs/ScarabBeyond", ["Metadata/Items/Currency/CurrencyHellscape"], "beyond"),
    ];

    const string ScarabFlag = "custombalance:focus-scarabs:";
    internal const string ChiselBonusFlag = "custombalance:mechanic-chisel-bonus:";

    static readonly ConditionalWeakTable<MapMods, double[]> Multipliers = new();
    static readonly ConditionalWeakTable<MapMods, double[]> AtlasPoints = new();

    /// <summary>Each mechanic's focus points from the player's Atlas alone on this map (after <see cref="MultipliersOf"/>).</summary>
    internal static double[] AtlasPointsOf(Player player, MapMods mods)
    {
        MultipliersOf(player, mods);
        return AtlasPoints.TryGetValue(mods, out var points) ? points : new double[Mechanics.Length];
    }

    internal static void Register(IModContext mod) => GameEvents.MapOpening.Add(mod.Manifest.Id, RecordScarabs);

    /// <summary>The mechanic a reward belongs to, or -1.</summary>
    internal static int MechanicOf(string itemId)
    {
        for (int i = 0; i < Mechanics.Length; i++)
            foreach (string prefix in Mechanics[i].Rewards)
                if (itemId.StartsWith(prefix, StringComparison.Ordinal)) return i;
        return -1;
    }

    /// <summary>Each mechanic's scarabs in the device, kept on the map's mods for its kills.</summary>
    static void RecordScarabs(MapOpening context)
    {
        if (context.Opening is not { } opening) return;
        var flags = new List<string>();
        for (int i = 0; i < Mechanics.Length; i++)
        {
            int count = context.Slots.Count(slot => slot.BaseId.StartsWith(Mechanics[i].Scarabs, StringComparison.Ordinal));
            if (count > 0) flags.Add(ScarabFlag + i.ToString(CultureInfo.InvariantCulture) + ":" + count.ToString(CultureInfo.InvariantCulture));
        }
        if (flags.Count > 0) context.Opening = opening with { Mods = opening.Mods.WithContentFlags(flags) };
    }

    /// <summary>Each mechanic's reward multiplier on this map: its focus bonus times its share of the Proliferation bonus.</summary>
    internal static double[] MultipliersOf(Player player, MapMods mods) => Multipliers.GetValue(mods, current =>
    {
        var points = new double[Mechanics.Length];
        double chiselBonus = 0;
        foreach (string flag in current.ContentFlags)
            if (flag.StartsWith(ScarabFlag, StringComparison.Ordinal)
                && flag[ScarabFlag.Length..].Split(':') is [var index, var count]
                && int.TryParse(index, CultureInfo.InvariantCulture, out int i) && (uint)i < (uint)Mechanics.Length
                && int.TryParse(count, CultureInfo.InvariantCulture, out int scarabs))
                points[i] += scarabs;
            else if (flag.StartsWith(ChiselBonusFlag, StringComparison.Ordinal)
                && double.TryParse(flag[ChiselBonusFlag.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out double bonus))
                chiselBonus = bonus;
        var beforeAtlas = (double[])points.Clone();
        AddAtlasPoints(player, points);
        AtlasPoints.AddOrUpdate(current, [.. points.Select((p, i) => p - beforeAtlas[i])]);
        var chiselShares = ChiselShares(points, chiselBonus);
        var multipliers = new double[Mechanics.Length];
        for (int i = 0; i < Mechanics.Length; i++)
        {
            double p = Math.Min(points[i], BalanceData.MaxFocusPoints);
            double focus = 1 + BalanceData.FocusBonusPerPoint * p + BalanceData.FocusBonusPerPointSquared * p * p;
            multipliers[i] = focus * (1 + chiselShares[i] / 100);
        }
        return multipliers;
    });

    /// <summary>Each focused mechanic's part of the Proliferation chisels' bonus (percent) on a map opened with these device
    /// items, for the chat when it opens.</summary>
    internal static List<(string Name, int Percent)> ChiselBonuses(Player player, IEnumerable<string> deviceBaseIds, double chiselBonus)
    {
        var points = new double[Mechanics.Length];
        foreach (string id in deviceBaseIds)
            for (int i = 0; i < Mechanics.Length; i++)
                if (id.StartsWith(Mechanics[i].Scarabs, StringComparison.Ordinal)) points[i]++;
        AddAtlasPoints(player, points);
        var shares = ChiselShares(points, chiselBonus);
        var bonuses = new List<(string, int)>();
        for (int i = 0; i < Mechanics.Length; i++)
            if ((int)Math.Round(shares[i]) is var percent and > 0) bonuses.Add((Mechanics[i].Name, percent));
        return bonuses;
    }

    static void AddAtlasPoints(Player player, double[] points)
    {
        foreach (var (stat, value) in Game.AtlasStats(player))
        {
            if (value == 0 || Program.Stats.Name(stat) is not { } name) continue;
            for (int i = 0; i < Mechanics.Length; i++)
                if (name.Contains(Mechanics[i].StatWord, StringComparison.Ordinal))
                    points[i] += 1.0 / BalanceData.AtlasStatsPerFocusPoint;
        }
    }

    /// <summary>Each mechanic's part of the chisel bonus (percent), by its focus points.</summary>
    static double[] ChiselShares(double[] points, double chiselBonus)
    {
        double total = points.Sum();
        // Several mechanics on one map share a larger chisel bonus, so mixing pays in total while one mechanic's own
        // rewards grow fastest when it alone is focused (its later points are worth more).
        int mixed = points.Count(p => p >= 1);
        chiselBonus *= 1 + BalanceData.MixedChiselBonusPerMechanic * Math.Max(0, mixed - 1);
        var shares = new double[points.Length];
        if (total > 0)
            for (int i = 0; i < points.Length; i++) shares[i] = chiselBonus * points[i] / total;
        return shares;
    }
}
