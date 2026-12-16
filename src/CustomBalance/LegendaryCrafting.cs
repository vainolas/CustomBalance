#if !CUSTOMBALANCE_CLIENT
using GameServer.Core.Protocol.Instance;
#endif

internal static class LegendaryCrafting
{
    internal const string CurrencyId = "Metadata/Items/Currency/CustomBalanceLegendaryOrb";
    internal const string CurrencyName = "Orb of Legendary Imprinting";
    internal const string SparkImplicitId = "CustomBalanceEverlastingSpark";
    internal const ushort SparkImplicitHash = 11055;
    internal const string SparkDescription = "Spark projectiles last 10 additional seconds";

#if !CUSTOMBALANCE_CLIENT
    internal static void Register(IModContext mod)
    {
        if (typeof(GameEvents).GetField("SkillEffectDurationBonus")?.GetValue(null)
            is not GameEvent<Func<Player, string?, int>> durationBonus)
        {
            mod.Log("Legendary Crafting requires the Gateway skill effect duration hook.");
            return;
        }

        var catalog = Program.Items;
        var stockCurrency = catalog.Find(CurrencyEffects.ChaosOrb)
            ?? throw new InvalidOperationException("Missing the Chaos Orb template.");
        var stockImplicit = catalog.Mods.ById("IncreasedLifeImplicitRing1")
            ?? throw new InvalidOperationException("Missing the implicit modifier template.");
        uint currencyHash = ItemCatalog.ComputeHash32(CurrencyId);
        if (catalog.ByHash(currencyHash) is not null || catalog.Mods.ByHash(SparkImplicitHash) is not null)
            throw new InvalidOperationException("Legendary Crafting requires free item and modifier identifiers.");

        ItemCatalog.RegisterOverlay(mod.Manifest.Id, stockCurrency with
        {
            Row = -1,
            Id = CurrencyId,
            Hash = currencyHash,
            Name = CurrencyName,
            MaxStack = 100,
        });
        ModCatalog.RegisterOverlay(mod.Manifest.Id, stockImplicit with
        {
            Row = -SparkImplicitHash,
            Id = SparkImplicitId,
            Hash = SparkImplicitHash,
            Name = "Everlasting Spark",
            Stats = [],
            SpawnWeights = [],
        });
        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
        {
            if (currency.Hash != currencyHash) return null;
            var rolls = Game.RollsFor(player);
            return (target, _) => target.Rarity == ItemRarity.Rare && rolls.Modifiable(target)
                && !target.Mods.Any(affix => affix.Hash == SparkImplicitHash)
                ? target with { Mods = [.. target.Mods, new ItemMod(ModSection.Implicit, SparkImplicitHash, [])] }
                : null;
        });
        durationBonus.Add(mod.Manifest.Id, (player, effect) =>
            (effect is "Spark" or "SparkAltX" or "SparkAltY" or "VaalSpark")
            && Game.EquipmentForStats(player).Any(entry => entry.Item.Item.Mods.Any(affix =>
                affix.Section == ModSection.Implicit && affix.Hash == SparkImplicitHash))
            ? 10_000 : 0);
    }
#endif
}
