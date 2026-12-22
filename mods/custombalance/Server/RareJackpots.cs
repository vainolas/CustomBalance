using GameServer.Core.Protocol.Instance;

/// <summary>Makes the rare "jackpot" drops rarer by lowering their weight (<see cref="BalanceData.JackpotDropShares"/>):
/// each one the server rolls is kept at that share, so quantity still scales them and any map can still drop one.</summary>
static class RareJackpots
{
    internal static void Register(IModContext mod) =>
        GameEvents.Drops.Add(mod.Manifest.Id, static roll =>
        {
            roll.Changes.Add(Thin);
            foreach (var (id, factor) in BalanceData.ScarabWeightFactors)
                roll.Weights.Items[id] = roll.Weights.Item(id) * factor;
            foreach (var (id, factor) in BalanceData.CardWeightFactors)
                roll.Weights.Items[id] = roll.Weights.Item(id) * factor;
        });

    static readonly Func<ItemDrops.Drop, Random, IEnumerable<ItemDrops.Drop>> Thin = static (drop, rng) =>
        BalanceData.JackpotDropShares.TryGetValue(drop.Type.Id, out double share) && rng.NextDouble() >= share ? [] : [drop];
}
