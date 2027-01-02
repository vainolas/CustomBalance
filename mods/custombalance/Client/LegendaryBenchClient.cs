using System;
using System.Linq;
using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

internal sealed class LegendaryBenchClient(IClientContext context, Func<bool> enabled) : IDisposable
{
    private const string LayoutPath = "Metadata/UI/Mods/CustomBalance/LegendaryBench.ui";
    // The server's bench state mask sets bit i for LegendaryCrafting.Offers[i]; this list is that array.
    private static readonly (ushort Hash, string Name, string Description)[] Effects =
        LegendaryCrafting.Offers.Select(offer => (offer.Hash, offer.Name, offer.Description)).ToArray();

    private readonly int[] rowEffect = new int[LegendaryBenchLayout.Rows];
    private IUiWindow? window;
    private ISlotAttachment? attachment;
    private float settingsRefreshIn;
    private uint itemId;
    private uint revision;
    private ushort current;
    private int available;
    private long balance;
    private int selection = -1;
    private bool paying;
    private float refreshIn;
    private float benchCheckIn;
    private string benchSignature = "";

    // The client numbers inventories from 1 (main inventory), one above the server's PlayerInventories rows, so the
    // crafting bench slot (server row 16) is client inventory 17.
    private const uint BenchInventoryId = 17;
    private string status = "";
    private bool lowLevel;

