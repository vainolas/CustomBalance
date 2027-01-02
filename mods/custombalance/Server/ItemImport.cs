#if !CUSTOMBALANCE_CLIENT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Reads an item written as text (December 19: Craft Item's import and /pob): Path of Building's form ("Rarity:",
/// name, base, "Key: value" lines, "Implicits: N", {tags} and {range:x}(min-max) values, {variant:n} lines) or the game's
/// Ctrl+C form ("Item Class:", sections between "--------", "(implicit)" lines). Each modifier line is worded back to
/// its stats through the stat descriptions (numbers turned into values by undoing the description's handlers), then the
/// item's modifiers are chosen so that their stats give those values: the base's pool, the ranked series I–V, then any
/// modifier. A unique is made from its catalog entry and given the values of its lines (a Timeless Jewel from its seed
/// and conqueror), so imported items keep their exact rolls.
/// </summary>
internal static class ItemImport
{
    internal sealed record Result(Item? Item, string Name, List<string> Unmatched, string? Error);

    sealed record Line(string Text, string Section, List<double> Numbers)
    {
        /// <summary>The affix name of the game's advanced copy header above the line ("Eternal Hardened Crystalising -
        /// Eternal"), when the text has one.</summary>
        public string? Header { get; init; }
    }

    // ---- Templates: a description variant's text with # for each value ----

    /// <param name="Literals">Per number of the text: the fixed number it shows ("20% chance …" for a value of 1), or NaN
    /// for a stat's placeholder.</param>
    sealed record Template(StatDescriptions.Description Description, StatDescriptions.Variant Variant, int[] Order,
        double[] Literals);

    static Dictionary<string, List<Template>>? templates;
    static readonly Regex Number = new(@"[+-]?\d+(?:\.\d+)?", RegexOptions.Compiled);
    static readonly Regex Placeholder = new(@"[+-]?\{(\d*)(?::[^}]*)?\}|[+-]?\d+(?:\.\d+)?", RegexOptions.Compiled);
    /// <summary>A stat the line words without a value (a flag, or a text with fixed numbers): any value fits.</summary>
    const int AnyValue = int.MinValue;
    const string MultiLine = "\u0001";
    /// <summary>Match's last pass: any value, kept as shown.</summary>
    const int Loose = int.MaxValue;

    static string Key(string text) =>
        Regex.Replace(Number.Replace(text, "#").ToLowerInvariant(), @"\s+", " ").Trim();

    static Dictionary<string, List<Template>> Templates()
    {
        if (templates is { } ready) return ready;
        var map = new Dictionary<string, List<Template>>(StringComparer.Ordinal);
        foreach (var description in StatDescriptions.Load().All)
            foreach (var variant in description.Variants)
                // A text over two lines is also one line: PoB writes Kurgal's Gaze's "… Arcane Surge on you per\n
                // Hypnotic Eye Jewel affecting you …" on one (December 30: the line was left out).
                foreach (string part in variant.Text.Replace("\\n", "\n").Split('\n') is { Length: > 1 } parts
                    ? (string[])[.. parts, string.Join(' ', parts)] : [variant.Text])
                {
                    // The order the placeholders appear in, as stat indexes ({} is the next one).
                    var order = new List<int>();
                    var literals = new List<double>();
                    int next = 0;
                    // A literal number in the text ("for 4 seconds") is -1: the line shows it, but it is no stat's value.
                    string text = Placeholder.Replace(part, m =>
                    {
                        if (!m.Value.Contains('{'))
                        {
                            order.Add(-1);
                            literals.Add(double.Parse(m.Value, CultureInfo.InvariantCulture));
                            return "#";
                        }
                        literals.Add(double.NaN);
                        int index = m.Groups[1].Value.Length > 0 ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : next;
                        next = index + 1;
                        order.Add(index);
                        return "#";
                    });
                    string key = Regex.Replace(text.ToLowerInvariant(), @"\s+", " ").Trim();
                    if (key.Length == 0 || key == "#") continue;
                    if (!map.TryGetValue(key, out var list)) map[key] = list = [];
                    list.Add(new(description, variant, [.. order], [.. literals]));
                }
        return templates = map;
    }

    /// <summary>The stat values a line means, one candidate per description that words it that way.</summary>
    static List<Dictionary<string, int>> Facts(Line line)
    {
        var result = new List<Dictionary<string, int>>();
        // An Eldritch implicit's "While a Unique Enemy is in your Presence, …": the line's own text, plus its flag stat.
        string text = line.Text;
        string? presence = null;
        foreach (var (prefix, stat) in Presence)
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { text = text[prefix.Length..]; presence = stat; break; }
        if (!Templates().TryGetValue(Key(text), out var list)) return result;
        foreach (var template in list)
        {
            if (template.Order.Length != line.Numbers.Count) continue;
            // A text with a fixed number is one value's wording: "40% chance to Summon an additional Skeleton" is
            // never the "20% chance …" variant.
            bool literalsMatch = true;
            for (int i = 0; i < template.Literals.Length; i++)
                if (!double.IsNaN(template.Literals[i]) && Math.Abs(Math.Abs(template.Literals[i]) - Math.Abs(line.Numbers[i])) > 1e-6)
                    literalsMatch = false;
            if (!literalsMatch) continue;
            var facts = new Dictionary<string, int>(StringComparer.Ordinal);
            bool shownExactly = true;
            for (int i = 0; i < template.Order.Length; i++)
            {
                int stat = template.Order[i];
                if (stat < 0 || stat >= template.Description.Stats.Count) continue;
                double value = Undo(template.Variant, stat, line.Numbers[i]);
                // A stat shown doubled (or times twenty) only ever shows multiples: "9% increased Mana Reservation
                // Efficiency" is never mana_reservation_efficiency_-2%_per_1 at -4.5, rounded to the 8% mod.
                if (Multiplied(template.Variant, stat) && Math.Abs(value - Math.Round(value)) > 1e-6) shownExactly = false;
                facts[template.Description.Stats[stat]] = (int)Math.Round(value);
            }
            if (!shownExactly) continue;
            // A description over several stats that this line words only partly: its other stats, when their condition
            // is one value, take it ("1" for a flag stat).
            for (int s = 0; s < template.Description.Stats.Count; s++)
                if (!facts.ContainsKey(template.Description.Stats[s]) && s < template.Variant.Conditions.Count
                    && int.TryParse(template.Variant.Conditions[s], out int fixedValue))
                    facts[template.Description.Stats[s]] = fixedValue;
                else if (!facts.ContainsKey(template.Description.Stats[s])) facts[template.Description.Stats[s]] = AnyValue;
            // One line of a text over several lines: the other lines word the same stats, and the same pick covers them.
            if (template.Variant.Text.Replace("\\n", "\n").Contains('\n')) facts[MultiLine] = 1;
            if (presence is not null) facts[presence] = 1;
            result.Add(facts);
        }
        return result;
    }

    /// <summary>The client's wording of an Eldritch implicit that needs a boss nearby (ClientStrings), and its flag stat:
    /// a line without the prefix is never that mod, and a line with it only that mod.</summary>
    internal static readonly (string Prefix, string Stat)[] Presence =
    [
        ("While a Unique Enemy is in your Presence, ", "local_influence_mod_requires_unique_monster_presence"),
        ("While a Pinnacle Atlas Boss is in your Presence, ", "local_influence_mod_requires_celestial_boss_presence"),
    ];

    /// <summary>Whether the description shows this stat multiplied by a whole number, so only multiples of it.</summary>
    static bool Multiplied(StatDescriptions.Variant variant, int index) =>
        variant.Handlers.Any(h => h.Item2 - 1 == index && h.Item1 is "double" or "negate_and_double" or "times_twenty");

