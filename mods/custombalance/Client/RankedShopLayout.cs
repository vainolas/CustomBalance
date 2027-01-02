using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Custom Balance shop panel (January 2 redesign, owner): category tabs (Currency, Essences, Synthesis), a grid of item
/// icons with one row per currency and one column per rank I–V (a layout slot per icon with its picture and owned count;
/// <see cref="RankedShopClient"/> sets the art), quantity chips, the chosen item and price, the balance tiles and Buy.
/// A tab with more currencies than <see cref="Rows"/> turns pages with the arrows left of the rank headings.
/// The window resizes freely from its bottom-right grip: <see cref="Compute"/> gives every control's place for a window
/// width. The icons shrink with a narrow window and stop at their own size (owner, January 2): past it the columns
/// spread and the chips, tiles and buttons keep widening. The fonts stay; the narrowest window still fits the title. Every control placed by <see cref="Compute"/> sits at 0, 0 in the
/// layout and is moved at runtime, so the result does not depend on whether the game adds a control's new location to
/// its layout location or replaces it.
/// </summary>
internal static class RankedShopLayout
{
    internal const string RootId = "custombalance_shop";
    internal const string SelectionId = "shop_selection";
    internal const string GripId = "shop_resize_grip";
    internal const string TipId = "shop_tip";
    /// <summary>Description, rank line, up to 11 essence class lines, price, owned.</summary>
    internal const int TipLines = 16;
    internal const int Columns = 5;
    internal const int Rows = 8;
    internal const int Tabs = 3;
    internal const int Tiles = 2;
    internal const int Gap = 6;
    internal const int MinWidth = 500;
    internal const int MaxWidth = 860;
    internal const int DefaultWidth = 560;
    private const int Pad = CbUi.Padding;
    private const int NameWidth = 190;
    private const int ChipGap = 8;
    private const int BuyWidth = 200;
    /// <summary>The page arrows' size, left of the rank headings (a tab with more than <see cref="Rows"/> currencies).</summary>
    private const int PagerButton = 40;
    private const int PagerHeight = 30;
    internal static readonly string[] TabNames = ["Currency", "Essences", "Synthesis"];

    internal static string CellId(int row, int column) => $"icon_{row}_{column}";
    internal static string ArtId(int row, int column) => CellId(row, column) + "_art";
    internal static string PictureId(int row, int column) => CellId(row, column) + "_pic";
    internal static string CountId(int row, int column) => CellId(row, column) + "_qty";
    private const int CountHeight = 22;

    /// <summary>The largest cell: an icon's own size (an 80-pixel icon, about an inventory cell, 59 units).</summary>
    internal const int NativeCell = 60;
    private const int NativeIcon = 59;
    /// <summary>How much wider than a cell a column may get once the cells stopped growing; the rest centres the grid.</summary>
    private const int MaxColumnSpread = 36;

    /// <summary>The icon texture size for a cell under <see cref="NativeCell"/>: the largest multiple of 4 pixels a
    /// Picture draws inside the cell; 0 for a full-size cell (the icon's own texture).</summary>
    internal static int IconPixels(int cell) =>
        cell >= NativeCell ? 0 : Math.Max(16, (int)(cell * CurrencyIcons.PixelsPerUnit) / 4 * 4);

    /// <summary>The icon's drawn size in a cell: the cell, up to the icon's own size.</summary>
    private static int IconUnits(int cell) => Math.Min(cell, NativeIcon);

    internal readonly record struct Box(int X, int Y, int Width, int Height);

    internal sealed record Geometry(int Width, int Height, int Cell, int ColumnStep, int RowStep, int GridX, int GridY,
        Dictionary<string, Box> Boxes);