    internal static void Register(IClientContext context, Func<bool> enabled)
    {
        var bench = new LegendaryBenchClient(context, enabled);
        context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LayoutPath, Layout, priority: 50));
        var button = context.Game.Screens.RegisterSlotButton(ScreenSlot.CraftingBenchExteriorRail,
            "custombalance.legendary-bench", "Legendary Implicits", bench.Open, new SlotAttachmentOptions(Width: 270, Height: 42));
        bench.attachment = button;
        button.Visible = enabled();
        context.TrackDisposable(button);
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(bench.Receive));
        context.Game.Lifecycle.Frame += bench.Tick;
        context.TrackDisposable(bench);
    }

    private bool BenchOpen() => context.Game.Screens.IsPanelOpen(GamePanel.CraftingBench) ||
        context.Game.Screens.IsPanelOpen(GamePanel.DynamicCraftingBench);

    private void Open()
    {
        if (!enabled() || !BenchOpen() || window is { IsOpen: true }) return;
        var panel = context.Game.Ui.Load(LayoutPath);
        if (panel.NativeHandle == nint.Zero)
        {
            // The native load failed (see nativemods-shim.log); a managed-only window would not receive input.
            context.Logger.Error($"Legendary Implicits panel failed to load natively from {LayoutPath}.");
            panel.Close();
            return;
        }
        window = panel;
        selection = -1;
        itemId = revision = 0;
        current = 0;
        available = 0;
        balance = 0;
        paying = false;
        status = "Reading Crafting Bench...";
        benchSignature = BenchSignature();
        CbUiEscape.Track(panel);
        panel.Closed += () => window = null;
        var sizing = CbUiResize.Restore(context, panel, "legendary",
            width => LegendaryBenchLayout.Build(LegendaryCrafting.BenchPrice, width), LegendaryBenchLayout.Widths);
        CbUiWindow.Attach(context, panel, "legendary");
        sizing.Attach();
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("apply").Clicked += Apply;
        for (int i = 0; i < rowEffect.Length; i++)
        {
            int row = i;
            panel.Require<IButton>("effect" + i).Clicked += () =>
            {
                if (rowEffect[row] < 0) return;
                selection = rowEffect[row];
                Render();
            };
        }
        Render();
        RequestState();
    }

    private void Tick(float elapsed)
    {
        bool benchOpen = BenchOpen();
        settingsRefreshIn -= elapsed;
        if (benchOpen && settingsRefreshIn <= 0 && attachment is not null)
        {
            attachment.Visible = enabled();
            settingsRefreshIn = 1;
        }
        if (window is not { IsOpen: true } panel) return;
        if (attachment?.Visible != true || !benchOpen)
        {
            panel.Close();
            return;
        }
        // Ask the server at once when the bench item changes instead of waiting for the periodic refresh.
        benchCheckIn -= elapsed;
        if (benchCheckIn <= 0 && !paying)
        {
            benchCheckIn = 0.1f;
            string signature = BenchSignature();
            if (signature != benchSignature)
            {
                benchSignature = signature;
                refreshIn = 0;
            }
        }
        refreshIn -= elapsed;
        if (refreshIn > 0) return;
        if (paying)
        {
            paying = false;
            available = 0;
            status = "Refreshing the Crafting Bench.";
            Render();
        }
        RequestState();
    }

    private string BenchSignature()
    {
        var items = context.Game.Inventory.GetInventoryItems(BenchInventoryId);
        return items.Count == 0 ? "" : string.Join(',', items.Select(item => $"{item.ItemId}:{item.EntityHandle}"));
    }

    private void RequestState()
    {
        refreshIn = 1.25f;
        context.Game.Chat.SendLine(LegendaryCrafting.BenchCommand + " state");
    }

    private bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(LegendaryCrafting.BenchMessagePrefix, StringComparison.Ordinal))
            return false;
        var parts = text[LegendaryCrafting.BenchMessagePrefix.Length..].Split('|');
        if (parts.Length != 6 ||
            !long.TryParse(parts[0], out long funds) || !uint.TryParse(parts[1], out uint id) ||
            !int.TryParse(parts[2], out int mask) || !ushort.TryParse(parts[3], out ushort existing) ||
            !uint.TryParse(parts[4], out uint version) || !int.TryParse(parts[5], out int code))
            return true;
        if (window is not { IsOpen: true } || paying && code == 0) return true;
        bool changed = itemId != id || revision != version;
        if (changed) selection = -1;
        (itemId, revision, current, available, balance) = (id, version, existing, mask, funds);
        paying = false;
        lowLevel = code == 5;
        status = code switch
        {
            1 => "Legendary implicit applied.",
            2 => "Not enough Divine Orbs.",
            3 => "The item changed or the implicit could not be applied.",
            4 => "Open the Crafting Bench.",
            5 => "", // the item hint already says "Item level too low"; a long status overlapped the balance line
            _ => changed || status == "Reading Crafting Bench..." ? "" : status,
        };
        Render();
        return true;
    }

    private bool CanApply() => !paying && itemId != 0 && selection >= 0 &&
        (available & (1 << selection)) != 0 && Effects[selection].Hash != current &&
        balance >= LegendaryCrafting.BenchPrice;

    private void Apply()
    {
        if (!CanApply() || !BenchOpen() || !enabled()) return;
        paying = true;
        refreshIn = 4;
        status = "Applying legendary implicit...";
        Render();
        context.Game.Chat.SendLine(FormattableString.Invariant(
            $"{LegendaryCrafting.BenchCommand} commit {itemId} {Effects[selection].Hash} {revision}"));
    }

    private void Render()
    {
        if (window is not { IsOpen: true } panel) return;
        // Rows keep their layout positions (SetPosition offsets from the layout location instead of replacing it);
        // shown effects fill them from the top.
        int slot = 0;
        Array.Fill(rowEffect, -1);
        for (int i = 0; i < Effects.Length; i++)
        {
            bool shown = (available & (1 << i)) != 0;
            if (shown && slot < rowEffect.Length) rowEffect[slot++] = i;
            else if (selection == i) selection = -1;
        }
        for (int row = 0; row < rowEffect.Length; row++)
        {
            int index = rowEffect[row];
            if (index < 0)
            {
                CbUiControls.SetRow(panel, "effect" + row, false);
                continue;
            }
            var (hash, name, _) = Effects[index];
            bool isCurrent = hash == current;
            var state = isCurrent || paying ? CbUiControls.RowState.Disabled
                : selection == index ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal;
            CbUiControls.SetRow(panel, "effect" + row, true, isCurrent ? name + "  -  current" : name, "", state);
        }

        string currentName = "";
        foreach (var effect in Effects)
            if (effect.Hash == current) currentName = effect.Name;
        string hint = itemId == 0 ? "Place a rare or unique weapon, shield, or ring in the bench."
            : lowLevel ? $"Item level too low (minimum {LegendaryCrafting.MinimumItemLevel})."
            : available == 0 ? "This item has no compatible legendary implicit."
            : currentName.Length > 0 ? "Current legendary implicit: " + currentName
            : "Choose a legendary implicit for this item.";
        CbUiControls.SetText(panel, "subtitle", hint);

        if (selection >= 0)
        {
            CbUiControls.SetText(panel, "details_name", Effects[selection].Name, CbUi.Legendary);
            CbUiControls.SetText(panel, "detail_text", Effects[selection].Description);
            CbUiControls.SetText(panel, "detail_note", currentName.Length > 0 ? "Replaces " + currentName
                : "Added alongside the item's other implicits");
        }
        else
        {
            CbUiControls.SetText(panel, "details_name", "No implicit selected", CbUi.Muted);
            CbUiControls.SetText(panel, "detail_text", itemId != 0 && available != 0 ? "Select an implicit to preview it." : "");
            CbUiControls.SetText(panel, "detail_note", "");
        }

        bool funded = balance >= LegendaryCrafting.BenchPrice;
        CbUiControls.SetText(panel, "owned_value", balance.ToString(CultureInfo.InvariantCulture),
            funded ? CbUi.Positive : CbUi.Negative);
        CbUiControls.SetText(panel, "owned_name", "OWNED");
        CbUiControls.SetText(panel, "price_value", LegendaryCrafting.BenchPrice.ToString(CultureInfo.InvariantCulture), CbUi.Gold);
        CbUiControls.SetText(panel, "price_name", "COST");
        CbUiControls.SetText(panel, "status", status);
        panel.Require<IButton>("apply").Enabled = CanApply();
    }

    public void Dispose()
    {
        context.Game.Lifecycle.Frame -= Tick;
        window?.Close();
    }

    private static readonly string Layout = LegendaryBenchLayout.Build(LegendaryCrafting.BenchPrice);
}
