using System.Text;

// Custom Balance UI kit: one look for every Custom Balance panel, built only from stock 3.29.3d controls (Frame, Label,
// BasicButton, Button, TextBox) and stock UIImages sprites. Build a layout with CbUi.Layout, then drive it at runtime
// with CbUiControls. Positions are absolute inside the window, in the 1600-high virtual space.
//
// Parser rules the kit already follows (LECE linter):
// - the layout starts with a comment line, never with <DEFINITIONS> at byte 0 (UI002);
// - every control has an explicit id, unique in its window (UI016): prefix ids with the component id;
// - never use a bare generic id such as "list": a Frame with id "list" crashed the native UI manager
//   (ACCESS_VIOLATION at exe RVA 0x18380C9) and left a window that blocked all input. Use specific ids
//   such as "implicit_list";
// - every window needs its own root id: a closed window stays loaded, and LECE refuses a second one with that id;
// - sprites are stretched with Frame + background = "...", stretch (Picture ignores size);
// - Labels and overlays inside a clickable BasicButton set mouse_enabled = false so the whole row stays clickable.
// - In-game text is wider than the nominal font size suggests: size labels for two lines whenever a text can be long.
internal static class CbUi
{
    // Palette: PoE item and crafting colours.
    internal const string Gold = "rgb( 227, 194, 146 )";
    internal const string Text = "rgb( 205, 205, 195 )";
    internal const string Muted = "rgb( 140, 132, 118 )";
    internal const string Magic = "rgb( 136, 136, 255 )";
    internal const string Legendary = "rgb( 230, 60, 60 )";
    internal const string Positive = "rgb( 120, 210, 120 )";
    internal const string Negative = "rgb( 225, 90, 80 )";
    internal const string Outline = "rgb( 0, 0, 0 )";

    // Fonts, largest to smallest.
    internal const string TitleFont = "Fonts.LargeSC";
    internal const string HeadingFont = "Fonts.NormalSC";
    internal const string BodyFont = "Fonts.Normal";
    internal const string SmallFont = "Fonts.SmallNormal";
    internal const string TagFont = "Fonts.SmallSC";

    // Shared metrics.
    internal const int Padding = 24;
    internal const int TitleHeight = 46;
    internal const int RowHeight = 46;
    internal const int RowGap = 6;
    internal const int ButtonHeight = 40;
    internal const int InputHeight = 34;

    private const string Art = "Art/2DArt/UIImages/";
    private const string Craft = Art + "InGame/Village/RecombinateCrafting/";

    /// <summary>A whole window: Kingsmarch crafting frame, title, round close button and ornate divider.
    /// Content starts at y = <see cref="ContentTop"/>. Close button id: <c>close</c>.</summary>
    internal static string Window(string id, int width, int height, string title, string content, bool titleBar = false)
    {
        int inner = width - 2 * Padding;
        var ui = new StringBuilder();
        ui.Append($$"""
            // Custom Balance UI - {{title}}.
            <DEFINITIONS>

            begin Frame
                id = {{id}};
                size = {{width}}, {{height}};
                mouse_enabled = true;
                propagate_properties = false;
                border = normal,
                    "{{Craft}}VillageCraftTopLeft", "{{Craft}}VillageCraftTop", "{{Craft}}VillageCraftTopRight",
                    "{{Craft}}VillageCraftLeft", "{{Craft}}VillageCraftRight",
                    "{{Craft}}VillageCraftBottomLeft", "{{Craft}}VillageCraftBottom", "{{Craft}}VillageCraftBottomRight";
                border_position = outside;
                background = "{{Craft}}VillageCraftingBorderCentre", tile;

            """);
        // With titleBar: the stock PanelTitleBar crest (no text: its gold plaque only fits short words such as "Stash")
        // and the title in the orange account banner below it; otherwise a plain title over an ornate divider.
        int bar = BarHeightFor(width), closeY = 14;
        // The window's top border overlaps its first pixels, so the crest starts lower to keep its wings whole.
        if (titleBar)
        {
            ui.Append(Indent(TitleBar("title_bar", Padding, BarTop, inner, bar)));
            ui.Append(Indent(Banner("title_banner", Padding + 20, BarTop + bar + BannerGap, inner - 40)));
            ui.Append(Indent(Label("title", Padding + 40, BarTop + bar + BannerGap, inner - 80, BannerHeight, TitleFont, Gold, "MiddleCentre", title)));
            closeY = BarTop + (bar - 41) / 2;
        }
        else
        {
            ui.Append(Indent(Label("title", Padding + 48, 12, inner - 96, TitleHeight, TitleFont, Gold, "MiddleCentre", title)));
        }
        ui.Append(Indent($$"""
            begin BasicButton
                id = close;
                location = {{width - Padding - (titleBar ? 52 : 41)}}, {{closeY}};
                size = 41, 41;
                mouse_enabled = true;
                background = "{{Art}}Common/ButtonCloseNormal", stretch;
            end

            """));
        if (!titleBar) ui.Append(Indent(Divider("title_divider", Padding + 20, 12 + TitleHeight + 4, inner - 40)));
        ui.Append(Indent(content));
        ui.Append("end\n");
        return ui.ToString();
    }

