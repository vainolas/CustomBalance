using System.Text;

// Loot Cleanup panel (owner, December 21): the Ranked Harvest look (CbUi modern components), one row per category with
// its name, what it removes and an ON/OFF toggle chip, then All on / All off buttons.
internal static class LootCleanupLayout
{
    internal const string RootId = "custombalance_lootcleanup";
    private const int Width = 760;
    private const int X = CbUi.Padding;
    private const int Inner = Width - 2 * CbUi.Padding;
    private const int RowHeight = 58;
    private const int ToggleWidth = 120;

    internal static string Build()
    {
        var content = new StringBuilder();
        int y = CbUi.ModernContentTop;

        content.Append(CbUi.Caption("categories_heading", X, y, Inner, "REMOVE THESE DROPS"));
        y += 26;
        int text = Inner - ToggleWidth - 16;
        for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
        {
            content.Append(CbUi.Label("cat" + i + "_label", X, y + 2, text, 26, CbUi.BodyFont, CbUi.Gold,
                "MiddleLeft", LootCleanupShared.Categories[i].Label));
            content.Append(CbUi.Label("cat" + i + "_text", X, y + 26, text, 24, CbUi.SmallFont, CbUi.Muted,
                "MiddleLeft", LootCleanupShared.Categories[i].Removes));
            content.Append(CbUi.Chip("cat" + i, X + Inner - ToggleWidth, y + 6, ToggleWidth, 40));
            y += RowHeight;
        }
        y += 4;
        content.Append(CbUi.Label("gear_note", X, y, Inner, 40, CbUi.SmallFont, CbUi.Text, "TopLeft",
            LootCleanupShared.GearNote + " Items a player drops are never removed. Saved for this character."));
        y += 44;

        content.Append(CbUi.Rule("footer_rule", X, y, Inner));
        y += 14;
        const int buttonWidth = 160;
        content.Append(CbUi.Label("status", X, y - 2, Inner - 2 * buttonWidth - 28, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("all_on", X + Inner - 2 * buttonWidth - 12, y, buttonWidth, "All on"));
        content.Append(CbUi.Button("all_off", X + Inner - buttonWidth, y, buttonWidth, "All off"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, Width, y, "Loot Cleanup", content.ToString());
    }
}
