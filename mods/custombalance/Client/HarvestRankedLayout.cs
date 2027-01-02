using System.Text;

// Ranked Harvest panel (owner, December 19: "more modern, still PoE"): the stock Kingsmarch frame around a flat layout
// of segmented tabs, chips, an accent summary card and balance tiles (CbUi modern components). The window resizes from
// its corner (CbUiResize): the chips, the card and the tiles follow its width.
internal static class HarvestRankedLayout
{
    internal const string RootId = "custombalance_rharvest";
    internal const int TypeColumns = 3;
    internal const int TypeRows = 5;
    internal const int TypeCells = TypeColumns * TypeRows;
    internal const int Tiles = 5;
    /// <summary>At 560 a tile still holds a shortened count ("123.4K") and a chip "Lightning".</summary>
    internal static readonly CbUi.Widths Widths = new(560, 640, 1000);
    private const int X = CbUi.Padding;
    private const int Gap = 8;

    internal static readonly string[] RankColours =
    [
        "rgb( 240, 240, 240 )", "rgb( 70, 140, 255 )", "rgb( 255, 215, 50 )", "rgb( 255, 135, 25 )", "rgb( 255, 45, 35 )",
    ];

    /// <summary>The layout the game loads: the window at its default width.</summary>
    internal static string Build() => Build(Widths.Default);

    internal static string Build(int width)
    {
        int inner = width - 2 * CbUi.Padding;
        var content = new StringBuilder();
        int y = CbUi.ModernContentTop;

        // Craft: segmented tabs.
        int third = (inner - 2 * 4) / 3;
        for (int i = 0; i < 3; i++)
            content.Append(CbUi.Chip("mode" + i, X + i * (third + 4), y, third, 44, underline: true));
        y += 44 + 18;

        content.Append(CbUi.Caption("type_heading", X, y, inner, "MODIFIER TYPE"));
        y += 26;
        int column = (inner - (TypeColumns - 1) * Gap) / TypeColumns;
        for (int i = 0; i < TypeCells; i++)
            content.Append(CbUi.Chip("type" + i, X + i % TypeColumns * (column + Gap), y + i / TypeColumns * (38 + 6), column, 38));
        y += TypeRows * (38 + 6) + 10;

        content.Append(CbUi.Caption("rank_heading", X, y, inner, "RANK"));
        y += 26;
        int rankWidth = (inner - 4 * Gap) / 5;
        for (int i = 0; i < 5; i++)
            content.Append(CbUi.Chip("rank" + i, X + i * (rankWidth + Gap), y, rankWidth, 46, accent: RankColours[i]));
        y += 46 + 18;

        // Summary: what the craft does and what it costs.
        const int cardHeight = 124;
        int text = inner - 36;
        content.Append(CbUi.AccentCard("details", X, y, inner, cardHeight,
            CbUi.Label("detail_title", 20, 10, text, 30, CbUi.HeadingFont, CbUi.Gold) +
            CbUi.Label("detail_text", 20, 40, text, 46, CbUi.SmallFont, CbUi.Magic, "TopLeft") +
            CbUi.Label("cost", 20, 90, text, 26, CbUi.SmallFont, CbUi.Text)));
        y += cardHeight + 18;

        content.Append(CbUi.Caption("balance_heading", X, y, inner, "YOUR LIFEFORCE"));
        y += 26;
        int tileWidth = (inner - (Tiles - 1) * Gap) / Tiles;
        for (int i = 0; i < Tiles; i++)
            content.Append(CbUi.Tile("bal" + i, X + i * (tileWidth + Gap), y, tileWidth, 56));
        y += 56 + 16;

        content.Append(CbUi.Rule("footer_rule", X, y, inner));
        y += 14;
        const int craftWidth = 200;
        content.Append(CbUi.Label("status", X, y - 2, inner - craftWidth - 16, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("craft", X + inner - craftWidth, y, craftWidth, "Craft"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, width, y, "Ranked Harvest", content.ToString(), resizable: true);
    }
}