    /// <summary>First free y below the window title and divider.</summary>
    internal const int ContentTop = 12 + TitleHeight + 4 + 8 + 12;

    internal const int BannerHeight = 50;
    private const int BannerGap = 4;
    private const int BarTop = 22;

    /// <summary>PanelTitleBar height at its native 969:123 ratio for a window of this width.</summary>
    internal static int BarHeightFor(int width) => (width - 2 * Padding) * 123 / 969;

    /// <summary>First free y below the title, with or without the stock title bar and banner.</summary>
    internal static int ContentTopFor(bool titleBar, int width) =>
        titleBar ? BarTop + BarHeightFor(width) + BannerGap + BannerHeight + 14 : ContentTop;

    /// <summary>Orange account-panel banner (AccountTitleBar, 3 pieces) for a title or a label of any length. The
    /// left piece holds the scroll ornament and is wide: keep the banner at least 420 px wide.</summary>
    internal static string Banner(string id, int x, int y, int width, int height = BannerHeight)
    {
        int left = 317 * height / 45, right = 50 * height / 45;
        return $$"""
            begin Frame
                id = {{id}}_left;
                location = {{x}}, {{y}};
                size = {{left}}, {{height}};
                mouse_enabled = false;
                background = "{{Art}}Common/AccountTitleBarLeft", stretch;
            end
            begin Frame
                id = {{id}}_middle;
                location = {{x + left}}, {{y}};
                size = {{width - left - right}}, {{height}};
                mouse_enabled = false;
                background = "{{Art}}Common/AccountTitleBarMiddle", stretch;
            end
            begin Frame
                id = {{id}}_right;
                location = {{x + width - right}}, {{y}};
                size = {{right}}, {{height}};
                mouse_enabled = false;
                background = "{{Art}}Common/AccountTitleBarRight", stretch;
            end

            """;
    }

    /// <summary>Ornate horizontal divider.</summary>
    internal static string Divider(string id, int x, int y, int width) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, 8;
            mouse_enabled = false;
            background = "{{Art}}InGame/Divider", stretch;
        end

        """;

    /// <summary>Dark inset card with a bronze border, for grouped details.</summary>
    internal static string Card(string id, int x, int y, int width, int height, string content = "") => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = false;
            background_colour = argb( 215, 10, 12, 16 );
            pixel_border_colour = rgb( 137, 100, 64 );
        {{Indent(content)}}end

        """;

    /// <summary>Text label. Alignment: MiddleLeft, MiddleCentre, MiddleRight, TopLeft...</summary>
    internal static string Label(string id, int x, int y, int width, int height, string font, string colour,
        string align = "MiddleLeft", string text = "") => $$"""
        begin Label
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            auto_size = false;
            mouse_enabled = false;
            text_align = {{align}};
            font = {{font}};
            foreground_colour = {{colour}};
            outline_colour = {{Outline}};
            text = "{{text.Replace("\"", "'")}}";
        end

        """;

    /// <summary>Small-caps gold section heading.</summary>
    internal static string Heading(string id, int x, int y, int width, string text, string align = "MiddleLeft") =>
        Label(id, x, y, width, 26, HeadingFont, Gold, align, text);

    /// <summary>Text input with the stock text box style.</summary>
    internal static string Input(string id, int x, int y, int width) => $$"""
        begin TextBox
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{InputHeight}};
            font = Fonts[ "TextBox" ].Normal;
            caret_colour = Colours.White;
        end

        """;

