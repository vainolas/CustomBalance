using System.Collections.Generic;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Escape closes the Custom Balance panel in front first (owner, December 29: Escape closed Faustus's window behind the
/// shop and left the shop open). Panels register when they open; Escape closes the most recently opened one that is still
/// open and keeps the key from the game, so the next Escape reaches the game's own windows.
/// </summary>
internal static class CbUiEscape
{
    private const int Escape = 0x1B;
    private static readonly List<IUiWindow> Open = [];
    // The key-up of an Escape the panel took is kept from the game too.
    private static bool swallowUp;

    internal static void Register(IClientContext context) =>
        context.TrackDisposable(context.Game.Input.OnKey(key =>
        {
            if (key.VirtualKey != Escape) return;
            if (!key.IsDown)
            {
                if (swallowUp) key.Handled = true;
                swallowUp = false;
                return;
            }
            Open.RemoveAll(window => !window.IsOpen);
            if (Open.Count == 0) return;
            key.Handled = true;
            if (key.IsRepeat) return;
            swallowUp = true;
            var top = Open[^1];
            Open.RemoveAt(Open.Count - 1);
            top.Close();
        }, priority: -100));

    /// <summary>Puts a panel that just opened in front of the others for Escape.</summary>
    internal static void Track(IUiWindow window)
    {
        Open.Remove(window);
        Open.Add(window);
        window.Closed += () => Open.Remove(window);
    }
}
