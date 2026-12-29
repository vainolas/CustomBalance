using System.Text;

// Custom Balance shop panel (December 19): the Ranked Harvest look (CbUi modern components) with currency, rank
// and quantity chips, a summary card with the price, and balance tiles. Currency chips show short names (Chaos,
// Alteration...) in three columns and add rows as the shop gains currencies (December 19: more are coming).
internal static class RankedShopLayout
{
    internal const string RootId = "custombalance_shop";
    internal const int FamilyColumns = 3;
    internal const int Tiles = 2;
    private const int Width = 640;
    private const int X = CbUi.Padding;
    private const int Inner = Width - 2 * CbUi.Padding;
    private const int Gap = 8;

    internal static string Build()
    {
        var content = new StringBuilder();
        int y = CbUi.ModernContentTop;

        content.Append(CbUi.Caption("family_heading", X, y, Inner, "CURRENCY"));
        y += 26;
        int families = RankedShop.Families.Length;
        int column = (Inner - (FamilyColumns - 1) * Gap) / FamilyColumns;
        for (int i = 0; i < families; i++)
            content.Append(CbUi.Chip("family" + i, X + i % FamilyColumns * (column + Gap), y + i / FamilyColumns * (40 + 6), column, 40));
        y += (families + FamilyColumns - 1) / FamilyColumns * (40 + 6) + 10;

        content.Append(CbUi.Caption("rank_heading", X, y, Inner, "RANK"));
        y += 26;
        int rankWidth = (Inner - 4 * Gap) / 5;
        for (int i = 0; i < 5; i++)
            content.Append(CbUi.Chip("rank" + i, X + i * (rankWidth + Gap), y, rankWidth, 46, accent: HarvestRankedLayout.RankColours[i]));
        y += 46 + 16;

        content.Append(CbUi.Caption("quantity_heading", X, y, Inner, "QUANTITY"));
        y += 26;
        int quantities = RankedShop.Quantities.Length;
        int quantityWidth = (Inner - (quantities - 1) * Gap) / quantities;
        for (int i = 0; i < quantities; i++)
            content.Append(CbUi.Chip("qty" + i, X + i * (quantityWidth + Gap), y, quantityWidth, 40));
        y += 40 + 18;

        // The description wraps on up to three lines, top-aligned so it never runs into the title (owner, December 29).
        const int cardHeight = 186;
        int text = Inner - 36;
        content.Append(CbUi.AccentCard("details", X, y, Inner, cardHeight,
            CbUi.Label("detail_title", 20, 10, text, 30, CbUi.HeadingFont, CbUi.Gold) +
            CbUi.Label("detail_desc", 20, 46, text, 70, CbUi.SmallFont, CbUi.Text, "TopLeft") +
            CbUi.Label("detail_text", 20, 120, text, 26, CbUi.SmallFont, CbUi.Magic) +
            CbUi.Label("cost", 20, 148, text, 26, CbUi.SmallFont, CbUi.Text)));
        y += cardHeight + 18;

        content.Append(CbUi.Caption("balance_heading", X, y, Inner, "INVENTORY AND STASH"));
        y += 26;
        int tileWidth = (Inner - (Tiles - 1) * Gap) / Tiles;
        for (int i = 0; i < Tiles; i++)
            content.Append(CbUi.Tile("bal" + i, X + i * (tileWidth + Gap), y, tileWidth, 56));
        y += 56 + 16;

        content.Append(CbUi.Rule("footer_rule", X, y, Inner));
        y += 14;
        const int buyWidth = 200;
        content.Append(CbUi.Label("status", X, y - 2, Inner - buyWidth - 16, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("buy", X + Inner - buyWidth, y, buyWidth, "Buy"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, Width, y, "Custom Balance Shop", content.ToString());
    }
}