    /// <summary>Stock PoE button for actions such as Apply or Cancel. Its small-caps font is wide: allow about 14 px
    /// per character (a 23-character label needs about 330 px).</summary>
    internal static string Button(string id, int x, int y, int width, string text) => $$"""
        begin Button
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{ButtonHeight}};
            text = "{{text.Replace("\"", "'")}}";
        end

        """;

    /// <summary>Clickable crafting-bench list row with a name on the left and a tag on the right. Child ids:
    /// <c>{id}_selected</c>, <c>{id}_dimmed</c>, <c>{id}_name</c>, <c>{id}_tag</c>. Drive it with
    /// <see cref="CbUiControls.SetRow"/>.</summary>
    /// <remarks>Compact rows (narrow grid cells) centre the name over the whole row and keep an empty, zero-width tag.</remarks>
    internal static string ListRow(string id, int x, int y, int width, int height = RowHeight, bool compact = false) => $$"""
        begin BasicButton
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = true;
            background = "{{Art}}InGame/CraftingWindow/MasterCraftingLesserRecipeDefault", stretch;
            pixel_border_colour = argb( 155, 76, 64, 48 );
            begin Frame
                id = {{id}}_selected;
                location = 0, 0;
                size = {{width}}, {{height}};
                mouse_enabled = false;
                visible = false;
                background = "{{Art}}InGame/CraftingWindow/MasterCraftingLesserRecipeSelected", stretch;
            end
            begin Frame
                id = {{id}}_dimmed;
                location = 0, 0;
                size = {{width}}, {{height}};
                mouse_enabled = false;
                visible = false;
                background_colour = argb( 150, 8, 8, 10 );
            end
        {{Indent(compact ? Label(id + "_name", 6, 0, width - 12, height, BodyFont, Gold, "MiddleCentre")
            : Label(id + "_name", 16, 0, width - 180, height, BodyFont, Gold))}}{{Indent(compact
            ? Label(id + "_tag", width - 6, 0, 1, height, TagFont, Muted, "MiddleRight")
            : Label(id + "_tag", width - 164, 0, 150, height, TagFont, Muted, "MiddleRight"))}}end

        """;

    // All components below loaded in game, alone and in the full bench panel (UI lab, December 17).

    /// <summary>Stock PoE panel title bar sprite (PanelTitleBar, about 7.9:1).</summary>
    internal static string TitleBar(string id, int x, int y, int width, int height) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = false;
            background = "{{Art}}Common/PanelTitleBar", stretch;
        end

        """;

    /// <summary>Framed group with the small ornate border, for lists. Child positions are relative to the section;
    /// keep children <see cref="SectionInset"/> px from its edges.</summary>
    internal static string Section(string id, int x, int y, int width, int height, string content) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            background_colour = argb( 170, 6, 6, 8 );
            border = normal,
                "{{Art}}Common/SmallOrnateTopLeft", "{{Art}}Common/SmallOrnateTop", "{{Art}}Common/SmallOrnateTopRight",
                "{{Art}}Common/SmallOrnateLeft", "{{Art}}Common/SmallOrnateRight",
                "{{Art}}Common/SmallOrnateBottomLeft", "{{Art}}Common/SmallOrnateBottom", "{{Art}}Common/SmallOrnateBottomRight";
            border_position = inside;
        {{Indent(content)}}end

        """;

    internal const int SectionInset = 16;

