using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;

static class AvariceScaling
{
    const string CurrencyPrefix = "Metadata/Items/Currency/CurrencyMapQuality";
    const string CurrencyApplications = "avarice-scaling:applications";
    const string RarityApplications = "avarice-scaling:rarity-applications";
    const string ScarabApplications = "avarice-scaling:scarab-applications";
    const string AffixStepsFlag = "avarice-scaling:affix-steps:";
    const string ScarabChiselFlag = "avarice-scaling:scarab-chiselled";

    static readonly Regex MonsterStatName = new(
        @"^map_(?:(?:normal|magic|rare|unique|non_unique)_)?(?:monsters?|boss)_",
        RegexOptions.CultureInvariant);
    static readonly Regex RewardOrMetadata = new(
        @"_(?:drop|drops|reward|rewards|experience|quantity|rarity|hash|index|id)(?:_|$)",
        RegexOptions.CultureInvariant);

    static bool IsNumericMonsterAffix(uint stat)
    {
        if (ClientTables.TableOrEmpty("Stats").Row((int)stat - 1) is not { } row
            || row.Int("Semantics") is not (1 or 3 or 6 or 7)
            || row.Text("Id") is not { } id
            || !MonsterStatName.IsMatch(id) || RewardOrMetadata.IsMatch(id))
            return false;
        return row.BoolOrNull("IsScalable") == true;
    }

    internal static void Register(IModContext mod)
    {
        GameEvents.CurrencyUse.Add(mod.Manifest.Id, UseChisel);
        GameEvents.MapOpening.Add(mod.Manifest.Id, ScaleMap);
        GameEvents.Drops.Add(mod.Manifest.Id, AddOverflowScarabs);
        GameEvents.ItemExtraMods.Add(mod.Manifest.Id, ChiselTooltipMods);
        // The display projection is optional on unpatched Gateways.
        if (typeof(GameEvents).GetField("ItemDisplayMods")?.GetValue(null)
            is GameEvent<Func<Item, IReadOnlyList<ItemMod>?>> displayMods)
            displayMods.Add(mod.Manifest.Id, ScaleDisplayedAffixes);
    }

    static IReadOnlyList<ItemMod>? ScaleDisplayedAffixes(Item item)
    {
        if (item.ContentData is null ||
            !item.Components.Contains("Map") && !item.Components.Contains("MapKey")) return null;
        var count = Applications(item, CurrencyApplications) + Applications(item, RarityApplications)
            + Applications(item, ScarabApplications);
        if (count.IsZero) return null;

        decimal multiplier = AffixMultiplier(count);
        var catalog = Program.Items.Mods;
        var totals = new Dictionary<uint, long>();
        return [.. item.Mods.Select(mod =>
        {
            if (mod.Section != ModSection.Explicit || catalog.ByHash(mod.Hash) is not { } row) return mod;
            var values = mod.Values.ToArray();
            for (int i = 0; i < Math.Min(values.Length, row.Stats.Count); i++)
            {
                uint stat = row.Stats[i].Id;
                long before = totals.GetValueOrDefault(stat);
                long after = totals[stat] = before + values[i];
                values[i] = (int)Math.Clamp(ScaleAffix(stat, after, multiplier) - ScaleAffix(stat, before, multiplier),
                    int.MinValue, int.MaxValue);
            }
            return mod with { Values = values };
        })];
    }

    static IReadOnlyList<ItemMod>? ChiselTooltipMods(Item item)
    {
        if (item.ContentData is null ||
            !item.Components.Contains("Map") && !item.Components.Contains("MapKey")) return null;

        List<ItemMod> display = [];
        Add(CurrencyApplications, BalanceData.CurrencyChiselDisplayHash);
        Add(RarityApplications, BalanceData.RarityChiselDisplayHash);
        Add(ScarabApplications, BalanceData.ScarabChiselDisplayHash);
        return display.Count > 0 ? display : null;

        void Add(string key, ushort hash)
        {
            int bonus = (int)BigInteger.Min(Applications(item, key) * BalanceData.RewardPerChisel, BalanceData.MaxRewardBonus);
            if (bonus > 0) display.Add(new ItemMod(ModSection.Hidden, hash, [bonus]));
        }
    }

    static Task UseChisel(CurrencyUseContext context)
    {
        string? key = Program.Items.ByHash(context.Currency.TypeHash)?.Id switch
        {
            CurrencyPrefix + "Currency" => CurrencyApplications,
            CurrencyPrefix + "Rarity" => RarityApplications,
            CurrencyPrefix + "Scarabs" => ScarabApplications,
            _ => null,
        };
        if (key is null
            || context.Target is { Corrupted: true } or { Mirrored: true } or { Vestigial: true }
            || Program.Items.ByHash(context.Target.TypeHash) is not { } targetType
            || !CurrencyEffects.IsMap(context.Target, targetType))
            return Task.CompletedTask;

        var data = context.Target.ContentData?.ToDictionary() ?? new Dictionary<string, string>();
        data[key] = (Applications(context.Target, key) + 1).ToString(CultureInfo.InvariantCulture);
        context.Result = context.Target with { ContentData = data };
        return Task.CompletedTask;
    }

    static BigInteger Applications(Item item, string key) =>
        BigInteger.TryParse(item.ContentData?.GetValueOrDefault(key), NumberStyles.None,
            CultureInfo.InvariantCulture, out var count) ? count : BigInteger.Zero;

