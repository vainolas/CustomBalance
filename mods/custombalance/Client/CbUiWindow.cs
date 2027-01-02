using System;
using System.Collections.Generic;
using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Movable Custom Balance windows (owner request, December 31). Every window built by <see cref="CbUi.ModernWindow"/> has
/// a transparent drag bar over its header (<see cref="CbUi.DragBarId"/>): dragging it moves the window, kept whole on
/// screen. The position is saved per window in the client mod's user settings (outside the mod folder) when the window
/// closes, and restored the next time it opens. The grip in the bottom-right corner resizes the window (the layout is
/// rebuilt at the nearest step of <see cref="CbUiScale.Percents"/>, saved per window). A double click on the header puts
/// the window back where the game places it, at its usual size, and forgets both.
/// </summary>
internal static class CbUiWindow
{
    private const string KeyPrefix = "window.";

    /// <summary>Registers a window layout at every size step (<see cref="CbUiScale"/>).</summary>
    internal static void RegisterLayout(IClientContext context, string path, string layout)
    {
        foreach (int percent in CbUiScale.Percents)
            context.TrackDisposable(context.Game.Files.RegisterVirtualTextFile(
                CbUiScale.PathAt(path, percent), CbUiScale.Apply(layout, percent), priority: 50));
    }

    /// <summary>Loads a window layout registered by <see cref="RegisterLayout"/> at the window's saved size.</summary>
    internal static IUiWindow Load(IClientContext context, string key, string path) =>
        context.Game.Ui.Load(CbUiScale.PathAt(path, SavedScale(context, key)));

    /// <summary>Call right after the window opened and took its default place. <paramref name="reopen"/> opens the
    /// window again (its layout then loads at the new size); without it the window cannot be resized.</summary>
    internal static void Attach(IClientContext context, IUiWindow window, string key, Action? reopen = null)
    {
        // The resize feedback is in every modern window's layout: hide it first, whatever fails below.
        var outline = window.Find<IUiControl>(CbUi.ResizeOutlineId);
        var readout = window.Find<IUiControl>(CbUi.ResizeValueId);
        ShowResize(outline, readout, false);
        try
        {
            if (context.Game.Ui.GetRootControl() is not { } root) return;
            if (window.Find<IUiControl>(CbUi.DragBarId) is not { } bar) return;
            var screen = root.Rect;
            var home = window.Rect;
            int width = (int)home.Width, height = (int)home.Height;
            int minX = (int)screen.X, minY = (int)screen.Y;
            int maxX = Math.Max(minX, (int)(screen.X + screen.Width) - width);
            int maxY = Math.Max(minY, (int)(screen.Y + screen.Height) - height);

            // Saved as an offset from the screen's top-left corner; the virtual width changes with the aspect ratio.
            if (Saved(context, key) is var (sx, sy))
                window.MoveTo(Math.Clamp(minX + sx, minX, maxX), Math.Clamp(minY + sy, minY, maxY));

            (int X, int Y)? moved = null;
            var drag = context.Game.Ui.EnableWindowDrag(window, bar, new UiDragMoveOptions
            {
                ConsumePointerEvents = true,
                ClampToViewport = false,
                MinX = minX,
                MinY = minY,
                MaxX = maxX,
                MaxY = maxY,
            });
            drag.Moved += rect => moved = ((int)rect.X - minX, (int)rect.Y - minY);

            int percent = SavedScale(context, key);
            var clicks = context.Game.Ui.AttachInteractions(bar, false);
            clicks.DoubleClicked += _ =>
            {
                window.MoveTo((int)home.X, (int)home.Y);
                moved = null;
                Forget(context, key);
                if (percent != CbUiScale.Default && reopen is not null) Resize(context, window, key, CbUiScale.Default, reopen);
            };

            IUiControlInteractions? grip = null;
            if (reopen is not null && window.Find<IUiControl>(CbUi.ResizeGripId) is { } gripControl)
            {
                int? chosen = null;
                grip = context.Game.Ui.AttachInteractions(gripControl, true);
                grip.DragEnabled = true;
                grip.DragThreshold = 2;
                grip.DragMoved += pointer =>
                {
                    // Keeps the aspect ratio: the pointer's farther edge sets the size.
                    var rect = window.Rect;
                    if (rect.Width <= 0 || rect.Height <= 0) return;
                    double factor = Math.Max((pointer.X - rect.X) / rect.Width, (pointer.Y - rect.Y) / rect.Height);
                    int next = CbUiScale.Snap(percent * factor);
                    chosen = next;
                    outline?.SetSize(rect.Width * next / percent, rect.Height * next / percent);
                    if (readout is ILabel label) label.Text = next + "%";
                    ShowResize(outline, readout, true);
                };
                grip.DragEnded += _ =>
                {
                    ShowResize(outline, readout, false);
                    if (chosen is int next && next != percent) Resize(context, window, key, next, reopen);
                    chosen = null;
                };
            }

            window.Closed += () =>
            {
                if (moved is var (x, y)) Save(context, key, x, y);
                drag.Dispose();
                clicks.Dispose();
                grip?.Dispose();
            };
        }
        catch (Exception error)
        {
            // A window that cannot be dragged still works; never let this break opening it.
            context.Logger.Warn($"Custom Balance: window {key} cannot be moved ({error.Message}).");
        }
    }

