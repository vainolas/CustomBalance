using System.Text;

// Craft Item panel (December 19): a minimal in-game Craft of Exile in the Custom Balance look. Left: rare or
// unique mode, the base (or unique) search and list, the item level and the influences. Right: the affix source (base
// tiers or ranks I-V), prefix or suffix, the affix search and list, and the item being made. Footer: status, Clear and
// Create. The window resizes from its corner (CbUiResize): the layout is built for a window width.
internal sealed class CraftItemLayout
{
    internal const string RootId = "custombalance_craft";
    internal const int Rows = CraftItem.PageSize;
    /// <summary>The window's widths. Wider, the base list, the affix list and the preview share the extra width; narrower,
    /// the base list and the preview give it back (the affix column's fixed chips need its default width).</summary>
    internal static readonly CbUi.Widths Widths = new(1900, 2100, 2800);
    private const int X = CbUi.Padding;
    private int Width { get; }
    private int LeftWidth { get; }
    private int RightX => X + LeftWidth + 36;
    private int RightWidth { get; }
    private int PreviewX => RightX + RightWidth + 36;
    private int PreviewWidth => Width - CbUi.Padding - PreviewX;
    internal const int ArtSize = 170;
    internal const int PreviewLines = CraftItem.PreviewImplicits + CraftItem.PreviewExplicits + 1;
    /// <summary>Room for a line that wraps once.</summary>
    private const int PreviewLineHeight = 42;
    private const int Gap = 10;
    private const int RowH = 60;
    private const int RowStep = RowH + 10;

    /// <summary>A list row with a two-line small name and a short tag; the same child ids as CbUi.ListRow.</summary>
    private static string Row(string id, int x, int y, int width, int height, int tagWidth) => $$"""
        begin BasicButton
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = true;
            background_colour = argb( 210, 16, 15, 14 );
            pixel_border_colour = {{CbUi.Hairline}};
            begin Frame
                id = {{id}}_selected;
                location = 0, 0;
                size = {{width}}, {{height}};
                mouse_enabled = false;
                visible = false;
                background_colour = argb( 60, 227, 194, 146 );
                pixel_border_colour = {{CbUi.GoldLine}};
            end
            begin Frame
                id = {{id}}_dimmed;
                location = 0, 0;
                size = {{width}}, {{height}};
                mouse_enabled = false;
                visible = false;
                background_colour = argb( 150, 8, 8, 10 );
            end
        {{Indent(CbUi.Label(id + "_name", 16, 0, width - tagWidth - 36, height, CbUi.SmallFont, CbUi.Text))}}{{Indent(CbUi.Label(id + "_tag", width - tagWidth - 14, 0, tagWidth, height, CbUi.TagFont, CbUi.Muted, "MiddleRight"))}}        end

        """;

    private static string Indent(string block)
    {
        var result = new StringBuilder();
        foreach (var line in block.Replace("\r\n", "\n").TrimEnd('\n').Split('\n')) result.Append("    ").Append(line).Append('\n');
        return result.ToString();
    }

    private CraftItemLayout(int width)
    {
        // Extra width: 3/10 to the base list, half to the affix list, the rest to the preview.
        int extra = width - Widths.Default;
        Width = width;
        LeftWidth = 540 + (extra >= 0 ? extra * 3 / 10 : extra / 2);
        RightWidth = 880 + (extra >= 0 ? extra / 2 : 0);
    }

    /// <summary>The layout the game loads: the window at its default width.</summary>
    internal static string Build() => Build(Widths.Default);

    internal static string Build(int width) => new CraftItemLayout(width).Text();

