using System.Linq;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

internal static class LegendaryCraftingClient
{
    private const uint LegendaryRed = 0xFF2828FF;

    internal static void Register(IClientContext context)
    {
        string path = LegendaryCrafting.CurrencyId + ".it";
        var files = context.Game.Files;
        if (!files.Exists(path))
            context.TrackDisposable(files.RegisterVirtualTextFile(
                path, "version 3\r\nextends \"Metadata/Items/Currency/StackableCurrency\"\r\n", priority: 50));

        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            if (!context.Game.Inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Implicit)
                .Any(mod => mod.Hash16 == LegendaryCrafting.SparkImplicitHash))
                return [];

            return [TooltipSection.SingleLine(LegendaryCrafting.SparkDescription, rgbaColor: LegendaryRed)];
        }));
    }
}