    /// <summary>The stat value behind a shown number: the description's handlers undone, last first.</summary>
    static double Undo(StatDescriptions.Variant variant, int index, double shown)
    {
        double v = shown;
        foreach (var (name, stat) in variant.Handlers.Reverse())
        {
            if (stat - 1 != index) continue;
            v = name switch
            {
                "negate" => -v,
                "negate_and_double" => -v / 2,
                "double" => v / 2,
                "divide_by_one_hundred" or "divide_by_one_hundred_2dp" or "divide_by_one_hundred_2dp_if_required" => v * 100,
                "divide_by_ten_0dp" or "divide_by_ten_1dp" or "divide_by_ten_1dp_if_required" => v * 10,
                "per_minute_to_per_second" or "per_minute_to_per_second_0dp" or "per_minute_to_per_second_1dp"
                    or "per_minute_to_per_second_2dp" or "per_minute_to_per_second_2dp_if_required" => v * 60,
                "milliseconds_to_seconds" or "milliseconds_to_seconds_0dp" or "milliseconds_to_seconds_1dp"
                    or "milliseconds_to_seconds_2dp" or "milliseconds_to_seconds_2dp_if_required" => v * 1000,
                "locations_to_metres" => v * 10,
                "divide_by_two_0dp" => v * 2,
                "divide_by_three" => v * 3,
                "divide_by_five" => v * 5,
                "divide_by_six" => v * 6,
                "divide_by_twelve" => v * 12,
                "divide_by_fifteen_0dp" => v * 15,
                "times_twenty" => v / 20,
                "times_one_point_five" => v / 1.5,
                "plus_two_hundred" => v - 200,
                "multiplicative_damage_modifier" => v - 100,
                "30%_of_value" => v / 0.3,
                "60%_of_value" => v / 0.6,
                "divide_by_one_thousand" => v * 1000,
                "deciseconds_to_seconds" => v * 10,
                "divide_by_twenty" => v * 20,
                "divide_by_four" => v * 4,
                "divide_by_one_hundred_and_negate" => -v * 100,
                "permyriad_per_minute_to_%_per_second" => v * 6000,
                "divide_by_twenty_then_double_0dp" => v * 10,
                _ => v,
            };
        }
        return v;
    }

    // ---- Parsing the text ----

    static readonly string[] Influences = ["Shaper", "Elder", "Crusader", "Redeemer", "Hunter", "Warlord"];

    internal static Result Parse(Player player, string text) => Parse(Game.ItemsFor(player), Game.RollsFor(player),
        Game.UniquesFor(player), text);

    internal static Result Parse(ItemCatalog items, ItemRolls rolls, UniqueCatalog uniques, string text)
    {
        var raw = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).ToList();
        while (raw.Count > 0 && raw[0].Length == 0) raw.RemoveAt(0);
        if (raw.Count < 2) return new(null, "", [], "No item text.");
        bool game = raw.Any(l => l.StartsWith("Item Class:", StringComparison.Ordinal)) || raw.Contains("--------");

