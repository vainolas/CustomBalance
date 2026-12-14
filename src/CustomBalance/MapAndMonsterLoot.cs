using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;

static class MapAndMonsterLoot
{
    internal static void Register(IModContext mod, CustomBalanceSettings settings)
    {
        if (settings.Scarabs && settings.MapLoot)
            GameEvents.MapOpening.Add(mod.Manifest.Id, OtherScarabEffects.ApplyMapOpening);
        if (settings.PantheonTouched || settings.AffixLoot || settings.MapLoot || settings.ItemDropOverrides)
            GameEvents.Drops.Add(mod.Manifest.Id, roll => ImproveMonsterDrops(roll, settings));
    }

    static void ImproveMonsterDrops(DropRoll roll, CustomBalanceSettings settings)
    {
        if (settings.ItemDropOverrides)
        {
            roll.MapRelated *= BalanceData.MapDropChance;
            foreach (var (id, factor) in BalanceData.ItemWeightOverrides)
                roll.Weights.Items[id] = roll.Weights.Item(id) * factor;
            roll.Changes.Add(static (drop, _) => BalanceData.ItemWeightOverrides.GetValueOrDefault(drop.Type.Id, 1) == 0
                ? [] : [drop]);
        }

        if (!(settings.PantheonTouched || settings.AffixLoot || settings.MapLoot)) return;

        var player = roll.Player;
        var monster = player.Area.Monsters.GetValueOrDefault(roll.Monster.ObjectId)
            ?? player.Area.DormantMonsters.GetValueOrDefault(roll.Monster.ObjectId);
        bool touched = settings.PantheonTouched && monster is not null && PantheonLoot.IsTouched(monster);
        if (settings.AffixLoot && monster is not null)
        {
            double quantity = 1, rarity = 1;
            foreach (var affix in monster.Mods.Affixes)
            {
                var bonus = MonsterAffixLoot.For(affix.Hash);
                quantity += bonus.Quantity;
                rarity += bonus.Rarity;
            }
            roll.Quantity *= quantity;
            roll.Rarity *= rarity;
        }

        if (player.Instance?.Map is not { } map || map.Area.Hash16 != player.Layout.Hash)
        {
            if (touched) PantheonLoot.ApplyConversion(roll, null);
            return;
        }

        var effective = Game.MapModsOf(player) ?? map.Mods;
        if (settings.MapLoot)
        {
            roll.Quantity *= BalanceData.MapQuantityAndRarity * MapLootProgression.OrdinaryFactor(
                map.Area.Tier, map.Mods.ExplicitMods.Count, BalanceData.MoreCurrencyFactor(effective));
            roll.Rarity *= BalanceData.MapQuantityAndRarity;
        }
        if (settings.AffixLoot)
        {
            var (difficulty, risk) = MapAffixDifficulty.Factors(map.Mods, effective);
            double challenge = difficulty * risk;
            roll.Quantity *= challenge;
            roll.Rarity *= 1 + (challenge - 1) * BalanceData.MapDifficultyRarityShare;
        }
        if (settings.MapLoot)
        {
            roll.Weights.Scarabs *= BalanceData.MapCardAndScarabWeight;
            roll.Weights.Cards *= BalanceData.MapCardAndScarabWeight;
            MapCurrencyLoot.ApplyWeights(roll.Weights, map.Mods, effective);
            if (!touched && !BreachRewardLoot.IsBreachMonster(roll))
                roll.Weights.Currency *= roll.Monster.Rarity is MonsterRarity.Rare or MonsterRarity.Unique
                    ? BalanceData.RareAndUniqueMapCurrencyWeight : BalanceData.MapCurrencyWeight;
        }
        if (settings.Scarabs && settings.MapLoot)
            OtherScarabEffects.ApplyDrops(roll, map.Mods, monster);
        if (touched)
            PantheonLoot.ApplyConversion(roll, effective);
    }
}

static class MapAffixDifficulty
{
    sealed record Difficulty(double Map, double Risk);
    static readonly ConditionalWeakTable<MapMods, ConditionalWeakTable<MapMods, Difficulty>> MapDifficulties = new();

    internal static (double Map, double Risk) Factors(MapMods source, MapMods effective)
    {
        var result = MapDifficulties.GetOrCreateValue(source)
            .GetValue(effective, current => CalculateMapDifficulty(source, current));
        return (result.Map, result.Risk);
    }

