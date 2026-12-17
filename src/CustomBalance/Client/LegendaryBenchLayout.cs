using System;
using System.Text;

// Legendary Implicits bench panel, built with the CbUi kit.
internal static class LegendaryBenchLayout
{
    // PoE-themed components. Shipped is the exact combination the owner loaded in game (UI lab test 12).
    [Flags]
    internal enum Style
    {
        None = 0, TitleBar = 1, Section = 2, ItemCard = 4, SearchLine = 8,
        // The first Section used the id "list", which crashed the native UI manager; renamed or drawn behind the rows,
        // it loads. SectionBehind keeps the rows as direct window children.
        SectionRenamed = 16, SectionBehind = 32,
    }

    internal const Style Shipped = Style.TitleBar | Style.SectionBehind | Style.ItemCard | Style.SearchLine;

    // At most three legendary implicits per item family (bossing, clear, hybrid), so three rows.
    internal const int Rows = 3;
    internal const string RootId = "custombalance_legendary";
    private const int Width = 640;
    private const int X = CbUi.Padding;
    private const int Inner = Width - 2 * CbUi.Padding;

    internal static string Build(int price, Style style = Style.None, string rootId = RootId)
    {
        var content = new StringBuilder();
        bool titleBar = style.HasFlag(Style.TitleBar);
        int y = CbUi.ContentTopFor(titleBar, Width);
        // Room for two lines: in-game fonts are wider than their nominal size.
        content.Append(CbUi.Label("item_hint", X, y, Inner, 44, CbUi.SmallFont, CbUi.Text, "MiddleCentre"));
        y += 48;
        if (style.HasFlag(Style.SearchLine))
        {
            content.Append(CbUi.SearchBox("search", X, y, Inner));
            y += CbUi.InputHeight + 10 + 10;
        }
        else
        {
            content.Append(CbUi.Input("search", X, y, Inner));
            y += CbUi.InputHeight + 10;
        }

        bool section = (style & (Style.Section | Style.SectionRenamed | Style.SectionBehind)) != 0;
        content.Append(CbUi.Heading("list_heading", X, y, Inner, "Available implicits", section ? "MiddleCentre" : "MiddleLeft"));
        y += 30;
        if (style.HasFlag(Style.SectionBehind))
        {
            // Ornate frame drawn behind the rows as a sibling: no control nested inside the bordered frame.
            int inset = CbUi.SectionInset;
            int height = 2 * inset + Rows * (CbUi.RowHeight + CbUi.RowGap) - CbUi.RowGap;
            content.Append(CbUi.Section("implicit_list", X, y, Inner, height, ""));
            for (int row = 0; row < Rows; row++)
                content.Append(CbUi.ListRow("effect" + row, X + inset, y + inset + row * (CbUi.RowHeight + CbUi.RowGap), Inner - 2 * inset));
            y += height + 14;
        }
        else if (section)
        {
            // Implicit list in an ornate section, styled like the crafting bench recipe list.
            int inset = CbUi.SectionInset;
            var rows = new StringBuilder();
            for (int row = 0; row < Rows; row++)
                rows.Append(CbUi.ListRow("effect" + row, inset, inset + row * (CbUi.RowHeight + CbUi.RowGap), Inner - 2 * inset));
            int height = 2 * inset + Rows * (CbUi.RowHeight + CbUi.RowGap) - CbUi.RowGap;
            content.Append(CbUi.Section(style.HasFlag(Style.SectionRenamed) ? "implicit_list" : "list", X, y, Inner, height, rows.ToString()));
            y += height + 14;
        }
        else
        {
            for (int row = 0; row < Rows; row++)
                content.Append(CbUi.ListRow("effect" + row, X, y + row * (CbUi.RowHeight + CbUi.RowGap), Inner));
            y += Rows * (CbUi.RowHeight + CbUi.RowGap) + 6;
        }

        if (style.HasFlag(Style.ItemCard))
        {
            // Selected implicit, drawn like a unique item tooltip; its name label is details_name.
            int body = CbUi.ItemCardBodyTop, text = Inner - 40;
            const int height = CbUi.ItemCardBodyTop + 52 + 4 + 26 + 14;
            content.Append(CbUi.ItemCard("details", X, y, Inner, height, CbUi.Legendary,
                CbUi.Label("detail_text", 20, body, text, 52, CbUi.SmallFont, CbUi.Magic, "MiddleCentre") +
                CbUi.Label("detail_note", 20, body + 56, text, 26, CbUi.SmallFont, CbUi.Muted, "MiddleCentre")));
            y += height + 16;
        }
        else
        {
            const int height = 128;
            int text = Inner - 28;
            content.Append(CbUi.Card("details", X, y, Inner, height,
                CbUi.Label("details_name", 14, 8, text, 28, CbUi.HeadingFont, CbUi.Legendary) +
                CbUi.Label("detail_text", 14, 40, text, 52, CbUi.SmallFont, CbUi.Magic, "TopLeft") +
                CbUi.Label("detail_note", 14, 96, text, 26, CbUi.SmallFont, CbUi.Muted)));
            y += height + 12;
            content.Append(CbUi.Divider("footer_divider", X + 20, y, Inner - 40));
            y += 16;
        }

        const int applyWidth = 340;
        content.Append(CbUi.Label("balance", X, y, Inner - applyWidth - 12, CbUi.ButtonHeight, CbUi.SmallFont, CbUi.Text));
        content.Append(CbUi.Button("apply", X + Inner - applyWidth, y, applyWidth, $"Apply - {price} Divine Orbs"));
        y += CbUi.ButtonHeight + 6;
        content.Append(CbUi.Label("status", X, y, Inner, 26, CbUi.SmallFont, CbUi.Gold, "MiddleCentre"));
        y += 26 + CbUi.Padding;

        return CbUi.Window(rootId, Width, y, "Legendary Implicits", content.ToString(), titleBar);
    }
}
