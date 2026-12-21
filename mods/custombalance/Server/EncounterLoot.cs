using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using GameServer.Core.Protocol.Instance;
using GameServer.Modules.Atlas;

static class EncounterLoot
{
    const string Currency = "Metadata/Items/Currency/";

    static readonly HashSet<string> OrdinaryCurrency = ItemDrops.Currency.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);

    sealed record MapChallenge(double Value);
    static readonly ConditionalWeakTable<MapMods, MapChallenge> MapChallenges = new();

    internal static void Register(IModContext mod, CustomBalanceSettings settings)
    {
        if (!settings.EncounterRewards) return;
        GameEvents.ChestDrops.Add(mod.Manifest.Id, (player, kind, id, drops) =>
            ImproveChests(player, kind, id, drops, settings.AffixLoot));
        GameEvents.GroundItemPreparing.Add(mod.Manifest.Id, (player, item) =>
            ImproveItem(player, item, settings.AffixLoot));
        GameEvents.ChestDrops.Add(mod.Manifest.Id, EldritchRewardLoot.DuplicateEncounterDrops);
    }

    internal readonly record struct Bonus(double Quality, double Quantity)
    {
        public double UpgradeChance => Math.Min(BalanceData.EncounterUpgradeChanceCap, Quality * BalanceData.EncounterUpgradeChanceFactor);
    }

    internal static Bonus RewardBonus(Player player, bool mapDifficulty = true, bool includeAltar = true)
    {
        if (player.Instance is null) return default;
        var map = Game.MapModsOf(player);
        if (map is null && !BalanceData.EndgameRewardAreas.Contains(player.Layout.Id) && ServerLevels.AreaLevel(player.Layout.Id) < BalanceData.EncounterRewardMinimumAreaLevel)
            return default;
        var stats = Game.PlayerStatValues(player);
        double rarity = Math.Max(0, (double)stats.GetValueOrDefault(Stat.BaseItemFoundRarityPlusPct)
            + stats.GetValueOrDefault(Stat.ItemFoundRarityPlusPct));
        double quantity = Math.Max(0, (double)stats.GetValueOrDefault(Stat.BaseItemFoundQuantityPlusPct)
            + stats.GetValueOrDefault(Stat.ItemFoundQuantityPlusPct));
        var altar = includeAltar ? EldritchRewardLoot.Stats(player) : null;
        return RewardBonus(rarity, quantity, map, mapDifficulty ? Game.MapRunOf(player)?.Mods ?? map : null,
            altar?.GetValueOrDefault(Stat.MapItemDropQuantityPlusPct) ?? 0,
            altar?.GetValueOrDefault(Stat.MapItemDropRarityPlusPct) ?? 0);
    }

    /// <summary>The character's Item Rarity raises the upgrade chance (Quality) and its Item Quantity the extra rewards and
    /// stack sizes (Quantity), as in the old game: rarity makes drops better, quantity makes more of them.</summary>
    static Bonus RewardBonus(double playerRarity, double playerQuantity, MapMods? map, MapMods? source, int altarQuantity, int altarRarity)
    {
        double character = playerRarity / (BalanceData.EncounterPlayerRarityHalfScore + playerRarity);
        double characterQuantity = playerQuantity / (BalanceData.EncounterPlayerQuantityHalfScore + playerQuantity);
        double rarity = EldritchRewardLoot.EffectiveBonus(map?.Rarity ?? 0, altarRarity);
        double quantity = EldritchRewardLoot.EffectiveBonus(map?.Quantity ?? 0, altarQuantity);
        double challenge = map is null || source is null ? 0 : MapChallenges.GetValue(map, current =>
        {
            var difficulty = MapAffixDifficulty.Factors(source, current);
            return new MapChallenge((difficulty.Map - 1) * BalanceData.EncounterMapDifficultyShare + (difficulty.Risk - 1));
        }).Value;
        return new Bonus(character + rarity / (BalanceData.EncounterMapRarityHalfScore + rarity) * BalanceData.EncounterMapRarityShare + challenge,
            quantity / (BalanceData.EncounterMapQuantityHalfScore + quantity) * BalanceData.EncounterMapQuantityShare
            + characterQuantity * BalanceData.EncounterPlayerQuantityShare + challenge * BalanceData.EncounterDifficultyQuantityShare);
    }

    static void ImproveChests(Player player, string kind, string id, List<ItemDrops.Drop> drops, bool mapDifficulty)
    {
        if (drops.Count == 0 || kind == "breach chest") return;
        var bonus = RewardBonus(player, mapDifficulty);
        if (bonus.Quality <= 0 && bonus.Quantity <= 0) return;
        var rng = Random.Shared;
        var catalog = Game.ItemsFor(player);
        var pool = Game.DropsFor(player);
        var league = Program.LeagueFor(player);
        var context = kind.Contains("strongbox", StringComparison.Ordinal)
            ? DropContext.Strongbox(areaId: player.Layout.Id, leagueId: league.Id, hardMode: league.HardMode)
            : DropContext.Container(areaId: player.Layout.Id, leagueId: league.Id, hardMode: league.HardMode);
        if (kind is not ("corrupted strongbox" or "ritual offer" or "ultimatum reward" or "expedition artifacts") &&
            rng.NextDouble() < Math.Min(BalanceData.EncounterExtraDropChanceCap, bonus.Quantity))
        {
            var bases = drops.Where(drop => IsEquipment(drop.Type) && drop.Type.Quest is null && !drop.Item.Corrupted && !drop.Item.Mirrored).ToArray();
            if (bases.Length > 0)
            {
                var seed = bases[rng.Next(bases.Length)];
                if (pool.RollBase(seed.Type, seed.Item.ItemLevel, MonsterRarity.Normal, rng,
                    increasedRarity: (int)(100 * bonus.Quality), context: context) is { } extra)
                    drops.Add(extra);
            }
        }

        bool singleOffer = kind is "ritual offer" or "ultimatum reward";
        int originalCount = drops.Count;
        if (!singleOffer && kind != "expedition artifacts" && rng.NextDouble() < Math.Min(BalanceData.EncounterExtraDropChanceCap, bonus.Quantity)
            && drops.Any(drop => IsCurrency(drop.Type)))
        {
            int level = Math.Max(1, drops.Max(drop => (int)drop.Item.ItemLevel));
            if (pool.CurrencyDrop(level, rng, weights: null, context) is { } extra)
                drops.Add(extra);
        }

        for (int i = 0; i < originalCount; i++)
        {
            var drop = drops[i];
            if (drop.Item.Corrupted || drop.Item.Mirrored || drop.Type.Quest is not null) continue;
            if (IsCurrency(drop.Type))
            {
                double moreCurrency = PositiveMapStat(player, Stat.MapCurrencyDropChancePlusPctFinalFromUberMod);
                int amount = ScaledStack(drop.Item.StackSize, drop.Type.MaxStack, bonus.Quantity + moreCurrency * BalanceData.EncounterCurrencyStackShare, rng);
                drop = drop with { Item = drop.Item with { StackSize = (ushort)amount } };
            }

            // Ritual offers go directly to inventory. Other rewards get their item bonuses at ground publication.
            if (kind is "ritual offer" or "expedition artifacts")
            {
                var item = ImproveItem(player, drop.Item, mapDifficulty, bonus);
                drop = new ItemDrops.Drop(item, catalog.ByHash(item.TypeHash) ?? drop.Type);
            }
            drops[i] = drop;
        }
    }

    static Item ImproveItem(Player player, Item item, bool mapDifficulty, Bonus? encounterBonus = null)
    {
        if (item.Corrupted || item.Mirrored || item.ContentData is { Count: > 0 }) return item;
        var catalog = Game.ItemsFor(player);
        if (catalog.ByHash(item.TypeHash) is not { Supported: true } type || type.Quest is not null) return item;
        bool equipment = item.Rarity == ItemRarity.Normal && item.Influences == ItemInfluence.None &&
            !item.Split && !item.Synthesised && item.FracturedCount == 0 &&
            IsEquipment(type) &&
            item.Mods.All(mod => mod.Section == ModSection.Implicit);
        if (!equipment && !IsEncounterStack(type)) return item;
        var bonus = encounterBonus ?? RewardBonus(player, mapDifficulty, includeAltar: false);
        if (bonus.Quality <= 0 && bonus.Quantity <= 0) return item;
        var rng = Random.Shared;
        if (equipment)
            return rng.NextDouble() < bonus.UpgradeChance &&
                Game.RollsFor(player).Roll(item, ItemRarity.Rare, rng) is { Rarity: ItemRarity.Rare } rolled
                ? rolled with { Identified = false } : item;

        var target = type;
        if (rng.NextDouble() < bonus.UpgradeChance && NextTier(type.Id) is { } next &&
            catalog.Find(next) is { Supported: true } upgraded && upgraded.MaxStack >= item.StackSize)
            target = upgraded;
        double extra = target.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal)
            ? PositiveMapStat(player, Stat.MapScarabDropChancePlusPctFinalFromUberMod) * BalanceData.EncounterScarabStackShare
            : target.Class == "DivinationCard"
                ? PositiveMapStat(player, Stat.MapDivinationCardDropChancePlusPctFinalFromQuality) * BalanceData.EncounterCardStackShare
                : 0;
        int amount = ScaledStack(item.StackSize, target.MaxStack, bonus.Quantity + extra, rng);
        return target == type
            ? amount == item.StackSize ? item : item with { StackSize = (ushort)amount }
            : ItemCatalog.Create(target) with { ItemLevel = item.ItemLevel, StackSize = (ushort)amount };
    }

    static double PositiveMapStat(Player player, uint stat)
    {
        double value = Math.Max(0, Game.MapModsOf(player)?.Get(stat) ?? 0);
        return value / (BalanceData.EncounterCategoryHalfScore + value);
    }

    static bool IsEquipment(ItemCatalog.BaseType type) =>
        ItemDrops.EquipmentClasses.Contains(type.Class) || type.Class is "Jewel" or "AbyssJewel";

    static bool IsCurrency(ItemCatalog.BaseType type) =>
        type.MaxStack > 1 && type.Class == "StackableCurrency" && type.Id.StartsWith(Currency, StringComparison.Ordinal)
        && OrdinaryCurrency.Contains(type.Id);

    static bool IsEncounterStack(ItemCatalog.BaseType type)
    {
        string id = type.Id;
        return type.MaxStack > 1 && (id is Currency + "HarvestSeedRed" or Currency + "HarvestSeedGreen" or Currency + "HarvestSeedBlue" or Currency + "CurrencyAfflictionShard" or "Metadata/Items/Heist/HeistCoin"
            || id.StartsWith(Currency + "CurrencyEssence", StringComparison.Ordinal)
            || id.StartsWith(Currency + "CurrencyAfflictionOrb", StringComparison.Ordinal)
            || id.StartsWith(Currency + "Mushrune", StringComparison.Ordinal)
            || id.StartsWith("Metadata/Items/Expedition/ExpeditionVendorCurrencyFaction", StringComparison.Ordinal)
            || id.StartsWith("Metadata/Items/Expedition/ExpeditionVendorRerollCurrency", StringComparison.Ordinal)
            || id.StartsWith("Metadata/Items/Chayula/", StringComparison.Ordinal) && id.EndsWith("Fruit", StringComparison.Ordinal)
            || id.StartsWith(Currency + "CurrencyLegion", StringComparison.Ordinal) && id.EndsWith("Shard", StringComparison.Ordinal)
            || id.StartsWith(Currency + "CurrencyBreach", StringComparison.Ordinal) && id.EndsWith("Shard", StringComparison.Ordinal)
            || id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal)
            || type.Class == "DivinationCard");
    }

    static string? NextTier(string id)
    {
        if (id.StartsWith(Currency + "CurrencyEssence", StringComparison.Ordinal) && id[^1] is >= '1' and < '7'
            && char.IsAsciiLetter(id[^2]))
            return id[..^1] + (char)(id[^1] + 1);
        if (id.StartsWith("Metadata/Items/Expedition/ExpeditionVendorCurrencyFaction", StringComparison.Ordinal)
            && id[^2] == '_' && id[^1] is >= '1' and < '4')
            return id[..^1] + (char)(id[^1] + 1);
        if (id.StartsWith(Currency, StringComparison.Ordinal) && BalanceData.OilUpgrades.GetValueOrDefault(id[Currency.Length..]) is string oil)
            return Currency + oil;
        return null;
    }

    static int ScaledStack(int amount, int maximum, double bonus, Random rng)
    {
        double expected = Math.Min(maximum, amount * (1 + bonus));
        int whole = (int)expected;
        return whole + (rng.NextDouble() < expected - whole ? 1 : 0);
    }
}

