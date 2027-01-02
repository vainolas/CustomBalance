using System;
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
// - a .ui file may name only sprites the game read at startup: one added with Files.RegisterSprite while playing is
//   unknown and crashed ui_create_window (same RVA 0x18380C9, December 22). CreateItemPreview draws at the item's own
//   size from its corner whatever size it gets, so it cannot fit a small slot: use a stock sprite in a stretched Frame;
// - check a new layout with the LECE UiLayoutLinter before testing it in game.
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
    internal const int ButtonHeight = 40;
    internal const int InputHeight = 34;

    private const string Art = "Art/2DArt/UIImages/";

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

    // All components below loaded in game, alone and in the full bench panel (UI lab, December 17).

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

    /// <summary>A stone window with a bronze hairline (no outer frame: the Kingsmarch crafting border's dark patterned
    /// tiles looked dated around the new body, owner, December 22) and a modern header: centred bold orange title (drawn twice 1 px apart over a
    /// shadow), a centred subtitle label (<c>subtitle</c>, two lines) under it, the close button on the right and a
    /// hairline below. Content starts at
    /// <see cref="ModernContentTop"/>.</summary>
    // The window body is the stock tutorial panel's warm brown stone, opaque to its edges, stretched once under a light
    // tint (owner, December 22: the grey repeating squares looked dull, a flat fill looked cheap, and the stash panel
    // stone left dark bands: its edges are rounded and its lower part fades out).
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
                background_colour = argb( 255, 14, 11, 9 );
                pixel_border_colour = argb( 220, 150, 110, 66 );
                begin Frame
                    id = window_stone;
                    location = 1, 1;
                    size = {{width - 2}}, {{height - 2}};
                    mouse_enabled = false;
                    background = "{{Art}}InGame/TutorialPictures/TutorialPanelBackgroundSmall", stretch;
                end
                begin Frame
                    id = window_tint;
                    location = 1, 1;
                    size = {{width - 2}}, {{height - 2}};
                    mouse_enabled = false;
                    background_colour = argb( 70, 14, 9, 5 );
                end
                begin Frame
                    id = {{DragBarId}};
                    location = 1, 1;
                    size = {{width - Padding - 41 - 12}}, 122;
                    mouse_enabled = true;
                end
            {{Indent(Label("title_shadow", Padding + 62, 32, inner - 120, 46, TitleFont, Outline, "MiddleCentre", title))}}{{Indent(Label("title", Padding + 60, 30, inner - 120, 46, TitleFont, TitleOrange, "MiddleCentre", title))}}{{Indent(Label("title_bold", Padding + 61, 30, inner - 120, 46, TitleFont, TitleOrange, "MiddleCentre", title))}}{{Indent(Label("subtitle", Padding + 20, 78, inner - 40, 40, SmallFont, Muted, "MiddleCentre"))}}    begin BasicButton
                    id = close;
                    location = {{width - Padding - 41}}, 32;
                    size = 41, 41;
                    mouse_enabled = true;
                    background = "{{Art}}Common/ButtonCloseNormal", stretch;
                end
            {{Indent(Rule("title_rule", Padding + 40, 124, inner - 80))}}{{Indent(content)}}{{Indent(ResizeControls(width, height))}}end

            """;
    }

    internal const int ModernContentTop = 138;

    /// <summary>Transparent header area that drags the window (<see cref="CbUiWindow"/>). It stops short of the close
    /// button and covers only the title and subtitle, which take no mouse input.</summary>
    internal const string DragBarId = "cb_drag_bar";

    internal const string ResizeGripId = "cb_resize_grip";
    internal const string ResizeOutlineId = "cb_resize_outline";
    internal const string ResizeValueId = "cb_resize_value";

    /// <summary>The bottom-right resize grip (<see cref="CbUiWindow"/>), inside the window padding so it covers no
    /// content, drawn as two nested gold corners; the outline and the percent label show the new size while dragging
    /// (hidden by <see cref="CbUiWindow"/> when the window opens). Last in the window, so they draw on top.</summary>
    private static string ResizeControls(int width, int height) => $$"""
        begin Frame
            id = {{ResizeOutlineId}};
            location = 0, 0;
            size = {{width}}, {{height}};
            mouse_enabled = false;
            pixel_border_colour = {{GoldLine}};
        end
        {{Label(ResizeValueId, width - 150, height - 48, 120, 22, SmallFont, Gold, "MiddleRight")}}begin Frame
            id = {{ResizeGripId}};
            location = {{width - 22}}, {{height - 22}};
            size = 20, 20;
            mouse_enabled = true;
            begin Frame
                id = {{ResizeGripId}}_v;
                location = 15, 3;
                size = 2, 14;
                mouse_enabled = false;
                background_colour = argb( 200, 227, 194, 146 );
            end
            begin Frame
                id = {{ResizeGripId}}_h;
                location = 3, 15;
                size = 14, 2;
                mouse_enabled = false;
                background_colour = argb( 200, 227, 194, 146 );
            end
            begin Frame
                id = {{ResizeGripId}}_v2;
                location = 10, 8;
                size = 2, 9;
                mouse_enabled = false;
                background_colour = argb( 150, 227, 194, 146 );
            end
            begin Frame
                id = {{ResizeGripId}}_h2;
                location = 8, 10;
                size = 9, 2;
                mouse_enabled = false;
                background_colour = argb( 150, 227, 194, 146 );
            end
        end

        """;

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
    /// <c>ListRow</c>, so <see cref="CbUiControls.SetRow"/> drives it.</summary>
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

    /// <summary>Clickable item card, built flat in the window (labels nested in a BasicButton were drawn at the window's
    /// corner, December 22): a dark body with a hairline border, an icon well on the left (<c>{id}_well</c>, <see cref="IconCardWell"/> px) showing the
    /// stock sprite <paramref name="icon"/> fitted and centred (never a sprite registered while playing: unknown to the
    /// game, it crashed the window load), a gold name
    /// (<c>{id}_label</c>), a muted description (<c>{id}_text</c>, up to three lines: give the card about 146 px), a state word under the
    /// well (<c>{id}_name</c>, so a long name keeps the card's full width), a shade over the icon (<c>{id}_shade</c>,
    /// hidden: show it for an inactive card) and, on top, a transparent BasicButton <c>{id}</c> holding the selected overlay (a gold
    /// hairline and a gold bar on the left over the dark body: a warm fill over the whole card looked muddy, December 22)
    /// and the dimmed one. Same
    /// ids as <see cref="Chip"/>, so <see cref="CbUiControls.SetRow"/> drives it.</summary>
    internal const int IconCardWell = 84;

    internal static string IconCard(string id, int x, int y, int width, int height, string? icon, int iconWidth, int iconHeight,
        string label, string text)
    {
        const int well = IconCardWell, wellX = 14, wellY = 12;
        int textX = wellX + well + 16;
        var result = new StringBuilder();
        result.Append($$"""
            begin Frame
                id = {{id}}_body;
                location = {{x}}, {{y}};
                size = {{width}}, {{height}};
                mouse_enabled = false;
                background_colour = argb( 185, 10, 8, 7 );
                pixel_border_colour = {{Hairline}};
            end
            begin Frame
                id = {{id}}_well;
                location = {{x + wellX}}, {{y + wellY}};
                size = {{well}}, {{well}};
                mouse_enabled = false;
                background_colour = argb( 255, 5, 5, 7 );
                pixel_border_colour = {{Hairline}};
            end

            """);
        if (icon is not null && iconWidth > 0 && iconHeight > 0)
        {
            // A stock sprite only (one the game read at startup), fitted inside the well and centred.
            double scale = (double)(well - 14) / Math.Max(iconWidth, iconHeight);
            int w = (int)Math.Round(iconWidth * scale), h = (int)Math.Round(iconHeight * scale);
            result.Append($$"""
                begin Frame
                    id = {{id}}_art;
                    location = {{x + wellX + (well - w) / 2}}, {{y + wellY + (well - h) / 2}};
                    size = {{w}}, {{h}};
                    mouse_enabled = false;
                    background = "{{icon}}", stretch;
                end
                begin Frame
                    id = {{id}}_shade;
                    location = {{x + wellX + 1}}, {{y + wellY + 1}};
                    size = {{well - 2}}, {{well - 2}};
                    mouse_enabled = false;
                    visible = false;
                    background_colour = argb( 165, 6, 5, 4 );
                end

                """);
        }
        result.Append(Label(id + "_label", x + textX, y + 10, width - textX - 12, 34, BodyFont, Gold, "MiddleLeft", label));
        result.Append(Label(id + "_text", x + textX, y + 42, width - textX - 14, height - 50, SmallFont, Muted, "TopLeft", text));
        result.Append(Label(id + "_name", x + wellX, y + wellY + well + 4, well, 28, HeadingFont, Muted, "MiddleCentre"));
        result.Append(Label(id + "_tag", x + width - 2, y, 1, 10, TagFont, Muted, "MiddleRight"));
        result.Append($$"""
            begin BasicButton
                id = {{id}};
                location = {{x}}, {{y}};
                size = {{width}}, {{height}};
                mouse_enabled = true;
                begin Frame
                    id = {{id}}_selected;
                    location = 0, 0;
                    size = {{width}}, {{height}};
                    mouse_enabled = false;
                    visible = false;
                    background_colour = argb( 12, 227, 194, 146 );
                    pixel_border_colour = {{GoldLine}};
                    begin Frame
                        id = {{id}}_bar;
                        location = 0, 0;
                        size = 4, {{height}};
                        mouse_enabled = false;
                        background_colour = {{GoldLine}};
                    end
                end
                begin Frame
                    id = {{id}}_dimmed;
                    location = 0, 0;
                    size = {{width}}, {{height}};
                    mouse_enabled = false;
                    visible = false;
                    background_colour = argb( 150, 8, 8, 10 );
                end
            end

            """);
        return result.ToString();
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