        string rarity = "normal";
        int itemLevel = 84, quality = 0, implicitCount = -1, selectedVariant = -1;
        string? sockets = null;
        var states = new List<string>();
        var header = new List<string>();
        var lines = new List<Line>();
        var ranks = new Dictionary<string, string>(StringComparer.Ordinal);
        int index = 0;
        string? affixName = null, affixSection = null;
        bool flavour = false;
        foreach (string l in raw)
        {
            if (l == "--------") { affixName = affixSection = null; flavour = false; }
            // A unique's flavour text: a block that opens with a quote, up to the next separator.
            if (game && lines.Count > 0 && l.StartsWith('"') && raw.IndexOf(l) is int at && at > 0 && raw[at - 1] == "--------")
                flavour = true;
            if (flavour) continue;
            if (l.StartsWith("Item Class:", StringComparison.Ordinal)) continue;
            if (l.StartsWith("Rarity:", StringComparison.Ordinal)) { rarity = l[7..].Trim().ToLowerInvariant(); continue; }
            if (header.Count < (rarity is "normal" or "magic" ? 1 : 2) && l.Length > 0 && l != "--------"
                && !l.Contains(':') && lines.Count == 0) { header.Add(l); continue; }
            if (l.Length == 0 || l == "--------" || l.EndsWith(':') || l.StartsWith("Place into an allocated", StringComparison.Ordinal)
                || l.StartsWith("Right click to remove", StringComparison.Ordinal)) continue;
            if (l.StartsWith("Item Level:", StringComparison.Ordinal)) { int.TryParse(l[11..].Trim(), out itemLevel); continue; }
            if (l.StartsWith("Quality", StringComparison.Ordinal) && l.Contains(':'))
            {
                var q = Number.Match(l);
                if (q.Success) quality = (int)Math.Abs(double.Parse(q.Value, CultureInfo.InvariantCulture));
                continue;
            }
            if (l.StartsWith("Sockets:", StringComparison.Ordinal)) { sockets = l[8..].Trim(); continue; }
            if (l.StartsWith("Implicits:", StringComparison.Ordinal)) { int.TryParse(l[10..].Trim(), out implicitCount); continue; }
            if (l.StartsWith("Selected Variant:", StringComparison.Ordinal)) { int.TryParse(l[17..].Trim(), out selectedVariant); continue; }
            if (l.StartsWith("Prefix:", StringComparison.Ordinal) || l.StartsWith("Suffix:", StringComparison.Ordinal))
            {
                // PoB names the Mods.dat Id of a crafted item's affix: "Prefix: {range:0.5}IncreasedLife7".
                string id = Regex.Replace(l[7..], @"\{[^}]*\}", "").Trim();
                if (id.Length > 0 && id != "None") ranks[id] = id;
                continue;
            }
            if (l is "Corrupted") { states.Add("corrupted"); continue; }
            if (l is "Mirrored") { states.Add("mirrored"); continue; }
            if (l is "Synthesised Item") { states.Add("synthesised"); continue; }
            if (l.EndsWith(" Item", StringComparison.Ordinal) && Influences.Contains(l[..^5])) { states.Add(l[..^5].ToLowerInvariant()); continue; }
            // "Abyss": an Abyss Jewel's class line in the game's copy, not a modifier.
            if (l is "Unidentified" or "Split" or "Fractured Item" or "Searing Exarch Item" or "Eater of Worlds Item" or "Abyss") continue;
            // Other "Key: value" lines; a mod's line with a colon ("Left ring slot: +250 to maximum Mana (implicit)") is
            // looked up without its suffix.
            if (Regex.IsMatch(l, @"^[A-Za-z][A-Za-z ]*: ") && !l.Contains('{') && !l.StartsWith(ClusterGrant, StringComparison.OrdinalIgnoreCase)
                && !Templates().ContainsKey(Key(Bare(l)))) continue;
            // {variant:1,2}: only the selected variant's lines.
            var variant = Regex.Match(l, @"\{variant:([\d,]+)\}");
            if (variant.Success && selectedVariant > 0
                && !variant.Groups[1].Value.Split(',').Contains(selectedVariant.ToString(CultureInfo.InvariantCulture))) { index++; continue; }
            if (l.StartsWith("Foil Unique", StringComparison.Ordinal)) continue; // a cosmetic foil
            // PoB writes an enchantment as a {crafted} line among the implicits (an anoint, a flask or cluster enchant).
            bool pobImplicit = !game && implicitCount >= 0 && index < implicitCount;
            string section = l.Contains("{enchant}") || l.EndsWith("(enchant)") || pobImplicit && l.Contains("{crafted}") ? "enchant"
                : l.EndsWith("(implicit)") || (!game && implicitCount >= 0 && index < implicitCount) ? "implicit"
                : "explicit";
            index++;
            if (l.StartsWith('{') && l.Contains("Modifier"))
            {
                // Ctrl+Alt+C header: { Prefix Modifier "Name" (Tier: 4) — tags }. Its name picks the affix of the lines below.
                var named = Regex.Match(l, "Modifier \"([^\"]+)\"");
                affixName = named.Success ? named.Groups[1].Value : null;
                // "{ Implicit Modifier …", "{ Corruption Implicit Modifier …": the advanced copy writes no "(implicit)".
                affixSection = l.Contains("Implicit Modifier") ? "implicit" : l.Contains("Enchant") ? "enchant" : "explicit";
                continue;
            }
            // The advanced copy's reminder text under a line: "(Your hits can't be Evaded. Never deal Critical Strikes)".
            if (affixSection is not null && l.StartsWith('(') && l.EndsWith(')')) { index--; continue; }
            if (affixSection is not null && section != "enchant") section = affixSection;
            // "Resolute Technique — Unscalable Value": the advanced copy's note after the line.
            string clean = CurrentWording(Bare(l));
            var numbers = Number.Matches(clean).Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
            lines.Add(new(clean, section, numbers) { Header = affixName });
        }
        if (header.Count == 0) return new(null, "", [], "No item name.");
        // "100% increased Explicit Modifier magnitudes" (Focused Amulet): the item shows its explicit values scaled, its
        // modifiers hold them unscaled.
        double magnitude = 1 + lines.Where(l => l.Section != "explicit")
            .Select(l => Regex.Match(l.Text, @"^(\d+)% (increased|reduced) Explicit Modifier magnitudes$", RegexOptions.IgnoreCase))
            .Where(m => m.Success).Sum(m => (m.Groups[2].Value == "reduced" ? -1 : 1) * double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)) / 100;
        if (magnitude > 0 && Math.Abs(magnitude - 1) > 0.001)
            lines = [.. lines.Select(l => l.Section != "explicit" ? l
                : l with { Numbers = [.. l.Numbers.Select(n => Math.Round(n / magnitude, n == Math.Floor(n) ? 0 : 2))] })];
        string name = header[0];
        string baseLine = header.Count > 1 ? header[1] : header[0];

        if (rarity == "unique" || rarity == "relic")
            return Unique(items, uniques, name, baseLine, lines, itemLevel, quality, sockets, states);
        if (Base(items, baseLine) is not { } type) return new(null, name, [], $"Unknown base: {baseLine}.");
        return Rare(items, rolls, type, name, rarity, lines, itemLevel, quality, sockets, states);
    }

    /// <summary>"{range:0.5}+(60-80) to Life" → "+70 to Life"; other {tags} removed.</summary>
    /// <summary>A line as its stat description words it: values resolved, without the advanced copy's "— Unscalable
    /// Value" note or a "(implicit)" / "(crafted)" … suffix.</summary>
    static string Bare(string line) => Regex.Replace(Regex.Replace(Resolve(line), @"\s+\p{Pd}+\s+Unscalable Value$", ""),
        @"\s*\((implicit|crafted|fractured|enchant|scourge)\)$", "");

    static string Resolve(string line)
    {
        double range = 1;
        var r = Regex.Match(line, @"\{range:([\d.]+)\}");
        if (r.Success) range = double.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture);
        string text = Regex.Replace(line, @"\{[^}]*\}", "");
        // The game's advanced copy (Ctrl+Alt+C) writes the rolled value with its tier's range after it: "728(562-770)".
        // The value is the roll; the range is dropped (read as PoB's "(min-max)", it was glued on: 728770).
        text = Regex.Replace(text, @"(?<=\d)\(-?[\d.]+(?:-(-?[\d.]+))?\)", ""); // "-2(1)": the unscaled value
        return Regex.Replace(text, @"\((-?[\d.]+)-(-?[\d.]+)\)", m =>
        {
            double lo = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), hi = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            double v = lo + (hi - lo) * range;
            bool whole = !m.Groups[1].Value.Contains('.') && !m.Groups[2].Value.Contains('.');
            return whole ? Math.Floor(v + 0.0001).ToString(CultureInfo.InvariantCulture) : Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);
        }).Trim();
    }

    /// <summary>The base a name line names: exact, else the longest base name inside it (a magic item's affixes).</summary>
    static ItemCatalog.BaseType? Base(ItemCatalog items, string line)
    {
        var craftable = items.All.Where(t => ItemCrafter.Craftable(items, t) && t.Name.Length > 0).ToList();
        // Any named base after the craftable ones (a tincture, a new base the crafter does not list).
        foreach (var list in new[] { craftable, items.All.Where(t => t.Name.Length > 0 && !t.Id.Contains("/Microtransactions/", StringComparison.Ordinal)).ToList() })
        {
            var found = list.FirstOrDefault(t => t.Name.Equals(line, StringComparison.OrdinalIgnoreCase))
                ?? list.Where(t => line.Contains(t.Name, StringComparison.OrdinalIgnoreCase)).MaxBy(t => t.Name.Length);
            if (found is not null) return found;
        }
        return null;
    }

    // ---- Choosing the modifiers ----

    /// <summary>
    /// Mods whose stats give the lines' values, in the candidates' order: each pick covers the most lines it can (hybrid
    /// mods first), with every one of its worded stats inside its range. Returns the picks and the unmatched lines.
    /// </summary>
    static (List<(ModCatalog.Mod Mod, int[] Values)> Picks, List<Line> Left) Match(List<Line> lines,
        IEnumerable<ModCatalog.Mod> candidates, Func<ModCatalog.Mod, int, (int Min, int Max)>? range = null,
        Func<ModCatalog.Mod, int>? penalty = null)
    {
        // Values inside a tier's range first, so 38 Strength is the tier of 38-42, not the one of 33-37 clamped;
        // then one off (a rounded divided value) for what is left.
        var list = candidates.Distinct().ToList();
        var (picks, left) = Match(lines, list, range, 0, penalty);
        if (left.Count == 0) return (picks, left);
        var (more, still) = Match(left, list.Where(m => picks.All(p => p.Mod.Id != m.Id)), range, 1, penalty);
        if (still.Count == 0) return ([.. picks, .. more], still);
        // Last: a value no roll range gives (a boosted or a corrupted item): the mod with that stat, at the value shown.
        var (loose, rest) = Match(still, list.Where(m => picks.Concat(more).All(p => p.Mod.Id != m.Id)), range, Loose, penalty);
        return ([.. picks, .. more, .. loose], rest);
    }

    static (List<(ModCatalog.Mod Mod, int[] Values)> Picks, List<Line> Left) Match(List<Line> lines,
        IEnumerable<ModCatalog.Mod> candidates, Func<ModCatalog.Mod, int, (int Min, int Max)>? range, int slack,
        Func<ModCatalog.Mod, int>? penalty = null)
    {
        var facts = lines.Select(Facts).ToList();
        // A line that is only a shared part of several multi-line texts ("Passage") supports a pick, never makes one.
        var weak = lines.Select((l, i) => l.Numbers.Count == 0 && facts[i].All(f => f.ContainsKey(MultiLine))
            && facts[i].Select(f => string.Join(',', f.Keys.Order(StringComparer.Ordinal))).Distinct().Count() > 1).ToList();
        var picks = new List<(ModCatalog.Mod, int[])>();
        var covered = new bool[lines.Count];
        var stats = Program.Stats;
        var list = candidates.Distinct().ToList();
        while (true)
        {
            (ModCatalog.Mod Mod, int[] Values, List<int> Lines, int Penalty)? best = null;
            foreach (var mod in list)
            {
                if (mod.Stats.Count == 0 || picks.Any(p => p.Item1.Id == mod.Id)) continue;
                var used = new List<int>();
                var values = new int[mod.Stats.Count];
                bool ok = true, any = false;
                for (int s = 0; s < mod.Stats.Count && ok; s++)
                {
                    string name = stats.Name(mod.Stats[s].Id);
                    var (min, max) = range?.Invoke(mod, s) ?? (Math.Min(mod.Stats[s].Min, mod.Stats[s].Max), Math.Max(mod.Stats[s].Min, mod.Stats[s].Max));
                    int found = -1;
                    // Lines that make a pick first, then the shared fragments.
                    foreach (int l in Enumerable.Range(0, lines.Count).OrderBy(i => weak[i]))
                    {
                        if (found >= 0) break;
                        if (covered[l] && !used.Contains(l)) continue;
                        foreach (var candidate in facts[l])
                            if (!Presence.Any(p => candidate.ContainsKey(p.Stat) && !mod.Stats.Any(x => stats.Name(x.Id) == p.Stat))
                                && candidate.TryGetValue(name, out int v) && (v == AnyValue || slack >= Loose || v >= min - slack && v <= max + slack))
                            {
                                values[s] = v == AnyValue ? max : slack >= Loose ? v : Math.Clamp(v, min, max);
                                found = l;
                                break;
                            }
                    }
                    if (found >= 0)
                    {
                        if (!weak[found]) any = true;
                        if (!used.Contains(found)) used.Add(found);
                        // The other lines of the same text: they show this value too.
                        for (int l = 0; l < lines.Count; l++)
                            if (l != found && !covered[l] && !used.Contains(l) && facts[l].Any(f => f.ContainsKey(MultiLine)
                                && f.TryGetValue(name, out int w) && (w == AnyValue || w == values[s])))
                                used.Add(l);
                    }
                    else if ((Worded(name) || Presence.Any(p => p.Stat == name)) && !(min == 0 && max == 0)
                        && !name.StartsWith("dummy_stat", StringComparison.Ordinal))
                        ok = false; // a shown stat with no line: not this mod
                    else values[s] = max;
                }
                if (!ok || !any) continue;
                // Among mods covering as many lines, the one whose stats fit the base: a body armour's "increased Attack
                // Speed" is the global stat, never a weapon's local one worded the same.
                int cost = penalty?.Invoke(mod) ?? 0;
                if (best is null || used.Count > best.Value.Lines.Count
                    || used.Count == best.Value.Lines.Count && cost < best.Value.Penalty) best = (mod, values, used, cost);
            }
            if (best is not { } pick) break;
            picks.Add((pick.Mod, pick.Values));
            foreach (int l in pick.Lines) covered[l] = true;
            if (covered.All(c => c)) break;
        }
        return (picks, [.. lines.Where((_, i) => !covered[i])]);
    }

    static readonly Dictionary<string, bool> worded = new(StringComparer.Ordinal);
    static bool Worded(string stat)
    {
        lock (worded)
        {
            if (worded.TryGetValue(stat, out bool known)) return known;
            return worded[stat] = Templates().Values.Any(list => list.Any(t => t.Description.Stats.Contains(stat)));
        }
    }

    static Result Rare(ItemCatalog items, ItemRolls rolls, ItemCatalog.BaseType type, string name, string rarity,
        List<Line> lines, int itemLevel, int quality, string? sockets, List<string> states)
    {
        if (type.Id.Contains("/Tinctures/", StringComparison.Ordinal))
            return Tincture(items, type, name, rarity, lines, itemLevel, quality, states);
        var influence = ItemInfluence.None;
        for (int i = 0; i < Influences.Length; i++)
            if (states.Contains(Influences[i].ToLowerInvariant())) influence |= (ItemInfluence)(1 << i);
        // Implicits: the base's, then any implicit-like mod (corruption, Eldritch, synthesis …).
        var pool = rolls.Pool(type, 100, influence);
        var fits = Fits(type, pool.Select(p => p.Mod));
        var implicitLines = lines.Where(l => l.Section == "implicit").ToList();
        var (implicitPicks, implicitLeft) = Match(implicitLines, (type.Implicits ?? [])
            .Concat(OtherMods(items).TakeWhile(m => m.Id.StartsWith("CustomBalance", StringComparison.Ordinal)))
            .Concat(items.Mods.All.Where(m => m.GenerationType is not (1 or 2) && m.Domain == type.ModDomain))
            .Concat(OtherMods(items)), penalty: fits);
        var enchantLines = lines.Where(l => l.Section == "enchant").ToList();
        var clusterMods = type.Cluster is { } cluster ? Cluster(cluster, enchantLines) : [];
        var (enchantPicks, enchantLeft) = Enchants(items, enchantLines);
        // Affixes: the base's pool at this item level, the ranked series, the bench, then any affix of the domain.
        var candidates = pool.Select(p => p.Mod).ToList();
        if (CurrencyCrafting.RankedPool is { } ranked)
            for (int rank = 1; rank <= 5; rank++) candidates.AddRange(ranked(pool, items.Mods, rank, 100, type.Tags).Select(p => p.Mod));
        candidates.AddRange(Program.Bench.All.Select(r => r.Mod).OfType<ModCatalog.Mod>());
        candidates.AddRange(items.Mods.All.Where(m => m.GenerationType is 1 or 2 && m.Domain == type.ModDomain));
        candidates.AddRange(items.Mods.All.Where(m => m.GenerationType is 1 or 2));
        var explicitLines = lines.Where(l => l.Section == "explicit").ToList();
        var aliased = Aliased(items, explicitLines);
        // The game's advanced copy names each affix: the lines under a name match the mods of that name first, so two
        // separate "Adds … Damage" affixes never become one hybrid.
        var namedPicks = new List<(ModCatalog.Mod Mod, int[] Values)>();
        var unnamed = new List<Line>();
        foreach (var group in explicitLines.GroupBy(l => l.Header))
        {
            if (group.Key is not { Length: > 0 } header) { unnamed.AddRange(group); continue; }
            var (picks, left) = Match([.. group], candidates.Where(m => string.Equals(m.Name, header, StringComparison.OrdinalIgnoreCase)), penalty: fits);
            namedPicks.AddRange(picks);
            unnamed.AddRange(left);
        }
        var (affixPicks, affixLeft) = Match(unnamed, candidates.Where(m => namedPicks.All(n => n.Mod.Id != m.Id)), penalty: fits);
        affixPicks = [.. aliased, .. namedPicks, .. affixPicks];
        // Lines no affix words (an unusual explicit: a Foulborn or league mod): any mod that does.
        if (affixLeft.Count > 0)
        {
            var (otherPicks, otherLeft) = Match(affixLeft, items.Mods.All.Where(m => m.GenerationType is not (1 or 2) && m.DefaultSection != ModSection.Enchant), penalty: fits);
            affixPicks = [.. affixPicks, .. otherPicks];
            affixLeft = otherLeft;
        }

        var mods = new JsonArray();
        void Add(IEnumerable<(ModCatalog.Mod Mod, int[] Values)> picks, string section)
        {
            foreach (var (mod, values) in picks)
                mods.Add(new JsonObject { ["id"] = mod.Id, ["section"] = section, ["values"] = new JsonArray([.. values.Select(v => JsonValue.Create(v))]) });
        }
        Add(clusterMods, "enchant");
        Add(enchantPicks, "enchant");
        Add(implicitPicks, "implicit");
        Add(affixPicks.OrderBy(p => p.Mod.GenerationType), "explicit");
        var spec = new JsonObject
        {
            ["base"] = type.Id,
            ["rarity"] = rarity is "magic" or "rare" ? rarity : affixPicks.Count == 0 ? "normal" : "rare",
            ["itemLevel"] = Math.Clamp(itemLevel, 1, 100),
            ["quality"] = Math.Clamp(quality, 0, 30),
            ["identified"] = true,
            ["states"] = new JsonArray([.. states.Distinct().Select(s => JsonValue.Create(s))]),
            ["mods"] = mods,
        };
        if (sockets is not null && Sockets(sockets) is { } words) spec["sockets"] = words;
        var item = ItemCrafter.Build(items, rolls, spec.ToJsonString(), itemLevel, Random.Shared, out string? error);
        var unmatched = implicitLeft.Concat(enchantLeft).Concat(affixLeft).Select(l => l.Text).ToList();
        return item is null ? new(null, name, unmatched, error ?? "Could not build the item.") : new(item, name, unmatched, null);
    }

    /// <summary>PoB keeps some lines in an older wording than this client's: rewritten to the client's words before
    /// matching (December 30: Bubonic Trail's "(16-24)% increased Reservation Efficiency while affected by a Unique
    /// Abyss Jewel" is "… Reservation Efficiency of Skills while …" here, and the line was left out).</summary>
    static readonly (Regex Old, string Current)[] Wordings =
    [
        (new(@"\bReservation Efficiency while affected by\b", RegexOptions.IgnoreCase), "Reservation Efficiency of Skills while affected by"),
        // The Dark Seer, Kalandra's Touch, Intuitive Leap (owner's aura bot, December 30).
        (new(@"^Blind does not affect your Chance to Hit$", RegexOptions.IgnoreCase), "Unaffected by Blind"),
        (new(@"^Reflects your other Ring$", RegexOptions.IgnoreCase), "Reflects opposite Ring"),
        (new(@"^Passives in Radius can be Allocated\b", RegexOptions.IgnoreCase), "Passive Skills in Radius can be Allocated"),
        // The Dark Seer's "+2 to maximum Mana per Level" (client: "+2 Maximum Mana per Level").
        (new(@"^([+-]?\d+) to maximum (Life|Mana|Energy Shield) per Level$", RegexOptions.IgnoreCase), "$1 Maximum $2 per Level"),
        // PoB reads "+150 to mana" (a hand-written line, owner's Mana Guardian ring) as maximum Mana.
        (new(@"^([+-]?\d+) to Mana$", RegexOptions.IgnoreCase), "$1 to maximum Mana"),
        // Shavronne's Wrappings and the other ES bypass lines: "Chaos Damage taken does not bypass …" here (owner, December 31).
        (new(@"^((?:\d+% of )?)Chaos Damage does not bypass Energy Shield", RegexOptions.IgnoreCase), "$1Chaos Damage taken does not bypass Energy Shield"),
    ];

    /// <summary>Rewordings that compute a number: Foulborn Choir of the Storm's "Mana is increased by 25% of Overcapped
    /// Lightning Resistance" is the client's "1% per 4% …" (the stat holds the 4).</summary>
    static readonly (Regex Old, MatchEvaluator Current)[] Computed =
    [
        (new(@"^Mana is increased by (\d+)% of Overcapped Lightning Resistance$", RegexOptions.IgnoreCase), m =>
            int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) is var pct and > 0 and not 50 and not 100 && 100 % pct == 0
                ? $"Mana is increased by 1% per {100 / pct}% Overcapped Lightning Resistance" : m.Value),
    ];

    static string CurrentWording(string line)
    {
        foreach (var (old, current) in Wordings) line = old.Replace(line, current);
        foreach (var (old, current) in Computed) line = old.Replace(line, current);
        return line;
    }

    /// <summary>Lines whose stat has no entry in the server's stat descriptions (the client words them itself): the mod they are.</summary>
    static readonly (Regex Line, string Mod)[] Aliases =
    [
        (new(@"^(\d+)% of Hit Damage from you and your Minions cannot be Reflected$", RegexOptions.IgnoreCase), "DamageCannotBeReflectedPercentEssence1"),
    ];

    /// <summary>The aliased lines' mods (values from the line), taking those lines out.</summary>
    static List<(ModCatalog.Mod Mod, int[] Values)> Aliased(ItemCatalog items, List<Line> lines)
    {
        var picks = new List<(ModCatalog.Mod, int[])>();
        foreach (var line in lines.ToList())
            foreach (var (regex, id) in Aliases)
                if (regex.Match(line.Text) is { Success: true } m && items.Mods.ById(id) is { } mod)
                {
                    int v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    picks.Add((mod, [.. mod.Stats.Select((s, i) => i == 0 ? v : s.Max)]));
                    lines.Remove(line);
                    break;
                }
        return picks;
    }

    static readonly Regex Anoint = new(@"^Allocates (.+)$", RegexOptions.Compiled);
    static Dictionary<string, int>? notables;

    /// <summary>Enchantment lines: anoints ("Allocates Charisma": the passive's graph id), enchantment mods, then any
    /// mod that is no affix (a Heist or league enchantment).</summary>
    static (List<(ModCatalog.Mod Mod, int[] Values)> Picks, List<Line> Left) Enchants(ItemCatalog items, List<Line> lines)
    {
        var picks = new List<(ModCatalog.Mod, int[])>();
        var rest = new List<Line>();
        int anoints = 0;
        foreach (var line in lines)
        {
            if (Anoint.Match(line.Text) is { Success: true } a && NotableGraphId(a.Groups[1].Value) is int graph
                && items.Mods.ById(anoints == 0 ? "GrantedPassive" : $"GrantedPassive{anoints + 1}") is { } mod)
            {
                picks.Add((mod, [.. mod.Stats.Select((s, i) => i == 0 ? graph : s.Max)]));
                anoints++;
            }
            else rest.Add(line);
        }
        var (enchants, left) = Match(rest, items.Mods.All.Where(m => m.DefaultSection == ModSection.Enchant));
        var (others, still) = Match(left, OtherMods(items));
        return ([.. picks, .. enchants, .. others], still);
    }

    /// <summary>How badly a mod fits the base, for lines several stats word the same: ten per retired stat, two per local
    /// stat ("local_…") and one per other stat that neither the base's implicits nor its affix pool has. A body armour's
    /// "+90 to maximum Energy Shield" is its local stat, a ring's the global one, and a weapon's local attack speed, crit
    /// or added damage never lands on armour.</summary>
    static Func<ModCatalog.Mod, int> Fits(ItemCatalog.BaseType type, IEnumerable<ModCatalog.Mod> pool)
    {
        var own = (type.Implicits ?? []).Concat(pool).SelectMany(m => m.Stats).Select(s => s.Id).ToHashSet();
        var stats = Program.Stats;
        return mod => mod.Stats.Sum(s => stats.Name(s.Id) is var name && Retired(name) ? 10
            : own.Contains(s.Id) ? 0 : name.StartsWith("local_", StringComparison.Ordinal) ? 2 : 1);
    }

    /// <summary>A stat the game keeps only for old items ("old_do_not_use_…" leech, "old_dagger_implicit_…"): a live mod
    /// worded the same is the one meant.</summary>
    static bool Retired(string stat) => stat.StartsWith("old_", StringComparison.Ordinal)
        || stat.Contains("do_not_use", StringComparison.Ordinal);

    /// <summary>The mods that are not affixes (implicits, corruption, enchantments …), for lines no other list words. The
    /// mod's own legendary implicits come first, lowest HASH16 first (the offered one before a retired twin), and monster
    /// mods never: Windborne Haste's "25% increased Action Speed" is also a Harbinger monster aura.</summary>
    static IEnumerable<ModCatalog.Mod> OtherMods(ItemCatalog items) => items.Mods.All
        .Where(m => m.GenerationType is not (1 or 2) && m.Domain != MonsterDomain)
        .OrderBy(m => m.Id.StartsWith("CustomBalance", StringComparison.Ordinal) ? 0 : 1)
        .ThenBy(m => m.Id.StartsWith("CustomBalance", StringComparison.Ordinal) ? m.Hash : 0);
    const int MonsterDomain = 3;

    /// <summary>A notable's name from its graph id (an anoint's "Allocates …" line).</summary>
    internal static string? NotableName(int graph)
    {
        NotableGraphId("");
        return notables!.FirstOrDefault(kv => kv.Value == graph).Key;
    }

    static int? NotableGraphId(string name)
    {
        if (notables is null)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (GameServer.Core.ClientTables.TableOrNull("PassiveSkills") is { } table)
                foreach (var r in table)
                    if (r.Text("Name") is { Length: > 0 } n && r.IntOrNull("PassiveSkillGraphId") is int id && !map.ContainsKey(n)
                        && (r.IntOrNull("IsNotable") ?? 0) != 0)
                        map[n] = id;
            notables = map;
        }
        return notables.TryGetValue(name.Trim(), out int graph) ? graph : null;
    }

    static readonly Regex ClusterPassives = new(@"^Adds (\d+) Passive Skills?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex ClusterSockets = new(@"^(\d+) Added Passive Skills? (?:are|is) (?:a )?Jewel Sockets?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    const string ClusterGrant = "Added Small Passive Skills grant: ";

    /// <summary>
    /// A cluster jewel's enchantments, which hold no worded stat: the passive count, the jewel sockets and the theme its
    /// small passives grant ("Added Small Passive Skills grant: 12% increased Fire Damage", one line per stat). Takes the
    /// lines it reads out of <paramref name="enchants"/>.
    /// </summary>
    static List<(ModCatalog.Mod Mod, int[] Values)> Cluster(ClusterJewels.Base cluster, List<Line> enchants)
    {
        int passives = cluster.MinNodes, sockets = 0;
        var grants = new List<Dictionary<string, int>>();
        foreach (var line in enchants.ToList())
        {
            string text = line.Text.Trim();
            if (ClusterPassives.Match(text) is { Success: true } p) passives = int.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture);
            else if (ClusterSockets.Match(text) is { Success: true } s) sockets = int.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture);
            else if (text.StartsWith(ClusterGrant, StringComparison.OrdinalIgnoreCase))
            {
                string effect = text[ClusterGrant.Length..];
                grants.AddRange(Facts(new Line(effect, "enchant", [.. Number.Matches(effect).Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))])));
            }
            else continue;
            enchants.Remove(line);
        }
        // The theme whose every stat a grant line gives, with the most stats (a theme of two stats over one of them).
        var theme = cluster.Themes.Concat(ClusterJewels.Themes).Distinct()
            .Where(t => t.Stats.Count > 0 && t.Stats.All(s => grants.Any(g => g.TryGetValue(s.Id, out int v) && (v == s.Value || v == AnyValue))))
            .OrderByDescending(t => t.Size == cluster.Size).ThenByDescending(t => t.Stats.Count).ThenBy(t => t.Retired).FirstOrDefault();
        var result = new List<(ModCatalog.Mod, int[])>
        {
            (cluster.Passives, [.. cluster.Passives.Stats.Select(s => s.Id == ClusterJewels.ThemeStat ? theme?.Value ?? 0
                : s.Id == ClusterJewels.CountStat ? passives : 0)]),
        };
        if (sockets > 0 && cluster.Sockets.GetValueOrDefault(Math.Min(sockets, cluster.DefaultSockets)) is { } socket)
            result.Add((socket, [.. socket.MaxValues()]));
        return result;
    }

    // ---- Tinctures ----

    /// <summary>What a tincture affix's line says, by its stat: the game words tinctures in their own description file,
    /// which the server does not hold, so their lines are recognised by these words.</summary>
    static readonly (string Stat, Regex Line)[] TinctureLines =
    [
        ("local_tincture_mod_effect_+%", new(@"^\d+% (increased|reduced) effect$", RegexOptions.IgnoreCase)),
        ("local_tincture_toxicity_rate_+%", new(@"Mana Burn rate", RegexOptions.IgnoreCase)),
        ("local_tincture_cooldown_recovery_+%", new(@"Cooldown Recovery", RegexOptions.IgnoreCase)),
        ("elemental_ailment_duration_+%_with_tinctured_weapons", new(@"Elemental Ailment", RegexOptions.IgnoreCase)),
        ("damage_over_time_multiplier_+_with_tinctured_weapons", new(@"Damage over Time Multiplier", RegexOptions.IgnoreCase)),
        ("penetrate_elemental_resistances_%_with_tinctured_weapons", new(@"Penetrate", RegexOptions.IgnoreCase)),
        ("critical_strike_multiplier_+_with_tinctured_weapons", new(@"Critical Strike Multiplier", RegexOptions.IgnoreCase)),
        ("attack_speed_+%_with_tinctured_weapons", new(@"Attack Speed", RegexOptions.IgnoreCase)),
        ("tinctured_weapon_damage_+%_vs_enemies_that_are_on_low_life", new(@"Low Life", RegexOptions.IgnoreCase)),
        ("life_gained_on_killing_enemies_with_tinctured_weapons", new(@"Life .*(Kill|Killing)", RegexOptions.IgnoreCase)),
        ("base_mana_gained_on_tinctured_weapon_kill", new(@"Mana .*(Kill|Killing)", RegexOptions.IgnoreCase)),
        ("life_gained_on_hitting_enemies_with_tinctured_weapons", new(@"Life .*Hit", RegexOptions.IgnoreCase)),
        ("mana_gained_on_hitting_enemies_with_tinctured_weapons", new(@"Mana .*Hit", RegexOptions.IgnoreCase)),
        ("flask_charges_granted_from_tinctured_weapon_kills_+%", new(@"Flask Charges", RegexOptions.IgnoreCase)),
        ("hits_ignore_enemy_monster_physical_damage_reduction_%_chance_with_tinctured_weapons", new(@"Physical Damage Reduction", RegexOptions.IgnoreCase)),
    ];

    /// <summary>
    /// A tincture: its base implicit, then its affixes. A magic one's name names them ("Concentrated … of Mastery" are
    /// the affixes' own names); a rare one's lines are recognised by their words. Its lines show values scaled by its
    /// effect and quality, so each value is the shown one within the affix's range. The crafter does not make
    /// tinctures, so the item is put together here.
    /// </summary>
    static Result Tincture(ItemCatalog items, ItemCatalog.BaseType type, string name, string rarity, List<Line> lines,
        int itemLevel, int quality, List<string> states)
    {
        var affixes = items.Mods.All.Where(m => m.Domain == 34 && m.GenerationType is 1 or 2).ToList();
        var picks = new List<ModCatalog.Mod>();
        var left = lines.Where(l => l.Section == "explicit").ToList();
        if (rarity == "magic")
            foreach (var mod in affixes.Where(m => m.Name.Length > 0 && (name.StartsWith(m.Name + " ", StringComparison.OrdinalIgnoreCase)
                         || name.EndsWith(" " + m.Name, StringComparison.OrdinalIgnoreCase)))
                     .GroupBy(m => m.GenerationType).Select(g => g.OrderByDescending(m => m.Level).First()))
                picks.Add(mod);
        int Shown(string stat) => left.FirstOrDefault(l => TinctureLines.Any(e => e.Stat == stat && e.Line.IsMatch(l.Text)))
            is { Numbers.Count: > 0 } l ? (int)Math.Abs(l.Numbers[0]) * (l.Text.Contains("reduced", StringComparison.OrdinalIgnoreCase) ? -1 : 1) : 0;
        if (picks.Count == 0)
            foreach (var line in left)
            {
                if (TinctureLines.FirstOrDefault(e => e.Line.IsMatch(line.Text)) is not { Stat: { } stat }) continue;
                var family = affixes.Where(m => m.Stats.Count > 0 && Program.Stats.Name(m.Stats[0].Id) == stat
                    && picks.All(p => p.GenerationType != m.GenerationType || picks.Count(q => q.GenerationType == m.GenerationType) < 3)).ToList();
                if (family.Count == 0 || picks.Any(p => p.Stats.Any(s => Program.Stats.Name(s.Id) == stat))) continue;
                // The effect with a Mana Burn line of the same sign is the hybrid affix.
                int burn = Shown("local_tincture_toxicity_rate_+%");
                var hybrid = family.Where(m => m.Stats.Count > 1 && burn != 0 && Math.Sign(m.Stats[1].Max) == Math.Sign(burn)).ToList();
                if (stat == "local_tincture_mod_effect_+%" && hybrid.Count > 0) family = hybrid;
                else family = [.. family.Where(m => m.Stats.Count == 1)];
                int shown = line.Numbers.Count > 0 ? (int)line.Numbers[0] : 0;
                picks.Add(family.OrderBy(m => Math.Abs(Math.Clamp(shown, Math.Min(m.Stats[0].Min, m.Stats[0].Max), Math.Max(m.Stats[0].Min, m.Stats[0].Max)) - shown))
                    .ThenByDescending(m => m.Level).First());
            }
        var mods = new List<ItemMod>();
        foreach (var implicitMod in type.Implicits ?? [])
            mods.Add(new ItemMod(ModSection.Implicit, implicitMod.Hash, [.. implicitMod.MaxValues()]));
        foreach (var mod in picks.OrderBy(m => m.GenerationType))
            mods.Add(new ItemMod(ModSection.Explicit, mod.Hash, [.. mod.Stats.Select(s =>
            {
                int lo = Math.Min(s.Min, s.Max), hi = Math.Max(s.Min, s.Max), shown = Shown(Program.Stats.Name(s.Id));
                return shown == 0 ? hi : Math.Clamp(shown, lo, hi);
            })]));
        var item = ItemCatalog.Create(type) with
        {
            Rarity = picks.Count == 0 ? ItemRarity.Normal : rarity == "rare" || picks.Count > 2 ? ItemRarity.Rare : ItemRarity.Magic,
            ItemLevel = (byte)Math.Clamp(itemLevel, 1, 100),
            Quality = (byte)Math.Clamp(quality, 0, 30),
            Identified = true,
            Corrupted = states.Contains("corrupted"),
            Mods = mods,
        };
        var unmatched = left.Where(l => !TinctureLines.Any(e => e.Line.IsMatch(l.Text) && picks.Any(p => p.Stats.Any(s => Program.Stats.Name(s.Id) == e.Stat))))
            .Select(l => l.Text).ToList();
        return new(item, name, unmatched, null);
    }

    /// <summary>PoB "R-G-B B" (dash links) as /sockets words ("RGB B"), or null when none is left. PoB's "A" is an
    /// abyssal socket, which the item's own "Has 1 Abyssal Socket" modifier makes: it is left out (December 29: read as
    /// a white socket, it made a Stygian Vise "can't have sockets" and the belt was not imported).</summary>
    static string? Sockets(string pob)
    {
        var groups = pob.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(group => group.Replace("-", "").ToUpperInvariant().Replace("A", ""))
            .Where(group => group.Length > 0).ToList();
        return groups.Count > 0 ? string.Join(' ', groups) : null;
    }

    /// <summary>
    /// Path of Building writes unique names in plain ASCII ("Doppelganger Guise" for Doppelgänger Guise, "Ngamahu's Sign"
    /// for Ngamahu’s Sign): names match ignoring case, diacritics and curly apostrophes.
    /// </summary>
    static bool SameName(string a, string b) => FoldAccents(a).Equals(FoldAccents(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The server runs in invariant globalization, where culture-aware accent folding is ordinal: an explicit table.</summary>
    const string Accented = "‘’àáâãäåÀÁÂÃÄÅçÇèéêëÈÉÊËìíîïÌÍÎÏñÑòóôõöøÒÓÔÕÖØùúûüÙÚÛÜýÿÝ";
    const string Plain = "''aaaaaaAAAAAAcCeeeeEEEEiiiiIIIInNooooooOOOOOOuuuuUUUUyyY";

    static string FoldAccents(string text)
    {
        if (text.All(c => c < 128)) return text;
        var chars = text.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (Accented.IndexOf(chars[i]) is >= 0 and var at) chars[i] = Plain[at];
        return new string(chars);
    }

    static Result Unique(ItemCatalog items, UniqueCatalog uniques, string name, string baseLine, List<Line> lines,
        int itemLevel, int quality, string? sockets, List<string> states)
    {
        var definitions = uniques.All.Where(d => SameName(d.Name, name)).ToList();
        // A Foulborn unique is the unique with mutated lines, which the matching below finds as any mod.
        if (definitions.Count == 0 && name.StartsWith("Foulborn ", StringComparison.OrdinalIgnoreCase))
            definitions = [.. uniques.All.Where(d => SameName(d.Name, name[9..]))];
        // A build's author can label a unique ("Jiquani's Potential (Endgame)", "Nadir Mode (CB)"): without its label.
        if (definitions.Count == 0 && Regex.Match(name, @"^(.+?)\s*\([^()]*\)$") is { Success: true } labelled)
        {
            string bare = labelled.Groups[1].Value;
            definitions = [.. uniques.All.Where(d => SameName(d.Name, bare))];
            if (definitions.Count == 0 && bare.StartsWith("Foulborn ", StringComparison.OrdinalIgnoreCase))
                definitions = [.. uniques.All.Where(d => SameName(d.Name, bare[9..]))];
        }
        // Or a title that starts with the unique's name ("Elegant Hubris 9000; 3; Pain Attunement"): the longest such name.
        if (definitions.Count == 0
            && uniques.All.Where(d => name.Length > d.Name.Length && SameName(name[..d.Name.Length], d.Name)
                    && !char.IsLetterOrDigit(name[d.Name.Length]))
                .MaxBy(d => d.Name.Length) is { } prefixed)
            definitions = [.. uniques.All.Where(d => SameName(d.Name, prefixed.Name))];
        if (definitions.Count == 0) return new(null, name, [], $"Unknown unique: {name}.");
        var definition = definitions.FirstOrDefault(d => items.Find(d.BaseTypeId)?.Name.Equals(baseLine, StringComparison.OrdinalIgnoreCase) == true)
            ?? definitions[0];
        Item? item;
        // A Timeless Jewel is its seed and conqueror ("Bathed in the blood of 2000 sacrificed in the name of Xibaqua").
        if (definition.BaseTypeId == TimelessJewelCatalog.BaseId && TimelessJewelCatalog.Find(definition.Name) is { } legion)
        {
            var seedLine = lines.FirstOrDefault(l => legion.Conquerors.Any(c => l.Text.Contains(c.Name, StringComparison.OrdinalIgnoreCase)));
            int? seed = seedLine?.Numbers.Count > 0 ? (int)seedLine.Numbers[0] : null;
            var conqueror = seedLine is null ? null : legion.Conquerors.FirstOrDefault(c => seedLine.Text.Contains(c.Name, StringComparison.OrdinalIgnoreCase));
            var shell = uniques.Create(definition, Random.Shared);
            var seeded = TimelessJewelCatalog.Create(items, legion.Name, seed, conqueror?.Index, random: Random.Shared);
            item = shell is null || seeded is null ? null : shell with { Mods = seeded.Mods };
            return item is null ? new(null, name, [], $"Could not make {name}.") : new(item, name, [], null);
        }
        // Impossible Escape names its keystone ("Passive Skills in Radius of Mind Over Matter can be Allocated"): the
        // stat is the keystone's graph id (a passive_hash), which the number matching below cannot read.
        if (definition.Name.Equals("Impossible Escape", StringComparison.OrdinalIgnoreCase))
        {
            var keyLine = lines.Select(l => Regex.Match(l.Text, @"Radius of (.+?) can be Allocated", RegexOptions.IgnoreCase))
                .FirstOrDefault(m => m.Success);
            if (keyLine is null || ImpossibleEscapeCatalogue.Find(keyLine.Groups[1].Value.Trim()) is not { } keystone
                || !keystone.Name.Equals(keyLine.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase))
                return new(null, name, [], $"Impossible Escape: unknown keystone{(keyLine is null ? "" : " " + keyLine.Groups[1].Value)}.");
            item = ImpossibleEscapeCatalogue.Create(items, keystone.Name);
            return item is null ? new(null, name, [], $"Could not make {name}.") : new(item, name, [], null);
        }
        // Forbidden Flame / Flesh name their ascendancy notable ("Allocates Frigid Wake if you have the matching
        // modifier on Forbidden Flesh"): the stat is the notable's graph id, as for Impossible Escape.
        if (ForbiddenJewels.Is(definition.Name))
        {
            var noteLine = lines.Select(l => Regex.Match(l.Text, @"Allocates (.+?) if you have the matching", RegexOptions.IgnoreCase))
                .FirstOrDefault(m => m.Success);
            string notable = noteLine?.Groups[1].Value.Trim() ?? "";
            int? graph = null;
            if (notable.Length > 0 && GameServer.Core.ClientTables.TableOrNull("PassiveSkills") is { } passives)
                foreach (var r in passives)
                    if (r.Text("Name")?.Equals(notable, StringComparison.OrdinalIgnoreCase) == true
                        && r.IntOrNull("PassiveSkillGraphId") is int g && ForbiddenJewels.ClassRowOf(g) is not null)
                    { graph = g; break; }
            if (graph is null) return new(null, name, [], $"{name}: unknown ascendancy notable {notable}.");
            string? cls = lines.Select(l => Regex.Match(l.Text, @"^Requires Class (\w+)", RegexOptions.IgnoreCase))
                .FirstOrDefault(m => m.Success)?.Groups[1].Value;
            var made = uniques.Create(cls is not null && ForbiddenJewels.IsClass(cls) ? definition with { CreationVariant = cls } : definition, Random.Shared);
            if (made is null) return new(null, name, [], $"Could not make {name}.");
            var mods = made.Mods.Select(m => items.Mods.ByHash(m.Hash) is { Stats.Count: > 0 } row
                && row.Stats[0].Id is Stat.UniqueJewelGrantsNotableHashPart1 or Stat.UniqueJewelGrantsNotableHashPart2 && m.Values.Count > 0
                    ? m with { Values = [graph.Value, .. m.Values.Skip(1)] } : m).ToList();
            item = made with { Mods = mods, Corrupted = states.Contains("corrupted") || made.Corrupted };
            return new(item, name, [], ForbiddenJewels.Read(item, items.Mods)?.Graph == graph ? null : $"{name}: the notable was not set.");
        }
        // Try each variant and keep the one whose lines match best.
        var tries = new List<UniqueCatalog.Definition> { definition };
        if (definition.Variants is { Length: > 0 } variants)
            tries = [.. variants.Select(v => definition with { CreationVariant = v.Name })];
        (Item Item, List<Line> Left, int Dropped)? best = null;
        foreach (var attempt in tries)
        {
            if (uniques.Create(attempt, Random.Shared) is not { } made) continue;
            var rolls = uniques.RollsOf(made);
            var own = made.Mods.Select(m => items.Mods.ByHash(m.Hash)).OfType<ModCatalog.Mod>().ToList();
            var (picks, left) = Match(lines, own, (mod, s) =>
                made.Mods.FirstOrDefault(m => m.Hash == mod.Hash) is { } line && rolls?.Invoke(mod, line.Section, s) is { } r
                    ? r : (Math.Min(mod.Stats[s].Min, mod.Stats[s].Max), Math.Max(mod.Stats[s].Min, mod.Stats[s].Max)));
            // A mod the text does not show is one the unique rolled at random (Watcher's Eye's aura mods): it goes, and
            // the lines left find their own mods below.
            int dropped = 0;
            var mods = new List<ItemMod>();
            foreach (var m in made.Mods)
            {
                if (picks.FirstOrDefault(p => p.Mod.Hash == m.Hash) is { Mod: not null } p) mods.Add(m with { Values = p.Values });
                else if (m.Section == ModSection.Explicit && items.Mods.ByHash(m.Hash) is { } mod
                    && mod.Stats.Any(s => Worded(Program.Stats.Name(s.Id))) && m.Values.Any(v => v != 0)) dropped++;
                else mods.Add(m);
            }
            // Lines the unique does not have: its random mods (unique mods of the base's domain), then a corruption
            // implicit or an enchantment (any mod that words them).
            var (rolled, rest) = Match([.. left.Where(l => l.Section == "explicit")],
                items.Mods.All.Where(m => m.GenerationType == 3));
            mods.AddRange(rolled.Select(e => new ItemMod(ModSection.Explicit, e.Mod.Hash, e.Values)));
            var (enchanted, enchantRest) = Enchants(items, [.. left.Where(l => l.Section == "enchant")]);
            mods.AddRange(enchanted.Select(e => new ItemMod(ModSection.Enchant, e.Mod.Hash, e.Values)));
            var (extra, still) = Match([.. rest, .. left.Where(l => l.Section == "implicit"), .. enchantRest],
                OtherMods(items));
            mods.AddRange(extra.Select(e => new ItemMod(e.Mod.DefaultSection, e.Mod.Hash, e.Values)));
            var candidate = made with { Mods = mods };
            if (best is null || still.Count < best.Value.Left.Count || still.Count == best.Value.Left.Count && dropped < best.Value.Dropped)
                best = (candidate, still, dropped);
        }
        if (best is not { } chosen) return new(null, name, [], $"Could not make {name}.");
        item = chosen.Item with
        {
            Quality = (byte)Math.Clamp(quality, 0, 30),
            Corrupted = chosen.Item.Corrupted || states.Contains("corrupted"),
            Mirrored = chosen.Item.Mirrored || states.Contains("mirrored"),
        };
        if (sockets is not null && Sockets(sockets) is { } words && items.Find(definition.BaseTypeId) is { } type
            && SocketLayout.Parse(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), out _) is var (colours, links)
            && SocketLayout.Apply(item, type, colours, links, out _, SocketLayout.CapacityOverride) is { } socketed)
            item = socketed with { Sockets = [.. socketed.Sockets, .. item.Sockets.Where(s => s.Colour == SocketColour.Abyss)],
                Links = [.. socketed.Links ?? [], .. item.Sockets.Where(s => s.Colour == SocketColour.Abyss).Select(_ => (byte)1)] };
        // PoB's "A" sockets are the unique's abyssal ones (Bubonic Trail's "Has 1 Abyssal Socket"), which a unique made
        // here does not have yet (December 30: its abyss jewel had no socket): added after the others, unlinked.
        int abyssWanted = sockets?.Count(c => c is 'A' or 'a') ?? 0;
        int abyssHave = item.Sockets.Count(s => s.Colour == SocketColour.Abyss);
        if (abyssWanted > abyssHave)
            item = item with
            {
                Sockets = [.. item.Sockets, .. Enumerable.Range(0, abyssWanted - abyssHave).Select(_ => new ItemSocket(SocketColour.Abyss, null))],
                Links = [.. item.Links ?? [.. Enumerable.Repeat((byte)1, item.Sockets.Count)], .. Enumerable.Repeat((byte)1, abyssWanted - abyssHave)],
            };
        return new(item, name, [.. chosen.Left.Select(l => l.Text)], null);
    }
}
#endif
