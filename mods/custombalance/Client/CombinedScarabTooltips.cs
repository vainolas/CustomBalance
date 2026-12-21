using System;
using System.Collections.Generic;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>The effects a combined scarab adds on the server (BalanceData.CombinedScarabStats), as tooltip lines.</summary>
internal static class CombinedScarabTooltips
{
    private static readonly Dictionary<string, string[]> Lines = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Metadata/Items/Scarabs/ScarabHarvest1"] = ["Harvest Crops are always high tier"],
        ["Metadata/Items/Scarabs/ScarabHarvest3"] =
        [
            "Area contains The Sacred Grove",
            "Lifeforce dropped by Harvest Monsters is Doubled",
        ],
        ["Metadata/Items/Scarabs/ScarabBeyond4"] = ["Slaying Enemies close together can attract monsters from Beyond"],
    };

    internal static void Register(IClientContext context, Func<bool> enabled) =>
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
            Lines.TryGetValue(tooltip.Item.MetadataPath, out var lines) && enabled()
                ? [new TooltipSection(Array.ConvertAll(lines, line => new TooltipLine(line)))]
                : []));
}
