using System;
using System.Collections.Generic;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Maps below T16 pay less (owner, December 27): a T5 Dunes with one mechanic scarab paid about what a T16 does, so the
/// map tier barely mattered. Every monster's loot and every encounter chest's loot on a map keeps
/// <see cref="BalanceData.TierRewardFactor"/> of its items (stacks shrink, single items drop out at random). Maps and
/// quest items are kept, so a player still climbs the tiers. T16 and above, and areas that are not maps, are unchanged.
/// Registered last, so it sees every other change.
/// </summary>
static class TierRewards
{
    internal static void Register(IModContext mod)
    {
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            double keep = Keep(roll.Player);
            if (keep < 1) roll.AddTransform(drops => Thin(drops, keep));
        });
        GameEvents.ChestDrops.Add(mod.Manifest.Id, (player, _, _, drops) =>
        {
            double keep = Keep(player);
            if (keep < 1) Thin(drops, keep);
        });
    }

    static double Keep(Player player) =>
        player.Instance?.Map is null ? 1 : BalanceData.TierRewardFactor(Game.MapRunOf(player)?.Area.Tier ?? 0);

    static void Thin(List<ItemDrops.Drop> drops, double keep)
    {
        var rng = Random.Shared;
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (drop.Type.Quest is not null || drop.Type.Class is "Map" or "MapKey") continue;
            if (drop.Type.MaxStack > 1 && drop.Item.StackSize > 1)
            {
                double scaled = drop.Item.StackSize * keep;
                int count = (int)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0);
                if (count <= 0) drops.RemoveAt(i);
                else drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)count } };
            }
            else if (rng.NextDouble() >= keep) drops.RemoveAt(i);
        }
    }
}
