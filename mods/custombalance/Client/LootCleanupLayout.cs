using System.Text;

// Loot Cleanup panel (owner, December 21; cards December 22): the Ranked Harvest look (CbUi modern components), one
// clickable card per category with an item icon, its name, what it removes and its ON/OFF state, two cards a row, then
// All on / All off buttons. The owner asked for a richer, game-like look (December 22 reference screenshots). The window
// resizes from its corner (CbUiResize): the cards follow its width.
internal static class LootCleanupLayout
{
    internal const string RootId = "custombalance_lootcleanup";
    /// <summary>Narrower than 860, "Cheap divination cards" would not fit on one line of its card.</summary>
    internal static readonly CbUi.Widths Widths = new(860, 1000, 1400);
    private const int X = CbUi.Padding;
    private const int CardHeight = 146;

    /// <summary>The layout the game loads: the window at its default width.</summary>
    internal static string Build() => Build(Widths.Default);

    internal static string Build(int width)
    {
        int inner = width - 2 * CbUi.Padding;
        var content = new StringBuilder();
        int y = CbUi.ModernContentTop;

        content.Append(CbUi.Caption("categories_heading", X, y, inner, "CLICK A CARD TO STOP THOSE DROPS"));
        y += 28;
        const int gap = 16;
        int cardWidth = (inner - gap) / 2;
        for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
        {
            int column = i % 2, row = i / 2;
            var icon = i < LootCleanupIcons.All.Length ? LootCleanupIcons.All[i] : null;
            content.Append(CbUi.IconCard("cat" + i, X + column * (cardWidth + gap), y + row * (CardHeight + gap), cardWidth, CardHeight,
                icon?.Sprite, icon?.Width ?? 0, icon?.Height ?? 0,
                LootCleanupShared.Categories[i].Label, LootCleanupShared.Categories[i].Removes));
        }
        y += (LootCleanupShared.Categories.Length + 1) / 2 * (CardHeight + gap) + 4;
        content.Append(CbUi.Label("gear_note", X, y, inner, 64, CbUi.SmallFont, CbUi.Text, "TopLeft",
            LootCleanupShared.GearNote + " Items a player drops are never removed. Saved for this character."));
        y += 70;

        content.Append(CbUi.Rule("footer_rule", X, y, inner));
        y += 14;
        const int buttonWidth = 160;
        content.Append(CbUi.Label("status", X, y - 2, inner - 2 * buttonWidth - 28, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("all_on", X + inner - 2 * buttonWidth - 12, y, buttonWidth, "All on"));
        content.Append(CbUi.Button("all_off", X + inner - buttonWidth, y, buttonWidth, "All off"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, width, y, "Loot Cleanup", content.ToString(), resizable: true);
    }
}