    /// <summary>Card drawn like a unique item tooltip: black body, unique header with a centred name
    /// (<c>{id}_name</c>) and the unique separator. Child positions are relative to the card; the body starts at
    /// <see cref="ItemCardBodyTop"/>.</summary>
    internal static string ItemCard(string id, int x, int y, int width, int height, string nameColour, string content)
    {
        const int header = 54, cap = 46;
        int separator = 300;
        return $$"""
            begin Frame
                id = {{id}};
                location = {{x}}, {{y}};
                size = {{width}}, {{height}};
                mouse_enabled = false;
                background_colour = argb( 235, 0, 0, 0 );
                pixel_border_colour = argb( 200, 175, 96, 37 );
                begin Frame
                    id = {{id}}_head_left;
                    location = 0, 0;
                    size = {{cap}}, {{header}};
                    mouse_enabled = false;
                    background = "{{Art}}InGame/ItemsHeaderUniqueSingleLineLeft", stretch;
                end
                begin Frame
                    id = {{id}}_head_middle;
                    location = {{cap}}, 0;
                    size = {{width - 2 * cap}}, {{header}};
                    mouse_enabled = false;
                    background = "{{Art}}InGame/ItemsHeaderUniqueSingleLineMiddle", stretch;
                end
                begin Frame
                    id = {{id}}_head_right;
                    location = {{width - cap}}, 0;
                    size = {{cap}}, {{header}};
                    mouse_enabled = false;
                    background = "{{Art}}InGame/ItemsHeaderUniqueSingleLineRight", stretch;
                end
            {{Indent(Label(id + "_name", cap, 0, width - 2 * cap, header, HeadingFont, nameColour, "MiddleCentre"))}}    begin Frame
                    id = {{id}}_separator;
                    location = {{(width - separator) / 2}}, {{header + 8}};
                    size = {{separator}}, 10;
                    mouse_enabled = false;
                    background = "{{Art}}InGame/ItemsSeparatorUnique", stretch;
                end
            {{Indent(content)}}end

            """;
    }

    internal const int ItemCardBodyTop = 54 + 8 + 10 + 8;

    /// <summary>Search field on the stock search line. TextBox id: <c>{id}</c>. The TextBox must stay a direct child of
    /// the window, beside the line sprite and not inside it: a TextBox nested in a Frame crashed the 3.29.3d UI manager
    /// (ACCESS_VIOLATION near ui.mgr_set_focus) and left a window that blocked all input.</summary>
    internal static string SearchBox(string id, int x, int y, int width) => $$"""
        begin Frame
            id = {{id}}_line;
            location = {{x}}, {{y}};
            size = {{width}}, {{InputHeight + 10}};
            mouse_enabled = false;
            background = "{{Art}}Common/SearchLine", stretch;
        end
        {{Input(id, x + 20, y + 5, width - 40)}}
        """;

    // ---- Modern components (Ranked Harvest, December 19): flat fills and hairline borders inside the stock frame. ----

    internal const string Hairline = "argb( 140, 137, 100, 64 )";
    internal const string GoldLine = "rgb( 227, 194, 146 )";
    /// <summary>Window title colour of the modern header: a warm orange, drawn twice 1 px apart for weight.</summary>
    internal const string TitleOrange = "rgb( 255, 158, 56 )";

    /// <summary>The stock Kingsmarch frame with a modern header: centred bold orange title (drawn twice 1 px apart over a
    /// shadow), a centred subtitle label (<c>subtitle</c>, two lines) under it, the close button on the right and a
    /// hairline below. Content starts at
    /// <see cref="ModernContentTop"/>.</summary>
    internal static string ModernWindow(string id, int width, int height, string title, string content)
    {
        int inner = width - 2 * Padding;
        return $$"""
            // Custom Balance UI - {{title}}.
            <DEFINITIONS>

            begin Frame
                id = {{id}};
                size = {{width}}, {{height}};
                mouse_enabled = true;
                propagate_properties = false;
                border = normal,
                    "{{Craft}}VillageCraftTopLeft", "{{Craft}}VillageCraftTop", "{{Craft}}VillageCraftTopRight",
                    "{{Craft}}VillageCraftLeft", "{{Craft}}VillageCraftRight",
                    "{{Craft}}VillageCraftBottomLeft", "{{Craft}}VillageCraftBottom", "{{Craft}}VillageCraftBottomRight";
                border_position = outside;
                background = "{{Craft}}VillageCraftingBorderCentre", tile;
            {{Indent(Label("title_shadow", Padding + 62, 32, inner - 120, 46, TitleFont, Outline, "MiddleCentre", title))}}{{Indent(Label("title", Padding + 60, 30, inner - 120, 46, TitleFont, TitleOrange, "MiddleCentre", title))}}{{Indent(Label("title_bold", Padding + 61, 30, inner - 120, 46, TitleFont, TitleOrange, "MiddleCentre", title))}}{{Indent(Label("subtitle", Padding + 20, 78, inner - 40, 40, SmallFont, Muted, "MiddleCentre"))}}    begin BasicButton
                    id = close;
                    location = {{width - Padding - 41}}, 32;
                    size = 41, 41;
                    mouse_enabled = true;
                    background = "{{Art}}Common/ButtonCloseNormal", stretch;
                end
            {{Indent(Rule("title_rule", Padding + 40, 124, inner - 80))}}{{Indent(content)}}end

            """;
    }