    /// <summary>Every arranged control's box for a window <paramref name="width"/> (clamped).</summary>
    internal static Geometry Compute(int width)
    {
        width = Math.Clamp(width, MinWidth, MaxWidth);
        int inner = width - 2 * Pad;
        int area = inner - NameWidth;
        int cell = Math.Min(NativeCell, (area - (Columns - 1) * Gap) / Columns);
        int columnStep = Math.Min(cell + MaxColumnSpread, (area - cell) / (Columns - 1)), rowStep = cell + Gap;
        var boxes = new Dictionary<string, Box>();
        int y = CbUi.ModernContentTop;

        int tabWidth = (inner - (Tabs - 1) * ChipGap) / Tabs;
        for (int i = 0; i < Tabs; i++) boxes["tab" + i] = new(Pad + i * (tabWidth + ChipGap), y, tabWidth, 40);
        y += 40 + 16;

        int gridX = Pad + NameWidth + (area - (Columns - 1) * columnStep - cell) / 2;
        // The page arrows and the page number sit above the row names, beside the rank headings.
        int pagerWidth = NameWidth - 12;
        boxes["page_prev"] = new(Pad, y, PagerButton, PagerHeight);
        boxes["page_label"] = new(Pad + PagerButton + 4, y, pagerWidth - 2 * (PagerButton + 4), PagerHeight);
        boxes["page_next"] = new(Pad + pagerWidth - PagerButton, y, PagerButton, PagerHeight);
        for (int c = 0; c < Columns; c++) boxes["rankhead" + c] = new(gridX + c * columnStep, y + (PagerHeight - 24) / 2, cell, 24);
        y += PagerHeight + 6;
        int gridY = y;
        int gridHeight = Rows * cell + (Rows - 1) * Gap;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                // The slot first, then its picture and count: a slot's move carries its children, which are placed after.
                int x = gridX + c * columnStep, top = gridY + r * rowStep;
                boxes[CellId(r, c)] = new(x, top, cell, cell);
                int icon = IconUnits(cell), inset = (cell - icon) / 2;
                boxes[ArtId(r, c)] = new(x + inset, top + inset, icon, icon);
                boxes[PictureId(r, c)] = new(x + inset, top + inset, icon, icon);
                boxes[CountId(r, c)] = new(x + 4, top + 2, cell - 6, CountHeight);
            }
        for (int r = 0; r < Rows; r++) boxes["rowname" + r] = new(Pad, gridY + r * rowStep, NameWidth - 12, cell);
        y += gridHeight + 16;

        boxes["quantity_heading"] = new(Pad, y, inner, 22);
        y += 26;
        int quantities = RankedShop.Quantities.Length;
        int quantityWidth = (inner - (quantities - 1) * ChipGap) / quantities;
        for (int i = 0; i < quantities; i++) boxes["qty" + i] = new(Pad + i * (quantityWidth + ChipGap), y, quantityWidth, 40);
        y += 40 + 16;

        boxes["detail_title"] = new(Pad, y, inner, 30);
        y += 30;
        boxes["cost"] = new(Pad, y, inner, 26);
        y += 26 + 12;

        int tileWidth = (inner - (Tiles - 1) * ChipGap) / Tiles;
        for (int i = 0; i < Tiles; i++) boxes["bal" + i] = new(Pad + i * (tileWidth + ChipGap), y, tileWidth, 56);
        y += 56 + 14;

        boxes["footer_rule"] = new(Pad, y, inner, 1);
        y += 14;
        boxes["status"] = new(Pad, y - 2, inner - BuyWidth - 16, 44);
        boxes["buy"] = new(Pad + inner - BuyWidth, y, BuyWidth, CbUi.ButtonHeight);
        y += CbUi.ButtonHeight + Pad;

