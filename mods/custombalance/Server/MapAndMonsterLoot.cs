using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;

static class MapAndMonsterLoot
{
    internal static void Register(IModContext mod, CustomBalanceSettings settings)
    {
        if (settings.Scarabs && settings.MapLoot)
            GameEvents.MapOpening.Add(mod.Manifest.Id, OtherScarabEffects.ApplyMapOpening);
        if (settings.PantheonTouched || settings.AffixLoot || settings.MapLoot)
            GameEvents.Drops.Add(mod.Manifest.Id, roll => ImproveMonsterDrops(roll, settings));
    }

    static void ImproveMonsterDrops(DropRoll roll, CustomBalanceSettings settings)
    {
        if (!(settings.PantheonTouched || settings.AffixLoot || settings.MapLoot)) return;

        var player = roll.Player;
        var monster = player.Area.Monsters.GetValueOrDefault(roll.Monster.ObjectId)
            ?? player.Area.DormantMonsters.GetValueOrDefault(roll.Monster.ObjectId);
        bool touched = settings.PantheonTouched && monster is not null && PantheonLoot.IsTouched(monster);
        if (player.Instance?.Map is not { } map || map.Area.Hash16 != player.Layout.Hash)
        {
            if (settings.AffixLoot && monster is not null)
                MonsterAffixLoot.Apply(roll, monster);
            if (touched) PantheonLoot.ApplyConversion(roll, null);
            return;
        }

        var effective = Game.MapModsOf(player) ?? map.Mods;
        double difficultyQuantity = 1;
        if (settings.AffixLoot)
        {
            double bonus = BalanceData.DifficultyQuantityPerPoint * MapAffixDifficulty.Points(map.Mods, effective);
            difficultyQuantity = 1 + bonus;
            roll.Quantity *= difficultyQuantity;
            // The difficulty's rarity adds to the player's increased rarity, as increased rarity does in the game
            // (owner, December 21): the server multiplies the player's factor by the map's, so scale it by (p + d) / p.
            double playerRarity = PlayerRarityFactor(player, roll.Monster.Rarity);
            if (playerRarity > 0.01)
                roll.Rarity *= (playerRarity + bonus * BalanceData.MapDifficultyRarityShare) / playerRarity;
        }
        if (settings.Scarabs && settings.MapLoot)
            OtherScarabEffects.ApplyDrops(roll, map.Mods, monster);
        double conversionCorrection = settings.AffixLoot && monster is not null
            ? MonsterAffixLoot.Apply(roll, monster) : 1;
        // The converted drops already hold the difficulty's quantity: the payout's own quantity factor leaves it out
        // (December 21: one Brine King-touched rare on a 2 Risk map paid 122 Divine Orbs).
        if (touched)
            PantheonLoot.ApplyConversion(roll, effective, conversionCorrection / difficultyQuantity);
    }

    /// <summary>The player's item rarity factor as the server's kill roll counts it (its diminishing returns included,
    /// without the kill's shocked or frozen extras): 1 + effective increased rarity / 100.</summary>
    static double PlayerRarityFactor(Player player, MonsterRarity monster)
    {
        var stats = Game.PlayerStatValues(player);
        long raw = (long)stats.GetValueOrDefault(Stat.BaseItemFoundRarityPlusPct) + stats.GetValueOrDefault(Stat.ItemFoundRarityPlusPct)
            + (monster == MonsterRarity.Magic ? stats.GetValueOrDefault(Stat.MagicMonsterDroppedItemRarityPlusPct) : 0)
            + (monster == MonsterRarity.Unique ? stats.GetValueOrDefault(Stat.UniqueMonsterDroppedItemRarityPlusPct) : 0);
        return Math.Max(0, 100 + ItemDrops.EffectivePlayerIir((int)Math.Clamp(raw, int.MinValue, int.MaxValue))) / 100;
    }
}

static class MapAffixDifficulty
{
    sealed record Difficulty(double Map, double Risk);
    static readonly ConditionalWeakTable<MapMods, ConditionalWeakTable<MapMods, Difficulty>> MapDifficulties = new();

    sealed record StockPoints(double Value);
    static readonly ConditionalWeakTable<MapMods, ConditionalWeakTable<MapMods, StockPoints>> MapPoints = new();

    /// <summary>The map's difficulty points for monster loot (<see cref="BalanceData.DifficultyQuantityPerPoint"/>): each
    /// explicit affix and each Risk modifier scores its weight plus the magnitude of its stock values (a Risk modifier's
    /// rolled values are not kept, so its range's middle), never the values the chisels scaled.</summary>
    internal static double Points(MapMods source, MapMods effective) =>
        MapPoints.GetOrCreateValue(source).GetValue(effective, current => new(CalculatePoints(source, current))).Value;

    static double CalculatePoints(MapMods source, MapMods effective)
    {
        double points = source.ExplicitMods.Sum(affix => AffixPoints(affix.Select(entry => (entry.Key, (double)entry.Value))));
        int riskAffixes = 0;
        foreach (string flag in source.ContentFlags)
        {
            if (!flag.StartsWith(BalanceData.RiskAffixPrefix, StringComparison.Ordinal) ||
                !ushort.TryParse(flag.AsSpan(BalanceData.RiskAffixPrefix.Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out ushort hash))
                continue;

            riskAffixes++;
            points += Program.Items.Mods.ByHash(hash) is { } mod
                ? AffixPoints(Enumerable.Range(0, mod.Stats.Count)
                    .Select(i => (mod.Stats[i].Id, (mod.RangeAt(i).Min + mod.RangeAt(i).Max) / 2.0)))
                : BalanceData.DefaultMapAffixWeight;
        }
        // Maps opened before Risk stored its affix IDs still get a weight for those mods.
        points += BalanceData.DefaultMapAffixWeight * Math.Max(0, effective.Get(Stat.MapNumberOfAdditionalMods) - riskAffixes);
        return points;
    }

    static double AffixPoints(IEnumerable<(uint Stat, double Value)> stats)
    {
        double weight = BalanceData.DefaultMapAffixWeight, magnitude = 0;
        foreach (var (stat, value) in stats)
        {
            if (!BalanceData.MapAffixes.TryGetValue(stat, out var danger)) continue;
            weight = Math.Max(weight, danger.Weight);
            magnitude += danger.Magnitude((int)Math.Round(value));
        }
        return weight + magnitude;
    }

    /// <summary>The saturating map and Risk factors encounter chests use (<c>EncounterLoot</c>).</summary>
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