    private static void ShowResize(IUiControl? outline, IUiControl? readout, bool visible)
    {
        if (outline is not null) outline.Visible = visible;
        if (readout is not null) readout.Visible = visible;
    }

    /// <summary>Saves the new size and reopens the window on the next frame, out of the input event that asked for it
    /// (closing the window disposes that event's source).</summary>
    private static void Resize(IClientContext context, IUiWindow window, string key, int percent, Action reopen)
    {
        SaveScale(context, key, percent);
        Action<float>? once = null;
        once = _ =>
        {
            context.Game.Lifecycle.Frame -= once;
            try
            {
                if (window.IsOpen) window.Close();
                reopen();
            }
            catch (Exception error)
            {
                context.Logger.Warn($"Custom Balance: window {key} could not reopen at {percent}% ({error.Message}).");
            }
        };
        context.Game.Lifecycle.Frame += once;
    }

    private static int SavedScale(IClientContext context, string key) =>
        Int(context.Settings.GetRawValues(), KeyPrefix + key + ".scale") is int percent && CbUiScale.Valid(percent)
            ? percent : CbUiScale.Default;

    private static void SaveScale(IClientContext context, string key, int percent)
    {
        var values = new Dictionary<string, object?>(context.Settings.GetRawValues());
        if (percent == CbUiScale.Default) values.Remove(KeyPrefix + key + ".scale");
        else values[KeyPrefix + key + ".scale"] = percent;
        context.Settings.SaveRawValues(values);
    }

    private static (int X, int Y)? Saved(IClientContext context, string key)
    {
        var values = context.Settings.GetRawValues();
        return Int(values, KeyPrefix + key + ".x") is int x && Int(values, KeyPrefix + key + ".y") is int y ? (x, y) : null;
    }

    private static int? Int(IReadOnlyDictionary<string, object?> values, string name) =>
        values.TryGetValue(name, out var value) && value is not null
        && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed : null;

    private static void Save(IClientContext context, string key, int x, int y)
    {
        var values = new Dictionary<string, object?>(context.Settings.GetRawValues())
        {
            [KeyPrefix + key + ".x"] = x,
            [KeyPrefix + key + ".y"] = y,
        };
        context.Settings.SaveRawValues(values);
    }

    private static void Forget(IClientContext context, string key)
    {
        var values = new Dictionary<string, object?>(context.Settings.GetRawValues());
        if (values.Remove(KeyPrefix + key + ".x") | values.Remove(KeyPrefix + key + ".y"))
            context.Settings.SaveRawValues(values);
    }
}
