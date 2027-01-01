using GameServer.Core.Protocol.Instance;

static class PantheonLoot
{
    internal static void EnableLevelingTouches(string owner)
    {
        foreach (string id in BalanceData.PantheonAffixes)
            if (Game.MonsterModRolls.Mods.ById(id) is { Level: > BalanceData.PantheonFirstMonsterLevel } mod)
                Game.MonsterModRolls.Mods.Register(owner, mod with { Level = BalanceData.PantheonFirstMonsterLevel });
    }

    /// <summary>Pantheon-touched rares come only from the game's own rare monster modifiers: a player
    /// must not be able to add them by hand, so the Scarab of Divinity's three (its MapFragmentMods stat) are removed.</summary>
    internal static void BlockAddedTouchedMonsters(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        const uint stat = Stat.MapRareMonstersPantheonTouchedNum;
        if (opening.Mods.Fragments.GetValueOrDefault(stat) != 0)
            request.Opening = opening with { Mods = opening.Mods.WithFragmentStat(stat, 0) };
    }

    internal static bool IsTouched(SpawnedMonster monster) =>
        monster.Rarity == MonsterRarity.Rare && monster.Mods.Affixes.Any(affix =>
            Game.MonsterModRolls.Mods.ByHash(affix.Hash) is { } mod && BalanceData.PantheonAffixes.Contains(mod.Id));

    internal static void ApplyConversion(DropRoll roll, MapMods? map, double conversionCorrection = 1)
    {
        if (map is not null)
            MapPantheonConversion.Register(roll, map, BalanceData.MoreCurrencyFactor(map), conversionCorrection);
        else if (Game.IsCampaignCombatArea(roll.Player.Layout.Id))
            CampaignPantheonLoot.Register(roll);
    }

    internal static bool IsEquipment(ItemCatalog.BaseType type) =>
        ItemDrops.EquipmentClasses.Contains(type.Class) || type.Class is "Jewel" or "AbyssJewel";

    internal static string? ConvertibleUniqueTier(ItemDrops.Drop drop, ItemCatalog catalog, UniqueCatalog uniques, ItemDrops pool)
    {
        var definition = uniques.All.FirstOrDefault(unique =>
            catalog.Find(unique.BaseTypeId)?.Hash == drop.Item.TypeHash &&
            uniques.NameWord(unique) is { } word && drop.Item.NameWords.Contains(word));
        if (definition is null || pool.UniqueWeight(definition.Name) <= 0) return null;
        string tier = pool.UniqueTierOf(definition.Name);
        return BalanceData.CanConvert(definition.Name, tier) ? tier : null;
    }

    internal static IEnumerable<ItemDrops.Drop> Stacks(ItemDrops.Drop seed, int amount)
    {
        while (amount > 0)
        {
            ushort count = (ushort)Math.Min(amount, BigStacks.Of(seed.Type));
            yield return seed with { Item = seed.Item with { StackSize = count } };
            amount -= count;
        }
    }
}

static class CampaignPantheonLoot
{
    internal readonly record struct RewardFloor(string CurrencyId, int FirstLevel, int LevelsPerUnit)
    {
        internal int MinimumAt(int level) => level < FirstLevel ? 0 : 1 + (level - FirstLevel) / LevelsPerUnit;
    }

    internal static void Register(DropRoll roll)
    {
        var pool = Game.DropsFor(roll.Player);
        var catalog = Game.ItemsFor(roll.Player);
        var uniques = Game.UniquesFor(roll.Player);
        var league = Program.LeagueFor(roll.Player);
        var context = DropContext.MonsterKill(roll.Monster.Rarity, varietyId: roll.Monster.VarietyId,
            areaId: roll.Player.Layout.Id, leagueId: league.Id, hardMode: league.HardMode);
        roll.Changes.Add((drop, rng) => roll.Cancel ? [drop] : Convert(drop, catalog, uniques, pool, roll.Monster.Level, context, rng));
        roll.AddTransform(drops =>
        {
            if (!roll.Cancel)
                ApplyRewardFloor(drops, pool, roll.Monster.Level, context, BalanceData.PantheonBaselineReward, Random.Shared);
        });
    }

