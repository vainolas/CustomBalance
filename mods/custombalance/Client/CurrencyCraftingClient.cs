using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

internal static class CurrencyCraftingClient
{
    internal static void Register(IClientContext context)
    {
        var files = context.Game.Files;
        var variants = CurrencyCrafting.Families.SelectMany(family => Enumerable.Range(1, CurrencyCrafting.RankNames.Length)
                .Select(rank => CurrencyCrafting.VariantId(family, rank)))
            .Concat(CurrencyCrafting.EssenceFamilies.SelectMany(family => Enumerable.Range(1, CurrencyCrafting.RankNames.Length)
                .Select(rank => CurrencyCrafting.EssenceVariantId(family, rank))));
        foreach (string variant in variants)
        {
            string path = variant + ".it";
            if (files.Exists(path)) continue;
            context.TrackDisposable(files.RegisterVirtualTextFile(
                path,
                "version 3\r\nextends \"Metadata/Items/Currency/StackableCurrency\"\r\n",
                priority: 50));
        }

        CurrencyIcons.Register(context);

        var tiers = CurrencyCrafting.TooltipTiers();
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            if (!tooltip.IsAltHeld || context.Game.Ui.WrapControl(tooltip.PopupHandle) is not { } popup)
                return [];
            var mods = context.Game.Inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Explicit)
                .Where(mod => tiers.ContainsKey(mod.Hash16)).ToArray();
            if (mods.Length == 0) return [];

            var controls = new Queue<IUiControl>();
            controls.Enqueue(popup);
            for (int inspected = 0; controls.Count > 0 && inspected < 128; inspected++)
            {
                var control = controls.Dequeue();
                string text = control.Text;
                if (text.Contains("Tier:", StringComparison.OrdinalIgnoreCase))
                    foreach (var mod in mods)
                        if (text.Contains(mod.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            control.Text = Regex.Replace(text, @"(?<=Tier:\s*)\d+",
                                tiers[mod.Hash16].ToString(System.Globalization.CultureInfo.InvariantCulture),
                                RegexOptions.IgnoreCase);
                            break;
                        }
                foreach (var child in control.Children) controls.Enqueue(child);
            }
            return [];
        }));
    }
}