    internal const int ModernContentTop = 138;

    /// <summary>One-pixel bronze rule.</summary>
    internal static string Rule(string id, int x, int y, int width) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, 1;
            mouse_enabled = false;
            background_colour = {{Hairline}};
        end

        """;

    /// <summary>Small-caps muted caption above a group, such as "MODIFIER TYPE".</summary>
    internal static string Caption(string id, int x, int y, int width, string text) =>
        Label(id, x, y, width, 22, TagFont, Muted, "MiddleLeft", text);

    /// <summary>Flat selectable chip: dark fill, hairline border, centred name. Selected: warm fill, gold border and,
    /// with <paramref name="underline"/>, a gold bar along the bottom (segmented tabs). An optional
    /// <paramref name="accent"/> colour draws a thin bar under the name (rank colours). Same child ids as
    /// <see cref="ListRow"/>, so <see cref="CbUiControls.SetRow"/> drives it.</summary>
    internal static string Chip(string id, int x, int y, int width, int height, bool underline = false, string? accent = null)
    {
        string accentBar = accent is null ? "" : $$"""
                begin Frame
                    id = {{id}}_accent;
                    location = {{width / 2 - 18}}, {{height - 7}};
                    size = 36, 3;
                    mouse_enabled = false;
                    background_colour = {{accent}};
                end

            """;
        string underlineBar = underline ? $$"""
                    begin Frame
                        id = {{id}}_bar;
                        location = 0, {{height - 3}};
                        size = {{width}}, 3;
                        mouse_enabled = false;
                        background_colour = {{GoldLine}};
                    end

            """ : "";
        return $$"""
            begin BasicButton
                id = {{id}};
                location = {{x}}, {{y}};
                size = {{width}}, {{height}};
                mouse_enabled = true;
                background_colour = argb( 210, 16, 15, 14 );
                pixel_border_colour = {{Hairline}};
                begin Frame
                    id = {{id}}_selected;
                    location = 0, 0;
                    size = {{width}}, {{height}};
                    mouse_enabled = false;
                    visible = false;
                    background_colour = argb( 60, 227, 194, 146 );
                    pixel_border_colour = {{GoldLine}};
            {{underlineBar}}        end
                begin Frame
                    id = {{id}}_dimmed;
                    location = 0, 0;
                    size = {{width}}, {{height}};
                    mouse_enabled = false;
                    visible = false;
                    background_colour = argb( 150, 8, 8, 10 );
                end
            {{accentBar}}{{Indent(Label(id + "_name", 4, 0, width - 8, height - (accent is null ? 0 : 4), BodyFont, Gold, "MiddleCentre"))}}{{Indent(Label(id + "_tag", width - 2, 0, 1, height, TagFont, Muted, "MiddleRight"))}}end

            """;
    }

    /// <summary>Summary card: dark body, hairline border and a gold accent bar on the left.</summary>
    internal static string AccentCard(string id, int x, int y, int width, int height, string content) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = false;
            background_colour = argb( 225, 8, 8, 10 );
            pixel_border_colour = {{Hairline}};
            begin Frame
                id = {{id}}_accent;
                location = 0, 0;
                size = 4, {{height}};
                mouse_enabled = false;
                background_colour = {{GoldLine}};
            end
        {{Indent(content)}}end

        """;

    /// <summary>Small value tile: a value (<c>{id}_value</c>) over a muted name (<c>{id}_name</c>).</summary>
    internal static string Tile(string id, int x, int y, int width, int height) => $$"""
        begin Frame
            id = {{id}};
            location = {{x}}, {{y}};
            size = {{width}}, {{height}};
            mouse_enabled = false;
            background_colour = argb( 200, 16, 15, 14 );
            pixel_border_colour = {{Hairline}};
        {{Indent(Label(id + "_value", 4, 4, width - 8, height / 2, BodyFont, Text, "MiddleCentre"))}}{{Indent(Label(id + "_name", 4, height / 2, width - 8, height / 2 - 4, TagFont, Muted, "MiddleCentre"))}}end

        """;

    private static string Indent(string block)
    {
        var lines = block.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        var result = new StringBuilder();
        foreach (var line in lines) result.Append("    ").Append(line).Append('\n');
        return result.ToString();
    }
}
