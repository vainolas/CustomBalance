using System.Text;

// Loot Cleanup panel (owner, December 21): the Ranked Harvest look (CbUi modern components), one row per category with
// its name, what it removes and an ON/OFF toggle chip, then All on / All off buttons.
internal static class LootCleanupLayout
{
    internal const string RootId = "custombalance_lootcleanup";
    private const int Width = 1000;
    private const int X = CbUi.Padding;
    private const int Inner = Width - 2 * CbUi.Padding;
    private const int RowHeight = 72;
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
            // The client draws these fonts taller than their nominal size: the name and its one-line description each get
            // a full line, so a long description never runs into the next category (owner's screenshot, December 22).
            content.Append(CbUi.Label("cat" + i + "_label", X, y, text, 34, CbUi.BodyFont, CbUi.Gold,
                "MiddleLeft", LootCleanupShared.Categories[i].Label));
            content.Append(CbUi.Label("cat" + i + "_text", X, y + 34, text, 32, CbUi.SmallFont, CbUi.Muted,
                "MiddleLeft", LootCleanupShared.Categories[i].Removes));
            content.Append(CbUi.Chip("cat" + i, X + Inner - ToggleWidth, y + 14, ToggleWidth, 40));
            y += RowHeight;
        }
        y += 8;
        content.Append(CbUi.Label("gear_note", X, y, Inner, 64, CbUi.SmallFont, CbUi.Text, "TopLeft",
            LootCleanupShared.GearNote + " Items a player drops are never removed. Saved for this character."));
        y += 70;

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
