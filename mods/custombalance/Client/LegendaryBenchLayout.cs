using System.Text;

// Legendary Implicits bench panel, in the modern CbUi style (December 19): the stock
// Kingsmarch frame, a centred orange title, flat chips for the offers, an accent card and balance tiles. The window
// resizes from its corner (CbUiResize): the rows, the card and the tiles follow its width.
internal static class LegendaryBenchLayout
{
    // At most three legendary implicits per item family (bossing, clear, hybrid), so three rows.
    internal const int Rows = 3;
    internal const string RootId = "custombalance_legendary";
    internal static readonly CbUi.Widths Widths = new(560, 640, 1000);
    private const int X = CbUi.Padding;
    private const int Gap = 8;

    /// <summary>The layout the game loads: the window at its default width.</summary>
    internal static string Build(int price) => Build(price, Widths.Default);

    internal static string Build(int price, int width)
    {
        int inner = width - 2 * CbUi.Padding;
        var content = new StringBuilder();
        int y = CbUi.ModernContentTop + 4;

        content.Append(CbUi.Caption("list_heading", X, y, inner, "AVAILABLE IMPLICITS"));
        y += 26;
        const int rowHeight = 50;
        for (int row = 0; row < Rows; row++)
            content.Append(CbUi.Chip("effect" + row, X, y + row * (rowHeight + 6), inner, rowHeight, accent: CbUi.Legendary));
        y += Rows * (rowHeight + 6) + 12;

        // Selected implicit: name, effect, and what it does to the item's implicits.
        const int cardHeight = 132;
        int text = inner - 36;
        content.Append(CbUi.AccentCard("details", X, y, inner, cardHeight,
            CbUi.Label("details_name", 20, 10, text, 30, CbUi.HeadingFont, CbUi.Legendary) +
            CbUi.Label("detail_text", 20, 42, text, 52, CbUi.SmallFont, CbUi.Magic, "TopLeft") +
            CbUi.Label("detail_note", 20, 98, text, 26, CbUi.SmallFont, CbUi.Muted)));
        y += cardHeight + 18;

        content.Append(CbUi.Caption("balance_heading", X, y, inner, "DIVINE ORBS"));
        y += 26;
        int tileWidth = (inner - Gap) / 2;
        content.Append(CbUi.Tile("owned", X, y, tileWidth, 56));
        content.Append(CbUi.Tile("price", X + tileWidth + Gap, y, tileWidth, 56));
        y += 56 + 16;

        content.Append(CbUi.Rule("footer_rule", X, y, inner));
        y += 14;
        const int applyWidth = 220;
        content.Append(CbUi.Label("status", X, y - 2, inner - applyWidth - 16, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("apply", X + inner - applyWidth, y, applyWidth, "Apply"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, width, y, "Legendary Implicits", content.ToString(), resizable: true);
    }
}
