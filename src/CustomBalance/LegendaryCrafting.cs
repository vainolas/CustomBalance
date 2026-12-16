#if !CUSTOMBALANCE_CLIENT
using GameServer.Core.Protocol.Instance;
#endif

internal static class LegendaryCrafting
{
    internal const string CurrencyId = "Metadata/Items/Currency/CustomBalanceLegendaryOrb";
    internal const string CurrencyName = "Orb of Legendary Imprinting";

#if !CUSTOMBALANCE_CLIENT
    internal static void Register(IModContext mod)
    {
        var catalog = Program.Items;
        var stockCurrency = catalog.Find(CurrencyEffects.ChaosOrb)
            ?? throw new InvalidOperationException("Missing the Chaos Orb template.");
        uint currencyHash = ItemCatalog.ComputeHash32(CurrencyId);
        if (catalog.ByHash(currencyHash) is not null)
            throw new InvalidOperationException("Legendary Crafting requires free item and modifier identifiers.");

        ItemCatalog.RegisterOverlay(mod.Manifest.Id, stockCurrency with
        {
            Row = -1,
            Id = CurrencyId,
            Hash = currencyHash,
            Name = CurrencyName,
            MaxStack = 100,
        });
    }
#endif
}