    static Difficulty CalculateMapDifficulty(MapMods source, MapMods effective)
    {
        var baseStats = new Dictionary<uint, int>();
        var riskStats = new Dictionary<uint, int>();
        double baseScore = source.ExplicitMods.Sum(affix => MapAffixWeight(affix.Keys, baseStats));
        double riskScore = 0;
        int riskAffixes = 0;
        foreach (string flag in source.ContentFlags)
        {
            if (!flag.StartsWith(BalanceData.RiskAffixPrefix, StringComparison.Ordinal) ||
                !ushort.TryParse(flag.AsSpan(BalanceData.RiskAffixPrefix.Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out ushort hash))
                continue;

            riskAffixes++;
            riskScore += Program.Items.Mods.ByHash(hash) is { } mod
                ? MapAffixWeight(mod.Stats.Select(stat => stat.Id).Distinct(), riskStats)
                : BalanceData.DefaultMapAffixWeight;
        }

        // Maps opened before Risk stored its affix IDs still get a weight for those mods.
        baseScore += BalanceData.DefaultMapAffixWeight * Math.Max(0, effective.Get(Stat.MapNumberOfAdditionalMods) - riskAffixes);

        double baseMagnitude = 0, riskMagnitude = 0;
        foreach (uint stat in baseStats.Keys.Union(riskStats.Keys))
        {
            double magnitude = BalanceData.MapAffixes[stat].Magnitude(effective.Get(stat));
            int fromRisk = riskStats.GetValueOrDefault(stat);
            double riskShare = (double)fromRisk / (fromRisk + baseStats.GetValueOrDefault(stat));
            riskMagnitude += magnitude * riskShare;
            baseMagnitude += magnitude * (1 - riskShare);
        }

        // Rank each affix once, then add a separate contribution for the actual scaled combat stats.
        baseScore += baseMagnitude;
        riskScore += riskMagnitude;
        double mapFactor = 1 + (BalanceData.MaxMapDifficultyFactor - 1) * baseScore / (1 + baseScore);
        double riskFactor = 1 + BalanceData.MaxRiskDifficultyBonus * riskScore / (BalanceData.RiskDifficultyHalfScore + riskScore);

        return new(mapFactor, riskFactor);
    }

    static double MapAffixWeight(IEnumerable<uint> stats, Dictionary<uint, int> contributors)
    {
        double weight = BalanceData.DefaultMapAffixWeight;
        foreach (uint stat in stats)
        {
            if (!BalanceData.MapAffixes.TryGetValue(stat, out var danger)) continue;
            weight = Math.Max(weight, danger.Weight);
            if (danger.Reference != 0) contributors[stat] = contributors.GetValueOrDefault(stat) + 1;
        }
        return weight;
    }
}

static class MonsterAffixLoot
{
    internal readonly record struct Bonus(double Quantity, double Rarity);

    internal static Bonus For(ushort hash) =>
        Game.MonsterModRolls.Mods.ByHash(hash) is { } mod && BalanceData.MonsterAffixes.TryGetValue(mod.Id, out var bonus)
            ? bonus
            : BalanceData.DefaultMonsterAffixBonus;
}

static class MapLootProgression
{
    internal static double OrdinaryFactor(int tier, int explicitAffixes, double moreCurrency)
    {
        if (tier <= 0) return 1;
        double tierBonus = BalanceData.FirstTierLootBonus + BalanceData.LootBonusPerTier * (Math.Min(tier, BalanceData.LastLootTier) - 1);
        // Keep the main benefit on low-investment maps. More Currency has its own roll budget.
        double tierFactor = 1 + tierBonus / Math.Sqrt(Math.Max(1, moreCurrency));
        double affixFactor = 1 + BalanceData.LootBonusPerAdditionalAffix * Math.Max(0, explicitAffixes - BalanceData.BaseMapAffixCount);
        return tierFactor * affixFactor;
    }
}

static class MapCurrencyLoot
{
    sealed record Profile(IReadOnlyDictionary<string, double> Factors);

    static readonly ConditionalWeakTable<MapMods, ConditionalWeakTable<MapMods, Profile>> Profiles = new();

    internal static void ApplyWeights(DropWeights weights, MapMods source, MapMods effective)
    {
        foreach (var (id, factor) in Profiles.GetOrCreateValue(source)
            .GetValue(effective, map => BuildProfile(source, map)).Factors)
            weights.Items[id] = weights.Item(id) * factor;
    }

    static Profile BuildProfile(MapMods source, MapMods effective)
    {
        var (map, risk) = MapAffixDifficulty.Factors(source, effective);
        double challenge = map * risk;
        double exponent = challenge <= BalanceData.RiskCurrencyDifficulty
            ? BalanceData.OrdinaryCurrencyPenalty - BalanceData.RiskCurrencyPenaltyReduction * Math.Clamp((challenge - BalanceData.OrdinaryCurrencyDifficulty) / (BalanceData.RiskCurrencyDifficulty - BalanceData.OrdinaryCurrencyDifficulty), 0, 1)
            : BalanceData.RiskCurrencyPenalty * Math.Clamp((BalanceData.FullCurrencyWeightDifficulty - challenge) / (BalanceData.FullCurrencyWeightDifficulty - BalanceData.RiskCurrencyDifficulty), 0, 1);

        return new(CurrencyWeights.NativeWeights
            .Where(entry => exponent > 0 && entry.Value < BalanceData.RareCurrencyWeightCutoff)
            .ToDictionary(entry => entry.Key, entry => Math.Pow(entry.Value / BalanceData.RareCurrencyWeightCutoff, exponent), StringComparer.Ordinal));
    }
}

static class CurrencyWeights
{
    internal static IReadOnlyDictionary<string, double> NativeWeights => BalanceData.NativeCurrencyWeights;

    internal static bool IsNative(ItemCatalog.BaseType type) => NativeWeights.ContainsKey(type.Id);

    internal static DropWeights NativeFactors(Func<double, double> multiplier)
    {
        var weights = new DropWeights();
        foreach (var (id, value) in NativeWeights)
            weights.Items[id] = multiplier(value);
        return weights;
    }
}
