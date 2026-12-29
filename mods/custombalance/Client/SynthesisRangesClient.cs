using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Alt on a synthesised item with ranked synthesis implicits (owner, December 29): the client shows the stock range,
/// "45(16-18)% increased Cast Speed", which cannot tell a ×2.5 implicit's min from its max. The client cannot know the
/// ranks (the server keeps them in the item's ContentData), so it asks the server with the hidden
/// <see cref="CurrencyCrafting.SynthesisRangesCommand"/> and rewrites each matching stock range to the multiplied one,
/// "45(40-45)%". Answers are kept per item for a short while and asked again while Alt stays held, so a new roll shows.
/// </summary>
internal static class SynthesisRangesClient
{
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(2);
    /// <summary>"(16-18)", or "(8)" for a stat whose stock range is one value.</summary>
    private static readonly Regex Range = new(@"\((-?\d+)(?:(?:-|–)(-?\d+))?\)", RegexOptions.Compiled);
    /// <summary>Alt shows a separate popup that the game builds without the tooltip callback (December 29: the
    /// rewrite of the callback's popup never showed), so the visible labels are scanned over the next frames, as
    /// <see cref="BalanceTooltips"/> does for ranked ailment chances.</summary>
    private const int RefreshFrames = 30;
    private const int Alt = 0x12;

    private sealed record Answer(DateTime At, Dictionary<(int, int), (int Min, int Max)> Ranges);

    private static readonly Dictionary<string, Answer> Answers = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, DateTime> Asked = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Logged = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Written = new(StringComparer.Ordinal);

    private static nint trackedEntity;
    private static string trackedKey = "";
    private static int refreshFrames;

