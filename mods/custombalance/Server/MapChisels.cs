using System.Globalization;
using System.Numerics;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;

static class AvariceScaling
{
    const string CurrencyPrefix = "Metadata/Items/Currency/CurrencyMapQuality";
    const string CurrencyApplications = "avarice-scaling:applications";
    const string RarityApplications = "avarice-scaling:rarity-applications";
    const string ScarabApplications = "avarice-scaling:scarab-applications";
    const string DivinationApplications = "avarice-scaling:divination-applications";
    const string AffixStepsFlag = "avarice-scaling:affix-steps:";
    const string ScarabChiselFlag = "avarice-scaling:scarab-chiselled";
    const string DivinationChiselFlag = "avarice-scaling:divination-chiselled";

    internal static void Register(IModContext mod)
    {
        GameEvents.CurrencyUse.Add(mod.Manifest.Id, UseChisel);
        GameEvents.MapOpening.Add(mod.Manifest.Id, ScaleMap);
        GameEvents.Drops.Add(mod.Manifest.Id, AddOverflowScarabs);
        GameEvents.Drops.Add(mod.Manifest.Id, AddOverflowCards);
        GameEvents.ItemExtraMods.Add(mod.Manifest.Id, ChiselTooltipMods);
    }

    static IReadOnlyList<ItemMod>? ChiselTooltipMods(Item item)
    {
        if (item.ContentData is null ||
            !item.Components.Contains("Map") && !item.Components.Contains("MapKey")) return null;

        List<ItemMod> display = [];
        var total = TotalApplications(item);
        Add(BalanceData.CurrencyChiselDisplayHash, BalanceData.ChiselBonus(Applications(item, CurrencyApplications), total));
        Add(BalanceData.RarityChiselDisplayHash, BalanceData.ChiselBonus(Applications(item, RarityApplications), total));
        Add(BalanceData.ScarabChiselDisplayHash, BalanceData.ChiselBonus(Applications(item, ScarabApplications), total));
        Add(BalanceData.DivinationChiselDisplayHash,
            BalanceData.ChiselBonus(Applications(item, DivinationApplications), total));
        int steps = AffixSteps(total);
        if (steps > 0)
            display.Add(new ItemMod(ModSection.Hidden, MapChiselScaling.PreviewHash,
                [MapChiselScaling.PreviewMarker - steps]));
        return display.Count > 0 ? display : null;

        void Add(ushort hash, int bonus)
        {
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
            CurrencyPrefix + "DivinationCards" => DivinationApplications,
            _ => null,
        };
        if (key is null
            || context.Target is { Corrupted: true } or { Mirrored: true } or { Vestigial: true }
            || Program.Items.ByHash(context.Target.TypeHash) is not { } targetType
            || !CurrencyEffects.IsMap(context.Target, targetType))
            return Task.CompletedTask;

        if (TotalApplications(context.Target) >= MapChiselScaling.MaxChisels)
        {
            context.Refusal = $"This map already holds the maximum of {MapChiselScaling.MaxChisels} chisels.";
            return Task.CompletedTask;
        }

        var data = context.Target.ContentData?.ToDictionary() ?? new Dictionary<string, string>();
        data[key] = (Applications(context.Target, key) + 1).ToString(CultureInfo.InvariantCulture);
        context.Result = context.Target with { ContentData = data };
        return Task.CompletedTask;
    }

    static BigInteger TotalApplications(Item item) => Applications(item, CurrencyApplications)
        + Applications(item, RarityApplications) + Applications(item, ScarabApplications)
        + Applications(item, DivinationApplications);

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
        var cards = Applications(map, DivinationApplications);
        var count = currency + rarity + scarabs + cards;
        if (count.IsZero) return;

        int steps = AffixSteps(count);
        var mods = opening.Mods;
        var contributions = new Dictionary<uint, int>();
        AddReward(Stat.MapCurrencyDropChancePlusPctFinalFromUberMod, BalanceData.ChiselBonus(currency, count));
        AddReward(Stat.MapItemDropRarityPlusPct, BalanceData.ChiselBonus(rarity, count));
        AddReward(Stat.MapScarabDropChancePlusPctFinalFromUberMod, BalanceData.ChiselBonus(scarabs, count));
        AddReward(Stat.MapDivinationCardDropChancePlusPct, BalanceData.ChiselBonus(cards, count));

