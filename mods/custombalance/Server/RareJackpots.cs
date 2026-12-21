using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;

/// <summary>Makes the rare "jackpot" drops rarer by lowering their weight (<see cref="BalanceData.JackpotDropShares"/>):
/// each one the server rolls is kept at that share, so quantity still scales them and any map can still drop one. A
/// scarab's share grows with the map's scarab bonus (Scarab chisels, Faridun's wish, increased scarab drops) up to its full
/// weight (owner, December 21): a map that does not focus scarabs drops fewer, a scarab-chiselled map drops many more.</summary>
static class RareJackpots
{
    const string ScarabPrefix = "Metadata/Items/Scarabs/";
    static readonly ConditionalWeakTable<MapMods, StrongBox<double>> ScarabFocus = [];

    internal static void Register(IModContext mod) =>
        GameEvents.Drops.Add(mod.Manifest.Id, static roll =>
        {
            double focus = Game.MapModsOf(roll.Player) is { } mods
                ? ScarabFocus.GetValue(mods, static m => new(Focus(m))).Value : 1;
            roll.Changes.Add((drop, rng) => Keep(drop, focus, rng) ? [drop] : []);
        });

    static bool Keep(ItemDrops.Drop drop, double scarabFocus, Random rng)
    {
        if (!BalanceData.JackpotDropShares.TryGetValue(drop.Type.Id, out double share)) return true;
        if (drop.Type.Id.StartsWith(ScarabPrefix, StringComparison.Ordinal)) share = Math.Min(1, share * scarabFocus);
        return rng.NextDouble() < share;
    }

    /// <summary>How many times the map multiplies its scarab drops (1: no scarab bonus).</summary>
    static double Focus(MapMods mods)
    {
        double Factor(uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);
        return Factor(Stat.MapScarabDropChancePlusPctFinalFromUberMod)
            * Factor(Stat.MapUnscaledScarabDropChancePlusPctFinalFromUberMod)
            * Factor(Stat.MapScarabDropChancePlusPctFinalFromFaridunWish)
            * Math.Max(1, Game.MapScarabQuantity(mods));
    }
}
