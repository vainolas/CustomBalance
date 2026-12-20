using System;
using System.Collections.Generic;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Tier currency (owner, December 20): every map's More Currency is multiplied by its tier's multiplier, from ×1 at T1 to
/// ×12 at T16, so a plain alch-and-go T16 already pays a little and each tier feels like progress. Custom Balance's ranked
/// orbs keep their per-map rate: each one the multiplier added is removed again (kept with probability 1/T).
/// </summary>
static class TierCurrency
{
    static readonly HashSet<string> RankedOrbs = new(CurrencyCrafting.DropWeights().Select(drop => drop.Id), StringComparer.Ordinal);

    /// <summary>Registered after every other map-opening handler that adds More Currency, so it multiplies their total.</summary>
    internal static void Register(IModContext mod)
    {
        GameEvents.MapOpening.Add(mod.Manifest.Id, request =>
        {
            if (request.Campaign || request.Opening is not { } opening)
                return;
            double multiplier = BalanceData.TierCurrencyMultiplier(opening.Area.Tier);
            if (multiplier <= 1)
                return;
            const uint stat = Stat.MapCurrencyDropChancePlusPctFinalFromUberMod;
            var mods = opening.Mods;
            long current = mods.Get(stat);
            long unscaled = mods.Get(Stat.MapUnscaledCurrencyDropChancePlusPctFinalFromUberMod);
            long target = (long)Math.Round(multiplier * (100 + current + unscaled)) - 100 - unscaled;
            long fragment = mods.Fragments.GetValueOrDefault(stat) + target - current;
            int value = (int)Math.Clamp(fragment, int.MinValue, int.MaxValue);
            request.Opening = opening with { Mods = mods.WithFragmentStats(new Dictionary<uint, int> { [stat] = value }) };
            mod.Log($"Tier currency: T{opening.Area.Tier} ×{multiplier:0.##}, More Currency {current} -> {target}");
        });
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            int tier = Game.MapRunOf(roll.Player)?.Area.Tier ?? 0;
            double multiplier = BalanceData.TierCurrencyMultiplier(tier);
            if (multiplier <= 1)
                return;
            double keep = 1 / multiplier;
            roll.AddTransform(drops => drops.RemoveAll(drop => RankedOrbs.Contains(drop.Type.Id) && Random.Shared.NextDouble() >= keep));
        });
    }

    /// <summary>The More Currency factor without the tier multiplier, for thresholds meant for chisel investment.</summary>
    internal static double ChiselFactor(Player player, MapMods mods) =>
        BalanceData.MoreCurrencyFactor(mods) / BalanceData.TierCurrencyMultiplier(Game.MapRunOf(player)?.Area.Tier ?? 0);
}