        // Leave room for the server's conversion from a bonus to a percentage of base pack size.
        long packSizeRoom = Math.Max(0L, (long)int.MaxValue - 100 - mods.PackSize);
        int packSizeBonus = (int)BigInteger.Min(AffixSteps(count) * BalanceData.PackSizePerChisel, Math.Min(packSizeRoom, int.MaxValue));
        AddBonus(Stat.MapPackSizePlusPct, packSizeBonus);

        foreach (var (stat, value) in ExplicitAffixValues(mods))
            AddBonus(stat, (int)(ScaleAffix(stat, value, steps) - value));

        var updated = mods.WithFragmentStats(contributions).WithContentFlags(
            [AffixStepsFlag + AffixSteps(count).ToString(CultureInfo.InvariantCulture)]);
        if (!scarabs.IsZero) updated = updated.WithContentFlags([ScarabChiselFlag]);
        if (!cards.IsZero) updated = updated.WithContentFlags([DivinationChiselFlag]);
        context.Opening = opening with { Mods = updated };

        void AddReward(uint stat, int bonus)
        {
            long room = Math.Max(0L, (long)BalanceData.MaxRewardBonus - mods.Get(stat));
            AddBonus(stat, (int)Math.Min(bonus, Math.Min(room, int.MaxValue)));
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

    /// <summary>The map's card factor can pass one extra card per kill; the native roll awards at most that first card,
    /// so the rest drops here, as for scarabs.</summary>
    static void AddOverflowCards(DropRoll roll)
    {
        if (Game.MapModsOf(roll.Player) is not { } mods || !mods.ContentFlags.Contains(DivinationChiselFlag)) return;

        double factor = CardFactor(Stat.MapDivinationCardDropChancePlusPct)
            * CardFactor(Stat.MapDivinationCardDropChancePlusPctFinalFromQuality)
            * CardFactor(Stat.MapDivinationCardDropChancePlusPctFinalFromFaridunWish);
        double expected = Math.Clamp(SystemSettings.Default.Get("drop_card_chance_pct"), 0, 100) / 100 * (factor - 1);
        if (expected > 1)
            roll.AddTransform(drops =>
            {
                if (roll.Cancel || roll.Weights.Cards <= 0) return;
                var rng = Random.Shared;
                double overflow = expected - 1;
                int count = (int)Math.Min(int.MaxValue - 1, Math.Floor(overflow));
                if (rng.NextDouble() < overflow - count) count++;
                var pool = Game.DropsFor(roll.Player);
                var league = Program.LeagueFor(roll.Player);
                string areaId = roll.Player.Layout.Id;
                int tier = Game.MapRunOf(roll.Player)?.Area.Tier ?? 0;
                var context = DropContext.MapCurrency(roll.Monster.Rarity, areaId: areaId,
                    leagueId: league.Id, hardMode: league.HardMode);
                for (int i = 0; i < count; i++)
                    if (pool.Card(rng, roll.Monster.Level, areaId, tier, roll.Weights, context) is { } card)
                        drops.Add(card);
            });

        double CardFactor(uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);
    }

    public static void ScaleRiskAffixes(Item map, MapMods mods, Dictionary<uint, int> riskStats)
    {
        var count = TotalApplications(map);
        if (count.IsZero) return;

        int steps = AffixSteps(count);
        var existing = ExplicitAffixValues(mods);
        foreach (uint stat in riskStats.Keys.ToArray())
        {
            long before = existing.GetValueOrDefault(stat);
            long after = before + riskStats[stat];
            riskStats[stat] = checked((int)(ScaleAffix(stat, after, steps) - ScaleAffix(stat, before, steps)));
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

    static int AffixSteps(BigInteger count) => (int)BigInteger.Min(count, MapChiselScaling.MaxChisels);

    static long ScaleAffix(uint stat, long value, int steps)
    {
        if (ClientTables.TableOrEmpty("Stats").Row((int)stat - 1) is not { } row ||
            row.Text("Id") is not { } id ||
            !MapChiselScaling.IsEligible(id, row.Int("Semantics"), row.BoolOrNull("IsScalable") == true))
            return value;
        return MapChiselScaling.Scale(id, value, steps);
    }
}
