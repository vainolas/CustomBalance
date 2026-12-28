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
/// <item>Ultimatum: about 150 chaos over ten rounds; every banked reward is duplicated (25% before December 24, when the
/// test bot measured about 14 Divine Orbs an hour against the owner's 20).</item>
/// <item>Blight: about 28 chaos of chest loot, plus Mirror Shards: Harbinger lanes picked their three shards uniformly
/// among eleven, so a Mirror Shard (about 3,250 chaos) came from one Blight Scarab in eleven. Shards now follow the
/// Harbinger shard weights (Mirror 0.15 of about 1,050), and the chests' stackable rewards (oils, currency, scarabs,
/// cards, essences, shards) drop 24 times as many (8 before December 24, when the test bot measured about 7 Divine Orbs
/// an hour against the owner's 20).</item>
/// <item>Strongboxes, Abyss, Bestiary and Incursion (December 22, from the server's code; ordinary kills are worth
/// about 0.05 chaos for a normal monster, 0.19 for a magic one and 0.25 for a rare on a plain T16): an Ambush Scarab's five
/// boxes paid about 7 chaos, an Abyss Scarab about 10, a Bestiary Scarab one red beast (about 17 chaos of crafts) and an
/// Incursion Scarab about 54. See <see cref="BalanceData.AmbushScarabStats"/> and the Abyss, Bestiary and Incursion values.</item>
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
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ImproveUltimatumReward);
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ImproveRitualOffer);
        GameEvents.Drops.Add(mod.Manifest.Id, ImproveAbyssMonsters);
    }

    static void AddEncounterStats(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        var bonuses = new Dictionary<uint, int>();
        void Add(uint stat, int bonus) => bonuses[stat] = bonuses.GetValueOrDefault(stat) + bonus;
        int Count(string scarab) => request.Slots.Count(slot => slot.BaseId == "Metadata/Items/Scarabs/" + scarab);
        foreach (var (stat, bonus) in BalanceData.EncounterMapStats) Add(stat, bonus);
        // Ambush: more rare boxes with more items, the box kinds left to investment. Once per map, not per scarab: the box
        // count already grows with the scarabs. Not with Containment's twenty boxes, or that scarab would pay several times
        // a Breach scarab.
        if (Count("ScarabStrongboxNew1") > 0)
            foreach (var (stat, bonus, withContainment) in BalanceData.AmbushScarabStats)
                if (withContainment || Count("ScarabStrongboxNew4") == 0) Add(stat, bonus);
        // Abyss: every arm magic, more rares in each wave and no Abyssal Depths (owner, December 22: the Abysses' monsters are
        // the money, the Depths pay little). Two more Abysses once; more come from more scarabs and Atlas passives.
        if (Count("ScarabAbyssNew1") > 0)
        {
            Add(Stat.MapAbyssNumAdditionalPits, BalanceData.AbyssExtraPits);
            foreach (var (stat, bonus) in BalanceData.AbyssScarabStats) Add(stat, bonus);
        }
        // Bestiary: more red beasts, so a valuable craft beast turns up more often (owner, December 22).
        if (Count("ScarabBeastsNew1") > 0)
        {
            Add(Stat.MapYellowBeastsReplacedByRedBeastsChancePct, 100);
            Add(Stat.MapAdditionalRedBeasts, opening.Area.Tier >= 12 ? 5 : opening.Area.Tier >= 6 ? 3 : 2);
        }
        // Incursion: every room's monsters magic (the old "magic Alva"), its packs 15% larger.
        if (Count("ScarabIncursion1") > 0)
            foreach (var (stat, bonus) in BalanceData.IncursionScarabStats) Add(stat, bonus);
        var stats = bonuses.ToDictionary(entry => entry.Key, entry => opening.Mods.Fragments.GetValueOrDefault(entry.Key) + entry.Value);
        request.Opening = opening with { Mods = opening.Mods.WithFragmentStats(stats) };
    }

    /// <summary>Abyss monsters drop <see cref="BalanceData.AbyssMonsterQuantity"/> times the items and Delirium's own
    /// monsters <see cref="BalanceData.DeliriumMonsterQuantity"/> times, with the same amount of gear: the extra draws go to
    /// currency, cards, scarabs and the rest.</summary>
    static void ImproveAbyssMonsters(DropRoll roll)
    {
        if (roll.Player.Instance?.Map is null) return;
        string variety = roll.Monster.VarietyId;
        double quantity = variety.Contains("/LeagueAbyss", StringComparison.Ordinal) || variety.Contains("/AbyssTwoLeague", StringComparison.Ordinal)
            ? BalanceData.AbyssMonsterQuantity
            : variety.Contains("/LeagueAffliction/", StringComparison.Ordinal) ? BalanceData.DeliriumMonsterQuantity : 0;
        if (quantity <= 0) return;
        roll.Quantity *= quantity;
        roll.Weights.Equipment /= quantity;
        // A juiced map multiplies hundreds of Abyss or Delirium monsters' loot: they take its bonuses more slowly, as Breach
        // monsters do.
        var player = roll.Player;
        if (player.Instance?.Map is not { } map || map.Area.Hash16 != player.Layout.Hash) return;
        var mods = Game.MapModsOf(player) ?? map.Mods;
        double difficulty = 1 + BalanceData.DifficultyQuantityPerPoint * MapAffixDifficulty.Points(map.Mods, mods);
        roll.Quantity *= Keep(difficulty / BalanceData.BreachMonsterDifficultyFloor);
        if (mods.Get(Stat.MapMonstersCanBeEmpoweredByXWildwoodWisps) > 0) roll.Quantity *= BalanceData.AbyssWispsShare;
        double currency = Keep(BalanceData.MoreCurrencyFactor(mods));
        double scarabs = Keep(Math.Max(0, 100 + mods.Get(Stat.MapScarabDropChancePlusPctFinalFromUberMod)) / 100.0
            * Math.Max(0, 100 + mods.Get(Stat.MapUnscaledScarabDropChancePlusPctFinalFromUberMod)) / 100.0);
        double cards = Keep(Math.Max(0, 100 + mods.Get(Stat.MapDivinationCardDropChancePlusPct)) / 100.0);
        if (currency >= 1 && scarabs >= 1 && cards >= 1) return;
        roll.Changes.Add((drop, rng) =>
        {
            double keep = drop.Type.Class == "DivinationCard" ? cards
                : drop.Type.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal) ? scarabs
                : OrdinaryCurrency.Contains(drop.Type.Id) ? currency : 1;
            return keep >= 1 || rng.NextDouble() < keep ? [drop] : [];
        });
    }

    static readonly HashSet<string> OrdinaryCurrency = ItemDrops.Currency.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>The share of a factor an Abyss monster keeps, so that it gets the factor to <see cref="BalanceData.AbyssMonsterJuicePower"/>.</summary>
    static double Keep(double factor) => factor > 1 ? Math.Pow(factor, BalanceData.AbyssMonsterJuicePower - 1) : 1;

    /// <summary>An Ultimatum reward is one item in its slot, so a larger stack replaces extra drops; a full stack stays full.</summary>
    static void ImproveUltimatumReward(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (kind != "ultimatum reward") return;
        var rng = Random.Shared;
        for (int i = 0; i < drops.Count; i++)
        {
            var drop = drops[i];
            if (!drop.Type.Stackable || drop.Type.MaxStack <= 1 || drop.Item.Corrupted || drop.Item.Mirrored || drop.Type.Quest is not null)
                continue;
            double scaled = Math.Max(1, (int)drop.Item.StackSize) * BalanceData.UltimatumRewardStackFactor;
            long total = (long)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0);
            drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(total, drop.Type.MaxStack) } };
        }
    }

    /// <summary>A Ritual favour is one item in its slot, priced before this: a larger stack, a full stack stays full.</summary>
    static void ImproveRitualOffer(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (kind != "ritual offer") return;
        var rng = Random.Shared;
        for (int i = 0; i < drops.Count; i++)
        {
            var drop = drops[i];
            if (!drop.Type.Stackable || drop.Type.MaxStack <= 1 || drop.Item.Corrupted || drop.Item.Mirrored || drop.Type.Quest is not null)
                continue;
            double scaled = Math.Max(1, (int)drop.Item.StackSize) * BalanceData.RitualOfferStackFactor;
            long total = (long)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0);
            drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(total, drop.Type.MaxStack) } };
        }
    }

    static void ImproveBlightChest(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (kind != "chest" || drops.Count == 0 || !id.StartsWith(BlightChest, StringComparison.Ordinal)) return;
        var rng = Random.Shared;
        var catalog = Game.ItemsFor(player);
        // Gear lanes (armour, weapons, trinkets, gems, maps, generic) paid almost nothing: most of them roll a currency-like
        // lane's loot instead (owner, December 25).
        if (GearBlightChests.Any(prefix => id.StartsWith(prefix, StringComparison.Ordinal))
            && rng.NextDouble() < BalanceData.BlightGearChestSwapChance)
        {
            string lane = PickLane(rng);
            var rolled = GameServer.Modules.Blight.BlightChests.RollChestItems(player, lane, drops[0].Item.ItemLevel, rng);
            var swapped = rolled.Select(item => catalog.ByHash(item.TypeHash) is { } type ? new ItemDrops.Drop(item, type) : (ItemDrops.Drop?)null)
                .OfType<ItemDrops.Drop>().ToList();
            if (swapped.Count > 0)
            {
                drops.Clear();
                drops.AddRange(swapped);
            }
        }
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
            double scaled = Math.Max(1, (int)drop.Item.StackSize)
                * (drop.Type.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal)
                    ? BalanceData.BlightScarabStackFactor : BalanceData.BlightChestStackFactor);
            long total = (long)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0);
            // The first stack keeps its place; the rest drop beside it in full stacks.
            int step = drop.Type.MaxStack;
            drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(total, step) } };
            for (long left = total - step; left > 0; left -= step)
                drops.Add(drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(left, step) } });
        }
    }

    static readonly string[] GearBlightChests =
    [
        "Metadata/Chests/BlightArmour", "Metadata/Chests/BlightWeapon", "Metadata/Chests/BlightTrinkets",
        "Metadata/Chests/BlightGems", "Metadata/Chests/BlightMaps", "Metadata/Chests/BlightGeneric",
    ];

    static string PickLane(Random rng)
    {
        int roll = rng.Next(BalanceData.BlightSwapLanes.Sum(lane => lane.Weight));
        foreach (var (lane, weight) in BalanceData.BlightSwapLanes)
            if ((roll -= weight) < 0) return lane;
        return BalanceData.BlightSwapLanes[0].Lane;
    }

    static HarbingerCatalog.ShardEntry PickShard(Random rng)
    {
        double roll = rng.NextDouble() * HarbingerCatalog.Shards.Sum(shard => shard.Weight);
        foreach (var shard in HarbingerCatalog.Shards)
            if ((roll -= shard.Weight) < 0) return shard;
        return HarbingerCatalog.Shards[0];
    }
}
