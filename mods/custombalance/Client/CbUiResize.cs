using System;
using System.Collections.Generic;
using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Free resize for the Custom Balance windows built by <see cref="CbUi.ModernWindow"/> with <c>resizable</c> (owner,
/// January 2: the other windows stretch and shrink like the shop). Dragging the gold grip in the bottom-right corner
/// (<see cref="CbUi.GripId"/>) sets the window's width; its height follows the content and the fonts stay. The window's
/// own layout, built again for the new width, gives every control's place and size, and the controls of the open window
/// move there: the window is never reloaded and no control is destroyed or rebuilt while it is open (both lost or crashed
/// the shop, see RankedShopClient). The width is saved per window in the client mod's user settings
/// (<c>window.&lt;key&gt;.width</c>) and restored the next time the window opens.
/// </summary>
internal sealed class CbUiResize
{
    /// <summary>A control of a layout: its id and its place inside the window (from the window's top-left corner).</summary>
    private readonly record struct Place(string Id, int X, int Y, int Width, int Height);

    private sealed record Layout(int Width, int Height, List<Place> Places, Dictionary<string, Place> ById);

    private sealed class Node
    {
        public Node? Parent;
        public string? Id;
        public int X, Y, Width, Height;
    }

    private readonly IClientContext context;
    private readonly IUiWindow window;
    private readonly string key;
    private readonly Func<int, string> build;
    private readonly CbUi.Widths widths;
    // Controls are found once: a window's controls live as long as it is open.
    private readonly Dictionary<string, IUiControl?> controls = new(StringComparer.Ordinal);
    // The layout the controls were last placed from; null while the window keeps the one it loaded.
    private Layout? current;
    private Layout? home;
    private IUiControlInteractions? input;

    private CbUiResize(IClientContext context, IUiWindow window, string key, Func<int, string> build, CbUi.Widths widths)
    {
        this.context = context;
        this.window = window;
        this.key = key;
        this.build = build;
        this.widths = widths;
        Width = widths.Default;
    }

    /// <summary>The window's width now.</summary>
    internal int Width { get; private set; }

    /// <summary>Raised when a resize ended: texts cut to fit their labels can be cut again for the new width.</summary>
    internal event Action? Resized;

    /// <summary>Call right after the window loaded, before its default placement: a saved width (or a screen narrower
    /// than the window) applies at once, so the default place and <see cref="CbUiWindow.Attach"/> see the real size.</summary>
    internal static CbUiResize Restore(IClientContext context, IUiWindow window, string key, Func<int, string> build,
        CbUi.Widths widths)
    {
        var resize = new CbUiResize(context, window, key, build, widths);
        try
        {
            int width = resize.Fit(CbUiWindow.SavedValue(context, key, "width") ?? widths.Default);
            if (width != widths.Default) resize.Arrange(width);
        }
        catch (Exception error)
        {
            // The window keeps the size it loaded with; never let this break opening it.
            context.Logger.Warn($"Custom Balance: window {key} keeps its size ({error.Message}).");
        }
        return resize;
    }

    /// <summary>Call after <see cref="CbUiWindow.Attach"/>: places the controls again from the window's final corner (the
    /// default place and the saved one moved the window) and lets the grip resize it.</summary>
    internal void Attach()
    {
        try
        {
            if (current is not null) Arrange(Width);
            if (window.Find<IUiControl>(CbUi.GripId) is not { } grip) return;
            home ??= Parse(build(widths.Default));
            // Every step places each control: a window with many follows the pointer in bigger steps.
            int step = home.Places.Count > 300 ? 12 : 4;
            var drag = context.Game.Ui.AttachInteractions(grip, true);
            drag.DragEnabled = true;
            drag.DragThreshold = 2;
            float startX = 0;
            int startWidth = Width, target = Width;
            drag.DragStarted += pointer =>
            {
                startX = pointer.X;
                startWidth = target = Width;
            };
            drag.DragMoved += pointer =>
            {
                if (!window.IsOpen) return;
                target = Fit(startWidth + (int)Math.Round(pointer.X - startX));
                if (Math.Abs(target - Width) >= step) Arrange(target);
            };
            drag.DragEnded += _ =>
            {
                if (!window.IsOpen) return;
                if (target != Width) Arrange(target);
                if (Width == startWidth) return;
                CbUiWindow.SaveValue(context, key, "width", Width);
                Resized?.Invoke();
            };
            input = drag;
            window.Closed += () =>
            {
                input?.Dispose();
                input = null;
            };
        }
        catch (Exception error)
        {
            context.Logger.Warn($"Custom Balance: window {key} cannot be resized ({error.Message}).");
        }
    }

    /// <summary>How many times wider a control is now than in the window's default layout (1 before any resize): a text
    /// cut to a number of characters for the default width fits this many times as many.</summary>
    internal double Ratio(string id)
    {
        if (current is null) return 1;
        home ??= Parse(build(widths.Default));
        return current.ById.TryGetValue(id, out var now) && home.ById.TryGetValue(id, out var then) && then.Width > 0
            ? (double)now.Width / then.Width
            : 1;
    }

    /// <summary>A width inside the window's range and the screen (a window never grows wider than the screen).</summary>
    private int Fit(int width)
    {
        float screen = context.Game.Ui.GetRootControl()?.Rect.Width ?? 0;
        int max = screen > 0 ? Math.Min(widths.Max, (int)screen - 20) : widths.Max;
        return Math.Clamp(width, widths.Min, Math.Max(widths.Min, max));
    }

    /// <summary>Sizes the window for <paramref name="width"/>, keeping its top-left corner, and places every control
    /// where the layout built for that width puts it. Controls are placed with <see cref="IUiControl.MoveTo"/> from the
    /// window's corner, a parent before its children (moving a control carries its children): SetPosition is relative to
    /// an origin the game picks from the parent's size, and resizing the window moves it (RankedShopClient.Arrange).</summary>
    private void Arrange(int width)
    {
        var layout = Parse(build(width));
        var corner = window.Rect;
        window.SetSize(layout.Width, layout.Height);
        if (corner.Width > 0) window.MoveTo(corner.X, corner.Y);
        var o = window.Rect;
        foreach (var place in layout.Places)
            PlaceAt(o, Control(place.Id), place.X, place.Y, place.Width, place.Height);
        current = layout;
        Width = width;
    }

    private IUiControl? Control(string id)
    {
        if (!controls.TryGetValue(id, out var control))
            controls[id] = control = window.Find<IUiControl>(id);
        return control;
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

    /// <summary>Every control of a CbUi layout, a parent before its children, with its place inside the window. A
    /// layout's locations are relative to the parent control, so a nested control adds its parents' locations. Only the
    /// lines CbUi writes are read: <c>begin</c>, <c>end</c>, and a control's own id, location and size.</summary>
    private static Layout Parse(string text)
    {
        var nodes = new List<Node>();
        var open = new Stack<Node>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("//", StringComparison.Ordinal)) continue;
            if (line.StartsWith("begin ", StringComparison.Ordinal))
            {
                var node = new Node { Parent = open.Count > 0 ? open.Peek() : null };
                nodes.Add(node);
                open.Push(node);
                continue;
            }
            if (line == "end")
            {
                if (open.Count > 0) open.Pop();
                continue;
            }
            int equals = line.IndexOf('=');
            if (open.Count == 0 || equals <= 0) continue;
            string value = line[(equals + 1)..].Trim().TrimEnd(';').Trim();
            var top = open.Peek();
            switch (line[..equals].Trim())
            {
                case "id": top.Id = value; break;
                case "location": (top.X, top.Y) = Pair(value); break;
                case "size": (top.Width, top.Height) = Pair(value); break;
            }
        }
        if (nodes.Count == 0) throw new FormatException("the layout has no control");

        // The root is the window; its location is where the game puts the window, not a place inside it.
        var origin = new Dictionary<Node, (int X, int Y)> { [nodes[0]] = (0, 0) };
        var places = new List<Place>(nodes.Count);
        var byId = new Dictionary<string, Place>(StringComparer.Ordinal);
        for (int i = 1; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var (px, py) = node.Parent is { } parent && origin.TryGetValue(parent, out var at) ? at : (0, 0);
            var place = (X: px + node.X, Y: py + node.Y);
            origin[node] = place;
            // Ids are unique in a CbUi window; a control without one cannot be found, so it keeps its place.
            if (node.Id is not { Length: > 0 } id || byId.ContainsKey(id)) continue;
            var entry = new Place(id, place.X, place.Y, node.Width, node.Height);
            places.Add(entry);
            byId[id] = entry;
        }
        return new Layout(nodes[0].Width, nodes[0].Height, places, byId);
    }

    private static (int A, int B) Pair(string value)
    {
        var parts = value.Split(',');
        return parts.Length == 2
            && int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int a)
            && int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b)
            ? (a, b)
            : (0, 0);
    }
}
