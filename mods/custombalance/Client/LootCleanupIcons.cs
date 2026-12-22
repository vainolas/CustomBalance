using System;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// The Loot Cleanup cards' icons: one stock item per category, read from the player's own client at load and registered
/// as a UI sprite, so the mod ships no game art. An icon that cannot be read leaves its card without one.
/// </summary>
internal static class LootCleanupIcons
{
    internal sealed record Icon(string Sprite, int Width, int Height);

    private const string SpriteFolder = "Art/2DArt/UIImages/Mods/CustomBalance/LootCleanup/";
    /// <summary>Largest icon side inside the card's 96-pixel well.</summary>
    private const int MaxSide = 80;

    /// <summary>A stock item icon for each category, in <see cref="LootCleanupShared.Categories"/> order (the
    /// <c>ItemVisualIdentity.DDSFile</c> of Plate Vest, Coral Ring, Iron Hat, Goldrim, Fireball, Viridian Jewel, Orb of
    /// Transmutation, Ambush Scarab and a divination card).</summary>
    private static readonly string[] Icons =
    [
        "Art/2DItems/Armours/BodyArmours/BodyStr1A.dds",
        "Art/2DItems/Rings/Ring2.dds",
        "Art/2DItems/Armours/Helmets/HelmetStr1.dds",
        "Art/2DItems/Armours/Helmets/Goldrim2.dds",
        "Art/2DItems/Gems/Fireball.dds",
        "Art/2DItems/Jewels/basicdex.dds",
        "Art/2DItems/Currency/CurrencyUpgradeToMagic.dds",
        "Art/2DItems/Currency/Scarabs/LesserScarabStrongboxes.dds",
        "Art/2DItems/Divination/InventoryIcon.dds",
    ];

    /// <summary>Reads each icon's size from its DDS header and registers it as a sprite. Called at the panel's first
    /// opening, when the game files are ready.</summary>
    internal static Icon?[] Register(IClientContext context)
    {
        var icons = new Icon?[LootCleanupShared.Categories.Length];
        for (int i = 0; i < icons.Length && i < Icons.Length; i++)
        {
            string path = Icons[i];
            try
            {
                byte[]? dds = context.Game.Files.ReadStockGameFile(path);
                if (dds is null || dds.Length < 20)
                {
                    context.Logger.Warn($"Loot Cleanup: icon {path} not found.");
                    continue;
                }
                int height = BitConverter.ToInt32(dds, 12), width = BitConverter.ToInt32(dds, 16);
                if (width <= 0 || height <= 0) continue;
                string sprite = SpriteFolder + LootCleanupShared.Categories[i].Id;
                context.TrackDisposable(context.Game.Files.RegisterSprite(sprite, path, 0, 0, width - 1, height - 1, width, height));
                double scale = (double)MaxSide / Math.Max(width, height);
                icons[i] = new Icon(sprite, Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
                context.Logger.Info($"Loot Cleanup: icon {path} {width}x{height} as {sprite}.");
            }
            catch (Exception e)
            {
                context.Logger.Warn($"Loot Cleanup: no icon {path}: {e.Message}");
            }
        }
        return icons;
    }
}
