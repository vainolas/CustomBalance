using System;
using System.Collections.Generic;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// League encounters whose rewards are not monster drops, brought near what a Breach Scarab of Instability pays (about 180
/// chaos at Allflame mid-league prices, no Atlas passives; owner, December 21: every mechanic worth doing, none far
/// above the others). Estimates from the installed server's code at area level 83 (December 21):
/// <list type="bullet">
/// <item>Ritual: about 2,700 tribute an encounter buys about 80 chaos of favours; +250% tribute buys about 165.</item>
/// <item>Ultimatum: about 150 chaos over ten rounds; a 25% chance to duplicate each banked reward gives about 185.</item>
/// <item>Blight: about 28 chaos of chest loot, plus Mirror Shards: Harbinger lanes picked their three shards uniformly
/// among eleven, so a Mirror Shard (about 3,250 chaos) came from one Blight Scarab in eleven. Shards now follow the
/// Harbinger shard weights (Mirror 0.15 of about 1,050), and the chests' stackable rewards (oils, currency, scarabs,
/// cards, essences, shards) drop eight times as many: about 170 chaos.</item>
/// </list>
/// </summary>
static class LeagueEncounterRewards
{
    const string BlightChest = "Metadata/Chests/Blight";
    static readonly Dictionary<string, HarbingerCatalog.ShardEntry> Shards =
        HarbingerCatalog.Shards.ToDictionary(shard => shard.Id, StringComparer.Ordinal);

    internal static void Register(IModContext mod)
    {
        GameEvents.MapOpening.Add(mod.Manifest.Id, AddEncounterStats);
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ImproveBlightChest);
    }

    static void AddEncounterStats(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        var stats = new Dictionary<uint, int>();
        foreach (var (stat, bonus) in BalanceData.EncounterMapStats)
            stats[stat] = opening.Mods.Fragments.GetValueOrDefault(stat) + bonus;
        request.Opening = opening with { Mods = opening.Mods.WithFragmentStats(stats) };
    }

    static void ImproveBlightChest(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (kind != "chest" || drops.Count == 0 || !id.StartsWith(BlightChest, StringComparison.Ordinal)) return;
        var rng = Random.Shared;
        var catalog = Game.ItemsFor(player);
        int count = drops.Count;
        for (int i = 0; i < count; i++)
        {
            var drop = drops[i];
            if (Shards.ContainsKey(drop.Type.Id) && PickShard(rng) is var shard && catalog.ById(shard.Id) is { Supported: true } type)
                drop = new ItemDrops.Drop(ItemCatalog.Create(type) with
                {
                    StackSize = (ushort)rng.Next(shard.MinStack, shard.MaxStack + 1),
                    ItemLevel = drop.Item.ItemLevel,
                }, type);
            drops[i] = drop;
            if (!drop.Type.Stackable || drop.Type.MaxStack <= 1 || drop.Item.Corrupted || drop.Item.Mirrored || drop.Type.Quest is not null)
                continue;
            double scaled = Math.Max(1, (int)drop.Item.StackSize) * BalanceData.BlightChestStackFactor;
            long total = (long)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0);
            // The first stack keeps its place; the rest drop beside it in full stacks.
            int step = drop.Type.MaxStack;
            drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(total, step) } };
            for (long left = total - step; left > 0; left -= step)
                drops.Add(drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(left, step) } });
        }
    }

    static HarbingerCatalog.ShardEntry PickShard(Random rng)
    {
        double roll = rng.NextDouble() * HarbingerCatalog.Shards.Sum(shard => shard.Weight);
        foreach (var shard in HarbingerCatalog.Shards)
            if ((roll -= shard.Weight) < 0) return shard;
        return HarbingerCatalog.Shards[0];
    }
}