    internal static void ApplyRewardFloor(List<ItemDrops.Drop> drops, ItemDrops pool, int level,
        DropContext context, RewardFloor reward, Random rng)
    {
        int missing = reward.MinimumAt(level) -
            drops.Where(drop => drop.Type.Id == reward.CurrencyId).Sum(drop => drop.Item.StackSize);
        if (missing <= 0) return;

        if (pool.CurrencyDrop(level, rng, weights: null, context, type => type.Id == reward.CurrencyId && Accepts(type) && CurrencyWeights.IsNative(type)) is { } seed)
            drops.AddRange(PantheonLoot.Stacks(seed, missing));
    }

    internal static IEnumerable<ItemDrops.Drop> Convert(ItemDrops.Drop drop, ItemCatalog catalog, UniqueCatalog uniques,
        ItemDrops pool, int level, DropContext context, Random rng)
    {
        if (drop.Type.Quest is not null || !PantheonLoot.IsEquipment(drop.Type) ||
            (drop.Item.Rarity == ItemRarity.Unique && PantheonLoot.ConvertibleUniqueTier(drop, catalog, uniques, pool) is null))
        {
            yield return drop;
            yield break;
        }

        var (minimum, maximum, preference) = drop.Item.Rarity switch
        {
            ItemRarity.Unique => BalanceData.PantheonUniqueRoll,
            ItemRarity.Rare => BalanceData.PantheonRareRoll,
            ItemRarity.Magic => BalanceData.PantheonMagicRoll,
            _ => BalanceData.PantheonNormalRoll,
        };
        var primary = CurrencyWeights.NativeFactors(weight => WeightFactor(weight, level, preference));
        if (pool.CurrencyDrop(level, rng, primary, context, AcceptsNative) is not { } converted)
        {
            yield return drop;
            yield break;
        }

        foreach (var stack in PantheonLoot.Stacks(converted, rng.Next(minimum, maximum + 1)))
            yield return stack;

        // Extra volume comes from a second common draw. The primary draw keeps its original stack size.
        var common = CurrencyWeights.NativeFactors(weight => weight < BalanceData.PantheonCommonWeight ? 0 : WeightFactor(weight, level, BalanceData.PantheonCommonPreference));
        if (pool.CurrencyDrop(level, rng, common, context, AcceptsNative) is { } extra)
        {
            double progress = Math.Clamp((level - BalanceData.PantheonLateBonusStart) / BalanceData.PantheonLateBonusSpan, 0, 1);
            int lateBonus = (rng.NextDouble() < progress ? 1 : 0) + (rng.NextDouble() < progress ? 1 : 0);
            foreach (var stack in PantheonLoot.Stacks(extra, rng.Next(maximum + BalanceData.PantheonCommonStackMinExtra, maximum + BalanceData.PantheonCommonStackMaxExtra + 1) + lateBonus))
                yield return stack;
        }
    }

    static double WeightFactor(double weight, int level, double preference)
    {
        if (weight <= 0) return 0;
        double threshold = 1 + Math.Ceiling(BalanceData.PantheonWeightThresholdSlope * Math.Max(0, Math.Log2(BalanceData.PantheonReferenceWeight / weight)));
        double progress = Math.Clamp((level - threshold + 1) / BalanceData.PantheonWeightRampLevels, 0, 1);
        return progress * Math.Pow(BalanceData.PantheonReferenceWeight / weight, preference);
    }

    static bool AcceptsNative(ItemCatalog.BaseType type) => Accepts(type) && CurrencyWeights.IsNative(type);

    static bool Accepts(ItemCatalog.BaseType type) =>
        type is { Class: "StackableCurrency", Quest: null, MaxStack: > 1 };
}

