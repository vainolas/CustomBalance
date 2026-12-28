using System;
using System.Collections.Generic;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// TEMPORARY: remove this file (and its line in CustomBalance.cs and BalanceData.cs) once LocalExile gives ordinary map
/// monsters the fog difficulty on delirious maps itself.
///
/// LocalExile 0.10.0 gives monsters in a Delirium mirror's fog the real game's difficulty (less damage taken by rarity,
/// more damage), but on a delirious map (Delirium Orbs in the device) its fog-difficulty pass is skipped, so the map's own
/// monsters get nothing and a 100% delirious map is as easy as a plain one. Here every hostile monster created on a
/// delirious map gets the same stats the fog gives at the map's depth; Delirium's own monsters already carry them.
/// The installed server already makes drops on delirious maps far larger, more than the extra time those tougher
/// monsters cost, so the monster item quantity is tuned down (<see cref="BalanceData.DeliriousMapQuantityBonusPct"/>)
/// and difficulty and reward still ship together.
/// </summary>
static class DeliriousMaps
{
    const string DeliriumMonsterPrefix = "Metadata/Monsters/LeagueAffliction/";

    internal static void Register(IModContext mod)
    {
        GameEvents.MonsterSpawnStats.Add(mod.Manifest.Id, (player, variety, rarity) =>
        {
            int depth = DepthPct(player);
            if (depth <= 0 || variety.StartsWith(DeliriumMonsterPrefix, StringComparison.Ordinal)) return null;
            double delirious = depth / 100d;
            return new Dictionary<uint, int>
            {
                [Stat.DamageTakenPlusPctFinalFromAfflictionDepth] = -LessDamageTakenPct(rarity, delirious),
                [Stat.MonsterRarityDamagePlusPctFinal] = (int)Math.Round(30 * delirious),
            };
        });
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            int depth = DepthPct(roll.Player);
            if (depth > 0) roll.Quantity *= 1 + BalanceData.DeliriousMapQuantityBonusPct / 100d * depth / 100d;
        });
    }

    /// <summary>The map's delirious percentage (20-100, as LocalExile clamps it), or 0 when the map is not delirious.</summary>
    static int DepthPct(Player player)
    {
        if (player.Instance is not { Map: not null } instance) return 0;
        var stats = instance.KeptAreaStats ?? Game.AreaLeagueStats(player);
        int depth = stats.GetValueOrDefault(Stat.MapEndgameFogDepth);
        return depth <= 0 ? 0 : Math.Clamp(depth, 20, 100);
    }

    /// <summary>The fog's less damage taken at deliriousness 0..1, as LocalExile's Delirium module has it (poewiki table:
    /// 100% = Unique 80, Rare 90, Magic and Normal 96).</summary>
    static int LessDamageTakenPct(MonsterRarity rarity, double delirious) => (int)Math.Round(Math.Min(96, rarity switch
    {
        MonsterRarity.Unique => 80,
        MonsterRarity.Rare => 90,
        MonsterRarity.Magic => 100,
        _ => 96,
    } * Math.Clamp(delirious, 0, 1)));
}
