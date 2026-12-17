using System.Linq.Expressions;
using GameServer.Core.Protocol.Instance;

static class MonsterAffixLoot
{
    internal readonly record struct Bonus(double Quantity, double Rarity);

    static readonly Func<double> RareQuantity = BindLootConstant("drop_engine.rare_monster.extra_affix_iiq_pct", 15);
    static readonly Func<double> RareRarity = BindLootConstant("drop_engine.rare_monster.extra_affix_iir_pct", 30);

    // The supported release exposes the native loot snapshot. Bind once so the mod also loads
    // on development builds where the snapshot API has changed.
    static readonly Func<Player, SpawnedMonster, (int, int)?, NativeLoot>? ReadNativeLoot = BindNativeLoot();

    internal static Bonus For(ushort hash) =>
        Game.MonsterModRolls.Mods.ByHash(hash) is { } mod && BalanceData.MonsterAffixes.TryGetValue(mod.Id, out var weighted)
            ? weighted : BalanceData.DefaultMonsterAffixBonus;

    internal static double Apply(DropRoll roll, SpawnedMonster monster)
    {
        double quantity = 1, rarity = 1;
        foreach (var affix in monster.Mods.Affixes)
        {
            var bonus = For(affix.Hash);
            quantity += bonus.Quantity;
            rarity += bonus.Rarity;
        }

        double conversionCorrection = 1;
        int extraAffixes = monster.Rarity == MonsterRarity.Rare ? Math.Max(0, monster.Mods.AffixCount - 2) : 0;
        if (extraAffixes > 0)
        {
            if (ReadNativeLoot is null) return 1;
            var native = ReadNativeLoot(roll.Player, monster, (roll.Monster.X, roll.Monster.Y));
            double quantityPct = monster.Effects[Stat.BaseItemFoundQuantityPlusPct]
                + monster.Effects[Stat.FromLeagueItemQuantityPlusPctPermyriad] / 100.0;
            double rarityPct = monster.Effects[Stat.BaseItemFoundRarityPlusPct]
                + monster.Effects[Stat.FromLeagueItemRarityPlusPctPermyriad] / 100.0;
            double baselineQuantity = WithoutCountBonus(native.MonsterQuantity, quantityPct, extraAffixes * RareQuantity());
            double baselineRarity = WithoutCountBonus(native.MonsterRarity, rarityPct, extraAffixes * RareRarity());
            int synthesisRarity = monster.Variety is { } variety &&
                Game.MonsterModRolls.HasVarietyTag(variety.Row, "synthesised_monster")
                ? (Game.MapModsOf(roll.Player)?.Get(Stat.MapSynthesisedRareMonsterDroppedItemRarityPlusPct) ?? 0) / 100
                : 0;

            var correction = Correct(native, baselineQuantity, baselineRarity, synthesisRarity, roll.Rarity * rarity);
            roll.Gold *= correction.Gold;
            conversionCorrection = Ratio(1, correction.Quantity * correction.Rarity);
            quantity *= correction.Quantity;
            rarity *= correction.Rarity;
        }

        roll.Quantity *= quantity;
        roll.Rarity *= rarity;
        return conversionCorrection;
    }

    static (double Quantity, double Rarity, double Gold) Correct(NativeLoot native, double baselineQuantity,
        double baselineRarity, int synthesisRarity, double rollRarity)
    {
        double quantityCorrection = Ratio(baselineQuantity, native.MonsterQuantity);
        double rarityCorrection = Ratio(
            Math.Max(0, 100d + RarityPercent(native.PlayerAndAreaRarity, baselineRarity) + synthesisRarity),
            Math.Max(0, 100d + RarityPercent(native.PlayerAndAreaRarity, native.MonsterRarity) + synthesisRarity));

        // Gold consumes the same roll multipliers after applying its own native caps and rarity curve.
        double desiredGoldQuantity = Math.Min(4, baselineQuantity);
        double actualGoldQuantity = Math.Min(4, native.MonsterQuantity) * quantityCorrection;
        double desiredGoldRarity = native.PlayerAndAreaRarity * Math.Min(3, baselineRarity) * rollRarity;
        double actualGoldRarity = native.PlayerAndAreaRarity * Math.Min(3, native.MonsterRarity)
            * (rollRarity * rarityCorrection);
        double goldCorrection = Ratio(desiredGoldQuantity, actualGoldQuantity)
            * Ratio(ItemDrops.GoldRarityScale(RarityPercent(desiredGoldRarity, 1)),
                ItemDrops.GoldRarityScale(RarityPercent(actualGoldRarity, 1)));
        return (quantityCorrection, rarityCorrection, goldCorrection);
    }

    static Func<double> BindLootConstant(string key, double fallback)
    {
        var type = typeof(ItemDrops).Assembly.GetType("LootConstant");
        if (type?.GetProperty("Value")?.GetMethod is not { } getter) return () => fallback;
        var constant = Activator.CreateInstance(type, key, fallback, null)!;
        return getter.CreateDelegate<Func<double>>(constant);
    }

    static double WithoutCountBonus(double native, double extraPercent, double countPercent) =>
        native * Ratio(Math.Max(0, 100 + extraPercent), Math.Max(0, 100 + extraPercent + countPercent));

    static double Ratio(double desired, double current) => current > 0 ? desired / current : 1;

    static int RarityPercent(double playerAndArea, double monster) =>
        (int)Math.Round((playerAndArea * monster - 1) * 100);

    readonly record struct NativeLoot(double MonsterQuantity, double MonsterRarity, double PlayerAndAreaRarity);

    static Func<Player, SpawnedMonster, (int, int)?, NativeLoot>? BindNativeLoot()
    {
        var method = typeof(Game).GetMethod("LootModifiersOf",
            [typeof(Player), typeof(SpawnedMonster), typeof(int?), typeof((int, int)?)]);
        if (method is null) return null;

        var player = Expression.Parameter(typeof(Player));
        var monster = Expression.Parameter(typeof(SpawnedMonster));
        var position = Expression.Parameter(typeof((int, int)?));
        var snapshot = Expression.Variable(method.ReturnType);
        var read = Expression.Assign(snapshot, Expression.Call(method, player, monster,
            Expression.Constant(null, typeof(int?)), position));
        var playerRarity = Expression.Divide(
            Expression.Call(typeof(Math), nameof(Math.Max), null, Expression.Constant(0d),
                Expression.Add(Expression.Constant(100d), Expression.Property(snapshot, "EffectivePlayerIirPct"))),
            Expression.Constant(100d));
        var result = Expression.New(typeof(NativeLoot).GetConstructor([typeof(double), typeof(double), typeof(double)])!,
            Expression.Property(snapshot, "MonsterIiqFactor"), Expression.Property(snapshot, "MonsterIirFactor"),
            Expression.Multiply(playerRarity, Expression.Property(snapshot, "AreaRarityFactor")));
        return Expression.Lambda<Func<Player, SpawnedMonster, (int, int)?, NativeLoot>>(
            Expression.Block([snapshot], read, result), player, monster, position).Compile();
    }
}
