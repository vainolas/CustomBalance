using System;
using System.Linq;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// The Loot Cleanup cards' icons: one stock item per category, shown with the game's own item-art preview inside each
/// card's well once the window has loaded, so the mod ships no game art. A sprite registered while playing is unknown to
/// the game and crashed the window load (December 22). An icon that cannot be resolved leaves its card without one.
/// </summary>
internal static class LootCleanupIcons
{
    /// <summary>Preview size before fitting.</summary>
    private const float Size = 80;
    /// <summary>Largest icon side once fitted, in the card's well.</summary>
    private const float Fill = CbUi.IconCardWell - 14;

    /// <summary>A stock item for each category, in <see cref="LootCleanupShared.Categories"/> order: its base item,
    /// then its icon file as a fallback (Plate Vest, Coral Ring, Iron Hat, Goldrim, Fireball, Viridian Jewel, Orb of
    /// Transmutation, Ambush Scarab and a divination card).</summary>
    private static readonly string[][] Items =
    [
        ["Metadata/Items/Armours/BodyArmours/BodyStr1", "Art/2DItems/Armours/BodyArmours/BodyStr1A.dds"],
        ["Metadata/Items/Rings/Ring2", "Art/2DItems/Rings/Ring2.dds"],
        ["Metadata/Items/Armours/Helmets/HelmetStr1", "Art/2DItems/Armours/Helmets/HelmetStr1.dds"],
        ["Goldrim", "Art/2DItems/Armours/Helmets/Goldrim2.dds"],
        ["Metadata/Items/Gems/SkillGemFireball", "Art/2DItems/Gems/Fireball.dds"],
        ["Metadata/Items/Jewels/JewelDex", "Art/2DItems/Jewels/basicdex.dds"],
        ["Metadata/Items/Currency/CurrencyUpgradeToMagic", "Art/2DItems/Currency/CurrencyUpgradeToMagic.dds"],
        ["Metadata/Items/Scarabs/ScarabStrongboxNew1", "Art/2DItems/Currency/Scarabs/LesserScarabStrongboxes.dds"],
        ["Metadata/Items/DivinationCards/DivinationCardRainOfChaos", "Art/2DItems/Divination/InventoryIcon.dds"],
    ];

    /// <summary>Puts each category's item art in its card's well (<c>cat{i}_well</c>). The preview draws the icon at a size
    /// set by the item's grid cells, from the preview's origin (December 22: icons too large and centred on the well's
    /// corner), so each icon is measured, scaled to fit the well and moved to its centre.</summary>
    internal static void Show(IClientContext context, IUiWindow panel)
    {
        int shown = 0;
        for (int i = 0; i < LootCleanupShared.Categories.Length && i < Items.Length; i++)
        {
            try
            {
                var well = panel.Require<IUiControl>($"cat{i}_well");
                var preview = context.Game.Ui.CreateItemPreview(well, "", new UiItemPreviewOptions { Size = Size }, $"cat{i}_icon");
                preview.Visible = Items[i].Any(preview.TrySetItem);
                if (!preview.Visible) continue;
                Fit(context, well, preview, i);
                shown++;
            }
            catch (Exception e)
            {
                context.Logger.Warn($"Loot Cleanup: no icon for {LootCleanupShared.Categories[i].Id}: {e.Message}");
            }
        }
        context.Logger.Info($"Loot Cleanup: {shown} of {LootCleanupShared.Categories.Length} icons shown.");
    }

    private static void Fit(IClientContext context, IUiControl well, IUiItemPreview preview, int index)
    {
        preview.Icon.UpdateLayout();
        var icon = preview.Icon.Rect;
        float largest = Math.Max(icon.Width, icon.Height);
        if (largest > 0)
        {
            preview.SetSize(Size * Fill / largest);
            preview.Icon.UpdateLayout();
        }
        var area = well.Rect;
        icon = preview.Icon.Rect;
        if (area.Width > 0 && icon.Width > 0)
            preview.Icon.MoveTo(area.X + (area.Width - icon.Width) / 2, area.Y + (area.Height - icon.Height) / 2);
        context.Logger.Info($"Loot Cleanup: icon {index} well {area} icon {preview.Icon.Rect}.");
    }
}
