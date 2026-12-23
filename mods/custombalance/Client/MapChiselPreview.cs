using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

internal sealed class MapChiselPreview(IClientContext context) : IDisposable
{
    private static readonly Regex VariantText = new("^(.*?)\"(.*)\"(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Placeholder = new(@"\{(\d*)(?::(\+?)d)?\}", RegexOptions.CultureInvariant);
    private static readonly Regex Link = new(@"\[([^\]|]*)(?:\|([^\]]*))?\]", RegexOptions.CultureInvariant);
    private static readonly Regex LineTokens = new(@"[+-]?\d+(?:[.,]\d+)?|\s+|[^\s+\-\d]+|.", RegexOptions.CultureInvariant);
    private const string AltRange = @"(?:\s*\(\s*[+-]?\d+(?:[.,]\d+)?\s*[-\u2013\u2212]\s*[+-]?\d+(?:[.,]\d+)?\s*\))?";
    private static readonly Regex Number = new(@"[+-]?\d+(?:[.,]\d+)?" + AltRange, RegexOptions.CultureInvariant);
    private static readonly Regex NativeMarkup = new(@"<[^<>\r\n]+>\{|\}|\[(?:[^\]|]*\|)?(?<label>[^\]]+)\]",
        RegexOptions.CultureInvariant);
    private ItemTooltipContext? pendingTooltip;
    private List<(string Original, string Scaled)> pendingLines = [];
    private int refreshFrames;
    private readonly Dictionary<string, IDatRow?> mods = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Description> descriptions = new(StringComparer.Ordinal);
    private bool loadedDescriptions;

    internal static void Register(IClientContext context)
    {
        var preview = new MapChiselPreview(context);
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(preview.BuildTooltip, priority: 20));
        context.TrackDisposable(context.Game.Input.OnKey(key =>
        {
            if (!key.IsRepeat && key.VirtualKey is 0x12 or 0xA4 or 0xA5 && preview.pendingTooltip is not null)
                preview.refreshFrames = 4;
        }));
        context.Game.Lifecycle.Frame += preview.Refresh;
        context.TrackDisposable(preview);
    }

    private IReadOnlyList<TooltipSection> BuildTooltip(ItemTooltipContext tooltip)
    {
        pendingTooltip = null;
        refreshFrames = 0;
        if (!tooltip.Item.MetadataPath.StartsWith("Metadata/Items/Maps/", StringComparison.OrdinalIgnoreCase))
            return [];

        var inventory = context.Game.Inventory;
        int steps = 0;
        var kinds = new int[MapChiselScaling.ChiselKindNames.Length];
        var bonuses = new int[MapChiselScaling.ChiselKindNames.Length];
        foreach (var mod in inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Hidden))
        {
            if (mod.Values is not [var value] || mod.Hash16 != MapChiselScaling.PreviewHash) continue;
            int bonusOffset = MapChiselScaling.KindBonusMarker - value;
            if (bonusOffset > 0 && bonusOffset / MapChiselScaling.KindBonusStride < bonuses.Length)
            {
                bonuses[bonusOffset / MapChiselScaling.KindBonusStride] = bonusOffset % MapChiselScaling.KindBonusStride;
                continue;
            }
            if (value >= MapChiselScaling.PreviewMarker - MapChiselScaling.MaxChisels &&
                value < MapChiselScaling.PreviewMarker)
                steps = MapChiselScaling.PreviewMarker - value;
            int offset = MapChiselScaling.KindCountMarker - value;
            if (offset > 0 && offset / 1_000 < kinds.Length && offset % 1_000 is > 0 and var count)
                kinds[offset / 1_000] = count;
        }
        if (steps == 0) return [];
        // Each kind's line gives its bonus from the map's own affixes; the chat gives the whole bonus when the map opens.
        var countLines = new List<TooltipLine> { new($"Chisels: {steps} / {MapChiselScaling.MaxChisels}") };
        for (int kind = 0; kind < kinds.Length; kind++)
            if (kinds[kind] > 0)
                countLines.Add(new TooltipLine($"  {MapChiselScaling.ChiselKindNames[kind]}: {kinds[kind]}"
                    + (bonuses[kind] > 0 ? $" (+{bonuses[kind]}% {MapChiselScaling.ChiselKindBonuses[kind]})" : "")));
        IReadOnlyList<TooltipSection> chiselCount = [new TooltipSection(countLines)];
        if (!tooltip.Item.IsIdentified) return chiselCount;

