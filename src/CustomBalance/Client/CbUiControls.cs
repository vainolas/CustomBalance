using LocalExile.Client.Sdk.Engine;

// Runtime side of the CbUi kit: updates components built by CbUi in a loaded window.
internal static class CbUiControls
{
    internal enum RowState { Normal, Selected, Disabled }

    /// <summary>Shows or hides a <see cref="CbUi.ListRow"/> and sets its text and state.</summary>
    internal static void SetRow(IUiWindow window, string id, bool visible, string name = "", string tag = "",
        RowState state = RowState.Normal)
    {
        var row = window.Require<IButton>(id);
        row.Visible = visible;
        if (!visible) return;
        row.Enabled = state != RowState.Disabled;
        window.Require<IUiControl>(id + "_selected").Visible = state == RowState.Selected;
        window.Require<IUiControl>(id + "_dimmed").Visible = state == RowState.Disabled;
        window.Require<ILabel>(id + "_name").Text = name;
        window.Require<ILabel>(id + "_tag").Text = tag;
    }

    /// <summary>Sets a label's text, and optionally its colour as an expression such as <see cref="CbUi.Gold"/>.</summary>
    internal static void SetText(IUiWindow window, string id, string text, string? colour = null)
    {
        var label = window.Require<ILabel>(id);
        label.Text = text;
        if (colour is not null) label.ForegroundColor = colour;
    }
}
