using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Craft Item panel (December 19): opened from the "Craft Item" button beside the shop's launcher at Faustus.
/// The server keeps the draft and sends <see cref="CraftItem.MessagePrefix"/> lines: S (the draft) and L (one list
/// page: bases or uniques, affixes); the panel only shows them and sends the player's clicks back as hidden
/// <see cref="CraftItem.Command"/> lines. <c>/cbcraft</c> in the chat opens it too.
/// </summary>
internal sealed class CraftItemClient(IClientContext context, Func<bool> enabled) : IDisposable
{
    private const string LayoutPath = "Metadata/UI/Mods/CustomBalance/CraftItem.ui";
    private const float SearchDelay = 0.4f;
    // A row holds two lines of the small font: a longer modifier text (a hybrid) is cut with "…" instead of spilling
    // over the next row. The preview shows it whole.
    private const int EditableNameChars = 44, FullNameChars = 120;
    // A list row: two lines beside its tag (the left column is narrower than the affix column).
    private const int LeftListChars = 58, AffixListChars = 110;
    // A preview line longer than this goes onto two lines (cut at a space) instead of running over the next one.
    private const int PreviewLineChars = 46;

    /// <summary>A preview line, on two lines when it is longer than <paramref name="max"/> (cut at the last space that
    /// fits).</summary>
    private static IEnumerable<string> Wrap(string text, int max)
    {
        if (text.Length <= max) { yield return text; yield break; }
        int cut = text.LastIndexOf(' ', max);
        if (cut <= max / 2) cut = max;
        yield return text[..cut].TrimEnd();
        yield return Fit(text[cut..].TrimStart(), max);
    }

    /// <summary>A text limit above for a label of the resized window: the limits fit the window's default width, so a
    /// label twice as wide holds twice as many characters.</summary>
    private int Chars(int chars, string label) => Math.Max(8, (int)(chars * (sizing?.Ratio(label) ?? 1)));

    private static string Fit(string text, int max)
    {
        if (text.Length <= max) return text;
        int cut = text.LastIndexOf(' ', max - 1);
        return text[..(cut > max / 2 ? cut : max - 1)].TrimEnd(',', ' ') + "…";
    }
    private static CraftItemClient? instance;

    private IUiWindow? window;
    private CbUiResize? sizing;
    private bool open;
    private bool unique;
    /// <summary>The editor holds an imported item: its lines can be deleted, and neither mode tab is lit.</summary>
    private bool imported;
    private string title = "";
    private int itemLevel = 84, influences, source;
    private bool suffix, corrupt, magic, maxRolls = true;
    private string[] selected = [];
    private string status = "";
    private readonly string[] baseKeys = new string[CraftItem.PageSize];
    private readonly string[] modKeys = new string[CraftItem.PageSize];
    private string basePage = "", modPage = "";
    private string? pendingBase, pendingMod;
    private float searchIn;
    private bool rendering;
    private IUiItemPreview? art;
    // The unique being edited (U line): variant chips, seed, and its lines.
    private string variantHeading = "";
    private string[] variants = [];
    private int variant = -1;
    private string seed = "", seedMin = "", seedMax = "";
    private string[][] uniqueRows = [];
    private string artKey = "";
    // The clipboard text still to send, in pieces (a few per frame).
    private readonly System.Collections.Generic.Queue<string> pasteQueue = new();

    internal static Func<bool> Enabled { get; private set; } = () => false;

