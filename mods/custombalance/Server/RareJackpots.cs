using GameServer.Core.Protocol.Instance;

/// <summary>Makes the rare "jackpot" drops rarer by lowering their weight (<see cref="BalanceData.JackpotDropShares"/>):
/// each one the server rolls is kept at that share, so quantity still scales them and any map can still drop one.</summary>
static class RareJackpots
{
    internal static void Register(IModContext mod)
    {
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ThinChestCards);
        GameEvents.Drops.Add(mod.Manifest.Id, static roll =>
        {
            roll.Changes.Add(Thin);
            foreach (var (id, factor) in BalanceData.ScarabWeightFactors)
                roll.Weights.Items[id] = roll.Weights.Item(id) * factor;
            foreach (var (id, factor) in BalanceData.CardWeightFactors)
                roll.Weights.Items[id] = roll.Weights.Item(id) * factor;
        });
    }

    /// <summary>Chests and strongboxes (a Diviner's box) pick their cards outside the monster roll: each card of a
    /// <see cref="BalanceData.CardWeightFactors"/> entry is kept at that share.</summary>
    static void ThinChestCards(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        var rng = Random.Shared;
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            if (!BalanceData.CardWeightFactors.TryGetValue(drops[i].Type.Id, out double share)) continue;
            int kept = 0;
            for (int card = Math.Max(1, (int)drops[i].Item.StackSize); card > 0; card--)
                if (rng.NextDouble() < share) kept++;
            if (kept == 0) drops.RemoveAt(i);
            else drops[i] = drops[i] with { Item = drops[i].Item with { StackSize = (ushort)kept } };
        }
    }

    static readonly Func<ItemDrops.Drop, Random, IEnumerable<ItemDrops.Drop>> Thin = static (drop, rng) =>
        BalanceData.JackpotDropShares.TryGetValue(drop.Type.Id, out double share) && rng.NextDouble() >= share ? [] : [drop];
}
