using GameServer.Core.Protocol.Instance;

/// <summary>
/// Map stats the mod adds for its own loot tuning stay out of the map's modifier list (owner, December 30: the list showed
/// Ritual tribute +2000%, Ultimatum categories and the like). They ride on the map as content flags and join the map's
/// composed Atlas stats, which the server applies like the map's own modifiers but never lists (it lists only their item
/// quantity, item rarity and pack size, which no hidden stat uses). The visible map affixes, Risk's modifiers and the
/// chisels' scaled affixes stay listed.
/// </summary>
static class HiddenMapStats
{
    const string Prefix = "cb-hidden|";

    internal static void Register(IModContext mod) =>
        GameHooks.MapAtlas.Add(mod.Manifest.Id, (_, map, _, atlas) =>
        {
            foreach (var (stat, value) in Of(map.Mods))
                atlas[stat] = (int)Math.Clamp((long)atlas.GetValueOrDefault(stat) + value, int.MinValue, int.MaxValue);
        });

    /// <summary>The map with these amounts added to its hidden stats. Each source adds once per opening: its flags name it.</summary>
    internal static MapMods Add(MapMods mods, string source, IReadOnlyDictionary<uint, int> amounts) =>
        mods.WithContentFlags(amounts.Where(entry => entry.Value != 0).Select(entry => string.Create(
            System.Globalization.CultureInfo.InvariantCulture, $"{Prefix}{source}|{entry.Key}|{entry.Value}")));

    /// <summary>The map's hidden stats, summed over their sources.</summary>
    internal static Dictionary<uint, int> Of(MapMods mods)
    {
        var stats = new Dictionary<uint, int>();
        foreach (string flag in mods.ContentFlags)
        {
            if (!flag.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            var parts = flag.Split('|');
            if (parts.Length == 4
                && uint.TryParse(parts[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out uint stat)
                && int.TryParse(parts[3], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int value))
                stats[stat] = (int)Math.Clamp((long)stats.GetValueOrDefault(stat) + value, int.MinValue, int.MaxValue);
        }
        return stats;
    }

    /// <summary>A stat with its hidden amount, for the handlers that read the opening map before the area stats exist.</summary>
    internal static int Get(MapMods mods, uint stat) =>
        (int)Math.Clamp((long)mods.Get(stat) + Of(mods).GetValueOrDefault(stat), int.MinValue, int.MaxValue);

    /// <summary>The opening map's stats with the hidden ones added, to read (never to open the map with).</summary>
    internal static MapMods WithHidden(MapMods mods)
    {
        var hidden = Of(mods);
        if (hidden.Count == 0) return mods;
        var stats = mods.Stats.ToDictionary();
        foreach (var (stat, value) in hidden) stats[stat] = (int)Math.Clamp((long)stats.GetValueOrDefault(stat) + value, int.MinValue, int.MaxValue);
        return new MapMods(stats, mods.Quality) { ContentFlags = mods.ContentFlags, MapRarity = mods.MapRarity, Corrupted = mods.Corrupted };
    }
}