        var dat = context.Game.DatTables;
        var values = new Dictionary<string, long>(StringComparer.Ordinal);
        var eligible = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mod in inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Explicit))
        {
            if (!mods.TryGetValue(mod.Id, out var definition))
                mods[mod.Id] = definition = dat.FindRowById("Mods", mod.Id);
            if (definition is null) continue;
            int valueIndex = 0;
            for (int slot = 1; slot <= 8 && valueIndex < mod.Values.Count; slot++)
            {
                if (definition.GetForeignRow($"StatsKey{slot}") is not ulong index || index > int.MaxValue) continue;
                int value = mod.Values[valueIndex++];
                if (dat.GetRow("Stats", (int)index) is not { } stat) continue;
                string id = stat.GetString("Id");
                if (id.Length == 0) continue;
                values[id] = values.GetValueOrDefault(id) + value;
                if (MapChiselScaling.IsEligible(id, stat.GetInt32("Semantics"), stat.GetBool("IsScalable")))
                    eligible.Add(id);
            }
        }

        var originalValues = new Dictionary<string, long>(values, StringComparer.Ordinal);
        var changed = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in eligible)
        {
            long scaled = MapChiselScaling.Scale(id, values[id], steps);
            if (scaled == values[id]) continue;
            values[id] = scaled;
            changed.Add(id);
        }
        if (changed.Count == 0) return chiselCount;

        LoadDescriptions();
        var projections = new List<(string Original, string Scaled)>();
        var rendered = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in changed)
        {
            if (!rendered.Add(id) || !descriptions.TryGetValue(id, out var description) ||
                Format(description, originalValues) is not { } original || Format(description, values) is not { } scaled)
                continue;

            foreach (string stat in description.Stats) rendered.Add(stat);
            projections.Add((original, scaled));
        }
        if (projections.Count > 0)
        {
            pendingTooltip = tooltip;
            pendingLines = projections;
            refreshFrames = 4;
            Apply(tooltip, projections);
        }
        return chiselCount;
    }

    public void Dispose() => context.Game.Lifecycle.Frame -= Refresh;

    private void Refresh(float _)
    {
        if (refreshFrames == 0 || pendingTooltip is not { } tooltip) return;
        refreshFrames--;
        if (context.Game.Hover.RefreshHoveredItem()?.EntityHandle == tooltip.Item.EntityHandle)
            Apply(tooltip, pendingLines);
    }

    private void Apply(ItemTooltipContext tooltip, List<(string Original, string Scaled)> lines)
    {
        var controls = GetTooltipControls(tooltip.PopupHandle);
        foreach (var (original, scaled) in lines)
            ReplaceLine(controls, original, scaled);
    }

    private List<IUiControl> GetTooltipControls(nint popupHandle)
    {
        if (popupHandle == 0 || context.Game.Ui.WrapControl(popupHandle) is not { } popup) return [];
        var controls = new List<IUiControl>();
        var handles = new HashSet<nint>();
        var pending = new Queue<IUiControl>();
        pending.Enqueue(popup);
        for (int inspected = 0; pending.Count > 0 && inspected < 128; inspected++)
        {
            var control = pending.Dequeue();
            if (control.NativeHandle != 0 && !handles.Add(control.NativeHandle)) continue;
            // Both normal and advanced labels are built together. Only one set is visible.
            if (control.ControlType == "Label" && control.Visible && control.Text.Length > 0) controls.Add(control);
            foreach (var child in control.Children) pending.Enqueue(child);
        }
        return controls;
    }

    private static void ReplaceLine(List<IUiControl> controls, string original, string scaled)
    {
        if (controls.Count == 0 || original == scaled) return;
        var basePattern = LinePattern(original, true);
        var scaledPattern = LinePattern(scaled, false);
        IUiControl? target = null;
        Match? originalMatch = null;
        string originalText = "";
        int[] positions = [];
        int scaledMatches = 0;
        foreach (var control in controls)
        {
            string nativeText = control.Text;
            var (visible, offsets) = VisibleText(nativeText);
            var matches = basePattern.Matches(visible);
            if (matches.Count > 1 || matches.Count == 1 && target is not null) return;
            if (matches.Count == 1)
            {
                target = control;
                originalMatch = matches[0];
                originalText = nativeText;
                positions = offsets;
            }
            scaledMatches += scaledPattern.Matches(visible).Count;
        }

        if (target is null || originalMatch is null || scaledMatches != 0) return;
        var before = Number.Matches(originalMatch.Value);
        var after = Number.Matches(scaled);
        if (before.Count == after.Count &&
            string.Equals(Number.Replace(originalMatch.Value, "#").Trim(), Number.Replace(scaled, "#").Trim(),
                StringComparison.OrdinalIgnoreCase))
        {
            // Keep the native color and link markup. Only replace the visible characters in each value.
            for (int i = before.Count - 1; i >= 0; i--)
            {
                int start = originalMatch.Index + before[i].Index;
                originalText = ReplaceVisible(originalText, positions, start, before[i].Length, after[i].Value);
            }
        }
        else
        {
            int indent = originalMatch.Groups["indent"].Length;
            originalText = ReplaceVisible(originalText, positions, originalMatch.Index + indent,
                originalMatch.Length - indent, scaled);
        }
        target.Text = originalText;
    }

    private static string ReplaceVisible(string text, int[] offsets, int start, int count, string replacement)
    {
        for (int i = start + count - 1; i >= start; i--)
            text = text.Remove(offsets[i], 1);
        return text.Insert(offsets[start], replacement);
    }

    private static (string Text, int[] Offsets) VisibleText(string native)
    {
        var text = new System.Text.StringBuilder(native.Length);
        var offsets = new List<int>(native.Length);
        int start = 0, depth = 0;
        foreach (Match token in NativeMarkup.Matches(native))
        {
            Append(start, token.Index);
            if (token.Groups["label"] is { Success: true } label)
                Append(label.Index, label.Index + label.Length);
            else if (token.Value[0] == '<')
                depth++;
            else if (depth > 0)
                depth--;
            else
                Append(token.Index, token.Index + 1);
            start = token.Index + token.Length;
        }
        Append(start, native.Length);
        return (text.ToString(), offsets.ToArray());

        void Append(int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                text.Append(native[i] == '\u2212' ? '-' : native[i]);
                offsets.Add(i);
            }
        }
    }

    private static Regex LinePattern(string text, bool advanced)
    {
        string pattern = string.Concat(LineTokens.Matches(text.Trim()).Select(token =>
        {
            string value = token.Value;
            if (char.IsWhiteSpace(value[0])) return @"\s+";
            string escaped = Regex.Escape(value);
            return advanced && (char.IsDigit(value[0]) || value.Length > 1 && char.IsDigit(value[1]))
                ? escaped + AltRange : escaped;
        }));
        return new Regex(@"(?m)^(?<indent>[ \t]*)" + pattern + @"(?=[ \t]*\r?$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private void LoadDescriptions()
    {
        if (loadedDescriptions) return;
        loadedDescriptions = true;
        foreach (string file in new[] { "map_stat_descriptions.txt", "stat_descriptions.txt" })
        {
            string? text = context.Game.Files.ReadAllText("Metadata/StatDescriptions/" + file);
            if (text is null) continue;
            string[] lines = text.Split('\n');
            for (int i = 0; i + 2 < lines.Length; i++)
            {
                if (lines[i].Trim() != "description") continue;
                var header = Words(lines[i + 1]);
                if (header.Length < 2 || !int.TryParse(header[0], out int stats) || stats != header.Length - 1 ||
                    !int.TryParse(lines[i + 2].Trim(), out int count) || count < 0 || count > lines.Length - i - 3)
                    continue;
                var variants = lines.Skip(i + 3).Take(count).Select(line => VariantText.Match(line.Trim()))
                    .Where(match => match.Success)
                    .Select(match => new Variant(Words(match.Groups[1].Value), match.Groups[2].Value,
                        Words(match.Groups[3].Value))).ToArray();
                var description = new Description(header[1..], variants);
                foreach (string stat in description.Stats)
                    descriptions.TryAdd(stat, description);
                i += count + 2;
            }
        }
    }

    private static string? Format(Description description, Dictionary<string, long> values)
    {
        if (description.Stats.Any(stat => !values.ContainsKey(stat))) return null;
        long[] raw = description.Stats.Select(stat => values[stat]).ToArray();
        foreach (var variant in description.Variants)
        {
            if (variant.Conditions.Length != raw.Length ||
                !variant.Conditions.Select((condition, index) => Matches(condition, raw[index])).All(match => match))
                continue;

            decimal[] display = raw.Select(value => (decimal)value).ToArray();
            for (int i = 0; i + 1 < variant.Handlers.Length; i++)
            {
                string handler = variant.Handlers[i];
                if (!int.TryParse(variant.Handlers[i + 1], out int argument) || argument < 1 || argument > display.Length)
                    continue;
                if (handler == "negate") display[argument - 1] = -display[argument - 1];
                else if (handler == "per_minute_to_per_second") display[argument - 1] /= 60;
                else return null;
                i++;
            }

            string text = Placeholder.Replace(variant.Text, match =>
            {
                int index = match.Groups[1].Length == 0 ? 0 : int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                if (index >= display.Length) return match.Value;
                string prefix = match.Groups[2].Value == "+" && display[index] >= 0 ? "+" : "";
                return prefix + display[index].ToString("0.##", CultureInfo.InvariantCulture);
            });
            return Link.Replace(text, match => match.Groups[2].Success ? match.Groups[2].Value : match.Groups[1].Value);
        }
        return null;
    }

    private static bool Matches(string condition, long value)
    {
        if (condition == "#") return true;
        if (condition == "!0") return value != 0;
        string[] range = condition.Split('|');
        if (range.Length == 2)
            return (range[0] == "#" || long.TryParse(range[0], out long min) && value >= min) &&
                (range[1] == "#" || long.TryParse(range[1], out long max) && value <= max);
        return long.TryParse(condition, out long exact) && exact == value;
    }

    private static string[] Words(string value) => value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private sealed record Description(string[] Stats, Variant[] Variants);
    private sealed record Variant(string[] Conditions, string Text, string[] Handlers);
}
