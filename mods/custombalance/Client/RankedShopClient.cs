using System;
using System.Globalization;
using System.Linq;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Custom Balance shop panel (December 19): a launcher button beside Faustus's Currency Exchange opens a panel to
/// pick a ranked orb family, a rank I–V and a quantity, with the price in Divine Orbs and the player's Divine Orbs
/// (inventory and stash). The server answers the hidden <see cref="RankedShop.Command"/> with
/// <see cref="RankedShop.MessagePrefix"/> state lines and says when the Currency Exchange opens or closes (code 4); the
/// launcher follows the window's "Currency Exchange" title, found in the UI tree, like the Ranked Harvest launcher.
/// <c>/cbshop</c> in the chat opens the panel too.
/// </summary>
internal sealed class RankedShopClient(IClientContext context, Func<bool> enabled) : IDisposable
{
    private const string LayoutPath = "Metadata/UI/Mods/CustomBalance/RankedShop.ui";
    private const string LauncherPath = "Metadata/UI/Mods/CustomBalance/RankedShopLauncher.ui";
    private const string DoubleLauncherPath = "Metadata/UI/Mods/CustomBalance/RankedShopCraftLauncher.ui";
    private const string WindowTitle = "Currency Exchange";
    private const int LauncherWidth = 320;
    private static readonly string Launcher = $$"""
        // Custom Balance UI - shop launcher.
        <DEFINITIONS>

        begin Frame
            id = custombalance_shop_launcher;
            size = {{LauncherWidth}}, 44;
            mouse_enabled = true;
            begin Button
                id = launch;
                location = 0, 2;
                size = {{LauncherWidth}}, 40;
                text = "Custom Balance Shop";
            end
        end
        """;
    /// <summary>The shop button and Craft Item's beside it (December 19: Craft Item at Faustus).</summary>
    private static readonly string DoubleLauncher = $$"""
        // Custom Balance UI - shop and Craft Item launcher.
        <DEFINITIONS>

        begin Frame
            id = custombalance_shop_craft_launcher;
            size = {{2 * LauncherWidth + 12}}, 44;
            mouse_enabled = true;
            begin Button
                id = launch;
                location = 0, 2;
                size = {{LauncherWidth}}, 40;
                text = "Custom Balance Shop";
            end
            begin Button
                id = craft;
                location = {{LauncherWidth + 12}}, 2;
                size = {{LauncherWidth}}, 40;
                text = "Craft Item";
            end
        end
        """;
    private const string Reading = "Reading your Divine Orbs...";
    private IUiWindow? window;
    private IUiWindow? launcher;
    private UiRect? title;
    private UiRect? frame;
    private float titleCheckIn;
    // Until the title has been seen once, the server's open/closed state alone drives the launcher (a title text that
    // differs from WindowTitle must not hide it every frame).
    private bool titleSeen;
    private bool exchangeOpen;
    private float refreshIn;
    private bool busy;

    private const string WindowKey = "shop";
    private int tab;
    private IUiItemGrid? grid;
    private IUiControlInteractions? gripInput;
    private RankedShopLayout.Geometry? geometry;
    /// <summary>The owned count each grid icon shows (-1: not placed), to update only the icons that changed.</summary>
    private readonly long[] shown = Enumerable.Repeat(-1L, RankedShop.Slots).ToArray();
    private int family = -1;
    private int rank = -1;
    private int quantity;
    private long divines;
    private readonly long[] owned = new long[RankedShop.Slots];
    private string status = "";

