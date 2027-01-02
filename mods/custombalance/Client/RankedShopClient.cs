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
    /// <summary>Each tab's page (only the Essences tab has more than one).</summary>
    private readonly int[] pages = new int[RankedShopLayout.Tabs];
    private IUiControlInteractions? gripInput;
    private RankedShopLayout.Geometry? geometry;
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
            ForgetIcons();
            window = null;
        };
        float screenHeight = context.Game.Ui.GetRootControl()?.Rect.Height ?? 0;
        int width = RankedShopLayout.FitWidth(
            CbUiWindow.SavedValue(context, WindowKey, "width") ?? RankedShopLayout.DefaultWidth, screenHeight);
        CreateIcons(panel);
        Arrange(panel, width);
        if (title is { } t) panel.MoveTo(t.X + t.Width / 2 - panel.Rect.Width / 2, t.Y + t.Height);
        CbUiWindow.Attach(context, panel, WindowKey);
        // Placed again from the window's final corner (the default place and the saved one moved it).
        Arrange(panel, width);
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("buy").Clicked += Buy;
        for (int i = 0; i < RankedShopLayout.Tabs; i++)
        {
            int cell = i;
            panel.Require<IButton>("tab" + i).Clicked += () =>
            {
                if (busy || tab == cell) return;
                tab = cell;
                Render();
            };
        }
        for (int i = 0; i < RankedShop.Quantities.Length; i++)
        {
            int cell = i;
            panel.Require<IButton>("qty" + i).Clicked += () => Pick(() => quantity = cell);
        }
        panel.Require<IButton>("page_prev").Clicked += () => TurnPage(-1);
        panel.Require<IButton>("page_next").Clicked += () => TurnPage(1);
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

    /// <summary>The families of a tab: Currency (the ranked orbs), Essences (in <see cref="EssenceOrder"/>), Synthesis
    /// (the two ranked synthesis orbs and the Orb of Imprinting).</summary>
    private static int[] TabFamilies(int index)
    {
        int orbs = CurrencyCrafting.Families.Length, synthesis = CurrencyCrafting.SynthesisOrbFamilies.Length + 1;
        var (start, count) = index switch
        {
            0 => (0, orbs),
            1 => (orbs + synthesis, RankedShop.Families.Length - orbs - synthesis),
            _ => (orbs, synthesis),
        };
        if (index != 1) return Enumerable.Range(start, count).ToArray();
        // The essence families follow CurrencyCrafting.EssenceFamilies from the first essence's place.
        int Order(int i) => Array.IndexOf(EssenceOrder, CurrencyCrafting.EssenceFamilies[i].Key) is int at and >= 0 ? at : int.MaxValue;
        return essenceTab ??= [.. Enumerable.Range(0, count).OrderBy(Order).ThenBy(i => i).Select(i => start + i)];
    }

    private static int[]? essenceTab;

    /// <summary>The Essences tab's order (owner, January 2: every Deafening essence): the game's Essence stash tab, read
    /// top to bottom (client.db EssenceStashTabLayout: its left block, then its right block, the corruption-only essences
    /// last); Desolation, not in that tab, after them.</summary>
    private static readonly string[] EssenceOrder =
    [
        "EssenceOfGreed", "EssenceOfContempt", "EssenceOfHatred", "EssenceOfWoe", "EssenceOfFear", "EssenceOfAnger",
        "EssenceOfTorment", "EssenceOfSorrow", "EssenceOfRage", "EssenceOfSuffering", "EssenceOfWrath", "EssenceOfDoubt",
        "EssenceOfLoathing", "EssenceOfZeal", "EssenceOfAnguish", "EssenceOfSpite", "EssenceOfScorn", "EssenceOfEnvy",
        "EssenceOfMisery", "EssenceOfDread", "EssenceOfInsanity", "EssenceOfHorror", "EssenceOfDelirium", "EssenceOfHysteria",
    ];

    private static int PageCount(int index) => Math.Max(1, (TabFamilies(index).Length + RankedShopLayout.Rows - 1) / RankedShopLayout.Rows);

    /// <summary>The families shown in the grid: the current tab's page.</summary>
    private int[] PageFamilies() =>
        [.. TabFamilies(tab).Skip(Math.Min(pages[tab], PageCount(tab) - 1) * RankedShopLayout.Rows).Take(RankedShopLayout.Rows)];

    private void TurnPage(int step)
    {
        int page = Math.Clamp(pages[tab] + step, 0, PageCount(tab) - 1);
        if (busy || page == pages[tab]) return;
        pages[tab] = page;
        HideTip();
        Render();
    }

    /// <summary>Places every control for a window width: the layout's places from <see cref="RankedShopLayout.Compute"/>,
    /// the chips' and tiles' inner parts, the icons and the selection frame.
    /// Controls are placed with <see cref="IUiControl.MoveTo"/> from the window's top-left corner: SetPosition is
    /// relative to an origin the game picks from the parent's size (January 2, in game: every control landed lower
    /// right), and MoveTo measures it. Resizing the window moves that origin, so every control is placed again.</summary>
    private void Arrange(IUiWindow panel, int width)
    {
        var g = RankedShopLayout.Compute(width);
        geometry = g;
        var corner = panel.Rect;
        panel.SetSize(g.Width, g.Height);
        if (corner.Width > 0) panel.MoveTo(corner.X, corner.Y);
        HideTip();
        var o = panel.Rect;
        void Place(IUiControl? control, float x, float y, float w, float h) => PlaceAt(o, control, x, y, w, h);
        foreach (var (id, box) in g.Boxes)
        {
            if (panel.Find<IUiControl>(id) is not { } control) continue;
            Place(control, box.X, box.Y, box.Width, box.Height);
            if (id.StartsWith("tab", StringComparison.Ordinal) || id.StartsWith("qty", StringComparison.Ordinal) ||
                id is "page_prev" or "page_next")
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
        // The icons are redrawn at the cell's size when the window opens and when a resize ends (not at every step).
        if (!resizing && RankedShopLayout.IconPixels(g.Cell) is var pixels && pixels != iconPixels)
        {
            int old = iconPixels;
            iconPixels = pixels;
            CurrencyIcons.ReleaseSizes(size => size == pixels || size == old);
        }
        UpdateIcons();
        PlaceSelection(panel);
    }

    /// <summary>Sizes a control and moves it to a place inside the window whose corner is <paramref name="o"/>.
    /// MoveTo measures only a visible control: a hidden one (a chip's selected overlay) is shown for the move; nothing
    /// is drawn between these steps.</summary>
    private static void PlaceAt(UiRect o, IUiControl? control, float x, float y, float w, float h)
    {
        if (control is null) return;
        control.SetSize(w, h);
        bool visible = control.Visible;
        if (!visible) control.Visible = true;
        control.MoveTo(o.X + x, o.Y + y);
        if (!visible) control.Visible = false;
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
            input.DragStarted += pointer =>
            {
                resizing = true;
                start = (pointer.X, pointer.Y, geometry?.Width ?? RankedShopLayout.DefaultWidth, geometry?.Height ?? 1);
            };
            input.DragMoved += pointer =>
            {
                if (window is not { IsOpen: true } open || start.Height <= 0) return;
                float dx = pointer.X - start.X, dy = (pointer.Y - start.Y) * start.Width / start.Height;
                int width = RankedShopLayout.FitWidth(start.Width + (int)Math.Round(Math.Max(dx, dy)), screenHeight);
                // Every step places about a hundred controls: follow the pointer in 4-unit steps.
                if (Math.Abs(width - (geometry?.Width ?? width)) >= 4) Arrange(open, width);
            };
            input.DragEnded += _ =>
            {
                resizing = false;
                if (window is not { IsOpen: true } open || geometry is not { } g) return;
                Arrange(open, g.Width);
                CbUiWindow.SaveValue(context, WindowKey, "width", g.Width);
            };
            gripInput = input;
        }
        catch (Exception error)
        {
            context.Logger.Warn($"Custom Balance shop: the window cannot be resized ({error.Message}).");
        }
    }

    // ---- Icons (January 2, fourth design): each grid slot of the layout holds an art frame, a picture and an owned count,
    // placed by Arrange like every other control and never destroyed while the window is open. The SDK item grid was
    // dropped: rebuilding it while resizing crashed the game (ACCESS_VIOLATION at exe RVA 0x1836E68, a size or position
    // call on a destroyed control), and its stock hit buttons hid the icons. Pictures created at runtime were dropped too:
    // they started about their frame's centre. A Picture draws its texture at about the texture's own size whatever its
    // box, and a frame background given a texture path draws nothing (owner tests 6 to 8), so the icon is its sprite
    // (CurrencyIcons.SpriteName) as the art frame's stretched background, drawn at the frame's size. An icon whose sprite
    // the game did not load at startup is a picture (a copy redrawn smaller in a small cell, CurrencyIcons.AtSize).

    private const int Cells = RankedShopLayout.Rows * RankedShopLayout.Columns;
    private readonly IUiControl?[] arts = new IUiControl?[Cells];
    private readonly IPicture?[] pictures = new IPicture?[Cells];
    // Set when the host refused a sprite as a background: every icon is then a picture.
    private bool artRefused, artLogged;
    private readonly IUiControl?[] counts = new IUiControl?[Cells];
    private readonly string?[] textures = new string?[Cells];
    private readonly System.Collections.Generic.List<IDisposable> iconInputs = [];
    private int iconPixels;
    private bool resizing;

    /// <summary>The shop item shown in a cell of the current tab: its family and rank number, or null.</summary>
    private (int Family, int Rank)? CellItem(int row, int column)
    {
        var families = PageFamilies();
        if (row >= families.Length) return null;
        var shop = RankedShop.Families[families[row]];
        return shop.Ranked || column == 0 ? (families[row], column + 1) : null;
    }

    private void CreateIcons(IUiWindow panel)
    {
        for (int r = 0; r < RankedShopLayout.Rows; r++)
            for (int c = 0; c < RankedShopLayout.Columns; c++)
            {
                int i = r * RankedShopLayout.Columns + c, row = r, column = c;
                if (panel.Find<IUiControl>(RankedShopLayout.CellId(r, c)) is not { } cell) continue;
                arts[i] = panel.Find<IUiControl>(RankedShopLayout.ArtId(r, c));
                pictures[i] = panel.Find<IPicture>(RankedShopLayout.PictureId(r, c));
                counts[i] = panel.Find<IUiControl>(RankedShopLayout.CountId(r, c));
                if (pictures[i] is null) context.Logger.Warn($"Custom Balance shop: icon {r},{c} has no picture.");
                try
                {
                    var input = context.Game.Ui.AttachInteractions(cell, true);
                    input.Clicked += _ =>
                    {
                        if (CellItem(row, column) is var (f, rankNumber)) Pick(() => (family, rank) = (f, rankNumber - 1));
                    };
                    input.MouseEnter += _ => ShowTip(row, column);
                    input.MouseLeave += _ => HideTip();
                    iconInputs.Add(input);
                }
                catch (Exception error)
                {
                    context.Logger.Warn($"Custom Balance shop: icon {r},{c} failed ({error.Message}).");
                }
            }
    }

    /// <summary>Forgets the icons when the window closed (its teardown destroyed them).</summary>
    private void ForgetIcons()
    {
        foreach (var input in iconInputs)
        {
            try { input.Dispose(); }
            catch (Exception) { }
        }
        iconInputs.Clear();
        resizing = false;
        Array.Clear(arts);
        Array.Clear(pictures);
        Array.Clear(counts);
        Array.Clear(textures);
    }


    /// <summary>Shows the current tab's items: art, owned count; empty cells hidden.</summary>
    private void UpdateIcons()
    {
        if (window is not { IsOpen: true } panel) return;
        var families = PageFamilies();
        for (int row = 0; row < RankedShopLayout.Rows; row++)
            CbUiControls.SetText(panel, "rowname" + row, row < families.Length ? RowName(RankedShop.Families[families[row]].Name) : "");
        for (int r = 0; r < RankedShopLayout.Rows; r++)
            for (int c = 0; c < RankedShopLayout.Columns; c++)
            {
                int i = r * RankedShopLayout.Columns + c;
                var item = CellItem(r, c);
                bool visible = item is not null, asArt = false;
                if (item is var (f, rankNumber))
                {
                    string icon = IconPath(RankedShop.Families[f], rankNumber), sprite = CurrencyIcons.SpriteName(icon);
                    asArt = !artRefused && arts[i] is not null && CurrencyIcons.ServedSprites(context).Contains(sprite);
                    string path = asArt ? sprite : iconPixels > 0 ? CurrencyIcons.AtSize(context, icon, iconPixels) : icon;
                    if (textures[i] != path)
                    {
                        textures[i] = path;
                        if (asArt && !SetArt(panel, arts[i]!, sprite))
                        {
                            asArt = false;
                            path = iconPixels > 0 ? CurrencyIcons.AtSize(context, icon, iconPixels) : icon;
                            textures[i] = path;
                        }
                        if (!asArt) pictures[i]?.SetTexture(path);
                    }
                    long held = owned[RankedShop.Slot(f, rankNumber)];
                    if (counts[i] is { } count) count.Text = held > 0 ? held.ToString("N0", CultureInfo.InvariantCulture) : "";
                }
                else if (counts[i] is { } count) count.Text = "";
                if (arts[i] is { } art && art.Visible != (visible && asArt)) art.Visible = visible && asArt;
                if (pictures[i] is { } picture && picture.Visible != (visible && !asArt)) picture.Visible = visible && !asArt;
            }
    }

    /// <summary>Sets an icon's sprite as its art frame's stretched background; false when the host refused it (every icon
    /// is then a picture). The first one of a session is logged, with how many shop sprites the game loaded.</summary>
    private bool SetArt(IUiWindow panel, IUiControl frame, string sprite)
    {
        bool ok;
        try { ok = frame.SetBackgroundTexture(sprite); }
        catch (Exception error)
        {
            ok = false;
            context.Logger.Warn($"Custom Balance shop: sprite icon failed ({error.Message}).");
        }
        if (!ok) artRefused = true;
        if (!artLogged || !ok)
        {
            artLogged = true;
            context.Logger.Info($"Custom Balance shop: icons as stretched sprites {(ok ? "set" : "refused, pictures shown")}; " +
                $"{CurrencyIcons.ServedSprites(context).Count} shop sprites loaded, cell {geometry?.Cell}, art {frame.Rect}, " +
                $"window {panel.Rect}, sprite {sprite}.");
        }
        return ok;
    }

    /// <summary>Shows the hovered icon's details over the window, beside its row.</summary>
    private void ShowTip(int row, int column)
    {
        if (window is not { IsOpen: true } panel || geometry is not { } g || CellItem(row, column) is not var (f, rankNumber)) return;
        if (panel.Find<IUiControl>(RankedShopLayout.TipId) is not { } tip) return;
        var shop = RankedShop.Families[f];
        var lines = new System.Collections.Generic.List<(string Text, string Colour)>();
        if (shop.Description.Length > 0) lines.Add((shop.Description, CbUi.Text));
        if (shop.Multipliers is { } multipliers)
            lines.Add((FormattableString.Invariant($"Synthesis implicits x{multipliers[rankNumber - 1]} (item level 84+)"), CbUi.Magic));
        else if (shop.Ranked) lines.Add(($"Rolls {SeriesName(rankNumber - 1)} modifiers (item level 84+)", CbUi.Magic));
        // A ranked essence: the modifier its rank puts on each item type, with its values (owner, January 2).
        string itemId = shop.Id(rankNumber);
        if (Array.Find(CurrencyCrafting.EssenceFamilies, e => CurrencyCrafting.EssenceVariantId(e, rankNumber) == itemId) is { } essence
            && EssenceTooltips.Lines(essence.Key, rankNumber) is { } essenceLines)
            foreach (string line in essenceLines.Take(RankedShopLayout.TipLines - 4)) lines.Add((line, CbUi.Text));
        lines.Add((FormattableString.Invariant($"Price: {RankedShop.ShopPrice(shop, rankNumber):N0} Divine Orbs each"), CbUi.Gold));
        lines.Add((FormattableString.Invariant($"In your inventory and stash: {owned[RankedShop.Slot(f, rankNumber)]:N0}"), CbUi.Muted));

        int width = Math.Min(g.Width - 2 * CbUi.Padding, TipWidth), text = width - 24;
        CbUiControls.SetText(panel, RankedShopLayout.TipId + "_title", shop.NameAt(rankNumber), CbUi.Gold);
        var heights = new int[RankedShopLayout.TipLines];
        int height = 12 + 34 + 8;
        for (int i = 0; i < RankedShopLayout.TipLines; i++)
        {
            string id = $"{RankedShopLayout.TipId}_line{i}";
            if (i >= lines.Count)
            {
                CbUiControls.SetText(panel, id, "");
                continue;
            }
            CbUiControls.SetText(panel, id, lines[i].Text, lines[i].Colour);
            // Each line wraps at word breaks, so its height is its wrapped line count times the font's line pitch
            // (owner test 8: lines estimated at 10 units a character and 24 units high overlapped).
            heights[i] = TipLineHeight(panel.Find<IUiControl>(id), lines[i].Text, text);
            height += heights[i] + 4;
        }
        height += 8;
        var cellBox = g.Boxes[RankedShopLayout.CellId(row, column)];
        int x = Math.Clamp(cellBox.X + cellBox.Width / 2 - width / 2, CbUi.Padding, g.Width - CbUi.Padding - width);
        // Under the row in the grid's upper half, above it in the lower half; the other side when that one has no room,
        // and always inside the window (an essence's tip is tall).
        int below = cellBox.Y + cellBox.Height + 8, above = cellBox.Y - height - 8;
        bool belowFits = below + height <= g.Height - 8, aboveFits = above >= 8;
        int y = (row < RankedShopLayout.Rows / 2 ? belowFits || !aboveFits : !aboveFits && belowFits) ? below : above;
        y = Math.Clamp(y, 8, Math.Max(8, g.Height - 8 - height));
        var o = panel.Rect;
        tip.Visible = true;
        PlaceAt(o, tip, x, y, width, height);
        PlaceAt(o, panel.Find<IUiControl>(RankedShopLayout.TipId + "_title"), x + 12, y + 12, text, 34);
        PlaceAt(o, panel.Find<IUiControl>(RankedShopLayout.TipId + "_rule"), x + 40, y + 12 + 34 + 3, width - 80, 1);
        int lineY = y + 12 + 34 + 8;
        for (int i = 0; i < RankedShopLayout.TipLines; i++)
        {
            var label = panel.Find<IUiControl>($"{RankedShopLayout.TipId}_line{i}");
            if (i >= lines.Count) { PlaceAt(o, label, x + 12, lineY, text, 1); continue; }
            PlaceAt(o, label, x + 12, lineY, text, heights[i]);
            lineY += heights[i] + 4;
        }
    }

    /// <summary>The tip's widest size: fewer wrapped lines in a wide window.</summary>
    private const int TipWidth = 600;
    /// <summary>The small font's line pitch when the host cannot measure text (owner test 8: about 27 units).</summary>
    private const int TipPitch = 27;
    private readonly System.Collections.Generic.Dictionary<string, float> wordWidths = [];
    private float spaceWidth, linePitch;

    /// <summary>The height of a tip label holding <paramref name="line"/> in <paramref name="width"/> units: its lines
    /// when wrapped at word breaks (words measured in the label's font, about 11 units a character when the host cannot
    /// measure), times the line pitch. The first measure is logged. The game wraps a little before the measured width, so
    /// the line is counted against a narrower room: one line too many leaves a gap, one too few overlaps the next line
    /// (owner test 9: "Amulet: (24-28)% Chance to Block Spell Damage" wrapped to two lines and overlapped).</summary>
    private int TipLineHeight(IUiControl? label, string line, int width)
    {
        if (linePitch <= 0)
        {
            var one = label?.MeasureText("Ag") ?? default;
            spaceWidth = label is null ? 0 : (label.MeasureText("A A").Width - label.MeasureText("AA").Width);
            if (spaceWidth <= 0) spaceWidth = 6;
            linePitch = one.Height > 0 ? Math.Max(TipPitch, MathF.Ceiling(one.Height * 1.12f)) : TipPitch;
            context.Logger.Info(FormattableString.Invariant(
                $"Custom Balance shop: tip text measures 'Ag' {one.Width}x{one.Height}, space {spaceWidth}, pitch {linePitch}."));
        }
        float room = (width - 16) * 0.94f, x = 0;
        int count = 1;
        foreach (string word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!wordWidths.TryGetValue(word, out float w))
            {
                w = label?.MeasureText(word).Width ?? 0;
                if (w <= 0) w = word.Length * 11f;
                wordWidths[word] = w;
            }
            if (x > 0 && x + spaceWidth + w > room)
            {
                count++;
                x = 0;
            }
            x += (x > 0 ? spaceWidth : 0) + w;
            // A word wider than the line runs on to the next ones.
            while (x > room)
            {
                count++;
                x -= room;
            }
        }
        return count * (int)linePitch;
    }

    private void HideTip()
    {
        if (window is { IsOpen: true } panel && panel.Find<IUiControl>(RankedShopLayout.TipId) is { Visible: true } tip) tip.Visible = false;
    }

    /// <summary>The item art registered by <see cref="CurrencyIcons"/> (the rank numeral on it); the Orb of Imprinting
    /// uses the stock imprint art of its datpatch row.</summary>
    private static string IconPath(RankedShop.ShopFamily shop, int rankNumber) => shop.Ranked
        ? CurrencyIcons.Folder + shop.Id(rankNumber)[CurrencyCrafting.CurrencyPath.Length..] + ".dds"
        : "Art/2DItems/Currency/CurrencyImprintOrb.dds";

    /// <summary>The gold frame behind the chosen icon, shown when it is in the current tab.</summary>
    private void PlaceSelection(IUiWindow panel)
    {
        if (panel.Find<IUiControl>(RankedShopLayout.SelectionId) is not { } frame || geometry is not { } g) return;
        int row = Array.IndexOf(PageFamilies(), family);
        if (row < 0 || rank < 0)
        {
            frame.Visible = false;
            return;
        }
        int edge = RankedShopLayout.Gap - 1;
        var o = panel.Rect;
        frame.Visible = true;
        frame.SetSize(g.Cell + 2 * edge, g.Cell + 2 * edge);
        frame.MoveTo(o.X + g.GridX + rank * g.ColumnStep - edge, o.Y + g.GridY + row * g.RowStep - edge);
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
        // The page arrows, shown only for a tab with more than one page.
        int pageCount = PageCount(tab), page = Math.Min(pages[tab], pageCount - 1);
        bool paged = pageCount > 1;
        CbUiControls.SetRow(panel, "page_prev", paged, "<", "",
            busy || page == 0 ? CbUiControls.RowState.Disabled : CbUiControls.RowState.Normal);
        CbUiControls.SetRow(panel, "page_next", paged, ">", "",
            busy || page == pageCount - 1 ? CbUiControls.RowState.Disabled : CbUiControls.RowState.Normal);
        CbUiControls.SetText(panel, "page_label", paged ? FormattableString.Invariant($"{page + 1} / {pageCount}") : "");

        CbUiControls.SetText(panel, "subtitle", "Paid in Divine Orbs: inventory first, then stash.");
        bool chosen = family >= 0 && rank >= 0;
        CbUiControls.SetText(panel, "detail_title", chosen
            ? $"{families[family].NameAt(rank + 1)}  x{RankedShop.Quantities[quantity]}" : "Choose an item above");
        if (chosen)
            CbUiControls.SetText(panel, "cost", FormattableString.Invariant($"Price: {Price:N0} Divine Orbs ({Each} each)"),
                divines >= Price ? CbUi.Positive : CbUi.Negative);
        else CbUiControls.SetText(panel, "cost", "Hover for details, click to choose.", CbUi.Muted);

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
        UpdateIcons();
        PlaceSelection(panel);
    }

    /// <summary>The chip name: "Orb of Alteration" → "Alteration", "Chaos Orb" → "Chaos", "Essence of Horror" → "Horror
    /// Essence", "Deafening Essence of Zeal" → "Zeal Essence".</summary>
    private static string ShortName(string name) =>
        name.IndexOf("Essence of ", StringComparison.Ordinal) is int at and >= 0 ? name[(at + 11)..] + " Essence"
        : name.StartsWith("Orb of ", StringComparison.Ordinal) ? name[7..]
        : name.EndsWith(" Orb", StringComparison.Ordinal) ? name[..^4] : name;

    /// <summary>A grid row's name: the chip name without " Essence" (the Essences tab says it; "Desolation Essence" took
    /// two lines at the narrowest window).</summary>
    private static string RowName(string name) => ShortName(name) is var shortName && shortName.EndsWith(" Essence", StringComparison.Ordinal)
        ? shortName[..^8] : shortName;

    private static string SeriesName(int rank) => rank switch
    {
        0 => "Transcendent", 1 => "Ascendant", 2 => "Exalted", 3 => "Mythic", _ => "Eternal",
    };

    public void Dispose()
    {
        context.Game.Lifecycle.Frame -= Tick;
        context.Game.Lifecycle.AreaLeft -= OnAreaLeft;
        HideLauncher();
        CurrencyIcons.ReleaseSizes(_ => false);
    }
}