static class EldritchRewardLoot
{
    internal static IReadOnlyDictionary<uint, int>? Stats(Player player) =>
        EldritchInfluence.ContextOf(player)?.PlayerDropSnapshot;

    internal static double EffectiveBonus(int map, int altar) =>
        Math.Max(0, (100.0 + map) * Math.Max(BalanceData.MinimumAltarFactor, 1 + altar / 100.0) - 100);

    internal static void DuplicateEncounterDrops(Player player, string kind, string _, List<ItemDrops.Drop> drops)
    {
        if (drops.Count != 0 && Stats(player) is { Count: > 0 } stats)
            DuplicateDrops(drops, stats, kind is "ritual offer" or "ultimatum reward", Random.Shared);
    }

    static void DuplicateDrops(List<ItemDrops.Drop> drops, IReadOnlyDictionary<uint, int> stats, bool singleOffer, Random rng)
    {
        int originalCount = drops.Count;
        for (int i = 0; i < originalCount; i++)
        {
            var drop = drops[i];
            if (drop.Type.Quest is not null) continue;
            int chance = Chance(stats, drop);
            if (chance <= 0 || rng.Next(100) >= chance) continue;
            if (!singleOffer)
                drops.Add(drop);
            else if (drop.Type.MaxStack > drop.Item.StackSize)
                drops[i] = drop with
                {
                    Item = drop.Item with { StackSize = (ushort)Math.Min(drop.Type.MaxStack, drop.Item.StackSize * 2) },
                };
        }
    }

    static int Chance(IReadOnlyDictionary<uint, int> stats, ItemDrops.Drop drop)
    {
        // Match the native Atlas player-side classification used for monster drops.
        uint stat = drop.Type.Class switch
        {
            "StackableCurrency" when drop.Type.Id.StartsWith("Metadata/Items/Currency/", StringComparison.Ordinal)
                => Stat.PctChanceToDuplicateDroppedCurrency,
            "Active Skill Gem" or "Support Skill Gem" => Stat.PctChanceToDuplicateDroppedGems,
            "MapFragment" when drop.Type.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal)
                => Stat.PctChanceToDuplicateDroppedScarabs,
            "Map" or "MapKey" => Stat.PctChanceToDuplicateDroppedMaps,
            "DivinationCard" => Stat.PctChanceToDuplicateDroppedDivinationCards,
            _ when drop.Item.Rarity == ItemRarity.Unique => Stat.PctChanceToDuplicateDroppedUniques,
            _ => 0,
        };
        return stat == 0 ? 0 : stats.GetValueOrDefault(stat);
    }
}
