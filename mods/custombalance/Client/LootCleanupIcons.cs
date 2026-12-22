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

    /// <summary>A stock item for each category, in <see cref="LootCleanupShared.Categories"/> order.</summary>
    private static readonly string[] Items =
    [
        "Metadata/Items/Armours/BodyArmours/BodyStr1",
        "Metadata/Items/Rings/Ring2",
        "Metadata/Items/Armours/Helmets/HelmetStr1",
        "Goldrim",
        "Metadata/Items/Gems/SkillGemFireball",
        "Metadata/Items/Jewels/JewelDex",
        "Metadata/Items/Currency/CurrencyUpgradeToMagic",
        "Metadata/Items/Scarabs/ScarabStrongboxNew1",
        "Metadata/Items/DivinationCards/DivinationCardRainOfChaos",
    ];

    internal static Icon?[] Register(IClientContext context)
    {
        var icons = new Icon?[LootCleanupShared.Categories.Length];
        for (int i = 0; i < icons.Length && i < Items.Length; i++)
        {
            try
            {
                if (!context.Game.Ui.TryResolveItemArt(Items[i], out var art) || art is null || string.IsNullOrEmpty(art.IconPath))
                    continue;
                byte[]? dds = context.Game.Files.ReadStockGameFile(art.IconPath);
                if (dds is null || dds.Length < 20) continue;
                int height = BitConverter.ToInt32(dds, 12), width = BitConverter.ToInt32(dds, 16);
                if (width <= 0 || height <= 0) continue;
                string sprite = SpriteFolder + LootCleanupShared.Categories[i].Id;
                context.TrackDisposable(context.Game.Files.RegisterSprite(sprite, art.IconPath, 0, 0, width - 1, height - 1, width, height));
                double scale = (double)MaxSide / Math.Max(width, height);
                icons[i] = new Icon(sprite, Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
            }
            catch (Exception e)
            {
                context.Logger.Warn($"Loot Cleanup: no icon for {LootCleanupShared.Categories[i].Id}: {e.Message}");
            }
        }
        return icons;
    }
}