    internal static void Register(IClientContext context, Func<bool> enabled)
    {
        var panel = new CraftItemClient(context, enabled);
        instance = panel;
        Enabled = enabled;
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LayoutPath, CraftItemLayout.Build(), priority: 50));
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(panel.Receive));
        context.Game.Lifecycle.Frame += panel.Tick;
        context.Game.Lifecycle.AreaLeft += panel.OnAreaLeft;
        context.TrackDisposable(panel);
    }

    /// <summary>Opens the panel (the shop launcher's Craft Item button).</summary>
    internal static void OpenPanel() => instance?.Open();

    /// <summary>Closes the panel (the Currency Exchange closed).</summary>
    internal static void ClosePanel() => instance?.window?.Close();

    private void OnAreaLeft(string area) => window?.Close();

    private void Send(string command)
    {
        status = "...";
        context.Game.Chat.SendLine(CraftItem.Command + " " + command);
    }

    private void Open()
    {
        if (!enabled() || window is { IsOpen: true }) return;
        var panel = context.Game.Ui.Load(LayoutPath);
        if (panel.NativeHandle == nint.Zero)
        {
            context.Logger.Error($"Craft Item panel failed to load natively from {LayoutPath}.");
            panel.Close();
            return;
        }
        window = panel;
        CbUiEscape.Track(panel);
        panel.Closed += () => window = null;
        var resize = CbUiResize.Restore(context, panel, "craft-item", CraftItemLayout.Build, CraftItemLayout.Widths);
        sizing = resize;
        if (context.Game.Ui.GetRootControl() is { } root)
            panel.MoveTo(root.Rect.X + root.Rect.Width / 2 - panel.Rect.Width / 2, root.Rect.Y + Math.Max(0, root.Rect.Height / 2 - panel.Rect.Height / 2));
        CbUiWindow.Attach(context, panel, "craft-item");
        resize.Attach();
        // The lists and the preview come cut for their labels' widths: after a resize the server sends them again.
        resize.Resized += () => context.Game.Chat.SendLine(CraftItem.Command + " state");
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("mode0").Clicked += () => Send("mode rare");
        panel.Require<IButton>("mode1").Clicked += () => Send("mode unique");
        panel.Require<IButton>("base_prev").Clicked += () => Send("page base -");
        panel.Require<IButton>("base_next").Clicked += () => Send("page base +");
        panel.Require<IButton>("mod_prev").Clicked += () => Send("page mod -");
        panel.Require<IButton>("mod_next").Clicked += () => Send("page mod +");
        panel.Require<IButton>("kind0").Clicked += () => Send("kind prefix");
        panel.Require<IButton>("kind1").Clicked += () => Send("kind suffix");
        panel.Require<IButton>("kind2").Clicked += () => Send("kind corrupted");
        panel.Require<IButton>("rarity0").Clicked += () => Send("rarity magic");
        panel.Require<IButton>("rarity1").Clicked += () => Send("rarity rare");
        panel.Require<IButton>("maxroll").Clicked += () => Send("maxroll");
        panel.Require<IButton>("clear").Clicked += () => Send("clear");
        panel.Require<IButton>("import").Clicked += () => Import(false);
        panel.Require<IButton>("create").Clicked += () => Send("create");
        for (int i = 0; i < CraftItem.PageSize; i++)
        {
            int row = i;
            panel.Require<IButton>("base" + i).Clicked += () =>
            {
                if (baseKeys[row] is { Length: > 0 } key) Send((imported ? "uadd " : unique ? "unique " : "base ") + key);
            };
            panel.Require<IButton>("mod" + i).Clicked += () =>
            {
                if (modKeys[row] is { Length: > 0 } key) Send("add " + key);
            };
        }
        for (int i = 0; i < CraftItem.ItemLevels.Length; i++)
        {
            int level = CraftItem.ItemLevels[i];
            panel.Require<IButton>("ilvl" + i).Clicked += () => Send("ilvl " + level.ToString(CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < CraftItem.InfluenceNames.Length; i++)
        {
            int bit = i;
            panel.Require<IButton>("infl" + i).Clicked += () => Send("infl " + bit.ToString(CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < CraftItem.SourceNames.Length; i++)
        {
            int cell = i;
            panel.Require<IButton>("source" + i).Clicked += () => Send("source " + cell.ToString(CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < CraftItem.SelectedRows; i++)
        {
            int slot = i;
            panel.Require<IButton>("sel" + i).Clicked += () => Send("remove " + slot.ToString(CultureInfo.InvariantCulture));
        }
        panel.Require<IButton>("reroll").Clicked += () => Send("reroll");
        panel.Require<IButton>("umaxall").Clicked += () => Send("maxroll");
        panel.Require<IButton>("uupgrade").Clicked += () => Send("uupgrade");
        for (int i = 0; i < CraftItem.UniqueVariants; i++)
        {
            int cell = i;
            panel.Require<IButton>("var" + i).Clicked += () => Send("variant " + cell.ToString(CultureInfo.InvariantCulture));
        }
        var seedBox = panel.Require<ITextBox>("seed_box");
        seedBox.Placeholder = "Seed";
        seedBox.Submitted += value => Send("seed " + value.Trim());
        for (int i = 0; i < CraftItem.UniqueRows; i++)
        {
            string row = i.ToString(CultureInfo.InvariantCulture);
            var box = panel.Require<ITextBox>("uval" + i);
            box.Submitted += value => Send("uset " + row + " " + value.Trim());
            panel.Require<IButton>("umin" + i).Clicked += () => Send("uset " + row + " min");
            panel.Require<IButton>("umax" + i).Clicked += () => Send("uset " + row + " max");
            panel.Require<IButton>("udel" + i).Clicked += () => Send("udel " + row);
        }
        var baseSearch = panel.Require<ITextBox>("base_search");
        baseSearch.Placeholder = "Search a base or class (Ring, Bow, Jewel...)";
        baseSearch.TextChanged += value => { if (!rendering) { pendingBase = value; searchIn = SearchDelay; } };
        var modSearch = panel.Require<ITextBox>("mod_search");
        modSearch.Placeholder = "Search an affix";
        modSearch.TextChanged += value => { if (!rendering) { pendingMod = value; searchIn = SearchDelay; } };
        artKey = "";
        try
        {
            art = context.Game.Ui.CreateItemPreview(panel.Require<IUiControl>("preview_art"), "",
                new UiItemPreviewOptions { Size = CraftItemLayout.ArtSize }, "craft_preview_icon");
            art.Visible = false;
        }
        catch (Exception ex)
        {
            art = null;
            context.Logger.Info($"Craft Item: no item art preview ({ex.Message}).");
        }
        ClearPreview(panel);
        status = "Loading...";
        Render();
        Send("state");
    }

    /// <summary>Sends the clipboard (an item, or a Path of Building link or code) to the server in base64 pieces.</summary>
    private void Import(bool create)
    {
        string text;
        try { text = context.Game.Clipboard.GetText() ?? ""; }
        catch (Exception ex) { text = ""; context.Logger.Info($"Craft Item: clipboard unreadable ({ex.Message})."); }
        text = text.Trim();
        if (text.Length == 0)
        {
            status = "Copy an item (Ctrl+C in game or in Path of Building) or a PoB link first, then Import.";
            if (create) context.Game.Chat.AddLocalMessage(status, "", 0);
            else Render();
            return;
        }
        string data = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text));
        int count = (data.Length + CraftItem.PastePiece - 1) / CraftItem.PastePiece;
        if (count > CraftItem.MaxPastePieces)
        {
            status = "The clipboard is too long: use a pobb.in link for a build.";
            if (create) context.Game.Chat.AddLocalMessage(status, "", 0);
            else Render();
            return;
        }
        pasteQueue.Clear();
        for (int i = 0; i < count; i++)
        {
            string piece = data.Substring(i * CraftItem.PastePiece, Math.Min(CraftItem.PastePiece, data.Length - i * CraftItem.PastePiece));
            pasteQueue.Enqueue($"{(create ? "pastecreate" : "paste")} {i.ToString(CultureInfo.InvariantCulture)} {count.ToString(CultureInfo.InvariantCulture)} {piece}");
        }
        status = "Importing...";
        if (!create) Render();
    }

    private void Tick(float elapsed)
    {
        for (int i = 0; i < 4 && pasteQueue.Count > 0; i++) context.Game.Chat.SendLine(CraftItem.Command + " " + pasteQueue.Dequeue());
        if (window is not { IsOpen: true }) return;
        if (!enabled()) { window.Close(); return; }
        if ((pendingBase is not null || pendingMod is not null) && (searchIn -= elapsed) <= 0)
        {
            if (pendingBase is { } b) Send("find base " + b.Trim());
            if (pendingMod is { } m) Send("find mod " + m.Trim());
            pendingBase = pendingMod = null;
        }
    }

    private bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(CraftItem.MessagePrefix, StringComparison.Ordinal)) return false;
        var parts = text[CraftItem.MessagePrefix.Length..].Split('|');
        // C: the server asks for the clipboard (/importitem creates the item, /pob alone reads a build).
        if (parts is ["C", var kind]) { Import(create: true); _ = kind; return true; }
        if (parts is ["S", var isOpen, var mode, var name, var level, var infl, var src, var suf, var mag, var max, var rows, var message, var code])
        {
            open = isOpen == "1";
            if (code == "3" && open) Open();
            if (!open) { window?.Close(); return true; }
            imported = mode == "imported";
            unique = mode == "unique" || imported;
            // The U line follows the S line only while a unique is chosen.
            uniqueRows = [];
            variants = [];
            variantHeading = "";
            seed = seedMin = seedMax = "";
            title = name;
            int.TryParse(level, out itemLevel);
            int.TryParse(infl, out influences);
            int.TryParse(src, out source);
            suffix = suf == "1";
            corrupt = suf == "2";
            magic = mag == "1";
            maxRolls = max == "1";
            selected = rows.Length == 0 ? [] : rows.Split(CraftItem.RowSep);
            status = message;
            Render();
        }
        else if (parts is ["P", var rarity, var pname, var pbase, var partKey, var plevel, var imps, var exps] && window is { IsOpen: true } shown)
        {
            ShowPreview(shown, rarity, pname, pbase, partKey, plevel,
                imps.Length == 0 ? [] : imps.Split(CraftItem.RowSep), exps.Length == 0 ? [] : exps.Split(CraftItem.RowSep));
        }
        else if (parts is ["U", var heading, var names, var chosen, var useed, var umin, var umax, var urows])
        {
            variantHeading = heading;
            variants = names.Length == 0 ? [] : names.Split(CraftItem.RowSep);
            int.TryParse(chosen, out variant);
            seed = useed; seedMin = umin; seedMax = umax;
            uniqueRows = urows.Length == 0 ? [] : Array.ConvertAll(urows.Split(CraftItem.RowSep), r => r.Split(CraftItem.FieldSep));
            Render();
        }
        else if (parts is ["L", var list, var page, var pages, var total, var listRows] && window is { IsOpen: true } panel)
        {
            bool mods = list == "mod";
            var keys = mods ? modKeys : baseKeys;
            var entries = listRows.Length == 0 ? [] : listRows.Split(CraftItem.RowSep);
            rendering = true;
            for (int i = 0; i < CraftItem.PageSize; i++)
            {
                string id = (mods ? "mod" : "base") + i;
                if (i < entries.Length && entries[i].Split(CraftItem.FieldSep) is [var key, var label, var tag, var on])
                {
                    keys[i] = key;
                    CbUiControls.SetRow(panel, id, true, Fit(label, Chars(mods ? AffixListChars : LeftListChars, id + "_name")), tag,
                        on == "1" ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
                }
                else
                {
                    keys[i] = "";
                    CbUiControls.SetRow(panel, id, false);
                }
            }
            int.TryParse(page, out int current);
            string summary = $"Page {current + 1} / {pages} · {total} found";
            if (mods) modPage = summary; else basePage = summary;
            CbUiControls.SetText(panel, mods ? "mod_page" : "base_page", summary);
            rendering = false;
        }
        return true;
    }

    private void Render()
    {
        if (window is not { IsOpen: true } panel) return;
        rendering = true;
        static CbUiControls.RowState State(bool on) => on ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal;
        CbUiControls.SetText(panel, "subtitle", "Free test tool: build any base with chosen affixes, or any unique.");
        CbUiControls.SetRow(panel, "mode0", true, "Rare / magic item", "", State(!unique));
        CbUiControls.SetRow(panel, "mode1", true, "Unique", "", State(unique && !imported));
        // An imported item's left list offers the affixes to add to it.
        CbUiControls.SetText(panel, "list_heading", imported ? "ADD AN AFFIX (CLICK TO ADD)" : unique ? "UNIQUE" : "BASE");
        panel.Require<ITextBox>("base_search").Placeholder = imported ? "Search: text, Prefix, Suffix, III, Veiled, Elevated..."
            : unique ? "Search a unique or its base" : "Search a base or class (Ring, Bow, Jewel...)";
        CbUiControls.SetRow(panel, "base_prev", true, "<", "");
        CbUiControls.SetRow(panel, "base_next", true, ">", "");

        // The rare/magic controls hide for a unique, which keeps its own modifiers.
        foreach (string id in new[] { "ilvl_heading", "infl_heading", "mod_heading", "mod_search", "mod_search_line", "mod_page",
                     "rarity0", "rarity1" })
            panel.Require<IUiControl>(id).Visible = !unique;
        for (int i = 0; i < CraftItem.ItemLevels.Length; i++)
            if (unique) panel.Require<IUiControl>("ilvl" + i).Visible = false;
            else CbUiControls.SetRow(panel, "ilvl" + i, true, CraftItem.ItemLevels[i].ToString(CultureInfo.InvariantCulture), "",
                State(CraftItem.ItemLevels[i] == itemLevel));
        for (int i = 0; i < CraftItem.InfluenceNames.Length; i++)
            if (unique) panel.Require<IUiControl>("infl" + i).Visible = false;
            else CbUiControls.SetRow(panel, "infl" + i, true, CraftItem.InfluenceNames[i], "", State((influences & (1 << i)) != 0));
        // An imported item keeps the source chips: they pick the page of affixes to add (Base, ranks I-V, Veiled, Elevated).
        for (int i = 0; i < CraftItem.SourceNames.Length; i++)
            if (unique && !imported) panel.Require<IUiControl>("source" + i).Visible = false;
            else CbUiControls.SetRow(panel, "source" + i, true, CraftItem.SourceNames[i], "", State(source == i));
        foreach (string id in new[] { "kind0", "kind1", "kind2", "mod_prev", "mod_next" })
            if (unique) panel.Require<IUiControl>(id).Visible = false;
        if (!unique)
        {
            CbUiControls.SetRow(panel, "kind0", true, "Prefix", "", State(!suffix && !corrupt));
            CbUiControls.SetRow(panel, "kind1", true, "Suffix", "", State(suffix));
            // Owner, December 30: a corrupted implicit replaces the base's implicits and corrupts the item.
            CbUiControls.SetRow(panel, "kind2", true, "Corrupted", "", State(corrupt));
            CbUiControls.SetText(panel, "mod_heading", corrupt ? "CORRUPTED IMPLICIT (REPLACES THE BASE'S, CORRUPTS THE ITEM)" : "AFFIXES");
            CbUiControls.SetRow(panel, "mod_prev", true, "<", "");
            CbUiControls.SetRow(panel, "mod_next", true, ">", "");
            CbUiControls.SetRow(panel, "rarity0", true, "Magic", "", State(magic));
            CbUiControls.SetRow(panel, "rarity1", true, "Rare", "", State(!magic));
        }
        else
            for (int i = 0; i < CraftItem.PageSize; i++) CbUiControls.SetRow(panel, "mod" + i, false);
        CbUiControls.SetRow(panel, "maxroll", true, "Max rolls", "", State(maxRolls));
        RenderUnique(panel);

        CbUiControls.SetText(panel, "item_heading", unique ? "YOUR ITEM" : "YOUR ITEM (CLICK AN AFFIX TO REMOVE IT)");
        CbUiControls.SetText(panel, "item_title", unique ? title : $"{title}   ·   ilvl {itemLevel}");
        for (int i = 0; i < CraftItem.SelectedRows; i++)
        {
            if (i < selected.Length && selected[i].Split(CraftItem.FieldSep) is [var line, var kind])
                CbUiControls.SetRow(panel, "sel" + i, true, line, kind switch { "P" => "Prefix", "C" => "Corrupted", _ => "Suffix" });
            else CbUiControls.SetRow(panel, "sel" + i, false);
        }
        if (imported)
            CbUiControls.SetText(panel, "status", status.Length > 0 ? status : "Click an affix on the left to add it, X to delete a line, type a value to change it.");
        else if (unique && selected.Length == 0)
            CbUiControls.SetText(panel, "status", status.Length > 0 ? status : "Uniques keep their own modifiers; Max gives their best rolls.");
        else CbUiControls.SetText(panel, "status", status);
        rendering = false;
    }

    private void RenderUnique(IUiWindow panel)
    {
        static CbUiControls.RowState State(bool on) => on ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal;
        bool editing = unique && uniqueRows.Length > 0;
        // The item area (title, rarity, Max, chosen affixes) is the rare item's; the preview names the unique.
        foreach (string id in new[] { "item_heading", "item_title", "maxroll" })
            panel.Require<IUiControl>(id).Visible = !unique;
        if (unique) for (int i = 0; i < CraftItem.SelectedRows; i++) CbUiControls.SetRow(panel, "sel" + i, false);

        bool hasVariants = editing && variants.Length > 0;
        panel.Require<IUiControl>("variant_heading").Visible = hasVariants;
        if (hasVariants) CbUiControls.SetText(panel, "variant_heading", variantHeading);
        for (int i = 0; i < CraftItem.UniqueVariants; i++)
            if (hasVariants && i < variants.Length) CbUiControls.SetRow(panel, "var" + i, true, variants[i], "", State(variant == i));
            else CbUiControls.SetRow(panel, "var" + i, false);
        bool hasSeed = editing && seedMin.Length > 0;
        panel.Require<IUiControl>("seed_label").Visible = hasSeed;
        panel.Require<IUiControl>("seed_box").Visible = hasSeed;
        panel.Require<IUiControl>("seed_box_line").Visible = hasSeed;
        if (hasSeed)
        {
            CbUiControls.SetText(panel, "seed_label", $"Seed {seedMin}-{seedMax}", CbUi.Gold);
            panel.Require<ITextBox>("seed_box").Text = seed;
        }
        if (editing)
        {
            // An imported item's affixes all go to the chosen source page's best tier (ranked currencies I-V …).
            if (imported) CbUiControls.SetRow(panel, "uupgrade", true, "Upgrade to " + CraftItem.SourceNames[Math.Clamp(source, 0, CraftItem.SourceNames.Length - 1)], "");
            else CbUiControls.SetRow(panel, "uupgrade", false);
            CbUiControls.SetRow(panel, "reroll", true, "Reroll", "");
            CbUiControls.SetRow(panel, "umaxall", true, "Max rolls", "", State(maxRolls));
        }
        else
        {
            CbUiControls.SetRow(panel, "uupgrade", false);
            CbUiControls.SetRow(panel, "reroll", false);
            CbUiControls.SetRow(panel, "umaxall", false);
        }
        panel.Require<IUiControl>("uniq_heading").Visible = editing;
        if (editing) CbUiControls.SetText(panel, "uniq_heading", imported
            ? "IMPORTED ITEM: TYPE VALUES AND PRESS ENTER, MIN / MAX, OR X TO DELETE A LINE"
            : "MODIFIERS: TYPE VALUES AND PRESS ENTER, OR USE MIN / MAX");
        for (int i = 0; i < CraftItem.UniqueRows; i++)
        {
            bool shown = editing && i < uniqueRows.Length && uniqueRows[i].Length == 4;
            bool editable = shown && uniqueRows[i][3] == "1";
            panel.Require<IUiControl>("urow" + i + "_bg").Visible = shown;
            panel.Require<IUiControl>("urow" + i + "_name").Visible = editable;
            panel.Require<IUiControl>("urow" + i + "_full").Visible = shown && !editable;
            panel.Require<IUiControl>("urow" + i + "_range").Visible = editable;
            panel.Require<IUiControl>("uval" + i).Visible = editable;
            panel.Require<IUiControl>("uval" + i + "_line").Visible = editable;
            if (shown && imported) CbUiControls.SetRow(panel, "udel" + i, true, "X", "");
            else CbUiControls.SetRow(panel, "udel" + i, false);
            if (shown) CbUiControls.SetText(panel, editable ? "urow" + i + "_name" : "urow" + i + "_full",
                Fit(uniqueRows[i][0], Chars(editable ? EditableNameChars : FullNameChars, "urow" + i + (editable ? "_name" : "_full"))));
            if (editable)
            {
                CbUiControls.SetText(panel, "urow" + i + "_range", uniqueRows[i][1]);
                panel.Require<ITextBox>("uval" + i).Text = uniqueRows[i][2];
                CbUiControls.SetRow(panel, "umin" + i, true, "Min", "");
                CbUiControls.SetRow(panel, "umax" + i, true, "Max", "");
            }
            else
            {
                CbUiControls.SetRow(panel, "umin" + i, false);
                CbUiControls.SetRow(panel, "umax" + i, false);
            }
        }
    }

    private static string RarityColour(string rarity) => rarity switch
    {
        "unique" => "rgb( 175, 96, 37 )",
        "rare" => "rgb( 255, 255, 119 )",
        "magic" => CbUi.Magic,
        _ => "rgb( 200, 200, 200 )",
    };

    private void ClearPreview(IUiWindow panel)
    {
        CbUiControls.SetText(panel, "preview_name", "");
        CbUiControls.SetText(panel, "preview_base", "");
        CbUiControls.SetText(panel, "preview_ilvl", "");
        for (int i = 0; i < CraftItemLayout.PreviewLines; i++) CbUiControls.SetText(panel, "preview_line" + i, "");
        if (art is not null) art.Visible = false;
    }

    private void ShowPreview(IUiWindow panel, string rarity, string name, string baseName, string artPath, string level,
        string[] implicits, string[] explicits)
    {
        string colour = RarityColour(rarity);
        CbUiControls.SetText(panel, "preview_name", name, colour);
        CbUiControls.SetText(panel, "preview_base", name == baseName ? "" : baseName, colour);
        CbUiControls.SetText(panel, "preview_ilvl", $"Item Level: {level}");
        int line = 0, chars = Chars(PreviewLineChars, "preview_line0");
        foreach (string text in implicits.SelectMany(entry => Wrap(entry, chars)))
            if (line < CraftItemLayout.PreviewLines) CbUiControls.SetText(panel, "preview_line" + line++, text, CbUi.Magic);
        if (implicits.Length > 0 && explicits.Length > 0 && line < CraftItemLayout.PreviewLines)
            CbUiControls.SetText(panel, "preview_line" + line++, "-  -  -  -  -  -  -  -", CbUi.Muted);
        foreach (string text in explicits.SelectMany(entry => Wrap(entry, chars)))
            if (line < CraftItemLayout.PreviewLines)
                CbUiControls.SetText(panel, "preview_line" + line++, text, CbUi.Magic);
        while (line < CraftItemLayout.PreviewLines) CbUiControls.SetText(panel, "preview_line" + line++, "");
        if (art is not null && artPath != artKey)
        {
            artKey = artPath;
            // "Unique name>base Id": the unique's own art, else its base's.
            try { art.Visible = artPath.Split('>').Any(path => path.Length > 0 && art.TrySetItem(path)); }
            catch (Exception ex) { context.Logger.Info($"Craft Item: no art for {artPath} ({ex.Message})."); art.Visible = false; }
        }
    }

    public void Dispose()
    {
        context.Game.Lifecycle.Frame -= Tick;
        context.Game.Lifecycle.AreaLeft -= OnAreaLeft;
        window?.Close();
        if (ReferenceEquals(instance, this)) instance = null;
    }
}