    internal static void Register(IClientContext context)
    {
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(Receive));
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            Guard(context, () =>
            {
                if (!Track(context, tooltip.Item.EntityHandle)) return;
                Rewrite(context, tooltip.PopupHandle);
            });
            return [];
        }));
        context.TrackDisposable(context.Game.Input.OnKey(key =>
        {
            if (key.IsRepeat || key.VirtualKey is not (Alt or 0xA4 or 0xA5)) return;
            Guard(context, () =>
            {
                // PoE reuses a cached popup when the pointer returns to an item: ask which item is hovered now.
                if (context.Game.Hover.RefreshHoveredItem() is not { } hovered || !Track(context, hovered.EntityHandle))
                    return;
                refreshFrames = RefreshFrames;
                Rewrite(context, 0);
            });
        }));
        void Frame(float _)
        {
            if (refreshFrames == 0) return;
            refreshFrames--;
            Guard(context, () =>
            {
                // A freed item handle crashed the client once (December 18): only the still hovered item is read.
                if (trackedEntity == 0 || context.Game.Hover.RefreshHoveredItem() is not { } hovered
                    || hovered.EntityHandle != trackedEntity)
                {
                    Forget();
                    return;
                }
                Rewrite(context, 0);
            });
        }
        context.Game.Lifecycle.Frame += Frame;
        context.TrackDisposable(new Unsubscribe(() => context.Game.Lifecycle.Frame -= Frame));
    }

    private static void Guard(IClientContext context, Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            Forget();
            if (Logged.Add("error " + e.GetType().Name)) context.Logger.Warn($"Synthesis ranges: {e}");
        }
    }

    private static void Forget()
    {
        trackedEntity = 0;
        trackedKey = "";
        refreshFrames = 0;
    }

    /// <summary>Tracks the item when it has synthesis implicits and asks the server for its ranks when needed.</summary>
    private static bool Track(IClientContext context, nint entity)
    {
        var implicits = context.Game.Inventory.GetItemMods(entity, ItemModKindMask.Implicit).ToArray();
        if (!implicits.Any(mod => mod.Id?.StartsWith("SynthesisImplicit", StringComparison.Ordinal) == true))
        {
            Forget();
            return false;
        }
        // The item is named by its implicits (the client's inventory ids are not the server's).
        string key = string.Join(';', implicits.Select(Entry).Order(StringComparer.Ordinal));
        trackedEntity = entity;
        trackedKey = key;
        // Text set later in the same rebuild may overwrite a line, so check again over the next few frames.
        refreshFrames = Math.Max(refreshFrames, 3);
        var now = DateTime.UtcNow;
        bool known = Answers.TryGetValue(key, out var answer);
        if ((!known || now - answer!.At > Fresh) && (!Asked.TryGetValue(key, out var asked) || now - asked > Fresh))
        {
            if (!known && Logged.Count < 64 && Logged.Add(key)) context.Logger.Info($"Synthesis ranges: asking for {key}.");
            Asked[key] = now;
            context.Game.Chat.SendLine($"{CurrencyCrafting.SynthesisRangesCommand} {key}");
        }
        return true;
    }

    /// <summary>Rewrites each stock range of the tracked item shown while Alt is held: in the tooltip popup and in the
    /// visible labels, which hold the separate Alt popup.</summary>
    private static void Rewrite(IClientContext context, nint popupHandle)
    {
        if (!context.Game.Input.IsKeyDown(Alt) || !Answers.TryGetValue(trackedKey, out var answer) || answer.Ranges.Count == 0)
            return;
        var controls = BalanceTooltips.VisibleLabels(context);
        if (popupHandle != 0 && context.Game.Ui.WrapControl(popupHandle) is { } popup)
        {
            var queue = new Queue<IUiControl>();
            queue.Enqueue(popup);
            for (int inspected = 0; queue.Count > 0 && inspected < 1024; inspected++)
            {
                var control = queue.Dequeue();
                controls.Add(control);
                foreach (var child in control.Children) queue.Enqueue(child);
            }
        }
        foreach (var control in controls)
        {
            string text = control.Text;
            if (text.Length == 0 || Written.Contains(text) || !Range.IsMatch(text)) continue;
            string rewritten = Range.Replace(text, match =>
                int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int min)
                && (match.Groups[2].Success
                    ? int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max)
                    : (max = min) == min)
                && answer.Ranges.TryGetValue((min, max), out var scaled)
                    ? scaled.Min == scaled.Max && !match.Groups[2].Success
                        ? string.Create(CultureInfo.InvariantCulture, $"({scaled.Min})")
                        : string.Create(CultureInfo.InvariantCulture, $"({scaled.Min}-{scaled.Max})")
                    : match.Value);
            if (rewritten == text) continue;
            if (Written.Count > 512) Written.Clear();
            Written.Add(rewritten);
            control.Text = rewritten;
            if (Logged.Count < 64 && Logged.Add("wrote " + trackedKey))
                context.Logger.Info($"Synthesis ranges: rewrote ranges for {trackedKey}.");
        }
    }

    private sealed class Unsubscribe(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }

    /// <summary><c>hash16:value,value</c>, or <c>hash16</c> alone when the client cannot read the values.</summary>
    private static string Entry(ItemModInfo mod)
    {
        try
        {
            if (mod.Values is { } values && values.Any())
                return string.Create(CultureInfo.InvariantCulture, $"{mod.Hash16}:{string.Join(',', values)}");
        }
        catch (Exception) { }
        return mod.Hash16.ToString(CultureInfo.InvariantCulture);
    }

    private static bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(CurrencyCrafting.SynthesisRangesPrefix, StringComparison.Ordinal))
            return false;
        var parts = text[CurrencyCrafting.SynthesisRangesPrefix.Length..].Split('|');
        if (parts.Length != 2) return true;
        var ranges = new Dictionary<(int, int), (int, int)>();
        foreach (var entry in parts[1].Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (entry.Split('>') is [var stock, var scaled] && Pair(stock) is { } from && Pair(scaled) is { } to)
                ranges[from] = to;
        if (Answers.Count > 256) Answers.Clear();
        Answers[parts[0]] = new Answer(DateTime.UtcNow, ranges);
        // The answer can arrive after the popup was shown: rewrite it over the next frames.
        if (parts[0] == trackedKey && ranges.Count > 0) refreshFrames = RefreshFrames;
        return true;
    }

    private static (int, int)? Pair(string text) =>
        text.Split('~') is [var a, var b]
        && int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int min)
        && int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max)
            ? (min, max) : null;
}