    internal static void Register(IClientContext context, Func<bool> enabled)
    {
        var panel = new RankedShopClient(context, enabled);
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LayoutPath, RankedShopLayout.Build(), priority: 50));
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LauncherPath, Launcher, priority: 50));
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(DoubleLauncherPath, DoubleLauncher, priority: 50));
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(panel.Receive));
        context.Game.Lifecycle.Frame += panel.Tick;
        context.Game.Lifecycle.AreaLeft += panel.OnAreaLeft;
        context.TrackDisposable(panel);
    }

    private void OnAreaLeft(string area) => HideLauncher();

    /// <summary>The Currency Exchange window's visible title control, or null when it is not shown.</summary>
    private IUiControl? FindTitle()
    {
        var pending = new System.Collections.Generic.Queue<IUiControl>();
        if (context.Game.Ui.GetRootControl() is not { } root) return null;
        pending.Enqueue(root);
        for (int visited = 0; pending.Count > 0 && visited < 20000; visited++)
        {
            var control = pending.Dequeue();
            if (!control.Visible) continue;
            if (control.Text.Trim().Equals(WindowTitle, StringComparison.OrdinalIgnoreCase)) return control;
            foreach (var child in control.Children) pending.Enqueue(child);
        }
        return null;
    }

    /// <summary>The Currency Exchange window around its title: the widest ancestor that is still narrower than the
    /// screen (the root and full-screen layers are skipped).</summary>
    private UiRect? WindowFrame(IUiControl titleControl)
    {
        float screen = context.Game.Ui.GetRootControl()?.Rect.Width ?? 0;
        UiRect? best = null;
        for (var control = titleControl.Parent; control is not null; control = control.Parent)
        {
            var rect = control.Rect;
            if (rect.Width <= 0 || rect.Height <= 0) continue;
            if (screen > 0 && rect.Width >= screen * 0.6f) break;
            if (best is not { } b || rect.Width >= b.Width) best = rect;
        }
        return best;
    }

    private void ShowLauncher()
    {
        bool craft = CraftItemClient.Enabled();
        if (!(enabled() || craft) || launcher is { IsOpen: true }) return;
        var found = FindTitle();
        title = found?.Rect;
        frame = found is null ? null : WindowFrame(found);
        context.Logger.Info($"Custom Balance shop: title {title}, window {frame}.");
        if (title is null) context.Logger.Info("Custom Balance shop: the Currency Exchange title was not found; the launcher stays centred.");
        var button = context.Game.Ui.Load(craft ? DoubleLauncherPath : LauncherPath);
        if (button.NativeHandle == nint.Zero)
        {
            context.Logger.Error($"Custom Balance shop launcher failed to load natively from {LauncherPath}.");
            button.Close();
            return;
        }
        launcher = button;
        button.Closed += () => launcher = null;
        var shop = button.Require<IButton>("launch");
        shop.Clicked += Open;
        shop.Visible = enabled();
        if (craft) button.Require<IButton>("craft").Clicked += CraftItemClient.OpenPanel;
        // Centred under the Currency Exchange window (December 19: right of the title sat badly).
        if (frame is { } f) button.MoveTo(f.X + f.Width / 2 - button.Rect.Width / 2, f.Y + f.Height + 6);
        else if (title is { } t) button.MoveTo(t.X + t.Width / 2 - button.Rect.Width / 2, t.Y + t.Height + 6);
    }

    private void HideLauncher()
    {
        launcher?.Close();
        launcher = null;
        window?.Close();
        CraftItemClient.ClosePanel();
    }

    private void Tick(float elapsed)
    {
        // Follow the Currency Exchange window: hide the launcher (and panel) the moment it closes, show it on reopening.
        if (exchangeOpen && enabled() && (titleCheckIn -= elapsed) <= 0)
        {
            titleCheckIn = 0.15f;
            bool found = FindTitle() is not null;
            titleSeen |= found;
            bool shown = found || !titleSeen;
            if (!shown && launcher is { IsOpen: true } && window is not { IsOpen: true }) HideLauncher();
            else if (shown && launcher is not { IsOpen: true }) ShowLauncher();
        }
        if (launcher is { IsOpen: true } && window is not { IsOpen: true })
        {
            if (!enabled()) HideLauncher();
            else if ((refreshIn -= elapsed) <= 0) RequestState();
            return;
        }
        if (window is not { IsOpen: true }) return;
        if (!exchangeOpen || !enabled())
        {
            HideLauncher();
            return;
        }
        refreshIn -= elapsed;
        if (refreshIn > 0) return;
        if (busy)
        {
            busy = false;
            status = "";
        }
        RequestState();
    }

    private void RequestState()
    {
        refreshIn = 1.5f;
        context.Game.Chat.SendLine(RankedShop.Command + " state");
    }

    private void Open()
    {
        if (!enabled() || window is { IsOpen: true }) return;
        var panel = context.Game.Ui.Load(LayoutPath);
        if (panel.NativeHandle == nint.Zero)
        {
            context.Logger.Error($"Custom Balance shop panel failed to load natively from {LayoutPath}.");
            panel.Close();
            return;
        }
        window = panel;
        busy = false;
        status = Reading;
        CbUiEscape.Track(panel);
        panel.Closed += () =>
        {
            gripInput?.Dispose();
            gripInput = null;
            DisposeGrid();
            window = null;
        };
        float screenHeight = context.Game.Ui.GetRootControl()?.Rect.Height ?? 0;
        int width = RankedShopLayout.FitWidth(
            CbUiWindow.SavedValue(context, WindowKey, "width") ?? RankedShopLayout.DefaultWidth, screenHeight);
        Arrange(panel, width, rebuildGrid: true);
        if (title is { } t) panel.MoveTo(t.X + t.Width / 2 - panel.Rect.Width / 2, t.Y + t.Height);
        CbUiWindow.Attach(context, panel, WindowKey);
        // Placed again from the window's final corner (the default place and the saved one moved it).
        Arrange(panel, width, rebuildGrid: false);
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("buy").Clicked += Buy;
        for (int i = 0; i < RankedShopLayout.Tabs; i++)
        {
            int cell = i;
            panel.Require<IButton>("tab" + i).Clicked += () =>
            {
                if (busy || tab == cell) return;
                tab = cell;
                FillGrid();
                Render();
            };
        }
        for (int i = 0; i < RankedShop.Quantities.Length; i++)
        {
            int cell = i;
            panel.Require<IButton>("qty" + i).Clicked += () => Pick(() => quantity = cell);
        }
        AttachGrip(panel, screenHeight);
        Render();
        RequestState();
    }

    private void Pick(Action change)
    {
        if (busy) return;
        change();
        status = "";
        Render();
    }

    /// <summary>The families of a tab, in shop order: Currency (the ranked orbs), Essences, Synthesis (the two ranked
    /// synthesis orbs and the Orb of Imprinting).</summary>
    private static int[] TabFamilies(int index)
    {
        int orbs = CurrencyCrafting.Families.Length, synthesis = CurrencyCrafting.SynthesisOrbFamilies.Length + 1;
        var (start, count) = index switch
        {
            0 => (0, orbs),
            1 => (orbs + synthesis, RankedShop.Families.Length - orbs - synthesis),
            _ => (orbs, synthesis),
        };
        return Enumerable.Range(start, Math.Min(count, RankedShopLayout.Rows)).ToArray();
    }

    /// <summary>Places every control for a window width: the layout's places from <see cref="RankedShopLayout.Compute"/>,
    /// the chips' and tiles' inner parts, the grid (rebuilt when its cell size changed) and the selection frame.
    /// Controls are placed with <see cref="IUiControl.MoveTo"/> from the window's top-left corner: SetPosition is
    /// relative to an origin the game picks from the parent's size (January 2, in game: every control landed lower
    /// right), and MoveTo measures it. Resizing the window moves that origin, so every control is placed again.</summary>
    private void Arrange(IUiWindow panel, int width, bool rebuildGrid)
    {
        var g = RankedShopLayout.Compute(width);
        geometry = g;
        var corner = panel.Rect;
        panel.SetSize(g.Width, g.Height);
        if (corner.Width > 0) panel.MoveTo(corner.X, corner.Y);
        var o = panel.Rect;
        void Place(IUiControl? control, float x, float y, float w, float h)
        {
            if (control is null) return;
            control.SetSize(w, h);
            // MoveTo measures only a visible control: a hidden one (a chip's selected overlay) is shown for the move;
            // nothing is drawn between these steps.
            bool visible = control.Visible;
            if (!visible) control.Visible = true;
            control.MoveTo(o.X + x, o.Y + y);
            if (!visible) control.Visible = false;
        }
        foreach (var (id, box) in g.Boxes)
        {
            if (panel.Find<IUiControl>(id) is not { } control) continue;
            Place(control, box.X, box.Y, box.Width, box.Height);
            if (id.StartsWith("tab", StringComparison.Ordinal) || id.StartsWith("qty", StringComparison.Ordinal))
            {
                Place(panel.Find<IUiControl>(id + "_selected"), box.X, box.Y, box.Width, box.Height);
                Place(panel.Find<IUiControl>(id + "_dimmed"), box.X, box.Y, box.Width, box.Height);
                Place(panel.Find<IUiControl>(id + "_name"), box.X + 4, box.Y, box.Width - 8, box.Height);
                Place(panel.Find<IUiControl>(id + "_bar"), box.X, box.Y + box.Height - 3, box.Width, 3);
            }
            else if (id.StartsWith("bal", StringComparison.Ordinal))
            {
                Place(panel.Find<IUiControl>(id + "_value"), box.X + 4, box.Y + 4, box.Width - 8, box.Height / 2);
                Place(panel.Find<IUiControl>(id + "_name"), box.X + 4, box.Y + box.Height / 2, box.Width - 8, box.Height / 2 - 4);
            }
            else if (id == RankedShopLayout.GripId)
            {
                Place(panel.Find<IUiControl>(id + "_v"), box.X + 17, box.Y + 3, 2, 16);
                Place(panel.Find<IUiControl>(id + "_h"), box.X + 3, box.Y + 17, 16, 2);
                Place(panel.Find<IUiControl>(id + "_v2"), box.X + 11, box.Y + 9, 2, 10);
                Place(panel.Find<IUiControl>(id + "_h2"), box.X + 9, box.Y + 11, 10, 2);
            }
        }
        if (rebuildGrid || grid is null || Math.Abs(grid.CellSize - g.Cell) >= 1) BuildGrid(panel);
        PlaceGrid(panel, g);
        PlaceSelection(panel);
    }

    /// <summary>Dragging the grip resizes the window: wider or taller, the aspect ratio follows the content.</summary>
    private void AttachGrip(IUiWindow panel, float screenHeight)
    {
        if (panel.Find<IUiControl>(RankedShopLayout.GripId) is not { } gripControl) return;
        try
        {
            var input = context.Game.Ui.AttachInteractions(gripControl, true);
            input.DragEnabled = true;
            input.DragThreshold = 2;
            (float X, float Y, int Width, int Height) start = default;
            input.DragStarted += pointer => start = (pointer.X, pointer.Y, geometry?.Width ?? RankedShopLayout.DefaultWidth,
                geometry?.Height ?? 1);
            input.DragMoved += pointer =>
            {
                if (window is not { IsOpen: true } open || start.Height <= 0) return;
                float dx = pointer.X - start.X, dy = (pointer.Y - start.Y) * start.Width / start.Height;
                int width = RankedShopLayout.FitWidth(start.Width + (int)Math.Round(Math.Max(dx, dy)), screenHeight);
                // Every step places about a hundred controls: follow the pointer in 4-unit steps.
                if (Math.Abs(width - (geometry?.Width ?? width)) >= 4) Arrange(open, width, rebuildGrid: false);
            };
            input.DragEnded += _ =>
            {
                if (window is not { IsOpen: true } open || geometry is not { } g) return;
                Arrange(open, g.Width, rebuildGrid: false);
                CbUiWindow.SaveValue(context, WindowKey, "width", g.Width);
            };
            gripInput = input;
        }
        catch (Exception error)
        {
            context.Logger.Warn($"Custom Balance shop: the window cannot be resized ({error.Message}).");
        }
    }

    private bool gridLogged;

    /// <summary>Puts the grid on its host's top-left corner. In game (January 2) the grid created inside the layout's
    /// host frame had its top-left corner at the host's centre, both at 0, 0 and after a MoveTo (its rect is not
    /// refreshed yet right after it is created), so it is moved back by half the host's size. The rects go to the
    /// client log once, to check it.</summary>
    private void PlaceGrid(IUiWindow panel, RankedShopLayout.Geometry g)
    {
        if (grid is not { } placed || panel.Find<IUiControl>(RankedShopLayout.GridHostId) is not { } host) return;
        var box = g.Boxes[RankedShopLayout.GridHostId];
        placed.SetPosition(-box.Width / 2f, -box.Height / 2f);
        if (gridLogged) return;
        gridLogged = true;
        placed.UpdateLayout();
        context.Logger.Info($"Custom Balance shop: grid host {host.Rect}, grid {placed.Rect}, window {panel.Rect}.");
    }

    private void BuildGrid(IUiWindow panel)
    {
        DisposeGrid();
        if (geometry is not { } g || panel.Find<IUiControl>(RankedShopLayout.GridHostId) is not { } host) return;
        try
        {
            // No grid tooltips: the grid's hit buttons are stock buttons whose brown skin hid the icons (January 2, in
            // game); Decorate hides them and handles the click and the tooltip on each icon itself.
            grid = context.Game.Ui.CreateItemGrid(host, new UiItemGridOptions(RankedShopLayout.Columns, RankedShopLayout.Rows,
                g.Cell, RankedShopLayout.Gap, null!, false), "shop_grid");
            for (int c = 0; c < RankedShopLayout.Columns; c++)
                for (int r = 0; r < RankedShopLayout.Rows; r++)
                    if (grid.Find<IUiControl>($"cell_btn_{c}_{r}") is { } empty) empty.Visible = false;
            FillGrid();
        }
        catch (Exception error)
        {
            context.Logger.Warn($"Custom Balance shop: the item grid failed ({error.Message}).");
            DisposeGrid();
        }
    }

    private void DisposeGrid()
    {
        DisposeIconInputs();
        try { grid?.Dispose(); }
        catch (Exception error) { context.Logger.Warn($"Custom Balance shop: grid cleanup failed ({error.Message})."); }
        grid = null;
        Array.Fill(shown, -1);
    }

    /// <summary>Puts the current tab's items in the grid: a row per currency, a column per rank (an unranked currency
    /// has only the first), with the owned count on the icon and a game-style tooltip.</summary>
    private void FillGrid()
    {
        if (window is not { IsOpen: true } panel) return;
        var families = TabFamilies(tab);
        for (int row = 0; row < RankedShopLayout.Rows; row++)
            CbUiControls.SetText(panel, "rowname" + row, row < families.Length ? ShortName(RankedShop.Families[families[row]].Name) : "");
        if (grid is not { } g) return;
        DisposeIconInputs();
        g.Clear();
        Array.Fill(shown, -1);
        for (int row = 0; row < families.Length; row++)
        {
            var shop = RankedShop.Families[families[row]];
            for (int r = 1; r <= (shop.Ranked ? CurrencyCrafting.RankNames.Length : 1); r++)
            {
                var item = Item(families[row], row, r);
                if (!g.PlaceItem(item)) continue;
                shown[RankedShop.Slot(families[row], r)] = owned[RankedShop.Slot(families[row], r)];
                Decorate(g, item, families[row], r);
            }
        }
        PlaceSelection(panel);
    }

    private readonly System.Collections.Generic.List<IDisposable> iconInputs = [];

    /// <summary>Hides the grid's stock hit button over an icon and puts the click and the tooltip on the icon's cell.</summary>
    private void Decorate(IUiItemGrid g, UiGridItem item, int familyIndex, int rankNumber)
    {
        if (g.Find<IUiControl>("item_hit_" + item.ItemId) is { } hit) hit.Visible = false;
        if (g.Find<IUiControl>("item_" + item.ItemId) is not { } cell) return;
        try
        {
            var input = context.Game.Ui.AttachInteractions(cell, true);
            input.Clicked += _ => Pick(() => (family, rank) = (familyIndex, rankNumber - 1));
            iconInputs.Add(input);
            iconInputs.Add(context.Game.Tooltips.AttachTooltip(cell, () =>
            {
                var current = Item(familyIndex, Math.Max(0, Array.IndexOf(TabFamilies(tab), familyIndex)), rankNumber);
                return TooltipContent.FromLines(current.Title ?? "", current.TooltipLines ?? [], ItemRarity.Normal);
            }));
        }
        catch (Exception error)
        {
            context.Logger.Warn($"Custom Balance shop: icon input failed ({error.Message}).");
        }
    }

    private void DisposeIconInputs()
    {
        foreach (var input in iconInputs)
        {
            try { input.Dispose(); }
            catch (Exception) { }
        }
        iconInputs.Clear();
    }

    private UiGridItem Item(int familyIndex, int row, int rankNumber)
    {
        var shop = RankedShop.Families[familyIndex];
        int slot = RankedShop.Slot(familyIndex, rankNumber);
        var lines = new System.Collections.Generic.List<TooltipLine>();
        if (shop.Description.Length > 0) lines.Add(new TooltipLine(shop.Description, CbUi.Text, false, 0));
        if (shop.Multipliers is { } multipliers)
            lines.Add(new TooltipLine(FormattableString.Invariant($"Synthesis implicits ×{multipliers[rankNumber - 1]} (item level 84+)"), CbUi.Magic, false, 0));
        else if (shop.Ranked)
            lines.Add(new TooltipLine($"Rolls {SeriesName(rankNumber - 1)} modifiers (item level 84+)", CbUi.Magic, false, 0));
        lines.Add(new TooltipLine(FormattableString.Invariant($"Price: {RankedShop.ShopPrice(shop, rankNumber):N0} Divine Orbs each"), CbUi.Gold, false, 0));
        lines.Add(new TooltipLine(FormattableString.Invariant($"In your inventory and stash: {owned[slot]:N0}"), CbUi.Muted, false, 0));
        return new UiGridItem($"shop_{familyIndex}_{rankNumber}", rankNumber - 1, row, 1, 1, IconPath(shop, rankNumber),
            (int)Math.Min(owned[slot], int.MaxValue), ItemRarity.Normal, shop.NameAt(rankNumber), lines, (familyIndex, rankNumber));
    }

    /// <summary>The item art registered by <see cref="CurrencyIcons"/> (the rank numeral on it); the Orb of Imprinting
    /// uses the stock imprint art of its datpatch row.</summary>
    private static string IconPath(RankedShop.ShopFamily shop, int rankNumber) => shop.Ranked
        ? CurrencyIcons.Folder + shop.Id(rankNumber)[CurrencyCrafting.CurrencyPath.Length..] + ".dds"
        : "Art/2DItems/Currency/CurrencyImprintOrb.dds";

    /// <summary>Updates the icons whose owned count changed (a full refill every state line would blink the tooltip).</summary>
    private void RefreshGrid()
    {
        if (grid is not { } g) return;
        var families = TabFamilies(tab);
        for (int row = 0; row < families.Length; row++)
        {
            var shop = RankedShop.Families[families[row]];
            for (int r = 1; r <= (shop.Ranked ? CurrencyCrafting.RankNames.Length : 1); r++)
            {
                int slot = RankedShop.Slot(families[row], r);
                if (shown[slot] == owned[slot]) continue;
                g.UpdateItem(Item(families[row], row, r));
                shown[slot] = owned[slot];
            }
        }
    }

    /// <summary>The gold frame behind the chosen icon, shown when it is in the current tab.</summary>
    private void PlaceSelection(IUiWindow panel)
    {
        if (panel.Find<IUiControl>(RankedShopLayout.SelectionId) is not { } frame || geometry is not { } g) return;
        int row = Array.IndexOf(TabFamilies(tab), family);
        if (row < 0 || rank < 0)
        {
            frame.Visible = false;
            return;
        }
        int step = g.Cell + RankedShopLayout.Gap, edge = RankedShopLayout.Gap - 1;
        var o = panel.Rect;
        frame.Visible = true;
        frame.SetSize(g.Cell + 2 * edge, g.Cell + 2 * edge);
        frame.MoveTo(o.X + g.GridX + rank * step - edge, o.Y + g.GridY + row * step - edge);
    }

    private bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(RankedShop.MessagePrefix, StringComparison.Ordinal))
            return false;
        var parts = text[RankedShop.MessagePrefix.Length..].Split('|');
        int count = 2 + owned.Length;
        if (parts.Length != count + 2 || !int.TryParse(parts[0], out int open) ||
            !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long divineCount) ||
            !int.TryParse(parts[count], out int code))
            return true;
        exchangeOpen = open == 1;
        if (!exchangeOpen && launcher is { IsOpen: true }) HideLauncher();
        if (code == 4)
        {
            if (exchangeOpen) ShowLauncher();
            else HideLauncher();
        }
        if (code == 3 && exchangeOpen)
        {
            ShowLauncher();
            Open();
        }
        if (window is not { IsOpen: true }) return true;
        divines = divineCount;
        for (int i = 0; i < owned.Length; i++)
            owned[i] = long.TryParse(parts[2 + i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0;
        if (code is 1 or 2)
        {
            busy = false;
            status = parts[count + 1];
        }
        else if (!busy && status == Reading) status = "";
        if (!exchangeOpen) status = "Open Faustus's Currency Exchange.";
        Render();
        return true;
    }

    private int Each => rank >= 0 && family >= 0 ? RankedShop.ShopPrice(RankedShop.Families[family], rank + 1) : 0;
    private int Price => Each * RankedShop.Quantities[quantity];

    /// <summary>Why the purchase cannot start, or null when it can (the server checks everything again).</summary>
    private string? Blocker()
    {
        if (!exchangeOpen) return "Open Faustus's Currency Exchange.";
        if (family < 0 || rank < 0) return "Choose an item.";
        if (divines < Price) return $"Not enough Divine Orbs ({Price} needed, {divines} owned).";
        return null;
    }

    private void Buy()
    {
        if (busy || Blocker() is not null || !enabled()) return;
        busy = true;
        refreshIn = 4;
        status = "Buying...";
        Render();
        context.Game.Chat.SendLine(FormattableString.Invariant(
            $"{RankedShop.Command} buy {family} {rank + 1} {RankedShop.Quantities[quantity]}"));
    }

    private void Render()
    {
        if (window is not { IsOpen: true } panel) return;
        var families = RankedShop.Families;
        for (int i = 0; i < RankedShopLayout.Tabs; i++)
            CbUiControls.SetRow(panel, "tab" + i, true, RankedShopLayout.TabNames[i], "",
                busy ? CbUiControls.RowState.Disabled : tab == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
        for (int i = 0; i < RankedShop.Quantities.Length; i++)
            CbUiControls.SetRow(panel, "qty" + i, true, "x" + RankedShop.Quantities[i].ToString(CultureInfo.InvariantCulture), "",
                busy ? CbUiControls.RowState.Disabled : quantity == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);

        CbUiControls.SetText(panel, "subtitle", "Paid in Divine Orbs from the inventory, then the stash. Hover an icon for details.");
        bool chosen = family >= 0 && rank >= 0;
        CbUiControls.SetText(panel, "detail_title", chosen
            ? $"{families[family].NameAt(rank + 1)}  x{RankedShop.Quantities[quantity]}" : "Choose an item above");
        if (chosen)
            CbUiControls.SetText(panel, "cost", FormattableString.Invariant($"Price: {Price:N0} Divine Orbs ({Each} each)"),
                divines >= Price ? CbUi.Positive : CbUi.Negative);
        else CbUiControls.SetText(panel, "cost", "Click an icon to choose it.", CbUi.Muted);

        CbUiControls.SetText(panel, "bal0_value", divines.ToString("N0", CultureInfo.InvariantCulture),
            chosen && divines < Price ? CbUi.Negative : CbUi.Text);
        CbUiControls.SetText(panel, "bal0_name", "DIVINE ORBS");
        CbUiControls.SetText(panel, "bal1_value", chosen ? owned[RankedShop.Slot(family, rank + 1)].ToString("N0", CultureInfo.InvariantCulture) : "-");
        CbUiControls.SetText(panel, "bal1_name", chosen
            ? (families[family].Ranked ? $"{ShortName(families[family].Name)} {CurrencyCrafting.RankNames[rank]}" : ShortName(families[family].Name))
                .ToUpperInvariant() : "OWNED");

        string? blocker = Blocker();
        CbUiControls.SetText(panel, "status", status.Length > 0 ? status : blocker ?? "");
        panel.Require<IButton>("buy").Enabled = !busy && blocker is null;
        RefreshGrid();
        PlaceSelection(panel);
    }

    /// <summary>The chip name: "Orb of Alteration" → "Alteration", "Chaos Orb" → "Chaos", "Essence of Horror" → "Horror
    /// Essence", "Deafening Essence of Zeal" → "Zeal Essence".</summary>
    private static string ShortName(string name) =>
        name.IndexOf("Essence of ", StringComparison.Ordinal) is int at and >= 0 ? name[(at + 11)..] + " Essence"
        : name.StartsWith("Orb of ", StringComparison.Ordinal) ? name[7..]
        : name.EndsWith(" Orb", StringComparison.Ordinal) ? name[..^4] : name;

    private static string SeriesName(int rank) => rank switch
    {
        0 => "Transcendent", 1 => "Ascendant", 2 => "Exalted", 3 => "Mythic", _ => "Eternal",
    };

    public void Dispose()
    {
        context.Game.Lifecycle.Frame -= Tick;
        context.Game.Lifecycle.AreaLeft -= OnAreaLeft;
        HideLauncher();
    }
}