    static void ScaleMap(MapOpening context)
    {
        if (context.Opening is not { } opening
            || context.Slots.FirstOrDefault(slot => slot.IsMap).SourceItem is not { } map)
            return;
        var currency = Applications(map, CurrencyApplications);
        var rarity = Applications(map, RarityApplications);
        var scarabs = Applications(map, ScarabApplications);
        var count = currency + rarity + scarabs;
        if (count.IsZero) return;

        decimal multiplier = AffixMultiplier(count);
        var mods = opening.Mods;
        var contributions = new Dictionary<uint, int>();
        AddReward(Stat.MapCurrencyDropChancePlusPctFinalFromUberMod, currency);
        AddReward(Stat.MapItemDropRarityPlusPct, rarity);
        AddReward(Stat.MapScarabDropChancePlusPctFinalFromUberMod, scarabs);

        // Leave room for the server's conversion from a bonus to a percentage of base pack size.
        long packSizeRoom = Math.Max(0L, (long)int.MaxValue - 100 - mods.PackSize);
        int packSizeBonus = (int)BigInteger.Min(count * BalanceData.PackSizePerChisel, Math.Min(packSizeRoom, int.MaxValue));
        AddBonus(Stat.MapPackSizePlusPct, packSizeBonus);

        foreach (var (stat, value) in ExplicitAffixValues(mods))
            AddBonus(stat, (int)(ScaleAffix(stat, value, multiplier) - value));

        var updated = mods.WithFragmentStats(contributions).WithContentFlags(
            [AffixStepsFlag + AffixSteps(count).ToString(CultureInfo.InvariantCulture)]);
        if (!scarabs.IsZero) updated = updated.WithContentFlags([ScarabChiselFlag]);
        context.Opening = opening with { Mods = updated };

        void AddReward(uint stat, BigInteger applications)
        {
            long room = Math.Max(0L, (long)BalanceData.MaxRewardBonus - mods.Get(stat));
            AddBonus(stat, (int)BigInteger.Min(applications * BalanceData.RewardPerChisel, Math.Min(room, int.MaxValue)));
        }

        void AddBonus(uint stat, int bonus)
        {
            if (bonus != 0) contributions[stat] = checked(mods.Fragments.GetValueOrDefault(stat) + bonus);
        }
    }

    static void AddOverflowScarabs(DropRoll roll)
    {
        if (Game.MapModsOf(roll.Player) is not { } mods || !mods.ContentFlags.Contains(ScarabChiselFlag)) return;

        double factor = ScarabFactor(Stat.MapScarabDropChancePlusPctFinalFromUberMod)
            * ScarabFactor(Stat.MapUnscaledScarabDropChancePlusPctFinalFromUberMod)
            * ScarabFactor(Stat.MapScarabDropChancePlusPctFinalFromFaridunWish);
        double expected = Math.Clamp(SystemSettings.Default.Get("drop_scarab_chance_pct"), 0, 100) / 100
            * (factor - 1) * Game.MapScarabQuantity(mods);
        // The native map bonus can already award the first scarab.
        if (expected > 1)
            roll.AddTransform(drops =>
            {
                if (roll.Cancel || roll.Weights.Scarabs <= 0) return;
                var rng = Random.Shared;
                double overflow = expected - 1;
                int count = (int)Math.Min(int.MaxValue - 1, Math.Floor(overflow));
                if (rng.NextDouble() < overflow - count) count++;
                var pool = Game.DropsFor(roll.Player);
                var league = Program.LeagueFor(roll.Player);
                var context = DropContext.MapCurrency(roll.Monster.Rarity, areaId: roll.Player.Layout.Id,
                    leagueId: league.Id, hardMode: league.HardMode);
                for (int i = 0; i < count; i++)
                    if (Game.MapScarab(pool, rng, roll.Monster.Level, mods, roll.Weights, context) is { } scarab)
                        drops.Add(scarab);
            });

        double ScarabFactor(uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);
    }

    public static void ScaleRiskAffixes(Item map, MapMods mods, Dictionary<uint, int> riskStats)
    {
        var count = Applications(map, CurrencyApplications)
            + Applications(map, RarityApplications) + Applications(map, ScarabApplications);
        if (count.IsZero) return;

        decimal multiplier = AffixMultiplier(count);
        var existing = ExplicitAffixValues(mods);
        foreach (uint stat in riskStats.Keys.ToArray())
        {
            long before = existing.GetValueOrDefault(stat);
            long after = before + riskStats[stat];
            riskStats[stat] = checked((int)(ScaleAffix(stat, after, multiplier) - ScaleAffix(stat, before, multiplier)));
        }
    }

    static Dictionary<uint, long> ExplicitAffixValues(MapMods mods)
    {
        var totals = new Dictionary<uint, long>();
        foreach (var affix in mods.ExplicitMods)
            foreach (var (stat, value) in affix)
                totals[stat] = totals.GetValueOrDefault(stat) + value;
        return totals;
    }

    static decimal AffixMultiplier(BigInteger count)
    {
        // The step limit lets a magnitude of 1 reach the largest affix cap.
        decimal multiplier = 1;
        int scalingSteps = AffixSteps(count);
        for (int step = 0; step < scalingSteps; step++)
            multiplier *= BalanceData.MonsterAffixMultiplierPerChisel;
        return multiplier;
    }

    static int AffixSteps(BigInteger count) => (int)BigInteger.Min(count, BalanceData.MaxChiselScalingSteps);

    static long ScaleAffix(uint stat, long value, decimal multiplier)
    {
        long magnitude = Math.Abs(value);
        int cap = BalanceData.ChiselAffixCap(stat);
        if (magnitude == 0 || magnitude >= cap || !IsNumericMonsterAffix(stat)) return value;
        return (long)Math.Min(magnitude * multiplier, cap) * Math.Sign(value);
    }
}
