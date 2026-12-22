/// <summary>
/// The Loot Cleanup cards' icons: stock UI sprites the game reads at startup (Kirac's mission reward icons and Sanctum's
/// currency reward), named in the layout and stretched into each card's well, so they scale with the screen like the
/// rest of the window and the mod ships no game art. Two earlier tries failed (December 22): sprites registered while
/// playing are unknown to the game and crashed the window load, and the item-art preview draws its picture at the item's
/// own size from the preview's corner, whatever size it is given.
/// </summary>
internal static class LootCleanupIcons
{
    internal sealed record Icon(string Sprite, int Width, int Height);

    private const string Kirac = "Art/2DArt/UIImages/InGame/MapDeviceWindow/KiracMissionIcon/";

    /// <summary>One icon a category, in <see cref="LootCleanupShared.Categories"/> order, with its sprite size.</summary>
    internal static readonly Icon[] All =
    [
        new(Kirac + "Armour", 129, 142),
        new(Kirac + "Weapon", 129, 142),
        new(Kirac + "Trinkets", 129, 142),
        new(Kirac + "Uniques", 129, 142),
        new(Kirac + "Gems", 129, 142),
        new(Kirac + "Abyss", 129, 142),
        new("Art/2DArt/UIImages/InGame/Sanctum/CurrencyRewardIcon", 77, 87),
        new(Kirac + "Scarabs", 129, 142),
        new(Kirac + "Divination", 129, 142),
    ];
}