static class MapPantheonConversion
{
    internal static void Register(DropRoll roll, MapMods map, double currencyFactor, double conversionCorrection)
    {
        var player = roll.Player;
        var catalog = Game.ItemsFor(player);
        var uniques = Game.UniquesFor(player);
        var pool = Game.DropsFor(player);
        if (currencyFactor <= 0 ||
            catalog.Find(CurrencyEffects.DivineOrb) is not { Supported: true, MaxStack: > 0 } ||
            catalog.Find(CurrencyEffects.ChaosOrb) is not { Supported: true, MaxStack: > 0 })
            return;

        // Item Quantity sizes the pile, as in the old game (owner, December 20): Item Rarity only improves the rarity of
        // what drops, so it no longer multiplies the payout.
        var stats = Game.PlayerStatValues(player);
        int playerQuantity = (int)Math.Clamp((long)stats.GetValueOrDefault(Stat.BaseItemFoundQuantityPlusPct)
            + stats.GetValueOrDefault(Stat.ItemFoundQuantityPlusPct), 0, int.MaxValue);
        double quantityFactor = 1 + ItemDrops.EffectivePlayerIiq(playerQuantity);
        double areaQuantity = Math.Max(0, 1 + map.Quantity / 100.0);
        roll.AddTransform(drops =>
        {
            if (roll.Cancel) return;
            // LocalExile 0.8 already applies party currency scaling to the source drops.
            double multiplier = Math.Sqrt(roll.Quantity * conversionCorrection * areaQuantity * currencyFactor) * quantityFactor;
            Convert(drops, catalog, uniques, pool, multiplier, Random.Shared);
        });
    }

    internal static void Convert(List<ItemDrops.Drop> drops, ItemCatalog catalog, UniqueCatalog uniques,
        ItemDrops pool, double multiplier, Random rng)
    {
        if (!double.IsFinite(multiplier) || multiplier <= 0 ||
            catalog.Find(CurrencyEffects.DivineOrb) is not { Supported: true, MaxStack: > 0 } divine ||
            catalog.Find(CurrencyEffects.ChaosOrb) is not { Supported: true, MaxStack: > 0 } chaos)
            return;

        double baseValue = 0;
        var kept = new List<ItemDrops.Drop>(drops.Count);
        foreach (var drop in drops)
        {
            double value = ChaosValue(drop, catalog, uniques, pool);
            if (value > 0)
                baseValue += value * Math.Max(1, (int)drop.Item.StackSize);
            else
                kept.Add(drop);
        }

        if (baseValue <= 0) return;
        double expected = Math.Min(int.MaxValue - 1, baseValue * multiplier);
        int payout = (int)expected;
        if (rng.NextDouble() < expected - payout) payout++;
        kept.AddRange(PantheonLoot.Stacks(new(ItemCatalog.Create(divine), divine), payout / BalanceData.ChaosPerDivine));
        kept.AddRange(PantheonLoot.Stacks(new(ItemCatalog.Create(chaos), chaos), payout % BalanceData.ChaosPerDivine));
        drops.Clear();
        drops.AddRange(kept);
    }

    static double ChaosValue(ItemDrops.Drop drop, ItemCatalog catalog, UniqueCatalog uniques, ItemDrops pool)
    {
        if (drop.Type.Quest is not null || drop.Type.Class == ItemDrops.GoldClass)
            return 0;
        if (drop.Item.Rarity == ItemRarity.Unique)
            return BalanceData.BaseChaosForTier(PantheonLoot.ConvertibleUniqueTier(drop, catalog, uniques, pool));
        if (PantheonLoot.IsEquipment(drop.Type))
            return drop.Item.Rarity switch
            {
                ItemRarity.Rare => BalanceData.PantheonRareEquipmentChaos,
                ItemRarity.Magic => BalanceData.PantheonMagicEquipmentChaos,
                _ => BalanceData.PantheonNormalEquipmentChaos,
            };

        return BalanceData.BaseChaosForOtherItem(drop.Type.Id);
    }
}
