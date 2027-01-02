using System;
using System.Collections.Generic;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Ranked essence tooltips (owner, January 2): a ranked essence's item tooltip lists the modifier its rank puts on each
/// item class, with the rank's values (<see cref="EssenceTexts"/>), like the stock essences' class lines.
/// </summary>
internal static class EssenceTooltips
{
    internal static void Register(IClientContext context)
    {
        var ranks = new Dictionary<string, (string Key, int Rank)>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in CurrencyCrafting.EssenceFamilies)
            for (int rank = 1; rank <= CurrencyCrafting.RankNames.Length; rank++)
                ranks[CurrencyCrafting.EssenceVariantId(family, rank)] = (family.Key, rank);
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
            ranks.TryGetValue(tooltip.Item.MetadataPath, out var essence) && Section(essence.Key, essence.Rank) is { } section
                ? [section] : []));
    }

    /// <summary>The rank's class lines, or null when the essence has none.</summary>
    internal static TooltipSection? Section(string key, int rank)
    {
        if (Lines(key, rank) is not { Length: > 0 } lines) return null;
        var result = new List<TooltipLine> { new($"Rank {CurrencyCrafting.RankNames[rank - 1]} modifier by item type:", CbUi.Muted) };
        foreach (string line in lines) result.Add(new TooltipLine(line, CbUi.Magic));
        return new TooltipSection(result);
    }

    /// <summary>One line per group of item classes ("Boots: 128% increased Movement Speed"), or null.</summary>
    internal static string[]? Lines(string key, int rank) =>
        EssenceTexts.Lines.TryGetValue(key, out var all) && rank >= 1 && rank <= all.Length ? all[rank - 1] : null;
}
