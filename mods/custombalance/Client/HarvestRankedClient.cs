using System;
using System.Globalization;
using System.Linq;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;
using Mode = HarvestRanked.Mode;

/// <summary>
/// Ranked Harvest panel (owner, December 18): a launcher button on the Horticrafting Station opens a panel to pick
/// Augment, Reforge or Remove, a modifier type and a rank I–V, with the cost and the player's lifeforce. The server
/// answers the hidden <see cref="HarvestRanked.Command"/> with <see cref="HarvestRanked.MessagePrefix"/> state lines. The
/// SDK has no Horticrafting panel or rail (the window is not even a GamePanel.LeftSide panel), so the server says when the station opens or closes (code 4), and the launcher is placed by the
/// window's "Horticrafting" title, found in the UI tree. <c>/rh</c> in the chat opens the panel too.
/// </summary>
internal sealed class HarvestRankedClient(IClientContext context, Func<bool> enabled) : IDisposable
{
    private const string LayoutPath = "Metadata/UI/Mods/CustomBalance/RankedHarvest.ui";
    private const string LauncherPath = "Metadata/UI/Mods/CustomBalance/RankedHarvestLauncher.ui";
    private const int LauncherWidth = 220;
    private static readonly string Launcher = $$"""
        // Custom Balance UI - Ranked Harvest launcher.
        <DEFINITIONS>

        begin Frame
            id = custombalance_rharvest_launcher;
            size = {{LauncherWidth}}, 44;
            mouse_enabled = true;
            begin Button
                id = launch;
                location = 0, 2;
                size = {{LauncherWidth}}, 40;
                text = "Ranked Harvest";
            end
        end
        """;
    // The client numbers inventories from 1, one above the server's rows: the Horticrafting slot (server row 43) is 44.
    private const uint SlotInventoryId = 44;
    private const string Reading = "Reading the Horticrafting Station...";
    private IUiWindow? window;
    private IUiWindow? launcher;
    private UiRect? title;
    // The server never hears that the Horticrafting window closed (its OpenWindowOwner stays "harvest" until the player
    // walks away), so while it says open the launcher follows the window: the visible UI tree is searched again for
    // its title every few frames. No control is kept between frames, as a closed window may free its natives.
    private float titleCheckIn;
    private bool stationOpen;
    private float refreshIn;
    private float slotCheckIn;
    private string slotSignature = "";
    private bool busy;

    private Mode mode = Mode.Augment;
    private int type = -1;
    private int rank = -1;
    private uint itemId;
    private int itemLevel;
    private int rarity;
    private bool influenced;
    private long possible, room, removable;
    private readonly long[] balances = new long[HarvestRanked.Currencies.Length];
    private string status = "";

