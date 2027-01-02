using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Resizable Custom Balance windows (owner request, December 31): a window's layout at another scale. The game UI has no
/// scale property, so every window layout is registered once per step of <see cref="Percents"/>, with its locations and
/// sizes multiplied and, at the smallest and largest steps, its fonts one size down or up.
/// </summary>
internal static class CbUiScale
{
    /// <summary>Window sizes the resize grip snaps to, in percent of the designed size.</summary>
    internal static readonly int[] Percents = [70, 80, 90, 100, 110, 120, 130];

    internal const int Default = 100;

    private static readonly Regex Pair = new(@"^(\s*(location|size) = )(-?\d+), (-?\d+);",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex Font = new(@"^(\s*font = )(Fonts\.[A-Za-z]+);",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    // Only fonts the windows already use, so every step names a font the client is known to have.
    private static readonly Dictionary<string, string> Smaller = new()
    {
        [CbUi.TitleFont] = CbUi.HeadingFont,
        [CbUi.HeadingFont] = CbUi.TagFont,
        [CbUi.BodyFont] = CbUi.SmallFont,
    };

    private static readonly Dictionary<string, string> Larger = new()
    {
        [CbUi.TagFont] = CbUi.HeadingFont,
        [CbUi.HeadingFont] = CbUi.TitleFont,
        [CbUi.SmallFont] = CbUi.BodyFont,
    };

    /// <summary>Nearest step for a wanted size, within the smallest and largest steps.</summary>
    internal static int Snap(double percent)
    {
        int best = Default;
        foreach (int step in Percents)
            if (Math.Abs(step - percent) < Math.Abs(best - percent)) best = step;
        return best;
    }

    internal static bool Valid(int percent) => Array.IndexOf(Percents, percent) >= 0;

    /// <summary>The virtual file of a layout at a step: the designed path at 100 %, <c>Name.s80.ui</c> otherwise.</summary>
    internal static string PathAt(string path, int percent) =>
        percent == Default || !path.EndsWith(".ui", StringComparison.Ordinal)
            ? path : string.Create(CultureInfo.InvariantCulture, $"{path[..^3]}.s{percent}.ui");

    /// <summary>The layout text at a step.</summary>
    internal static string Apply(string layout, int percent)
    {
        if (percent == Default) return layout;
        string scaled = Pair.Replace(layout, match =>
        {
            bool size = match.Groups[2].Value == "size";
            return match.Groups[1].Value + Scale(match.Groups[3].Value, percent, size) + ", "
                + Scale(match.Groups[4].Value, percent, size) + ";";
        });
        var fonts = percent <= 80 ? Smaller : percent >= 120 ? Larger : null;
        return fonts is null ? scaled : Font.Replace(scaled, match =>
            match.Groups[1].Value + (fonts.TryGetValue(match.Groups[2].Value, out var font) ? font : match.Groups[2].Value) + ";");
    }

    private static string Scale(string number, int percent, bool size)
    {
        int value = int.Parse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        int scaled = (int)Math.Round(value * percent / 100.0, MidpointRounding.AwayFromZero);
        // A one-pixel rule stays visible.
        if (size && value > 0) scaled = Math.Max(1, scaled);
        return scaled.ToString(CultureInfo.InvariantCulture);
    }
}