        int height = y;
        // The window frame (CbUi.ModernWindow): only what depends on the width.
        boxes["window_stone"] = new(1, 1, width - 2, height - 2);
        boxes["window_tint"] = new(1, 1, width - 2, height - 2);
        boxes[CbUi.DragBarId] = new(1, 1, width - Pad - 41 - 12, 122);
        // The title is centred between margins that clear the close button; in a narrow window it starts at the padding
        // and ends before the close button (January 2, in game: "Custom Balance Shop" is about 390 units wide and wrapped
        // at 480).
        int titleX = Pad + 44, titleWidth = width - 2 * titleX;
        if (titleWidth < 400) (titleX, titleWidth) = (Pad, width - Pad - 41 - 4 - Pad);
        boxes["title_shadow"] = new(titleX + 2, 32, titleWidth, 46);
        boxes["title"] = new(titleX, 30, titleWidth, 46);
        boxes["title_bold"] = new(titleX + 1, 30, titleWidth, 46);
        boxes["subtitle"] = new(Pad + 20, 78, inner - 40, 40);
        boxes["close"] = new(width - Pad - 41, 32, 41, 41);
        boxes["title_rule"] = new(Pad + 40, 124, inner - 80, 1);
        boxes[GripId] = new(width - 24, height - 24, 22, 22);
        return new Geometry(width, height, cell, columnStep, rowStep, gridX, gridY, boxes);
    }

    /// <summary>The widest window whose height fits <paramref name="screenHeight"/>.</summary>
    internal static int FitWidth(int width, float screenHeight)
    {
        width = Math.Clamp(width, MinWidth, MaxWidth);
        while (width > MinWidth && screenHeight > 0 && Compute(width).Height > screenHeight - 20) width -= 10;
        return width;
    }

    internal static string Build()
    {
        var g = Compute(DefaultWidth);
        var content = new StringBuilder();
        // Arranged controls sit at 0, 0 and get their default size; RankedShopClient moves them (see the class summary).
        Box Size(string id) => g.Boxes[id];

        for (int i = 0; i < Tabs; i++) content.Append(CbUi.Chip("tab" + i, 0, 0, Size("tab" + i).Width, 40, underline: true));
        for (int c = 0; c < Columns; c++)
            content.Append(CbUi.Label("rankhead" + c, 0, 0, g.Cell, 24, CbUi.HeadingFont, HarvestRankedLayout.RankColours[c],
                "MiddleCentre", CurrencyCrafting.RankNames[c]));
        content.Append(CbUi.Chip("page_prev", 0, 0, PagerButton, PagerHeight));
        content.Append(CbUi.Label("page_label", 0, 0, Size("page_label").Width, PagerHeight, CbUi.SmallFont, CbUi.Muted, "MiddleCentre"));
        content.Append(CbUi.Chip("page_next", 0, 0, PagerButton, PagerHeight));
        // The selected icon's gold frame, behind the grid (it shows in the gap around the cell).
        content.Append($$"""
            begin Frame
                id = {{SelectionId}};
                location = 0, 0;
                size = {{g.Cell + 2 * Gap - 2}}, {{g.Cell + 2 * Gap - 2}};
                mouse_enabled = false;
                visible = false;
                background_colour = argb( 70, 227, 194, 146 );
                pixel_border_colour = {{CbUi.GoldLine}};
            end

            """);
        // One dark slot per icon with its art, a fallback picture and the owned count, all placed like every other control.
        // The art is a stretched background set at runtime (RankedShopClient): a Frame's stretched background follows the
        // Frame's size like the window body does, while a Picture did not follow its size in game (January 2). The stock
        // sprite only sets the stretch mode; the frame stays hidden until the item art replaced it.
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
                content.Append($$"""
                    begin Frame
                        id = {{CellId(r, c)}};
                        location = 0, 0;
                        size = {{g.Cell}}, {{g.Cell}};
                        mouse_enabled = true;
                        background_colour = argb( 120, 8, 8, 10 );
                        begin Frame
                            id = {{ArtId(r, c)}};
                            location = 0, 0;
                            size = {{g.Cell}}, {{g.Cell}};
                            mouse_enabled = false;
                            visible = false;
                            background = "Art/2DArt/UIImages/Common/SearchLine", stretch;
                        end
                        begin Picture
                            id = {{PictureId(r, c)}};
                            location = 0, 0;
                            size = {{g.Cell}}, {{g.Cell}};
                            mouse_enabled = false;
                            visible = false;
                        end
                    {{CbUi.Indent(CbUi.Label(CountId(r, c), 0, 0, g.Cell - 6, CountHeight, CbUi.SmallFont, CbUi.Text, "TopLeft"))}}end

                    """);
        for (int r = 0; r < Rows; r++)
            content.Append(CbUi.Label("rowname" + r, 0, 0, Size("rowname" + r).Width, g.Cell, CbUi.BodyFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Caption("quantity_heading", 0, 0, Size("quantity_heading").Width, "QUANTITY"));
        for (int i = 0; i < RankedShop.Quantities.Length; i++) content.Append(CbUi.Chip("qty" + i, 0, 0, Size("qty" + i).Width, 40));
        content.Append(CbUi.Label("detail_title", 0, 0, Size("detail_title").Width, 30, CbUi.HeadingFont, CbUi.Gold));
        content.Append(CbUi.Label("cost", 0, 0, Size("cost").Width, 26, CbUi.SmallFont, CbUi.Text));
        for (int i = 0; i < Tiles; i++) content.Append(CbUi.Tile("bal" + i, 0, 0, Size("bal" + i).Width, 56));
        content.Append(CbUi.Rule("footer_rule", 0, 0, Size("footer_rule").Width));
        content.Append(CbUi.Label("status", 0, 0, Size("status").Width, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        content.Append(CbUi.Button("buy", 0, 0, BuyWidth, "Buy"));
        content.Append(Grip());
        content.Append(Tip());
        return CbUi.ModernWindow(RootId, g.Width, g.Height, "Custom Balance Shop", content.ToString(), arranged: true);
    }

    /// <summary>The item details shown while an icon is hovered, last so it draws over the whole window (the client's
    /// shared tooltip window was drawn under the shop, January 2). RankedShopClient sizes and places it.</summary>
    private static string Tip()
    {
        var lines = new StringBuilder();
        for (int i = 0; i < TipLines; i++)
            lines.Append(CbUi.Indent(CbUi.Label($"{TipId}_line{i}", 0, 0, 100, 24, CbUi.SmallFont, CbUi.Text, "MiddleCentre")));
        return $$"""
            begin Frame
                id = {{TipId}};
                location = 0, 0;
                size = 300, 120;
                mouse_enabled = false;
                visible = false;
                background_colour = argb( 255, 6, 5, 4 );
                pixel_border_colour = {{CbUi.GoldLine}};
            {{CbUi.Indent(CbUi.Label(TipId + "_title", 0, 0, 300, 34, CbUi.HeadingFont, CbUi.Gold, "MiddleCentre"))}}    begin Frame
                    id = {{TipId}}_rule;
                    location = 0, 0;
                    size = 280, 1;
                    mouse_enabled = false;
                    background_colour = {{CbUi.GoldLine}};
                end
            {{lines}}end

            """;
    }

    /// <summary>Two nested gold corners; dragging them resizes the window.</summary>
    private static string Grip() => $$"""
        begin Frame
            id = {{GripId}};
            location = 0, 0;
            size = 22, 22;
            mouse_enabled = true;
            begin Frame
                id = {{GripId}}_v;
                location = 17, 3;
                size = 2, 16;
                mouse_enabled = false;
                background_colour = argb( 220, 227, 194, 146 );
            end
            begin Frame
                id = {{GripId}}_h;
                location = 3, 17;
                size = 16, 2;
                mouse_enabled = false;
                background_colour = argb( 220, 227, 194, 146 );
            end
            begin Frame
                id = {{GripId}}_v2;
                location = 11, 9;
                size = 2, 10;
                mouse_enabled = false;
                background_colour = argb( 160, 227, 194, 146 );
            end
            begin Frame
                id = {{GripId}}_h2;
                location = 9, 11;
                size = 10, 2;
                mouse_enabled = false;
                background_colour = argb( 160, 227, 194, 146 );
            end
        end

        """;
}
