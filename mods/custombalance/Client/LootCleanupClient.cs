using System;
using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Loot Cleanup panel (owner, December 21): <c>/cleanup</c> in the chat opens it (the server answers with a
/// <see cref="LootCleanupShared.MessagePrefix"/> line, code 1). Each toggle turns a category on or off for the character
/// at once through the hidden <see cref="LootCleanupShared.Command"/>; the server saves it and answers with the new state.
/// </summary>
internal sealed class LootCleanupClient(IClientContext context, Func<bool> enabled) : IDisposable
{
    private const string LayoutPath = "Metadata/UI/Mods/CustomBalance/LootCleanup.ui";
    private IUiWindow? window;
    private int mask;
    private string status = "";
    private bool layoutRegistered;

    internal static void Register(IClientContext context, Func<bool> enabled)
    {
        var panel = new LootCleanupClient(context, enabled);
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(panel.Receive));
        context.TrackDisposable(panel);
    }

    private void Open()
    {
        if (!enabled() || window is { IsOpen: true }) return;
        if (!layoutRegistered)
        {
            context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(LayoutPath, LootCleanupLayout.Build(), priority: 50));
            layoutRegistered = true;
        }
        var panel = context.Game.Ui.Load(LayoutPath);
        if (panel.NativeHandle == nint.Zero)
        {
            // The native load failed (see nativemods-shim.log); a managed-only window would not receive input.
            context.Logger.Error($"Loot Cleanup panel failed to load natively from {LayoutPath}.");
            panel.Close();
            return;
        }
        window = panel;
        status = "";
        CbUiEscape.Track(panel);
        panel.Closed += () => window = null;
        var sizing = CbUiResize.Restore(context, panel, "loot-cleanup", LootCleanupLayout.Build, LootCleanupLayout.Widths);
        CbUiWindow.Attach(context, panel, "loot-cleanup");
        sizing.Attach();
        panel.Require<IButton>("close").Clicked += panel.Close;
        panel.Require<IButton>("all_on").Clicked += () => Set(LootCleanupShared.AllId, LootCleanupShared.AllMask, true);
        panel.Require<IButton>("all_off").Clicked += () => Set(LootCleanupShared.AllId, LootCleanupShared.AllMask, false);
        for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
        {
            int index = i;
            panel.Require<IButton>("cat" + i).Clicked += () =>
                Set(LootCleanupShared.Categories[index].Id, 1 << index, (mask & (1 << index)) == 0);
        }
        Render();
        context.Game.Chat.SendLine(LootCleanupShared.Command + " state");
    }

    /// <summary>Shows the change at once and sends it; the server's state line confirms or corrects it.</summary>
    private void Set(string id, int bits, bool on)
    {
        if (!enabled()) return;
        mask = on ? mask | bits : mask & ~bits;
        status = "Saving...";
        Render();
        context.Game.Chat.SendLine($"{LootCleanupShared.Command} set {id} {(on ? "on" : "off")}");
    }

    private bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(LootCleanupShared.MessagePrefix, StringComparison.Ordinal))
            return false;
        var parts = text[LootCleanupShared.MessagePrefix.Length..].Split('|', 3);
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int state) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
            return true;
        mask = state;
        status = parts[2];
        if (code == 1) Open();
        Render();
        return true;
    }

    private void Render()
    {
        if (window is not { IsOpen: true } panel) return;
        int on = 0;
        for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
        {
            bool enabledCategory = (mask & (1 << i)) != 0;
            if (enabledCategory) on++;
            CbUiControls.SetRow(panel, "cat" + i, true, enabledCategory ? "ON" : "OFF", "",
                enabledCategory ? CbUiControls.RowState.Selected : CbUiControls.RowState.Normal);
            CbUiControls.SetText(panel, "cat" + i + "_name", enabledCategory ? "ON" : "OFF", enabledCategory ? CbUi.Positive : CbUi.Muted);
            CbUiControls.SetText(panel, "cat" + i + "_text", LootCleanupShared.Categories[i].Removes, enabledCategory ? CbUi.Text : CbUi.Muted);
            CbUiControls.SetText(panel, "cat" + i + "_label", LootCleanupShared.Categories[i].Label, enabledCategory ? CbUi.Gold : CbUi.Muted);
            panel.Require<IUiControl>("cat" + i + "_shade").Visible = !enabledCategory;
        }
        CbUiControls.SetText(panel, "subtitle", on == 0
            ? "Nothing is removed. Turn a category on to stop those drops from being created."
            : $"{on} of {LootCleanupShared.Categories.Length} categories removed: those drops are never created.");
        CbUiControls.SetText(panel, "status", status);
    }

    public void Dispose() => window?.Close();
}
