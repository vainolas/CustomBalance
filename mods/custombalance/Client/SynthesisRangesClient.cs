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

    private sealed record Answer(DateTime At, Dictionary<(int, int), (int Min, int Max)> Ranges);

    private static readonly Dictionary<(uint, uint), Answer> Answers = new();
    private static readonly Dictionary<(uint, uint), DateTime> Asked = new();
    private static readonly HashSet<string> Written = new(StringComparer.Ordinal);

    internal static void Register(IClientContext context)
    {
        context.TrackDisposable(context.Game.Chat.RegisterInterceptor(Receive));
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            if (!tooltip.IsAltHeld || tooltip.Item.InventoryId == 0) return [];
            var implicits = context.Game.Inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Implicit);
            if (!implicits.Any(mod => mod.Id.StartsWith("SynthesisImplicit", StringComparison.Ordinal))) return [];
            var key = (tooltip.Item.InventoryId, tooltip.Item.ItemId);
            var now = DateTime.UtcNow;
            bool known = Answers.TryGetValue(key, out var answer);
            if ((!known || now - answer!.At > Fresh) && (!Asked.TryGetValue(key, out var asked) || now - asked > Fresh))
            {
                Asked[key] = now;
                context.Game.Chat.SendLine(string.Create(CultureInfo.InvariantCulture,
                    $"{CurrencyCrafting.SynthesisRangesCommand} {key.InventoryId} {key.ItemId}"));
            }
            if (!known || answer!.Ranges.Count == 0 || context.Game.Ui.WrapControl(tooltip.PopupHandle) is not { } popup)
                return [];

            var controls = new Queue<IUiControl>();
            controls.Enqueue(popup);
            for (int inspected = 0; controls.Count > 0 && inspected < 128; inspected++)
            {
                var control = controls.Dequeue();
                string text = control.Text;
                if (text.Length > 0 && !Written.Contains(text) && Range.IsMatch(text))
                {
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
                    if (rewritten != text)
                    {
                        if (Written.Count > 512) Written.Clear();
                        Written.Add(rewritten);
                        control.Text = rewritten;
                    }
                }
                foreach (var child in control.Children) controls.Enqueue(child);
            }
            return [];
        }));
    }

    private static bool Receive(string sender, string text)
    {
        if (!string.IsNullOrEmpty(sender) || !text.StartsWith(CurrencyCrafting.SynthesisRangesPrefix, StringComparison.Ordinal))
            return false;
        var parts = text[CurrencyCrafting.SynthesisRangesPrefix.Length..].Split('|');
        if (parts.Length != 3 || !uint.TryParse(parts[0], out uint inventory) || !uint.TryParse(parts[1], out uint item))
            return true;
        var ranges = new Dictionary<(int, int), (int, int)>();
        foreach (var entry in parts[2].Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (entry.Split('>') is [var stock, var scaled] && Pair(stock) is { } from && Pair(scaled) is { } to)
                ranges[from] = to;
        if (Answers.Count > 256) Answers.Clear();
        Answers[(inventory, item)] = new Answer(DateTime.UtcNow, ranges);
        return true;
    }

    private static (int, int)? Pair(string text) =>
        text.Split('~') is [var a, var b]
        && int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int min)
        && int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max)
            ? (min, max) : null;
}
