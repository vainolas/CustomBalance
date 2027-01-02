using System;
using System.Collections.Generic;
using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Movable Custom Balance windows (owner request, December 31). Every window built by <see cref="CbUi.ModernWindow"/> has
/// a transparent drag bar over its header (<see cref="CbUi.DragBarId"/>): dragging it moves the window, kept whole on
/// screen. The position is saved per window in the client mod's user settings (outside the mod folder) when the window
/// closes, and restored the next time it opens. A double click on the header puts the window back where the game places
/// it and forgets the saved position.
/// </summary>
internal static class CbUiWindow
{
    private const string KeyPrefix = "window.";

    /// <summary>Call right after the window opened and took its default place.</summary>
    internal static void Attach(IClientContext context, IUiWindow window, string key)
    {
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

            var clicks = context.Game.Ui.AttachInteractions(bar, false);
            clicks.DoubleClicked += _ =>
            {
                window.MoveTo((int)home.X, (int)home.Y);
                moved = null;
                Forget(context, key);
            };

            window.Closed += () =>
            {
                if (moved is var (x, y)) Save(context, key, x, y);
                drag.Dispose();
                clicks.Dispose();
            };
        }
        catch (Exception error)
        {
            // A window that cannot be dragged still works; never let this break opening it.
            context.Logger.Warn($"Custom Balance: window {key} cannot be moved ({error.Message}).");
        }
    }

    /// <summary>A window's own saved number, such as the shop's width (<c>window.&lt;key&gt;.&lt;name&gt;</c>).</summary>
    internal static int? SavedValue(IClientContext context, string key, string name) =>
        Int(context.Settings.GetRawValues(), KeyPrefix + key + "." + name);

    internal static void SaveValue(IClientContext context, string key, string name, int value)
    {
        var values = new Dictionary<string, object?>(context.Settings.GetRawValues()) { [KeyPrefix + key + "." + name] = value };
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