    private string Text()
    {
        var c = new StringBuilder();
        int top = CbUi.ModernContentTop;

        // ---- Left column ----
        int half = (LeftWidth - Gap) / 2;
        c.Append(CbUi.Chip("mode0", X, top, half, 38, underline: true));
        c.Append(CbUi.Chip("mode1", X + half + Gap, top, half, 38, underline: true));
        int y = top + 58;
        c.Append(CbUi.Caption("list_heading", X, y, LeftWidth, "BASE"));
        y += 24;
        c.Append(CbUi.SearchBox("base_search", X, y, LeftWidth));
        y += CbUi.InputHeight + 22;
        for (int i = 0; i < Rows; i++)
            c.Append(Row("base" + i, X, y + i * RowStep, LeftWidth, RowH, 170));
        y += Rows * RowStep + 4;
        c.Append(CbUi.Chip("base_prev", X, y, 90, 34));
        c.Append(CbUi.Label("base_page", X + 100, y, LeftWidth - 200, 34, CbUi.SmallFont, CbUi.Muted, "MiddleCentre"));
        c.Append(CbUi.Chip("base_next", X + LeftWidth - 90, y, 90, 34));
        y += 34 + 22;

        c.Append(CbUi.Caption("ilvl_heading", X, y, LeftWidth, "ITEM LEVEL"));
        y += 24;
        int levels = CraftItem.ItemLevels.Length;
        int levelWidth = (LeftWidth - (levels - 1) * Gap) / levels;
        for (int i = 0; i < levels; i++)
            c.Append(CbUi.Chip("ilvl" + i, X + i * (levelWidth + Gap), y, levelWidth, 38));
        y += 38 + 22;

        c.Append(CbUi.Caption("infl_heading", X, y, LeftWidth, "INFLUENCES (TWO AT MOST)"));
        y += 24;
        int third = (LeftWidth - 2 * Gap) / 3;
        for (int i = 0; i < CraftItem.InfluenceNames.Length; i++)
            c.Append(CbUi.Chip("infl" + i, X + i % 3 * (third + Gap), y + i / 3 * (38 + 10), third, 38));
        int leftBottom = y + 2 * (38 + 10);

        // ---- Right column ----
        // Base, Veiled and Elevated first (December 20), wider for their names, then ranks I-V.
        int[] sourceOrder = [0, CraftItem.VeiledSource, CraftItem.ElevatedSource, 1, 2, 3, 4, 5];
        int[] sourceWidths = [110, 110, 130, 92, 92, 92, 92, 92];
        int sourceX = RightX;
        for (int slot = 0; slot < sourceOrder.Length; slot++)
        {
            int i = sourceOrder[slot];
            c.Append(CbUi.Chip("source" + i, sourceX, top, sourceWidths[slot], 38,
                accent: i is >= 1 and <= 5 ? HarvestRankedLayout.RankColours[i - 1] : null));
            sourceX += sourceWidths[slot] + Gap;
        }
        y = top + 58;
        c.Append(CbUi.Caption("mod_heading", RightX, y, RightWidth, "AFFIXES"));
        y += 24;
        c.Append(CbUi.Chip("kind0", RightX, y, 120, 38, underline: true));
        c.Append(CbUi.Chip("kind1", RightX + 128, y, 120, 38, underline: true));
        c.Append(CbUi.Chip("kind2", RightX + 256, y, 140, 38, underline: true));
        c.Append(CbUi.SearchBox("mod_search", RightX + 414, y - 2, RightWidth - 414));
        y += CbUi.InputHeight + 22;
        for (int i = 0; i < Rows; i++)
            c.Append(Row("mod" + i, RightX, y + i * RowStep, RightWidth, RowH, 140));
        y += Rows * RowStep + 4;
        c.Append(CbUi.Chip("mod_prev", RightX, y, 90, 34));
        c.Append(CbUi.Label("mod_page", RightX + 100, y, RightWidth - 200, 34, CbUi.SmallFont, CbUi.Muted, "MiddleCentre"));
        c.Append(CbUi.Chip("mod_next", RightX + RightWidth - 90, y, 90, 34));
        y += 34 + 22;

        c.Append(CbUi.Caption("item_heading", RightX, y, RightWidth, "YOUR ITEM (CLICK AN AFFIX TO REMOVE IT)"));
        y += 24;
        c.Append(CbUi.Label("item_title", RightX, y, RightWidth - 390, 38, CbUi.HeadingFont, CbUi.Gold, "MiddleLeft"));
        c.Append(CbUi.Chip("rarity0", RightX + RightWidth - 380, y, 120, 38));
        c.Append(CbUi.Chip("rarity1", RightX + RightWidth - 250, y, 120, 38));
        c.Append(CbUi.Chip("maxroll", RightX + RightWidth - 120, y, 120, 38));
        y += 50;
        for (int i = 0; i < CraftItem.SelectedRows; i++)
            c.Append(Row("sel" + i, RightX, y + i * 56, RightWidth, 50, 110));
        int rightBottom = y + CraftItem.SelectedRows * 56;

        // ---- Unique editor (same column, shown instead of the affix controls for a unique) ----
        {
            int uy = top;
            c.Append(CbUi.Caption("variant_heading", RightX, uy, RightWidth, "VARIANT"));
            uy += 24;
            int variantWidth = (RightWidth - (CraftItem.UniqueVariants - 1) * Gap) / CraftItem.UniqueVariants;
            for (int i = 0; i < CraftItem.UniqueVariants; i++)
                c.Append(CbUi.Chip("var" + i, RightX + i * (variantWidth + Gap), uy, variantWidth, 38));
            uy += 38 + 14;
            c.Append(CbUi.Label("seed_label", RightX, uy, 300, 40, CbUi.BodyFont, CbUi.Gold, "MiddleLeft"));
            c.Append(CbUi.SearchBox("seed_box", RightX + 310, uy - 2, 200));
            c.Append(CbUi.Chip("uupgrade", RightX + RightWidth - 640, uy, 290, 38));
            c.Append(CbUi.Chip("reroll", RightX + RightWidth - 340, uy, 160, 38));
            c.Append(CbUi.Chip("umaxall", RightX + RightWidth - 170, uy, 170, 38));
            uy += 38 + 16;
            c.Append(CbUi.Caption("uniq_heading", RightX, uy, RightWidth, "MODIFIERS: TYPE VALUES AND PRESS ENTER, OR USE MIN / MAX"));
            uy += 26;
            const int rowHeight = 64;
            for (int i = 0; i < CraftItem.UniqueRows; i++)
            {
                int ry = uy + i * (rowHeight + 8);
                c.Append($$"""
                    begin Frame
                        id = urow{{i}}_bg;
                        location = {{RightX}}, {{ry}};
                        size = {{RightWidth}}, {{rowHeight}};
                        mouse_enabled = false;
                        background_colour = argb( 210, 16, 15, 14 );
                        pixel_border_colour = {{CbUi.Hairline}};
                    end

                    """);
                // A line with values to set leaves room for its controls; a fixed line spans the row (_full). An imported
                // item's line ends with a delete chip (udel).
                const int deleteWidth = 44;
                c.Append(CbUi.Label("urow" + i + "_name", RightX + 16, ry, RightWidth - 16 - 130 - 230 - 64 - 64 - 56 - deleteWidth - 8, rowHeight, CbUi.SmallFont, CbUi.Magic));
                c.Append(CbUi.Label("urow" + i + "_full", RightX + 16, ry, RightWidth - 32 - deleteWidth - 8, rowHeight, CbUi.SmallFont, CbUi.Magic));
                c.Append(CbUi.Chip("udel" + i, RightX + RightWidth - 10 - deleteWidth, ry + 13, deleteWidth, 38));
                int rx = RightX + RightWidth - 10 - deleteWidth - 8 - 64 - 8 - 64 - 8 - 230 - 8 - 130;
                c.Append(CbUi.Label("urow" + i + "_range", rx, ry, 130, rowHeight, CbUi.TagFont, CbUi.Muted, "MiddleRight"));
                c.Append(CbUi.SearchBox("uval" + i, rx + 138, ry + 10, 230));
                c.Append(CbUi.Chip("umin" + i, rx + 138 + 238, ry + 13, 64, 38));
                c.Append(CbUi.Chip("umax" + i, rx + 138 + 238 + 72, ry + 13, 64, 38));
            }
        }

        // ---- Preview: an item tooltip (name, base, art, item level, implicits, affixes) ----
        int py = top;
        c.Append(CbUi.Caption("preview_heading", PreviewX, py, PreviewWidth, "PREVIEW"));
        py += 24;
        int lines = PreviewLines;
        int cardHeight = 44 + 30 + ArtSize + 16 + 28 + 14 + lines * PreviewLineHeight + 20;
        c.Append($$"""
            begin Frame
                id = preview_card;
                location = {{PreviewX}}, {{py}};
                size = {{PreviewWidth}}, {{cardHeight}};
                mouse_enabled = false;
                background_colour = argb( 235, 6, 6, 8 );
                pixel_border_colour = {{CbUi.Hairline}};
            end

            """);
        int previewInner = PreviewWidth - 24;
        int px = PreviewX + 12;
        c.Append(CbUi.Label("preview_name", px, py + 8, previewInner, 36, CbUi.HeadingFont, CbUi.Gold, "MiddleCentre"));
        c.Append(CbUi.Label("preview_base", px, py + 44, previewInner, 28, CbUi.BodyFont, CbUi.Gold, "MiddleCentre"));
        int art = py + 78;
        c.Append($$"""
            begin Frame
                id = preview_art;
                location = {{PreviewX + PreviewWidth / 2 - ArtSize / 2}}, {{art}};
                size = {{ArtSize}}, {{ArtSize}};
                mouse_enabled = false;
            end

            """);
        int ly = art + ArtSize + 12;
        c.Append(CbUi.Label("preview_ilvl", px, ly, previewInner, 28, CbUi.SmallFont, CbUi.Muted, "MiddleCentre"));
        ly += 30;
        c.Append(CbUi.Rule("preview_rule0", px + 30, ly, previewInner - 60));
        ly += 8;
        // One stack of lines: implicits, a separator line, then the affixes (the client fills them in order).
        for (int i = 0; i < PreviewLines; i++)
            c.Append(CbUi.Label("preview_line" + i, px, ly + i * PreviewLineHeight, previewInner, PreviewLineHeight, CbUi.SmallFont, CbUi.Magic, "MiddleCentre"));
        int previewBottom = py + cardHeight;

        // ---- Footer ----
        y = System.Math.Max(System.Math.Max(leftBottom, rightBottom), previewBottom) + 20;
        c.Append(CbUi.Rule("footer_rule", X, y, Width - 2 * CbUi.Padding));
        y += 14;
        const int buttonWidth = 200;
        int inner = Width - 2 * CbUi.Padding;
        c.Append(CbUi.Label("status", X, y - 2, inner - 3 * buttonWidth - 48, 44, CbUi.SmallFont, CbUi.Gold, "MiddleLeft"));
        // Import reads the clipboard: an item copied in game or in Path of Building, or a PoB link or code (/pob).
        c.Append(CbUi.Button("import", X + inner - 3 * buttonWidth - 32, y, buttonWidth, "Import"));
        c.Append(CbUi.Button("clear", X + inner - 2 * buttonWidth - 16, y, buttonWidth, "Clear"));
        c.Append(CbUi.Button("create", X + inner - buttonWidth, y, buttonWidth, "Create"));
        y += CbUi.ButtonHeight + CbUi.Padding;

        return CbUi.ModernWindow(RootId, Width, y, "Craft Item", c.ToString(), resizable: true);
    }
}
