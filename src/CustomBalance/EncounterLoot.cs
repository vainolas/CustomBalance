using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using GameServer.Core.Protocol.Instance;
using GameServer.Modules.Atlas;
using GameServer.Modules.Breach;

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
        BreachRewardLoot.Register(mod, settings);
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
        var altar = includeAltar ? EldritchRewardLoot.Stats(player) : null;
        return RewardBonus(rarity, map, mapDifficulty ? Game.MapRunOf(player)?.Mods ?? map : null,
            altar?.GetValueOrDefault(Stat.MapItemDropQuantityPlusPct) ?? 0,
            altar?.GetValueOrDefault(Stat.MapItemDropRarityPlusPct) ?? 0);
    }

    static Bonus RewardBonus(double playerRarity, MapMods? map, MapMods? source, int altarQuantity, int altarRarity)
    {
        double character = playerRarity / (BalanceData.EncounterPlayerRarityHalfScore + playerRarity);
        double rarity = EldritchRewardLoot.EffectiveBonus(map?.Rarity ?? 0, altarRarity);
        double quantity = EldritchRewardLoot.EffectiveBonus(map?.Quantity ?? 0, altarQuantity);
        double challenge = map is null || source is null ? 0 : MapChallenges.GetValue(map, current =>
        {
            var difficulty = MapAffixDifficulty.Factors(source, current);
            return new MapChallenge((difficulty.Map - 1) * BalanceData.EncounterMapDifficultyShare + (difficulty.Risk - 1));
        }).Value;
        return new Bonus(character + rarity / (BalanceData.EncounterMapRarityHalfScore + rarity) * BalanceData.EncounterMapRarityShare + challenge,
            quantity / (BalanceData.EncounterMapQuantityHalfScore + quantity) * BalanceData.EncounterMapQuantityShare
            + character * BalanceData.EncounterPlayerQuantityShare + challenge * BalanceData.EncounterDifficultyQuantityShare);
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

static class BreachRewardLoot
{
    sealed class RewardState
    {
        internal readonly HashSet<byte> Completions = [];
        internal readonly HashSet<(byte Breach, int X, int Y)> Chests = [];

        internal RewardState(BreachEncounter.Encounter encounter)
        {
            foreach (var breach in encounter.Breaches)
            {
                if (breach.CompletionAwarded) Completions.Add(breach.Index);
                foreach (var chest in breach.Chests)
                    if (chest.Opened) Chests.Add((breach.Index, chest.X, chest.Y));
            }
        }
    }

    internal static void Register(IModContext mod, CustomBalanceSettings settings)
    {
        var rewards = new ConditionalWeakTable<InstanceState, RewardState>();
        GameEvents.AreaTick.Add(mod.Manifest.Id, start => start.Instance?.Map is not null
            ? (player, _) => AwardNewRewards(player, settings, rewards) : null);
    }

    static async Task AwardNewRewards(Player player, CustomBalanceSettings settings,
        ConditionalWeakTable<InstanceState, RewardState> rewards)
    {
        if (player.Closed || player.LeavingArea || player.Instance is not { Map: not null } instance ||
            BreachWorldHost.Current?.Unstable.Of(instance) is not { } encounter) return;

        var state = rewards.GetValue(instance, _ => new RewardState(encounter));
        var pending = new List<(string Kind, string Id, (int X, int Y) Cell)>();
        lock (state)
        {
            foreach (var breach in encounter.Breaches)
            {
                // In 0.8 the native Breach module does not publish ChestDrops for these rewards.
                if (breach.Stabilised && breach.CompletionAwarded && state.Completions.Add(breach.Index))
                    pending.Add(("breach completion", breach.Kills.ToString(CultureInfo.InvariantCulture), (breach.X, breach.Y)));
                foreach (var chest in breach.Chests)
                    if (chest.Opened && state.Chests.Add((breach.Index, chest.X, chest.Y)))
                        pending.Add(("breach chest", chest.IsLarge ? "coffer" : "hand", (chest.X, chest.Y)));
            }
        }
        foreach (var reward in pending)
        {
            if (player.Instance != instance || player.Closed || player.LeavingArea) break;
            List<ItemDrops.Drop> drops = [];
            Add(player, reward.Kind, reward.Id, drops, settings);
            foreach (var drop in drops)
                await BreachTables.DropGroundItem(player, reward.Cell, drop.Item, "Custom Balance Breach reward");
        }
    }

    internal static bool IsBreachMonster(DropRoll roll) =>
        roll.Player.Instance is { } instance && BreachWorldHost.Current?.Unstable.Of(instance) is { } encounter &&
        encounter.Breaches.Any(breach => breach.Monsters.Contains(roll.Monster.ObjectId) ||
            breach.FinalMonsters.Contains(roll.Monster.ObjectId) || breach.Bosses.Contains(roll.Monster.ObjectId));

    internal static void Add(Player player, string kind, string id, List<ItemDrops.Drop> drops, CustomBalanceSettings settings)
    {
        bool completion = kind == "breach completion";
        if (!completion && kind != "breach chest") return;
        if (Game.MapRunOf(player) is not { } run || Game.MapModsOf(player) is not { } map) return;

        var rng = Random.Shared;
        int level = Math.Clamp(run.Area.Level > 0 ? run.Area.Level : ServerLevels.AreaLevel(player.Layout.Id), 1, 100);
        var altar = EldritchRewardLoot.Stats(player);
        int altarQuantity = altar?.GetValueOrDefault(Stat.MapItemDropQuantityPlusPct) ?? 0;
        var difficulty = MapAffixDifficulty.Factors(run.Mods, map);
        double challenge = settings.AffixLoot ? difficulty.Map * difficulty.Risk : 1;
        var budget = Budget(map, run.Area.Tier, run.Mods.ExplicitMods.Count,
            altarQuantity, completion ? KillLootFactor(id, settings.AffixLoot) : 1, challenge, settings.MapLoot);
        var pool = Game.DropsFor(player);
        var league = Program.LeagueFor(player);
        var context = DropContext.Container(areaId: player.Layout.Id, leagueId: league.Id, hardMode: league.HardMode);

        if (!completion)
        {
            // Extra jets use the native chest pool. The original drops remain in the list.
            int rolls = Count(budget.ChestRolls * (id == "hand" ? 1 : BalanceData.BreachCofferRollFactor), rng);
            if (rolls > 0)
            {
                var stats = Game.PlayerStatValues(player);
                double playerRarity = (double)stats.GetValueOrDefault(Stat.BaseItemFoundRarityPlusPct)
                    + stats.GetValueOrDefault(Stat.ItemFoundRarityPlusPct);
                int altarRarity = altar?.GetValueOrDefault(Stat.MapItemDropRarityPlusPct) ?? 0;
                double rarity = EffectiveRarity(map.Rarity, playerRarity, altarRarity, challenge);
                drops.AddRange(pool.Container(level, rolls, BreachAtlas.From(player).BrequelMonsterRarityPct + (int)rarity,
                    rng, accepts: null, context: context));
            }
            return;
        }

        var weights = settings.MapLoot ? new DropWeights() : null;
        if (weights is not null) MapCurrencyLoot.ApplyWeights(weights, run.Mods, map);
        AddCompletionCurrency(pool, level, context, rng, weights, budget.CurrencyRolls, drops);
    }

    static double EffectiveRarity(int mapRarity, double playerRarity, int altarRarity, double challenge) =>
        (100 + EldritchRewardLoot.EffectiveBonus(mapRarity, altarRarity)) *
        (1 + ItemDrops.EffectivePlayerIir((int)Math.Clamp(playerRarity, 0, int.MaxValue)) / 100) *
        (1 + (challenge - 1) * BalanceData.MapDifficultyRarityShare) - 100;

    static double KillLootFactor(string reward, bool useAffixWeights)
    {
        if (double.TryParse(reward, NumberStyles.Float, CultureInfo.InvariantCulture, out double legacyScore))
            return KillFactor(legacyScore);

        using var document = JsonDocument.Parse(reward);
        var data = document.RootElement;
        double score = data.GetProperty("Score").GetDouble();
        if (useAffixWeights)
        foreach (var entry in data.GetProperty("Affixes").EnumerateObject())
        {
            ushort hash = ushort.Parse(entry.Name, CultureInfo.InvariantCulture);
            double contribution = entry.Value.GetDouble();
            var bonus = MonsterAffixLoot.For(hash);
            // The score from the module contains the original flat 15% for each affix.
            score += contribution * (bonus.Quantity - BalanceData.LegacyBreachAffixQuantity);
        }
        return KillFactor(score);
    }

    static double KillFactor(double score) =>
        double.IsFinite(score) && score >= 0 ? BalanceData.BreachBaseKillFactor + BalanceData.BreachMaxKillBonus * score / (BalanceData.BreachKillHalfScore + score) : 1;

    static void AddCompletionCurrency(ItemDrops pool, int level, DropContext context, Random rng,
        DropWeights? weights, double rolls, List<ItemDrops.Drop> drops)
    {
        int count = Count(rolls, rng);
        for (int i = 0; i < count; i++)
            if (pool.CurrencyDrop(level, rng, weights, context) is { } currency)
                drops.Add(currency);
    }

    internal static (double ChestRolls, double CurrencyRolls) Budget(MapMods map, int tier, int explicitAffixes,
        int altarQuantity, double killFactor, double challenge, bool mapLootProgression = true)
    {
        double quantity = Math.Max(0, 1 + map.Quantity / 100.0) * Math.Max(BalanceData.MinimumAltarFactor, 1 + altarQuantity / 100.0);
        double currency = BalanceData.MoreCurrencyFactor(map);

        double ordinary = mapLootProgression ? MapLootProgression.OrdinaryFactor(tier, explicitAffixes, currency) : 1;
        double currencyBudget = Math.Max(0, currency + ordinary - 1);
        return (Math.Min(BalanceData.BreachChestRollCap, quantity * BalanceData.BreachChestBaseRolls * challenge), Math.Min(BalanceData.BreachCurrencyRollCap, BalanceData.BreachCurrencyBaseRolls * quantity * currencyBudget * killFactor * challenge));
    }

    static int Count(double expected, Random rng)
    {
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