    internal static void Register(IClientContext context, Func<bool> enabled)
    {
        var panel = new HarvestRankedClient(context, enabled);
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LayoutPath, HarvestRankedLayout.Build(), priority: 50));
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LauncherPath, Launcher, priority: 50));
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(panel.Receive));
        context.Game.Lifecycle.Frame += panel.Tick;
        context.Game.Lifecycle.AreaLeft += panel.OnAreaLeft;
        context.TrackDisposable(panel);
    }

    private HarvestRanked.Recipe[] Recipes => HarvestRanked.RecipesOf(mode);
    private bool Ranked => HarvestRanked.Ranked(mode);

    private void OnAreaLeft(string area) => HideLauncher();

    /// <summary>The Horticrafting window's visible title control, or null when it is not shown.</summary>
    private IUiControl? FindTitle()
    {
        var pending = new System.Collections.Generic.Queue<IUiControl>();
        if (context.Game.Ui.GetRootControl() is not { } root) return null;
        pending.Enqueue(root);
        for (int visited = 0; pending.Count > 0 && visited < 20000; visited++)
        {
            var control = pending.Dequeue();
            if (!control.Visible) continue;
            if (control.Text.Trim().Equals("Horticrafting", StringComparison.OrdinalIgnoreCase)) return control;
            foreach (var child in control.Children) pending.Enqueue(child);
        }
        return null;
    }

    private void ShowLauncher()
    {
        if (!enabled() || launcher is { IsOpen: true }) return;
        title = FindTitle()?.Rect;
        if (title is null) context.Logger.Info("Ranked Harvest: the Horticrafting title was not found; the launcher stays centred.");
        var button = context.Game.Ui.Load(LauncherPath);
        if (button.NativeHandle == nint.Zero)
        {
            context.Logger.Error($"Ranked Harvest launcher failed to load natively from {LauncherPath}.");
            button.Close();
            return;
        }
        launcher = button;
        button.Closed += () => launcher = null;
        button.Require<IButton>("launch").Clicked += Open;
        PlaceLauncher(button);
    }

    /// <summary>On the row of the station's five lifeforce tabs, right of the last tab, kept on screen.</summary>
    private void PlaceLauncher(IUiWindow button)
    {
        if (title is not { } t) return;
        float w = button.Rect.Width, h = button.Rect.Height;
        float x = t.X + t.Width + 78, y = t.Y + t.Height / 2 + 82 - h / 2;
        if (context.Game.Ui.GetRootControl()?.Rect is { Width: > 0, Height: > 0 } screen)
        {
            x = Math.Clamp(x, screen.X + 4, Math.Max(screen.X + 4, screen.X + screen.Width - w - 4));
            y = Math.Clamp(y, screen.Y + 4, Math.Max(screen.Y + 4, screen.Y + screen.Height - h - 4));
        }
        button.MoveTo(x, y);
        placedFor = t;
    }

    // The title rect the launcher was last placed for: the launcher follows the window when another panel moves it.
    private UiRect? placedFor;

    private void HideLauncher()
    {
        launcher?.Close();
        launcher = null;
        window?.Close();
    }

    private void Tick(float elapsed)
    {
        // Follow the Horticrafting window: hide the launcher (and panel) the moment it closes, show it again on reopening.
        if (stationOpen && enabled() && (titleCheckIn -= elapsed) <= 0)
        {
            titleCheckIn = 0.15f;
            var titleControl = FindTitle();
            bool shown = titleControl is not null;
            if (titleControl is not null && launcher is { IsOpen: true } open && !Equals(titleControl.Rect, placedFor))
            {
                title = titleControl.Rect;
                PlaceLauncher(open);
            }
            if (!shown && launcher is { IsOpen: true }) HideLauncher();
            else if (shown && launcher is not { IsOpen: true }) ShowLauncher();
        }
        // A missed "station closed" message must not leave the launcher on screen: re-ask while it is shown.
        if (launcher is { IsOpen: true } && window is not { IsOpen: true })
        {
            if (!enabled()) HideLauncher();
            else if ((refreshIn -= elapsed) <= 0) RequestState();
            return;
        }
        if (window is not { IsOpen: true }) return;
        if (!stationOpen || !enabled())
        {
            HideLauncher();
            return;
        }
        // Ask the server at once when the station item changes instead of waiting for the periodic refresh.
        slotCheckIn -= elapsed;
        if (slotCheckIn <= 0 && !busy)
        {
            slotCheckIn = 0.1f;
            string signature = SlotSignature();
            if (signature != slotSignature)
            {
                slotSignature = signature;
                refreshIn = 0;
            }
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

    private string SlotSignature()
    {
        var items = context.Game.Inventory.GetInventoryItems(SlotInventoryId);
        return items.Count == 0 ? "" : string.Join(',', items.Select(item => $"{item.ItemId}:{item.EntityHandle}"));
    }

    private void RequestState()
    {
        refreshIn = 1.5f;
        context.Game.Chat.SendLine(HarvestRanked.Command + " state");
    }

    private void Open()
    {
        if (!enabled() || window is { IsOpen: true }) return;
        var panel = context.Game.Ui.Load(LayoutPath);
        if (panel.NativeHandle == nint.Zero)
        {
            // The native load failed (see nativemods-shim.log); a managed-only window would not receive input.
            context.Logger.Error($"Ranked Harvest panel failed to load natively from {LayoutPath}.");
            panel.Close();
            return;
        }
        window = panel;
        busy = false;
        status = Reading;
        slotSignature = SlotSignature();
        CbUiEscape.Track(panel);
        panel.Closed += () => window = null;
        // Over the station's recipe list, leaving its item slot (right of the title) in view.
        if (title is { } t) panel.MoveTo(t.X + t.Width / 2 - panel.Rect.Width + 280, t.Y + t.Height);
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("craft").Clicked += Craft;
        for (int i = 0; i < HarvestRanked.ModeNames.Length; i++)
        {
            var picked = (Mode)i;
            panel.Require<IButton>("mode" + i).Clicked += () =>
            {
                if (mode == picked || busy) return;
                string? tag = type >= 0 && type < Recipes.Length ? Recipes[type].Tag : null;
                mode = picked;
                type = tag is null ? -1 : Array.FindIndex(Recipes, r => r.Tag == tag);
                status = "";
                Render();
            };
        }
        for (int i = 0; i < HarvestRankedLayout.TypeCells; i++)
        {
            int cell = i;
            panel.Require<IButton>("type" + i).Clicked += () =>
            {
                if (cell >= Recipes.Length || busy) return;
                type = cell;
                status = "";
                Render();
            };
        }
        for (int i = 0; i < 5; i++)
        {
            int cell = i;
            panel.Require<IButton>("rank" + i).Clicked += () =>
            {
                if (!Ranked || busy) return;
                rank = cell;
                status = "";
                Render();
            };
        }
        Render();
        RequestState();
    }

    private bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(HarvestRanked.MessagePrefix, StringComparison.Ordinal))
            return false;
        var parts = text[HarvestRanked.MessagePrefix.Length..].Split('|');
        int count = 8 + balances.Length;
        if (parts.Length != count + 2 ||
            !int.TryParse(parts[0], out int station) || !uint.TryParse(parts[1], out uint id) ||
            !int.TryParse(parts[2], out int level) || !int.TryParse(parts[3], out int itemRarity) ||
            !int.TryParse(parts[4], out int isInfluenced) || !long.TryParse(parts[5], out long canRoll) ||
            !long.TryParse(parts[6], out long hasRoom) || !long.TryParse(parts[7], out long canRemove) ||
            !int.TryParse(parts[count], out int code))
            return true;
        stationOpen = station == 1;
        if (!stationOpen && launcher is { IsOpen: true }) HideLauncher();
        if (code == 4)
        {
            if (stationOpen) ShowLauncher();
            else HideLauncher();
        }
        if (code == 3 && stationOpen)
        {
            // /rh in the chat: open the panel (the state below fills it).
            ShowLauncher();
            Open();
        }
        if (window is not { IsOpen: true }) return true;
        for (int i = 0; i < balances.Length; i++)
            balances[i] = long.TryParse(parts[8 + i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0;
        (itemId, itemLevel, rarity, influenced) = (id, level, itemRarity, isInfluenced == 1);
        (possible, room, removable) = (canRoll, hasRoom, canRemove);
        if (code is 1 or 2)
        {
            busy = false;
            status = parts[count + 1];
        }
        else if (!busy && status == Reading) status = "";
        if (!stationOpen) status = "Open the Horticrafting Station.";
        Render();
        return true;
    }

    private static bool Bit(long mask, int index) => (mask & (1L << index)) != 0;

    /// <summary>Whether the item can take this type in the current mode at all (the type cell is dimmed otherwise).</summary>
    private bool Available(int index) => itemId == 0 || mode switch
    {
        Mode.Remove => Bit(removable, index),
        _ => Bit(possible, index),
    };

    /// <summary>Why the selected craft cannot start, or null when it can (the server checks everything again).</summary>
    private string? Blocker()
    {
        if (!stationOpen) return "Open the Horticrafting Station.";
        if (itemId == 0) return "Place an item in the Horticrafting Station.";
        if (Ranked && itemLevel < CurrencyCrafting.MinimumItemLevel)
            return $"Item level too low ({itemLevel}; minimum {CurrencyCrafting.MinimumItemLevel}).";
        if (mode == Mode.Reforge && rarity != 2) return "Reforges need a rare item.";
        if (mode != Mode.Reforge && rarity is not (1 or 2)) return $"{HarvestRanked.ModeNames[(int)mode]} needs a magic or rare item.";
        if (type < 0 || type >= Recipes.Length) return "Choose a modifier type.";
        string name = Recipes[type].Name;
        if (mode == Mode.Remove && !Bit(removable, type)) return $"The item has no {name} modifier to remove.";
        if (mode != Mode.Remove && !Bit(possible, type)) return $"This item cannot have a {name} modifier.";
        if (mode == Mode.Augment && !Bit(room, type))
            return $"No room for a new {name} modifier: its prefixes or suffixes are full, or it already has them.";
        if (Ranked && rank < 0) return "Choose a rank.";
        foreach (var (currency, amount) in HarvestRanked.CostsFor(mode, Recipes[type], Ranked ? rank + 1 : 0))
            if (balances[currency] < amount)
                return currency == HarvestRanked.Currencies.Length - 1
                    ? $"Not enough Hinekora's Locks ({amount} needed, {balances[currency]} owned)."
                    : $"Not enough {HarvestRanked.Currencies[currency].Name} lifeforce.";
        return null;
    }

    private void Craft()
    {
        if (busy || Blocker() is not null || !enabled()) return;
        busy = true;
        refreshIn = 4;
        status = "Crafting...";
        Render();
        context.Game.Chat.SendLine(FormattableString.Invariant(
            $"{HarvestRanked.Command} craft {HarvestRanked.ModeNames[(int)mode].ToLowerInvariant()} {Recipes[type].Tag} {(Ranked ? rank + 1 : 0)} {itemId}"));
    }

    /// <summary>Amounts as the station shows them: 301, 70.4K, 1.2M.</summary>
    private static string Short(long amount) => amount switch
    {
        >= 1_000_000 => (amount / 1_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M",
        >= 10_000 => (amount / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K",
        _ => amount.ToString(CultureInfo.InvariantCulture),
    };

    private void Render()
    {
        if (window is not { IsOpen: true } panel) return;
        for (int i = 0; i < HarvestRanked.ModeNames.Length; i++)
            CbUiControls.SetRow(panel, "mode" + i, true, HarvestRanked.ModeNames[i], "",
                busy ? CbUiControls.RowState.Disabled : (int)mode == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
        var recipes = Recipes;
        for (int i = 0; i < HarvestRankedLayout.TypeCells; i++)
        {
            bool shown = i < recipes.Length;
            CbUiControls.SetRow(panel, "type" + i, shown, shown ? recipes[i].Name : "", "",
                busy ? CbUiControls.RowState.Disabled : type == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
            if (shown) CbUiControls.SetText(panel, "type" + i + "_name", recipes[i].Name, Available(i) ? CbUi.Gold : CbUi.Muted);
        }
        for (int i = 0; i < 5; i++)
        {
            CbUiControls.SetRow(panel, "rank" + i, true, CurrencyCrafting.RankNames[i], "",
                busy || !Ranked ? CbUiControls.RowState.Disabled : rank == i ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
            CbUiControls.SetText(panel, "rank" + i + "_name", CurrencyCrafting.RankNames[i], Ranked ? HarvestRankedLayout.RankColours[i] : CbUi.Muted);
        }
        CbUiControls.SetText(panel, "rank_heading", Ranked ? "RANK" : "RANK  -  NOT USED BY REMOVE");

        string rarityName = rarity switch { 1 => "Magic", 2 => "Rare", 3 => "Unique", _ => "Normal" };
        CbUiControls.SetText(panel, "subtitle", itemId == 0
            ? "Place a magic or rare item in the Horticrafting Station."
            : $"{rarityName} item, item level {itemLevel}{(influenced ? ", influenced" : "")}.");

        string series = rank >= 0 ? SeriesName(rank) : "ranked";
        string typeName = type >= 0 && type < recipes.Length ? recipes[type].Name : "<type>";
        CbUiControls.SetText(panel, "detail_title", string.Join("  -  ", new[]
        {
            HarvestRanked.ModeNames[(int)mode], Ranked && rank >= 0 ? SeriesName(rank) : null,
            type >= 0 && type < recipes.Length ? recipes[type].Name : null,
        }.Where(part => part is not null)));
        CbUiControls.SetText(panel, "detail_text", mode switch
        {
            Mode.Augment => $"Add a new {series} {typeName} modifier. Nothing is removed; the item needs room for it.",
            Mode.Reforge => $"Reforge a rare item with {series} modifiers, including a {typeName} modifier.",
            _ => $"Remove a random {typeName} modifier (fractured and locked modifiers stay).",
        });
        bool chosen = type >= 0 && type < recipes.Length && (rank >= 0 || !Ranked);
        if (chosen)
        {
            var costs = HarvestRanked.CostsFor(mode, recipes[type], Ranked ? rank + 1 : 0).ToArray();
            bool funded = costs.All(c => balances[c.Currency] >= c.Amount);
            CbUiControls.SetText(panel, "cost", "Cost: " + string.Join(", ", costs.Select(c =>
                FormattableString.Invariant($"{c.Amount:N0} {HarvestRanked.Currencies[c.Currency].Name}"))),
                funded ? CbUi.Positive : CbUi.Negative);
        }
        else CbUiControls.SetText(panel, "cost", Ranked ? "Choose a modifier type and a rank." : "Choose a modifier type.", CbUi.Muted);
        // Remove is paid in Hinekora's Locks, the other crafts in lifeforce: tiles show the balances that matter, in red
        // when below the selected cost.
        int locks = HarvestRanked.Currencies.Length - 1;
        var needed = chosen ? HarvestRanked.CostsFor(mode, recipes[type], Ranked ? rank + 1 : 0).ToArray() : [];
        CbUiControls.SetText(panel, "balance_heading", mode == Mode.Remove ? "YOUR HINEKORA'S LOCKS" : "YOUR LIFEFORCE");
        for (int i = 0; i < HarvestRankedLayout.Tiles; i++)
        {
            int currency = mode == Mode.Remove ? (i == 0 ? locks : -1) : i;
            panel.Require<IUiControl>("bal" + i).Visible = currency >= 0;
            if (currency < 0) continue;
            bool short_ = needed.Any(c => c.Currency == currency && balances[currency] < c.Amount);
            CbUiControls.SetText(panel, "bal" + i + "_value", Short(balances[currency]), short_ ? CbUi.Negative : CbUi.Text);
            CbUiControls.SetText(panel, "bal" + i + "_name", currency == locks ? "LOCKS" : HarvestRanked.Currencies[currency].Name.ToUpperInvariant());
        }

        string? blocker = Blocker();
        CbUiControls.SetText(panel, "status", status.Length > 0 ? status : blocker ?? "");
        panel.Require<IButton>("craft").Enabled = !busy && blocker is null;
    }

    /// <summary>The affix series a rank rolls (the ranked orbs' names).</summary>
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
