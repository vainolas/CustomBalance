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
        PlaceLauncher(button);
    }

    /// <summary>Centred under the Currency Exchange window (December 19: right of the title sat badly). When that is
    /// below the screen (a small or tall client window), it goes inside the window's bottom edge instead; it never
    /// leaves the screen (owner, December 31).</summary>
    private void PlaceLauncher(IUiWindow button)
    {
        var anchor = frame ?? title;
        if (anchor is not { } f) return;
        float w = button.Rect.Width, h = button.Rect.Height;
        float x = f.X + f.Width / 2 - w / 2, y = f.Y + f.Height + 6;
        if (context.Game.Ui.GetRootControl()?.Rect is { Width: > 0, Height: > 0 } screen)
        {
            if (y + h > screen.Y + screen.Height - 4) y = f.Y + f.Height - h - 12;
            x = Math.Clamp(x, screen.X + 4, Math.Max(screen.X + 4, screen.X + screen.Width - w - 4));
            y = Math.Clamp(y, screen.Y + 4, Math.Max(screen.Y + 4, screen.Y + screen.Height - h - 4));
        }
        button.MoveTo(x, y);
        placedFor = anchor;
    }

    // The window rect the launcher was last placed for: opening the inventory or the stash moves the Currency
    // Exchange window, and the launcher follows it.
    private UiRect? placedFor;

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
            var titleControl = FindTitle();
            bool found = titleControl is not null;
            titleSeen |= found;
            if (titleControl is not null && launcher is { IsOpen: true } open)
            {
                title = titleControl.Rect;
                frame = WindowFrame(titleControl);
                if (!Equals(frame ?? title, placedFor)) PlaceLauncher(open);
            }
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
        panel.Closed += () => window = null;
        if (title is { } t) panel.MoveTo(t.X + t.Width / 2 - panel.Rect.Width / 2, t.Y + t.Height);
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("buy").Clicked += Buy;
        for (int i = 0; i < RankedShop.Families.Length; i++)
        {
            int cell = i;
            // An unranked currency has one price: its rank is chosen with it.
            panel.Require<IButton>("family" + i).Clicked += () => Pick(() =>
            {
                family = cell;
                if (!RankedShop.Families[cell].Ranked) rank = 0;
            });
        }
        for (int i = 0; i < 5; i++)
        {
            int cell = i;
            panel.Require<IButton>("rank" + i).Clicked += () => Pick(() =>
            {
                if (family < 0 || RankedShop.Families[family].Ranked) rank = cell;
            });
        }
        for (int i = 0; i < RankedShop.Quantities.Length; i++)
        {
            int cell = i;
            panel.Require<IButton>("qty" + i).Clicked += () => Pick(() => quantity = cell);
        }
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
        if (family < 0) return "Choose a currency.";
        if (rank < 0) return "Choose a rank.";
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
        for (int i = 0; i < families.Length; i++)
            CbUiControls.SetRow(panel, "family" + i, true, ShortName(families[i].Name), "",
                busy ? CbUiControls.RowState.Disabled : family == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
        bool ranked = family < 0 || families[family].Ranked;
        for (int i = 0; i < 5; i++)
        {
            CbUiControls.SetRow(panel, "rank" + i, true, CurrencyCrafting.RankNames[i], "",
                busy || !ranked ? CbUiControls.RowState.Disabled : rank == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
            CbUiControls.SetText(panel, "rank" + i + "_name", CurrencyCrafting.RankNames[i], HarvestRankedLayout.RankColours[i]);
        }
        for (int i = 0; i < RankedShop.Quantities.Length; i++)
            CbUiControls.SetRow(panel, "qty" + i, true, "x" + RankedShop.Quantities[i].ToString(CultureInfo.InvariantCulture), "",
                busy ? CbUiControls.RowState.Disabled : quantity == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);

        CbUiControls.SetText(panel, "subtitle", "Paid in Divine Orbs from the inventory, then the stash.");
        bool chosen = family >= 0 && rank >= 0;
        string name = chosen ? families[family].NameAt(rank + 1) : family >= 0 ? families[family].Name : "Ranked orb";
        CbUiControls.SetText(panel, "detail_title", chosen ? $"{name}  x{RankedShop.Quantities[quantity]}" : name);
        CbUiControls.SetText(panel, "detail_desc", family >= 0 ? families[family].Description : "Choose a currency to see what it does.");
        var prices = (family >= 0 ? families[family].Prices : RankedShop.RankPrices).Select(value => value * RankedShop.ShopMarkup);
        CbUiControls.SetText(panel, "detail_text", chosen && !ranked
            ? "No rank."
            : chosen
            ? families[family].Multipliers is { } multipliers
                ? FormattableString.Invariant($"Synthesis implicits ×{multipliers[rank]} (item level 84+).")
                : $"Rolls {SeriesName(rank)} modifiers."
            : "Divine Orbs each: " + string.Join(", ", prices.Select((price, i) =>
                $"{CurrencyCrafting.RankNames[i]} {price}")) + ".");
        if (chosen)
            CbUiControls.SetText(panel, "cost", FormattableString.Invariant(
                    $"Price: {Price:N0} Divine Orbs ({Each} each)"),
                divines >= Price ? CbUi.Positive : CbUi.Negative);
        else CbUiControls.SetText(panel, "cost", "Choose a currency and a rank.", CbUi.Muted);

        CbUiControls.SetText(panel, "bal0_value", divines.ToString("N0", CultureInfo.InvariantCulture),
            chosen && divines < Price ? CbUi.Negative : CbUi.Text);
        CbUiControls.SetText(panel, "bal0_name", "DIVINE ORBS");
        CbUiControls.SetText(panel, "bal1_value", chosen ? owned[RankedShop.Slot(family, rank + 1)].ToString(CultureInfo.InvariantCulture) : "-");
        // Short name, like the Divine tile ("11" over "ALTERATION I"): the long "ORB OF ALTERATION I OWNED" wrapped over
        // the value (December 19).
        CbUiControls.SetText(panel, "bal1_name", chosen
            ? (ranked ? $"{ShortName(families[family].Name)} {CurrencyCrafting.RankNames[rank]}" : ShortName(families[family].Name))
                .ToUpperInvariant() : "CHOOSE A CURRENCY");

        string? blocker = Blocker();
        CbUiControls.SetText(panel, "status", status.Length > 0 ? status : blocker ?? "");
        panel.Require<IButton>("buy").Enabled = !busy && blocker is null;
    }

    /// <summary>The chip name: "Orb of Alteration" → "Alteration", "Chaos Orb" → "Chaos".</summary>
    private static string ShortName(string name) =>
        name.StartsWith("Orb of ", StringComparison.Ordinal) ? name[7..]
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
