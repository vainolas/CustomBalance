#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using GameServer.Core.Protocol.Instance;
#endif
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Craft Item (December 19): a free test tool beside Faustus's Currency Exchange, a small in-game Craft of Exile.
/// Pick a base, its item level and influences, then its affixes from the base's real pool (stock tiers, or a ranked
/// series I–V of the ranked orbs), or pick any unique; the item goes into the inventory. The server keeps each
/// player's draft and answers the client panel (CraftItemClient) through hidden chat commands, as the shop does.
/// </summary>
internal static class CraftItem
{
    internal const string Command = "/nm cbcraft";
    internal const string MessagePrefix = "CBCRAFT1|";
    internal const int PageSize = 8;
    internal static readonly int[] ItemLevels = [68, 75, 82, 84, 86, 100];
    internal static readonly string[] InfluenceNames = ["Shaper", "Elder", "Crusader", "Redeemer", "Hunter", "Warlord"];
    /// <summary>Affix sources: 0 the base's stock pool, 1–5 the ranked series of that rank.</summary>
    internal static readonly string[] SourceNames = ["Base", "I", "II", "III", "IV", "V", "Veiled", "Elevated"];
    /// <summary>Pages of Jun's unveiled affixes and of every influence's Elevated affixes (December 20).</summary>
    internal const int VeiledSource = 6, ElevatedSource = 7;
    internal const int MaxPrefixes = 3, MaxSuffixes = 3;
    /// <summary>The item rows of a rare: its affixes, then its corrupted implicit (owner, December 30).</summary>
    internal const int SelectedRows = MaxPrefixes + MaxSuffixes + 1;

    /// <summary>Row and field separators in the state lines (chat text cannot carry control characters).</summary>
    internal const char RowSep = '^', FieldSep = '~';
    /// <summary>The preview shows at most this many implicit and explicit lines.</summary>
    internal const int PreviewImplicits = 4, PreviewExplicits = 14;
    /// <summary>A unique shows at most this many editable lines, and this many variant chips.</summary>
    internal const int UniqueRows = 12, UniqueVariants = 6;

    /// <summary>The clipboard text pieces the client sends at most (180 characters each: about 50 KB of text).</summary>
    internal const int MaxPastePieces = 400, PastePiece = 180;

#if !CUSTOMBALANCE_CLIENT
    const string ExchangeWindow = "currency-exchange";

    sealed class Draft
    {
        public bool Unique;
        public string? BaseId;
        public int UniqueIndex = -1;
        public int ItemLevel = 86; // the highest stock tiers (life, % defences) need item level 86 for their ranked series
        public ItemInfluence Influences;
        public int Source;
        public bool Suffix;
        /// <summary>The affix list shows the corrupted implicits (owner, December 30: a "Corrupted" choice that adds one
        /// and corrupts the item).</summary>
        public bool Corrupt;
        /// <summary>The chosen corrupted implicit (Mods Id), which replaces the base's implicits, as a Vaal Orb does.</summary>
        public string? CorruptedImplicit;
        public bool Magic;
        public bool MaxRolls = true;
        public readonly List<string> Mods = [];
        public string BaseQuery = "", ModQuery = "";
        public int BasePage, ModPage;
        /// <summary>The unique being made: rolled when picked, then rerolled or edited line by line.</summary>
        public Item? UniqueItem;
        public int Variant = -1;
        public int? Seed;
        /// <summary>The unique editor holds an imported item (any rarity) rather than a rolled unique.</summary>
        public bool Imported;
        public string ImportName = "";
        /// <summary>The affixes an imported item can take (every source page), for the base, item level and influences in
        /// AddKey.</summary>
        public List<(ModCatalog.Mod Mod, string Tag, int Source)>? AddList;
        public string AddKey = "";
        /// <summary>The clipboard text arriving in base64 pieces ("paste i n piece").</summary>
        public string[]? Paste;
    }


    static readonly ConditionalWeakTable<Player, Draft> Drafts = new();
    static StatDescriptions? descriptions;
    static (long Revision, UniqueCatalog.Definition[] All) uniqueCache = (-1, []);

    internal static void Register(IModContext mod)
    {
        GameEvents.Command(mod.Manifest.Id, "cbcraft",
            "/cbcraft (opens Craft Item while Faustus's Currency Exchange is open)", Run);
        Client.OnCommand(mod.Manifest.Id, Handle);
        // /importitem: the client reads its clipboard (an item copied in game or in Path of Building) and the item goes
        // straight into the inventory. The chat cannot carry a pasted item (one line), so the server asks the client.
        foreach (string name in new[] { "importitem", "createitem" })
            GameEvents.Command(mod.Manifest.Id, name,
                $"/{name} (copy an item in game or in Path of Building first): creates it in your inventory",
                (player, _) => Program.PlayerOf(player).Tell(MessagePrefix + "C|item"));
    }

    static bool ExchangeOpen(Player player) => Program.WorldOf(player).OpenWindowOwner == ExchangeWindow;

    static async Task Run(Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        if (!ExchangeOpen(player))
        {
            await who.Tell("Talk to Faustus and open the Currency Exchange first.");
            return;
        }
        foreach (string line in Lines(player, Drafts.GetOrCreateValue(player), "", open: true)) await who.Tell(line);
    }

    static async Task<bool> Handle(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase)) words = words[1..];
        if (words.Length < 2 || !words[0].Equals("cbcraft", StringComparison.OrdinalIgnoreCase)) return false;
        var player = channel.Player;
        var draft = Drafts.GetOrCreateValue(player);
        string status = "";
        if (words[1].Equals("pastecreate", StringComparison.OrdinalIgnoreCase))
        {
            if (await Paste(player, draft, words, create: true) is { } said) await Program.PlayerOf(player).Tell(said);
            return true;
        }
        if (words[1].Equals("paste", StringComparison.OrdinalIgnoreCase))
        {
            if (await Paste(player, draft, words) is not { } done) return true; // more pieces to come
            status = done;
            foreach (string line in Lines(player, draft, status, open: false)) await channel.SendChat(line);
            return true;
        }
        string rest = string.Join(' ', words.Skip(2));
        lock (draft)
        {
            switch (words[1].ToLowerInvariant())
            {
                case "state": break;
                case "mode": draft.Unique = rest == "unique"; draft.BasePage = 0; draft.BaseQuery = ""; draft.Imported = false; break;
                case "find":
                    // find base|mod <text>: a new search starts on its first page.
                    string query = words.Length > 3 ? string.Join(' ', words.Skip(3)) : "";
                    if (words.Length > 2 && words[2] == "mod") { draft.ModQuery = query; draft.ModPage = 0; }
                    else { draft.BaseQuery = query; draft.BasePage = 0; }
                    break;
                case "page":
                    int step = words.Length > 3 && words[3] == "-" ? -1 : 1;
                    if (words.Length > 2 && words[2] == "mod") draft.ModPage = Math.Max(0, draft.ModPage + step);
                    else draft.BasePage = Math.Max(0, draft.BasePage + step);
                    break;
                case "base":
                    if (Game.ItemsFor(player).Find(rest) is { } type && ItemCrafter.Craftable(Game.ItemsFor(player), type))
                    {
                        if (draft.BaseId != type.Id) { draft.Mods.Clear(); draft.CorruptedImplicit = null; }
                        draft.BaseId = type.Id;
                        draft.ModPage = 0;
                    }
                    break;
                case "unique":
                    if (int.TryParse(rest, out int index) && (index != draft.UniqueIndex || draft.Imported))
                    {
                        draft.UniqueIndex = index;
                        draft.Variant = -1;
                        draft.Seed = null;
                        status = RollUnique(player, draft);
                    }
                    break;
                case "reroll":
                    draft.Seed = null;
                    status = RollUnique(player, draft);
                    break;
                case "variant":
                    if (int.TryParse(rest, out int variant)) { draft.Variant = variant; status = RollUnique(player, draft); }
                    break;
                case "seed":
                    if (int.TryParse(rest, out int seed)) { draft.Seed = seed; status = RollUnique(player, draft); }
                    break;
                case "uupgrade":
                    status = UpgradeImported(player, draft);
                    break;
                case "uadd":
                    status = AddToImported(player, draft, rest);
                    break;
                case "udel":
                    status = DeleteImportedLine(player, draft, rest);
                    break;
                case "uset":
                    status = SetUniqueValues(player, draft, words.Skip(2).ToArray());
                    break;
                case "ilvl":
                    if (int.TryParse(rest, out int level)) { draft.ItemLevel = Math.Clamp(level, 1, 100); draft.ModPage = 0; }
                    break;
                case "infl":
                    if (int.TryParse(rest, out int bit) && bit is >= 0 and < 6)
                    {
                        var flag = (ItemInfluence)(1 << bit);
                        if ((draft.Influences & flag) != 0) draft.Influences &= ~flag;
                        else if (System.Numerics.BitOperations.PopCount((uint)draft.Influences) < 2) draft.Influences |= flag;
                        else status = "Two influences at most.";
                        draft.ModPage = 0;
                    }
                    break;
                case "source":
                    if (int.TryParse(rest, out int source) && source >= 0 && source < SourceNames.Length) { draft.Source = source; draft.ModPage = 0; draft.BasePage = 0; }
                    break;
                case "kind": draft.Suffix = rest == "suffix"; draft.Corrupt = rest == "corrupted"; draft.ModPage = 0; break;
                case "rarity": draft.Magic = rest == "magic"; Trim(draft, player); break;
                case "maxroll":
                    draft.MaxRolls = !draft.MaxRolls;
                    if (draft.Unique && draft.MaxRolls && draft.UniqueItem is { } current) draft.UniqueItem = MaximisedUnique(player, current);
                    break;
                case "add": status = Add(player, draft, rest); break;
                case "remove":
                    if (int.TryParse(rest, out int slot) && slot >= 0 && slot < draft.Mods.Count) draft.Mods.RemoveAt(slot);
                    // The corrupted implicit's row follows the affixes.
                    else if (slot == draft.Mods.Count) draft.CorruptedImplicit = null;
                    break;
                case "clear": draft.Mods.Clear(); draft.CorruptedImplicit = null; break;
                case "create": break;
                default: return false;
            }
        }
        if (words[1].Equals("create", StringComparison.OrdinalIgnoreCase)) status = await Create(player, draft);
        foreach (string line in Lines(player, draft, status, open: false)) await channel.SendChat(line);
        return true;
    }

    // ---- Lists ----

    static IEnumerable<ItemCatalog.BaseType> Bases(ItemCatalog items, string query) => items.All
        .Where(t => ItemCrafter.Craftable(items, t) && !t.Id.Contains("/Maps/", StringComparison.Ordinal)
            && (query.Length == 0 || t.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || t.Class.Contains(query, StringComparison.OrdinalIgnoreCase)))
        .GroupBy(t => t.Name).Select(g => g.First())
        .OrderByDescending(t => t.DropLevel).ThenBy(t => t.Name, StringComparer.Ordinal);

    static UniqueCatalog.Definition[] Uniques(Player player)
    {
        var catalog = Game.UniquesFor(player);
        var cache = uniqueCache;
        if (cache.Revision == catalog.Revision) return cache.All;
        var items = Game.ItemsFor(player);
        var all = catalog.All.Where(d => d.Name.Length > 0 && items.Find(d.BaseTypeId) is not null)
            .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        uniqueCache = (catalog.Revision, all);
        return all;
    }

    /// <summary>The affixes the draft's base can take with its item level, influences and source, prefixes or suffixes,
    /// best tier first, with each one's tier in its family.</summary>
    static List<(ModCatalog.Mod Mod, int Tier, string Source)> Affixes(Player player, Draft draft)
    {
        var items = Game.ItemsFor(player);
        if (draft.BaseId is null || items.Find(draft.BaseId) is not { } type) return [];
        var pool = Game.RollsFor(player).Pool(type, draft.ItemLevel, draft.Influences);
        int wanted = draft.Suffix ? 2 : 1;
        // The Veiled and Elevated pages list those affixes alone, whatever influences the draft has: an Elevated affix
        // brings its influence when it is added.
        if (draft.Source is VeiledSource or ElevatedSource)
            return [.. (draft.Source == VeiledSource ? Unveiled(items, type, draft.ItemLevel) : ElevatedForAllInfluences(player, type, draft.ItemLevel))
                .Where(e => e.Mod.GenerationType == wanted).DistinctBy(e => e.Mod.Id)
                .Select(e => (e.Mod, 0, e.Source))
                .OrderBy(e => FamilyKey(e.Mod), StringComparer.Ordinal).ThenByDescending(e => e.Mod.Level)];
        IEnumerable<ModCatalog.Mod> mods = draft.Source == 0 || CurrencyCrafting.RankedPool is null
            ? pool.Select(p => p.Mod)
            : CurrencyCrafting.RankedPool(pool, items.Mods, draft.Source, draft.ItemLevel, type.Tags).Select(p => p.Mod);
        int generation = draft.Suffix ? 2 : 1;
        var list = mods.Where(m => m.GenerationType == generation).Distinct().ToList();
        // Tier: rank by required level, then by size (a negative stat like "-40 to Total Mana Cost" is better than -32),
        // among the mods of the same family, generation and stats (Channelling and Non-Channelling mana cost share a
        // family but are not tiers of each other).
        var tiers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var group in list.GroupBy(m => FamilyKey(m) + "|" + string.Join(',', m.Stats.Select(s => s.Id))))
        {
            int tier = 1;
            foreach (var m in group.OrderByDescending(m => m.Level).ThenByDescending(m => m.Stats.Sum(s => (long)Math.Abs(s.Max))))
                tiers[m.Id] = CurrencyCrafting.RankedTiers.TryGetValue(m.Id, out int ranked) ? ranked : tier++;
        }
        var result = list.Select(m => (m, tiers[m.Id], "")).ToList();
        // The stock source also offers the affixes no natural roll gives (December 19): Elevated, essence-only,
        // fossil, Jun (unveiled) and bench affixes, each labelled with where it comes from.
        if (draft.Source == 0)
        {
            var seen = list.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (mod, source) in ExtraAffixes(items, type, draft.ItemLevel, list))
                if (mod.GenerationType == generation && seen.Add(mod.Id)) result.Add((mod, 0, source));
        }
        return [.. result.OrderBy(e => FamilyKey(e.Item1), StringComparer.Ordinal).ThenBy(e => e.Item2 == 0 ? 0 : 1).ThenBy(e => e.Item2)];
    }

    /// <summary>Essences.dat column per item class (as the core's EssenceCrafting reads it).</summary>
    static readonly Dictionary<string, string> EssenceColumns = new(StringComparer.Ordinal)
    {
        ["Helmet"] = "Helmet_ModsKey", ["Body Armour"] = "BodyArmour_ModsKey",
        ["Boots"] = "Boots_ModsKey", ["Gloves"] = "Gloves_ModsKey", ["Bow"] = "Bow_ModsKey",
        ["Wand"] = "Wand_ModsKey", ["Staff"] = "Staff_ModsKey", ["Warstaff"] = "Staff_ModsKey",
        ["Two Hand Sword"] = "TwoHandSword_ModsKey", ["Two Hand Axe"] = "TwoHandAxe_ModsKey",
        ["Two Hand Mace"] = "TwoHandMace_ModsKey", ["Claw"] = "Claw_ModsKey",
        ["Dagger"] = "Dagger_ModsKey", ["Rune Dagger"] = "Dagger_ModsKey",
        ["One Hand Sword"] = "OneHandSword_ModsKey", ["Thrusting One Hand Sword"] = "OneHandThrustingSword_ModsKey",
        ["One Hand Axe"] = "OneHandAxe_ModsKey", ["One Hand Mace"] = "OneHandMace_ModsKey",
        ["Sceptre"] = "Sceptre_ModsKey", ["Belt"] = "Belt_ModsKey", ["Amulet"] = "Amulet_ModsKey",
        ["Ring"] = "Ring_ModsKey", ["Shield"] = "Shield_ModsKey", ["Quiver"] = "Display_Quiver_ModsKey",
    };

    /// <summary>Affixes the base can carry that its natural pool never rolls: the Elevated version of each influenced
    /// affix in <paramref name="pool"/>, the essence-only affixes of its class, Delve fossil affixes, Jun's unveiled
    /// affixes and the crafting bench's affixes for its class.</summary>
    static IEnumerable<(ModCatalog.Mod Mod, string Source)> ExtraAffixes(ItemCatalog items, ItemCatalog.BaseType type,
        int itemLevel, IReadOnlyList<ModCatalog.Mod> pool)
    {
        var mods = items.Mods;
        bool Fits(ModCatalog.Mod m) => m.GenerationType is 1 or 2 && m.Level <= itemLevel;

        foreach (var elevated in Elevated(mods, pool)) yield return (elevated, "Elevated");

        if (EssenceColumns.TryGetValue(type.Class, out string? column))
            foreach (var r in GameServer.Core.ClientTables.TableOrEmpty("Essences"))
                if (r.IntOrNull(column) is int row && mods.Row(row) is { } m && m.Domain == type.ModDomain && Fits(m))
                    yield return (m, "Essence");

        foreach (var r in GameServer.Core.ClientTables.TableOrEmpty("DelveCraftingModifiers"))
            foreach (string col in new[] { "AddedModsKeys", "ForcedAddModsKeys" })
                foreach (int row in r.Ints(col))
                    if (mods.Row(row) is { } m && Fits(m) && m.WeightFor(type.Tags) > 0) yield return (m, "Fossil");

        foreach (var e in Unveiled(items, type, itemLevel)) yield return e;

        foreach (var recipe in Program.Bench.All)
            if (recipe.Mod is { Domain: 9 } m && m.GenerationType is 1 or 2 && recipe.Classes.Contains(type.ClassRow))
                yield return (m, "Bench");
    }

    /// <summary>Elevated: follow InfluenceModUpgrades from each influenced affix to its last upgrade.</summary>
    static IEnumerable<ModCatalog.Mod> Elevated(ModCatalog mods, IEnumerable<ModCatalog.Mod> pool)
    {
        var next = new Dictionary<int, int>();
        foreach (var r in GameServer.Core.ClientTables.TableOrEmpty("InfluenceModUpgrades"))
            if (r.IntOrNull("InfluenceMod") is int from && r.IntOrNull("UpgradedMod") is int to) next[from] = to;
        foreach (var m in pool)
        {
            int row = m.Row, steps = 0;
            while (next.TryGetValue(row, out int up) && steps++ < 8) row = up;
            if (steps > 0 && mods.Row(row) is { } elevated && elevated.GenerationType is 1 or 2) yield return elevated;
        }
    }

    /// <summary>Jun's unveiled affixes the base can take at this item level.</summary>
    static IEnumerable<(ModCatalog.Mod Mod, string Source)> Unveiled(ItemCatalog items, ItemCatalog.BaseType type, int itemLevel)
    {
        foreach (var m in items.Mods.All)
            if (m.Domain == 28 && m.GenerationType is 1 or 2 && m.Level <= itemLevel && CurrencyCrafting.VeiledWeight(m, type.Tags) > 0)
                yield return (m, "Unveiled");
    }

    /// <summary>The Elevated affixes of each influence on this base, labelled with the influence ("Elevated Hunter").</summary>
    static IEnumerable<(ModCatalog.Mod Mod, string Source)> ElevatedForAllInfluences(Player player, ItemCatalog.BaseType type, int itemLevel)
    {
        var rolls = Game.RollsFor(player);
        var mods = Game.ItemsFor(player).Mods;
        var plain = rolls.Pool(type, itemLevel).Select(p => p.Mod.Id).ToHashSet(StringComparer.Ordinal);
        for (int bit = 0; bit < InfluenceNames.Length; bit++)
        {
            var influenced = rolls.Pool(type, itemLevel, (ItemInfluence)(1 << bit)).Select(p => p.Mod).Where(m => !plain.Contains(m.Id));
            foreach (var elevated in Elevated(mods, influenced)) yield return (elevated, "Elevated " + InfluenceNames[bit]);
        }
    }

    /// <summary>The corrupted implicits a Vaal Orb can give the draft's base at its item level.</summary>
    static List<ModCatalog.Mod> CorruptedImplicits(Player player, Draft draft)
    {
        var items = Game.ItemsFor(player);
        if (draft.BaseId is null || items.Find(draft.BaseId) is not { } type) return [];
        return [.. Game.RollsFor(player).CorruptedImplicitPool(type, draft.ItemLevel).Select(p => p.Mod).DistinctBy(m => m.Id)
            .OrderBy(FamilyKey, StringComparer.Ordinal).ThenByDescending(m => m.Level)];
    }

    static string FamilyKey(ModCatalog.Mod m) => m.Families.Count > 0
        ? string.Join(',', m.Families) : m.ModType.Length > 0 ? m.ModType : m.Id;

    // ---- Changes ----

    static string Add(Player player, Draft draft, string id)
    {
        if (draft.Unique) return "Uniques keep their own modifiers.";
        var mods = Game.ItemsFor(player).Mods;
        if (draft.Corrupt)
        {
            if (CorruptedImplicits(player, draft).FirstOrDefault(m => m.Id == id) is null) return "That corrupted implicit cannot roll on this base.";
            draft.CorruptedImplicit = draft.CorruptedImplicit == id ? null : id;
            return "";
        }
        if (mods.ById(id) is not { } mod || mod.GenerationType is not (1 or 2)) return "Unknown affix.";
        var listed = Affixes(player, draft).FirstOrDefault(e => e.Mod.Id == id);
        if (listed.Mod is null) return "That affix cannot roll on this base.";
        var chosen = draft.Mods.Select(mods.ById).OfType<ModCatalog.Mod>().ToList();
        if (chosen.Any(c => c.Id == id)) return "Already on the item.";
        if (chosen.Any(c => c.Families.Intersect(mod.Families).Any() || FamilyKey(c) == FamilyKey(mod)))
            return "The item already has an affix of that family.";
        int prefixes = chosen.Count(c => c.GenerationType == 1), suffixes = chosen.Count(c => c.GenerationType == 2);
        int maxEach = draft.Magic ? 1 : MaxPrefixes;
        if (mod.GenerationType == 1 && prefixes >= maxEach) return $"{maxEach} prefix{(maxEach > 1 ? "es" : "")} at most.";
        if (mod.GenerationType == 2 && suffixes >= (draft.Magic ? 1 : MaxSuffixes)) return $"{(draft.Magic ? 1 : MaxSuffixes)} suffix{(draft.Magic ? "" : "es")} at most.";
        // An Elevated affix from the Elevated page brings its influence (at most two on an item).
        if (listed.Source.StartsWith("Elevated ", StringComparison.Ordinal)
            && Array.IndexOf(InfluenceNames, listed.Source[9..]) is int bit and >= 0)
        {
            var flag = (ItemInfluence)(1 << bit);
            if ((draft.Influences & flag) == 0)
            {
                if (System.Numerics.BitOperations.PopCount((uint)draft.Influences) >= 2)
                    return $"This {listed.Source[9..]} affix needs that influence; the item already has two.";
                draft.Influences |= flag;
            }
        }
        draft.Mods.Add(id);
        return "";
    }

    /// <summary>A magic item keeps one prefix and one suffix.</summary>
    static void Trim(Draft draft, Player player)
    {
        if (!draft.Magic) return;
        var mods = Game.ItemsFor(player).Mods;
        bool prefix = false, suffix = false;
        draft.Mods.RemoveAll(id =>
        {
            bool isSuffix = mods.ById(id)?.GenerationType == 2;
            ref bool seen = ref isSuffix ? ref suffix : ref prefix;
            if (seen) return true;
            seen = true;
            return false;
        });
    }

    static async Task<string> Create(Player player, Draft draft)
    {
        if (!ExchangeOpen(player)) return "Open Faustus's Currency Exchange.";
        var items = Game.ItemsFor(player);
        Item? item;
        string name;
        lock (draft)
        {
            if (draft.Unique && draft.Imported && draft.UniqueItem is { } imported)
            {
                name = draft.ImportName;
                item = imported;
            }
            else if (draft.Unique)
            {
                var all = Uniques(player);
                if ((uint)draft.UniqueIndex >= all.Length || draft.UniqueItem is null) return "Choose a unique.";
                name = all[draft.UniqueIndex].Name;
                item = draft.UniqueItem;
            }
            else
            {
                if (draft.BaseId is null || items.Find(draft.BaseId) is not { } type) return "Choose a base.";
                name = type.Name;
                var mods = new JsonArray();
                // A corrupted implicit replaces the base's implicits and corrupts the item, like a Vaal Orb's outcome.
                var corrupted = draft.CorruptedImplicit is { } corruptedId ? items.Mods.ById(corruptedId) : null;
                foreach (var implicitMod in corrupted is not null ? [corrupted] : type.Implicits ?? [])
                    mods.Add(Spec(implicitMod, "implicit", draft.MaxRolls));
                foreach (string id in draft.Mods)
                    if (items.Mods.ById(id) is { } mod) mods.Add(Spec(mod, "explicit", draft.MaxRolls));
                var states = new JsonArray();
                for (int bit = 0; bit < 6; bit++)
                    if (((int)draft.Influences & (1 << bit)) != 0) states.Add(InfluenceNames[bit].ToLowerInvariant());
                if (corrupted is not null) states.Add("corrupted");
                int explicits = draft.Mods.Count;
                var spec = new JsonObject
                {
                    ["base"] = type.Id,
                    ["rarity"] = explicits == 0 ? "normal" : draft.Magic ? "magic" : "rare",
                    ["itemLevel"] = draft.ItemLevel,
                    ["quality"] = type.Components.Contains("Quality") ? 20 : 0,
                    ["identified"] = true,
                    ["states"] = states,
                    ["mods"] = mods,
                };
                item = ItemCrafter.Build(items, Game.RollsFor(player), spec.ToJsonString(), draft.ItemLevel, Random.Shared, out string? error);
                if (item is null) return $"Could not create the item: {error}";
            }
        }
        if (item is null) return $"Could not create {name}.";
        return await Give(player, item, name);
    }

    /// <summary>Puts the item into the main inventory and tells the client.</summary>
    static async Task<string> Give(Player player, Item item, string name)
    {
        var inventory = Game.ItemsOf(player);
        if (ItemMoves.BuyToInventory(inventory, null, item, null, Game.ShapeOf, out string why) is not { } bought)
            return $"Not created: {why}.";
        var into = bought.Into;
        await Program.Send(player, InstanceItems.InventoryChange(PlayerInventories.InventoryId(PlayerInventories.MainInventory),
            inventory.NextRevision(PlayerInventories.MainInventory), into.RemovedIds, into.AddedItems),
            $"Craft Item: {name} into the inventory");
        return $"{name} is in your inventory.";
    }

    // ---- Import ----

    /// <summary>paste i n piece: a piece of the clipboard text (base64). On the last piece: an item ("Rarity:") goes
    /// into the editor with its exact values; anything else is read as a Path of Building link or code (/pob).
    /// Null while pieces are still coming.</summary>
    static async Task<string?> Paste(Player player, Draft draft, string[] words, bool create = false)
    {
        if (words.Length < 5 || !int.TryParse(words[2], out int index) || !int.TryParse(words[3], out int count)
            || count is < 1 or > MaxPastePieces || (uint)index >= (uint)count) return "Could not read the clipboard.";
        string text;
        lock (draft)
        {
            if (index == 0 || draft.Paste is null || draft.Paste.Length != count) draft.Paste = new string[count];
            draft.Paste[index] = words[4];
            if (draft.Paste.Any(p => p is null)) return null;
            try { text = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(draft.Paste))); }
            catch (FormatException) { draft.Paste = null; return "Could not read the clipboard."; }
            draft.Paste = null;
        }
        if (text.Contains("Rarity:", StringComparison.Ordinal))
        {
            if (!create) return Import(player, draft, text);
            var made = ItemImport.Parse(player, text);
            if (made.Item is not { } item) return $"Could not import the item: {made.Error}";
            string given = await Give(player, item, made.Name);
            return made.Unmatched.Count == 0 ? given : $"{given} Not matched: {string.Join(" / ", made.Unmatched.Take(3))}";
        }
        if (!PobAvailable) return "Copy an item (Ctrl+C on it in game, or Copy in Path of Building) first.";
        var who = Program.PlayerOf(player);
        foreach (string line in await PobImport.Prepare(player, text)) await who.Tell(line);
        return "Build read: see the chat, then type /pob confirm.";
    }

    /// <summary>Whether /pob is on (the setting), for the Import button's build texts.</summary>
    internal static bool PobAvailable;

    static string Import(Player player, Draft draft, string text)
    {
        var result = ItemImport.Parse(player, text);
        if (result.Item is not { } item) return result.Error ?? "Could not read the item.";
        lock (draft)
        {
            draft.Unique = true;
            draft.Imported = true;
            draft.ImportName = result.Name.Length > 0 ? result.Name : "Imported item";
            draft.UniqueItem = item;
            draft.BaseQuery = "";
            draft.BasePage = 0;
            draft.AddList = null;
            draft.Variant = -1;
            draft.Seed = null;
            draft.MaxRolls = false;
            var all = Uniques(player);
            draft.UniqueIndex = item.Rarity == ItemRarity.Unique
                ? Array.FindIndex(all, d => d.Name.Equals(result.Name, StringComparison.OrdinalIgnoreCase)) : -1;
        }
        return result.Unmatched.Count == 0 ? $"Imported {result.Name}: edit its values, then Create."
            : $"Imported {result.Name}; not matched: {string.Join(" / ", result.Unmatched.Take(2))}";
    }

    // ---- Uniques ----

    /// <summary>Rolls the draft's unique again with its chosen variant (or Timeless conqueror) and seed.</summary>
    static string RollUnique(Player player, Draft draft)
    {
        if (draft.Imported && (uint)draft.UniqueIndex >= (uint)Uniques(player).Length) return "An imported item cannot be rerolled: edit its lines.";
        draft.Imported = false;
        var all = Uniques(player);
        if ((uint)draft.UniqueIndex >= all.Length) { draft.UniqueItem = null; return "Choose a unique."; }
        var definition = all[draft.UniqueIndex];
        var items = Game.ItemsFor(player);
        var catalog = Game.UniquesFor(player);
        Item? item;
        if (definition.BaseTypeId == TimelessJewelCatalog.BaseId && TimelessJewelCatalog.Find(definition.Name) is { } legion)
        {
            var shell = catalog.Create(definition, Random.Shared);
            if (draft.Seed is { } wanted)
                draft.Seed = Math.Clamp(wanted, legion.DisplayedMinSeed, legion.DisplayedMaxSeed);
            int? conqueror = (uint)draft.Variant < legion.Conquerors.Length ? legion.Conquerors[draft.Variant].Index : null;
            var seeded = TimelessJewelCatalog.Create(items, legion.Name, draft.Seed, conqueror, random: Random.Shared);
            item = shell is null || seeded is null ? null : shell with { Mods = seeded.Mods };
        }
        else
        {
            if (definition.Variants is { Length: > 0 } variants && (uint)draft.Variant < variants.Length)
                definition = definition with { CreationVariant = variants[draft.Variant].Name };
            item = catalog.Create(definition, Random.Shared);
        }
        if (item is null) { draft.UniqueItem = null; return $"Could not roll {definition.Name}."; }
        draft.UniqueItem = draft.MaxRolls ? MaximisedUnique(player, item) : item;
        return "";
    }

    /// <summary>Every value at the top of its range (the unique's own range where it has one).</summary>
    static Item MaximisedUnique(Player player, Item item)
    {
        var mods = Game.ItemsFor(player).Mods;
        var rolls = Game.UniquesFor(player).RollsOf(item);
        return item with { Mods = [.. item.Mods.Select(m => Fixed(mods, m) ? m
            : Maximised(mods, m, (mod, i) => rolls?.Invoke(mod, m.Section, i)))] };
    }

    /// <summary>Lines the tool leaves alone: a Timeless Jewel's seed line (edited through its own seed).</summary>
    static bool Fixed(ModCatalog mods, ItemMod m) =>
        mods.ByHash(m.Hash)?.Id is { } id && (TimelessJewelCatalog.All.Any(e => e.ModId == id) || Anointment(id));

    /// <summary>An anoint ("Allocates Charisma"): its value is a passive's graph id, not a number to set.</summary>
    static bool Anointment(string id) => id.StartsWith("GrantedPassive", StringComparison.Ordinal);

    /// <summary>The range of each value of a line: the unique's own, else the mod's.</summary>
    static (int Min, int Max)[] Ranges(Player player, Item item, ItemMod m)
    {
        if (Game.ItemsFor(player).Mods.ByHash(m.Hash) is not { } mod) return [];
        var rolls = Game.UniquesFor(player).RollsOf(item);
        return [.. mod.Stats.Select((s, i) => rolls?.Invoke(mod, m.Section, i) ?? (Math.Min(s.Min, s.Max), Math.Max(s.Min, s.Max)))];
    }

    /// <summary>uset row v1 [v2 …] (each value clamped to its range), or uset row min|max.</summary>
    static string SetUniqueValues(Player player, Draft draft, string[] args)
    {
        if (draft.UniqueItem is not { } item) return "Choose a unique.";
        var rows = EditableRows(player, item, draft.Imported);
        if (args.Length < 2 || !int.TryParse(args[0], out int row) || (uint)row >= rows.Count) return "";
        int at = rows[row];
        var line = item.Mods[at];
        var ranges = Ranges(player, item, line);
        var values = line.Values.ToArray();
        for (int i = 0; i < values.Length && i < ranges.Length; i++)
        {
            var (min, max) = ranges[i];
            if (args[1] == "min") values[i] = min;
            else if (args[1] == "max") values[i] = max;
            else if (i + 1 < args.Length && int.TryParse(args[i + 1].Trim('(', ')', ',', '+', '%'), out int typed))
                values[i] = Math.Clamp(typed, min, max);
        }
        var mods = item.Mods.ToArray();
        mods[at] = line with { Values = values };
        draft.UniqueItem = item with { Mods = mods };
        return "";
    }

    /// <summary>The item's lines shown for editing (an imported item's enchantments, then implicits, then explicits), as
    /// indexes into its mod list.</summary>
    static List<int> EditableRows(Player player, Item item, bool imported = false)
    {
        var mods = Game.ItemsFor(player).Mods;
        return [.. item.Mods.Select((m, i) => (m, i))
            .Where(e => (e.m.Section is ModSection.Implicit or ModSection.Explicit || imported && e.m.Section == ModSection.Enchant)
                && mods.ByHash(e.m.Hash) is not null)
            .OrderBy(e => e.m.Section switch { ModSection.Enchant => 0, ModSection.Implicit => 1, _ => 2 })
            .Select(e => e.i).Take(UniqueRows)];
    }

    /// <summary>Every affix the imported item's base can take at its item level: each source page (Base, ranks I-V, Veiled,
    /// Elevated), prefixes then suffixes, tagged with its kind and page.</summary>
    static List<(ModCatalog.Mod Mod, string Tag, int Source)> ImportAffixes(Player player, Draft draft, Item item)
    {
        var items = Game.ItemsFor(player);
        if (items.ByHash(item.TypeHash) is not { } type) return [];
        string key = $"{type.Id}|{item.ItemLevel}|{(int)item.Influences}";
        if (draft.AddList is { } ready && draft.AddKey == key) return ready;
        var list = new List<(ModCatalog.Mod, string, int)>();
        foreach (bool suffix in new[] { false, true })
            for (int source = 0; source < SourceNames.Length; source++)
            {
                var page = new Draft { BaseId = type.Id, ItemLevel = item.ItemLevel, Influences = item.Influences, Source = source, Suffix = suffix };
                foreach (var (mod, tier, from) in Affixes(player, page).DistinctBy(e => e.Mod.Id))
                    list.Add((mod, $"{(suffix ? "Suffix" : "Prefix")} · {(from.Length > 0 ? from : source == 0 ? $"T{tier}" : $"Rank {SourceNames[source]} T{tier}")}", source));
            }
        draft.AddKey = key;
        return draft.AddList = list;
    }

    /// <summary>The ranked tiers (T1 last in each series) of every family for a rank page, whatever the base.</summary>
    static List<(ModCatalog.Mod Mod, string Tag, int Source)> AnyBaseAffixes(int source)
    {
        if (source is < 1 or > 5 || CurrencyCrafting.RankedSeriesAll is not { } all) return [];
        var list = new List<(ModCatalog.Mod, string, int)>();
        foreach (var series in all(source))
            for (int i = 0; i < series.Length; i++)
                if (series[i].GenerationType is 1 or 2)
                    list.Add((series[i], $"{(series[i].GenerationType == 2 ? "Suffix" : "Prefix")} · Rank {SourceNames[source]} T{series.Length - i} · any base", source));
        return list;
    }

    /// <summary>uupgrade: every affix of the imported item becomes the best tier of its family on the chosen source page
    /// (Base, ranks I-V, Veiled, Elevated), best roll with Max rolls, else a random one. An affix with no such version
    /// stays.</summary>
    static string UpgradeImported(Player player, Draft draft)
    {
        if (!draft.Imported || draft.UniqueItem is not { } item) return "Import an item first.";
        var mods = Game.ItemsFor(player).Mods;
        // Tiered entries only ("T1"), best first: the Base page's extras (essence, bench …) are no upgrade target.
        var page = ImportAffixes(player, draft, item)
            .Where(e => e.Source == draft.Source && (draft.Source is VeiledSource or ElevatedSource || System.Text.RegularExpressions.Regex.IsMatch(e.Tag, @"\bT\d+$")))
            .OrderByDescending(e => e.Mod.Level).ThenByDescending(e => e.Mod.Stats.Sum(s => (long)Math.Abs(s.Max))).ToList();
        static string Stats(ModCatalog.Mod m) => string.Join(',', m.Stats.Select(s => s.Id).Order());
        var lines = item.Mods.ToArray();
        int changed = 0, kept = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Section != ModSection.Explicit || mods.ByHash(lines[i].Hash) is not { GenerationType: 1 or 2 } mod) continue;
            // The best tier of the same kind and family (or the same stats) on the page.
            var best = page.FirstOrDefault(e => e.Mod.GenerationType == mod.GenerationType && FamilyKey(e.Mod) == FamilyKey(mod)).Mod
                ?? page.FirstOrDefault(e => e.Mod.GenerationType == mod.GenerationType && Stats(e.Mod) == Stats(mod)).Mod;
            // An affix the base never rolls (a ranked crit multiplier on a ring) still takes its family's best tier.
            if (best is null && draft.Source is >= 1 and <= 5 && CurrencyCrafting.RankedSeriesOf?.Invoke(mod.Id, draft.Source) is { Length: > 0 } series)
                best = series[^1];
            if (best is null) { kept++; continue; }
            int[] values = [.. best.Stats.Select(s => draft.MaxRolls ? s.Max : Random.Shared.Next(Math.Min(s.Min, s.Max), Math.Max(s.Min, s.Max) + 1))];
            lines[i] = new ItemMod(ModSection.Explicit, best.Hash, values);
            changed++;
        }
        draft.UniqueItem = item with { Mods = lines };
        return $"{changed} affix{(changed == 1 ? "" : "es")} set to {SourceNames[draft.Source]}" + (kept > 0 ? $"; {kept} with no {SourceNames[draft.Source]} version kept." : ".");
    }

    /// <summary>Whether every word of the search is in the text, a plural also finding its singular ("skills gems" finds
    /// "+1 to Level of all Skill Gems").</summary>
    static bool Found(string query, string text)
    {
        foreach (string word in query.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (!text.Contains(word, StringComparison.OrdinalIgnoreCase)
                && !(word.Length > 3 && word.EndsWith('s') && text.Contains(word[..^1], StringComparison.OrdinalIgnoreCase)))
                return false;
        return true;
    }

    /// <summary>uadd id: puts an affix on the imported item (best roll with Max rolls, else a random one), within three
    /// prefixes and three suffixes and one affix per family. An Elevated affix brings its influence.</summary>
    static string AddToImported(Player player, Draft draft, string id)
    {
        if (!draft.Imported || draft.UniqueItem is not { } item) return "Import an item first.";
        var mods = Game.ItemsFor(player).Mods;
        var listed = ImportAffixes(player, draft, item).FirstOrDefault(e => e.Mod.Id == id);
        if (listed.Mod is null) listed = AnyBaseAffixes(draft.Source).FirstOrDefault(e => e.Mod.Id == id);
        if (listed.Mod is not { } mod) return "That affix cannot go on this base.";
        var explicits = item.Mods.Where(m => m.Section == ModSection.Explicit).Select(m => mods.ByHash(m.Hash)).OfType<ModCatalog.Mod>().ToList();
        if (explicits.Any(c => c.Id == id)) return "Already on the item.";
        if (explicits.Any(c => c.Families.Intersect(mod.Families).Any() || FamilyKey(c) == FamilyKey(mod)))
            return "The item already has an affix of that family: delete it first (X).";
        int same = explicits.Count(c => c.GenerationType == mod.GenerationType);
        // The item's own limits: experimental bases change them (Helical Ring: -2 prefixes, +1 suffix).
        var (maxPrefix, maxSuffix) = Game.RollsFor(player).RareMaxAffixes(item);
        int most = mod.GenerationType == 1 ? maxPrefix : maxSuffix;
        if (same >= most) return $"{most} {(mod.GenerationType == 1 ? "prefixes" : "suffixes")} at most: delete one first (X).";
        var influences = item.Influences;
        int at = listed.Tag.IndexOf("Elevated ", StringComparison.Ordinal);
        if (at >= 0 && Array.IndexOf(InfluenceNames, listed.Tag[(at + 9)..]) is int bit and >= 0)
        {
            var flag = (ItemInfluence)(1 << bit);
            if ((influences & flag) == 0 && System.Numerics.BitOperations.PopCount((uint)influences) >= 2)
                return $"This {InfluenceNames[bit]} affix needs that influence; the item already has two.";
            influences |= flag;
        }
        int[] values = [.. mod.Stats.Select(s => draft.MaxRolls ? s.Max : Random.Shared.Next(Math.Min(s.Min, s.Max), Math.Max(s.Min, s.Max) + 1))];
        int count = explicits.Count + 1;
        var rarity = item.Rarity == ItemRarity.Unique ? ItemRarity.Unique
            : count > 2 || explicits.Any(c => c.GenerationType == mod.GenerationType) ? ItemRarity.Rare
            : item.Rarity == ItemRarity.Rare ? ItemRarity.Rare : ItemRarity.Magic;
        draft.UniqueItem = item with
        {
            Mods = [.. item.Mods, new ItemMod(ModSection.Explicit, mod.Hash, values)],
            Influences = influences,
            Rarity = rarity,
        };
        if (influences != item.Influences) draft.AddList = null;
        return "";
    }

    /// <summary>udel row: takes a line off an imported item (any line: enchantment, implicit or affix).</summary>
    static string DeleteImportedLine(Player player, Draft draft, string arg)
    {
        if (!draft.Imported || draft.UniqueItem is not { } item) return "Only an imported item's lines can be deleted.";
        var rows = EditableRows(player, item, imported: true);
        if (!int.TryParse(arg, out int row) || (uint)row >= rows.Count) return "";
        var mods = item.Mods.ToList();
        mods.RemoveAt(rows[row]);
        draft.UniqueItem = item with { Mods = mods };
        return "";
    }

    /// <summary>A line worded with its actual values.</summary>
    static string WordsOf(ModCatalog mods, ItemMod m) => string.Join(", ", LinesOf(mods, m));

    static IEnumerable<string> LinesOf(ModCatalog mods, ItemMod m) => mods.ByHash(m.Hash) is { } mod
        ? Anointment(mod.Id) && m.Values.Count > 0
            ? [$"Allocates {ItemImport.NotableName(m.Values[0]) ?? m.Values[0].ToString(System.Globalization.CultureInfo.InvariantCulture)}"]
        : WordLines(mod with { Stats = [.. mod.Stats.Select((s, i) => i < m.Values.Count ? s with { Min = m.Values[i], Max = m.Values[i] } : s)] })
        : [];

    static JsonObject Spec(ModCatalog.Mod mod, string section, bool max)
    {
        var spec = new JsonObject { ["id"] = mod.Id, ["section"] = section };
        if (max) spec["values"] = new JsonArray([.. mod.Stats.Select(s => JsonValue.Create(s.Max))]);
        return spec;
    }

    static ItemMod Maximised(ModCatalog mods, ItemMod m, Func<ModCatalog.Mod, int, (int Min, int Max)?> range)
    {
        if (mods.ByHash(m.Hash) is not { } mod) return m;
        return m with { Values = [.. m.Values.Select((v, i) =>
            range(mod, i) is { } r ? r.Max : i < mod.Stats.Count ? mod.Stats[i].Max : v)] };
    }

    // ---- Wording ----

    /// <summary>The mod with a unique's own roll ranges (UniqueCatalog.RollRange) in place of Mods.dat's.</summary>
    static ModCatalog.Mod WithRanges(ModCatalog.Mod mod, UniqueCatalog.Definition definition, bool isImplicit)
    {
        if (definition.Ranges is not { Length: > 0 } ranges) return mod;
        var own = ranges.Where(r => r.Mod == mod.Id && r.Implicit == isImplicit).ToList();
        if (own.Count == 0) return mod;
        return mod with { Stats = [.. mod.Stats.Select((s, i) => own.FirstOrDefault(r => r.Stat == i) is { } r
            ? s with { Min = r.Min, Max = r.Max } : s)] };
    }

    static StatDescriptions Descriptions => descriptions ??= StatDescriptions.Load();

    /// <summary>A mod's lines as the client words them, each value as (min-max) when it rolls.</summary>
    internal static string Words(ModCatalog.Mod mod, bool max = false)
    {
        var lines = WordLines(mod, max).ToList();
        return lines.Count > 0 ? string.Join(", ", lines) : mod.Id;
    }

    /// <summary>Stats the server's stat descriptions lack but the client words: their tooltip line.</summary>
    static readonly Dictionary<string, string> Unworded = new(StringComparer.Ordinal)
    {
        ["%_of_your_and_your_minions_damage_cannot_be_reflected"] = "{0}% of Hit Damage from you and your Minions cannot be Reflected",
    };

    /// <summary>A mod's lines as the client shows them, one per tooltip line.</summary>
    internal static IEnumerable<string> WordLines(ModCatalog.Mod mod, bool max = false)
    {
        var lines = new List<string>();
        var used = new HashSet<int>();
        for (int i = 0; i < mod.Stats.Count; i++)
        {
            if (used.Contains(i)) continue;
            string statName = Program.Stats.Name(mod.Stats[i].Id);
            if (Descriptions.For(statName) is not { } description)
            {
                if (Unworded.TryGetValue(statName, out var words))
                {
                    var s = mod.Stats[i];
                    int lo = max ? s.Max : s.Min;
                    lines.Add(string.Format(words, lo == s.Max ? $"{lo}" : $"({lo}-{s.Max})"));
                }
                continue;
            }
            var indexes = description.Stats.Select(s => mod.Stats.ToList().FindIndex(x => Program.Stats.Name(x.Id) == s)).ToList();
            foreach (int index in indexes) if (index >= 0) used.Add(index);
            var mins = indexes.Select(x => x >= 0 ? (max ? mod.Stats[x].Max : mod.Stats[x].Min) : 0).ToArray();
            var maxes = indexes.Select(x => x >= 0 ? mod.Stats[x].Max : 0).ToArray();
            var variant = description.Variants.FirstOrDefault(v => Matches(v, maxes)) ?? description.Variants.FirstOrDefault();
            if (variant is null) continue;
            lines.AddRange(Format(variant, mins, maxes).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        // An Eldritch implicit that needs a boss nearby: the client puts "While a Unique Enemy is in your Presence, " first.
        foreach (var (prefix, stat) in ItemImport.Presence)
            if (mod.Stats.Any(s => Program.Stats.Name(s.Id) == stat))
                return lines.Select(l => prefix + l);
        return lines;
    }

    static bool Matches(StatDescriptions.Variant variant, int[] values)
    {
        for (int i = 0; i < variant.Conditions.Count && i < values.Length; i++)
        {
            string c = variant.Conditions[i];
            int v = values[i];
            if (c == "#") continue;
            if (c.StartsWith('!')) { if (int.TryParse(c[1..], out int not) && v == not) return false; continue; }
            var parts = c.Split('|');
            int lo = parts[0] == "#" ? int.MinValue : int.TryParse(parts[0], out int a) ? a : int.MinValue;
            int hi = parts.Length == 1 ? lo : parts[1] == "#" ? int.MaxValue : int.TryParse(parts[1], out int b) ? b : int.MaxValue;
            if (v < lo || v > hi) return false;
        }
        return true;
    }

    static string Format(StatDescriptions.Variant variant, int[] mins, int[] maxes)
    {
        string Value(int index, bool plus)
        {
            if (index >= mins.Length) return "#";
            double lo = Handle(variant, index, mins[index]), hi = Handle(variant, index, maxes[index]);
            if (lo > hi) (lo, hi) = (hi, lo);
            string Show(double v) => (plus && v > 0 ? "+" : "") + v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return lo == hi ? Show(hi) : $"({Show(lo)}-{Show(hi).TrimStart('+')})";
        }
        int next = 0;
        string text = System.Text.RegularExpressions.Regex.Replace(variant.Text, @"\{(\d*)(:[^}]*)?\}", m =>
        {
            int index = m.Groups[1].Value.Length > 0 ? int.Parse(m.Groups[1].Value) : next;
            next = index + 1;
            return Value(index, m.Groups[2].Value.Contains('+'));
        });
        return text.Replace("\\n", "\n");
    }

    static double Handle(StatDescriptions.Variant variant, int index, int value)
    {
        double v = value;
        foreach (var (name, stat) in variant.Handlers)
        {
            if (stat - 1 != index) continue;
            v = name switch
            {
                "negate" or "negate_and_double" => name == "negate" ? -v : -2 * v,
                "double" => v * 2,
                "divide_by_one_hundred" or "divide_by_one_hundred_2dp" or "divide_by_one_hundred_2dp_if_required" => v / 100,
                "divide_by_ten_0dp" or "divide_by_ten_1dp" or "divide_by_ten_1dp_if_required" => v / 10,
                "per_minute_to_per_second" or "per_minute_to_per_second_0dp" or "per_minute_to_per_second_1dp"
                    or "per_minute_to_per_second_2dp" or "per_minute_to_per_second_2dp_if_required" => v / 60,
                "milliseconds_to_seconds" or "milliseconds_to_seconds_0dp" or "milliseconds_to_seconds_1dp"
                    or "milliseconds_to_seconds_2dp" or "milliseconds_to_seconds_2dp_if_required" => v / 1000,
                "locations_to_metres" => v / 10,
                "divide_by_two_0dp" => v / 2,
                "divide_by_three" => v / 3,
                "divide_by_five" => v / 5,
                "divide_by_six" => v / 6,
                "divide_by_twelve" => v / 12,
                "divide_by_fifteen_0dp" => v / 15,
                "divide_by_twenty_then_double_0dp" => Math.Floor(v / 20) * 2,
                "times_twenty" => v * 20,
                "times_one_point_five" => v * 1.5,
                "plus_two_hundred" => v + 200,
                "multiplicative_damage_modifier" => v + 100,
                "30%_of_value" => v * 0.3,
                "60%_of_value" => v * 0.6,
                "divide_by_one_thousand" => v / 1000,
                "deciseconds_to_seconds" => v / 10,
                "divide_by_twenty" => v / 20,
                "divide_by_four" => v / 4,
                "divide_by_one_hundred_and_negate" => -v / 100,
                "permyriad_per_minute_to_%_per_second" => v / 6000,
                _ => v,
            };
        }
        return v;
    }

    static string Clean(string text) => text.Replace('|', '/').Replace(RowSep, ' ').Replace(FieldSep, '-');

    // ---- State lines ----

    /// <summary>
    /// S|open|mode|title|ilvl|influence bits|source|kind|magic|maxroll|selected rows|status|code — kind is 0 prefixes,
    /// 1 suffixes, 2 corrupted implicits; selected rows are "text~P or S" for each chosen affix, then "text~C" for the
    /// corrupted implicit; code 3 asks the client to open the panel.
    /// L|list (base, unique or mod)|page|pages|total|rows — each row "key~name~tag~selected (1/0)".
    /// </summary>
    static IEnumerable<string> Lines(Player player, Draft draft, string status, bool open)
    {
        var items = Game.ItemsFor(player);
        string title;
        var selected = new List<string>();
        string preview = "", unique = "";
        var lists = new List<string>();
        lock (draft)
        {
            if (draft.Unique)
            {
                var all = Uniques(player);
                title = (uint)draft.UniqueIndex < all.Length ? all[draft.UniqueIndex].Name : "Choose a unique";
                var matching = all.Select((d, i) => (d, i)).Where(e => draft.BaseQuery.Length == 0
                    || e.d.Name.Contains(draft.BaseQuery, StringComparison.OrdinalIgnoreCase)
                    || (items.Find(e.d.BaseTypeId)?.Name.Contains(draft.BaseQuery, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
                draft.BasePage = Math.Min(draft.BasePage, Math.Max(0, (matching.Count - 1) / PageSize));
                if (draft.Imported && draft.UniqueItem is { } imported)
                {
                    title = draft.ImportName;
                    var baseType = items.ByHash(imported.TypeHash);
                    var rowsOf = EditableRows(player, imported, imported: true);
                    var implicits = rowsOf.Where(i => imported.Mods[i].Section is ModSection.Enchant or ModSection.Implicit)
                        .SelectMany(i => LinesOf(items.Mods, imported.Mods[i]));
                    var explicits = rowsOf.Where(i => imported.Mods[i].Section == ModSection.Explicit).SelectMany(i => LinesOf(items.Mods, imported.Mods[i]));
                    string rarity = imported.Rarity switch { ItemRarity.Unique => "unique", ItemRarity.Rare => "rare", ItemRarity.Magic => "magic", _ => "normal" };
                    string art = imported.Rarity == ItemRarity.Unique ? draft.ImportName + ">" + baseType?.Id : baseType?.Id ?? "";
                    preview = Preview(rarity, draft.ImportName, baseType?.Name ?? "", art, imported.ItemLevel, implicits, explicits);
                    var definition = (uint)draft.UniqueIndex < all.Length && imported.Rarity == ItemRarity.Unique ? all[draft.UniqueIndex] : null;
                    unique = UniqueLine(player, draft, definition, imported, rowsOf);
                }
                else if ((uint)draft.UniqueIndex < all.Length && draft.UniqueItem is { } made)
                {
                    var d = all[draft.UniqueIndex];
                    var baseType = items.Find(d.BaseTypeId);
                    var rowsOf = EditableRows(player, made);
                    var implicits = rowsOf.Where(i => made.Mods[i].Section == ModSection.Implicit).SelectMany(i => LinesOf(items.Mods, made.Mods[i]));
                    var explicits = rowsOf.Where(i => made.Mods[i].Section == ModSection.Explicit).SelectMany(i => LinesOf(items.Mods, made.Mods[i]));
                    preview = Preview("unique", d.Name, baseType?.Name ?? "", d.Name + ">" + d.BaseTypeId, made.ItemLevel, implicits, explicits);
                    unique = UniqueLine(player, draft, d, made, rowsOf);
                }
                else if ((uint)draft.UniqueIndex < all.Length)
                {
                    var d = all[draft.UniqueIndex];
                    var baseType = items.Find(d.BaseTypeId);
                    IEnumerable<ModCatalog.Mod> implicitMods = d.Implicits is { } ids
                        ? ids.Select(items.Mods.ById).OfType<ModCatalog.Mod>() : baseType?.Implicits ?? [];
                    var implicits = implicitMods.SelectMany(m => WordLines(WithRanges(m, d, true), draft.MaxRolls));
                    var explicits = d.Mods.Select(items.Mods.ById).OfType<ModCatalog.Mod>()
                        .SelectMany(m => WordLines(WithRanges(m, d, false), draft.MaxRolls));
                    preview = Preview("unique", d.Name, baseType?.Name ?? "", d.Name + ">" + d.BaseTypeId, d.ItemLevel, implicits, explicits);
                }
                if (draft.Imported && draft.UniqueItem is { } importedItem)
                {
                    // The left list offers the affixes to add (search by text, name or page: "Suffix", "III", "Veiled").
                    var on = importedItem.Mods.Select(m => m.Hash).ToHashSet();
                    // The source chips pick the page (Base, ranks I-V, Veiled, Elevated), as for a rare.
                    var affixes = ImportAffixes(player, draft, importedItem).Where(e => e.Source == draft.Source
                        && Found(draft.BaseQuery, Words(e.Mod) + " " + e.Mod.Name + " " + e.Tag)).ToList();
                    // A search also finds the ranked tiers of families this base never rolls (owner, December 31).
                    if (draft.BaseQuery.Trim().Length > 0)
                    {
                        var listedIds = affixes.Select(e => e.Mod.Id).ToHashSet(StringComparer.Ordinal);
                        affixes.AddRange(AnyBaseAffixes(draft.Source).Where(e => !listedIds.Contains(e.Mod.Id)
                            && Found(draft.BaseQuery, Words(e.Mod) + " " + e.Mod.Name + " " + e.Tag)));
                    }
                    draft.BasePage = Math.Min(draft.BasePage, Math.Max(0, (affixes.Count - 1) / PageSize));
                    lists.Add(List("base", draft.BasePage, affixes.Count, affixes.Skip(draft.BasePage * PageSize).Take(PageSize)
                        .Select(e => Row(e.Mod.Id, Words(e.Mod), e.Tag + "  ·  ilvl " + e.Mod.Level, on.Contains(e.Mod.Hash)))));
                }
                else
                    lists.Add(List("unique", draft.BasePage, matching.Count, matching.Skip(draft.BasePage * PageSize).Take(PageSize)
                        .Select(e => Row(e.i.ToString(System.Globalization.CultureInfo.InvariantCulture), e.d.Name,
                            items.Find(e.d.BaseTypeId)?.Name ?? "", e.i == draft.UniqueIndex))));
            }
            else
            {
                var type = draft.BaseId is null ? null : items.Find(draft.BaseId);
                title = type?.Name ?? "Choose a base";
                var bases = Bases(items, draft.BaseQuery).ToList();
                draft.BasePage = Math.Min(draft.BasePage, Math.Max(0, (bases.Count - 1) / PageSize));
                lists.Add(List("base", draft.BasePage, bases.Count, bases.Skip(draft.BasePage * PageSize).Take(PageSize)
                    .Select(t => Row(t.Id, t.Name, $"{t.Class} {t.DropLevel}", t.Id == draft.BaseId))));
                var affixes = (draft.Corrupt
                        ? CorruptedImplicits(player, draft).Select(m => (Mod: m, Tier: 0, Source: "Corrupted"))
                        : Affixes(player, draft))
                    .Where(e => Found(draft.ModQuery, Words(e.Mod) + " " + e.Mod.Name)).ToList();
                draft.ModPage = Math.Min(draft.ModPage, Math.Max(0, (affixes.Count - 1) / PageSize));
                lists.Add(List("mod", draft.ModPage, affixes.Count, affixes.Skip(draft.ModPage * PageSize).Take(PageSize)
                    .Select(e => Row(e.Mod.Id, Words(e.Mod), $"{(e.Tier > 0 ? $"T{e.Tier}" : e.Source)}  ·  ilvl {e.Mod.Level}",
                        draft.Mods.Contains(e.Mod.Id) || e.Mod.Id == draft.CorruptedImplicit))));
                foreach (string id in draft.Mods)
                    if (items.Mods.ById(id) is { } mod)
                        selected.Add(Clean(Words(mod)) + FieldSep + (mod.GenerationType == 1 ? "P" : "S"));
                var corruptedMod = draft.CorruptedImplicit is { } cid ? items.Mods.ById(cid) : null;
                if (corruptedMod is not null) selected.Add(Clean(Words(corruptedMod)) + FieldSep + "C");
                if (type is not null)
                {
                    // Prefixes first, then suffixes, as the game lists them.
                    var chosen = draft.Mods.Select(items.Mods.ById).OfType<ModCatalog.Mod>()
                        .OrderBy(m => m.GenerationType).SelectMany(m => WordLines(m, draft.MaxRolls)).ToList();
                    string rarity = chosen.Count == 0 ? "normal" : draft.Magic ? "magic" : "rare";
                    string name = rarity == "rare" ? "Rare " + type.Name : type.Name;
                    if (corruptedMod is not null) chosen.Add("Corrupted");
                    preview = Preview(rarity, name, type.Name, type.Id, draft.ItemLevel,
                        (corruptedMod is not null ? [corruptedMod] : type.Implicits ?? []).SelectMany(m => WordLines(m, draft.MaxRolls)), chosen);
                }
            }
        }
        string Bool(bool b) => b ? "1" : "0";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        yield return MessagePrefix + string.Join('|', "S", Bool(ExchangeOpen(player)), draft.Imported ? "imported" : draft.Unique ? "unique" : "rare", Clean(title),
            draft.ItemLevel.ToString(inv), ((int)draft.Influences).ToString(inv), draft.Source.ToString(inv), draft.Corrupt ? "2" : Bool(draft.Suffix),
            Bool(draft.Magic), Bool(draft.MaxRolls), string.Join(RowSep, selected), Clean(status), open ? "3" : "0");
        foreach (string list in lists) yield return list;
        if (preview.Length > 0) yield return preview;
        if (unique.Length > 0) yield return unique;
    }

    /// <summary>U|variant heading|variant names|chosen variant|seed|seed min|seed max|rows — each row
    /// "text~range~values~editable (1/0)"; seed fields are empty for a unique without a seed.</summary>
    static string UniqueLine(Player player, Draft draft, UniqueCatalog.Definition? definition, Item item, List<int> rows)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var mods = Game.ItemsFor(player).Mods;
        string heading = "", seed = "", seedMin = "", seedMax = "";
        string[] variants = [];
        if (definition is null) { }
        else if (definition.BaseTypeId == TimelessJewelCatalog.BaseId && TimelessJewelCatalog.Find(definition.Name) is { } legion)
        {
            heading = "CONQUEROR";
            variants = [.. legion.Conquerors.Select(c => c.Name)];
            var spec = TimelessJewelCatalog.Read(item, mods);
            seed = spec?.DisplayedSeed.ToString(inv) ?? "";
            seedMin = legion.DisplayedMinSeed.ToString(inv);
            seedMax = legion.DisplayedMaxSeed.ToString(inv);
        }
        else if (definition.Variants is { Length: > 0 } list)
        {
            heading = "VARIANT";
            variants = [.. list.Select(v => v.Name)];
        }
        var lines = rows.Select(i =>
        {
            var m = item.Mods[i];
            bool editable = !Fixed(mods, m) && Ranges(player, item, m).Any(r => r.Min != r.Max);
            string range = string.Join(" / ", Ranges(player, item, m).Where(r => r.Min != r.Max).Select(r => $"{r.Min}-{r.Max}"));
            return string.Join(FieldSep, Clean(WordsOf(mods, m)), Clean(range),
                string.Join(' ', m.Values.Select(v => v.ToString(inv))), editable ? "1" : "0");
        });
        return MessagePrefix + string.Join('|', "U", heading, string.Join(RowSep, variants.Take(UniqueVariants).Select(Clean)),
            draft.Variant.ToString(inv), seed, seedMin, seedMax, string.Join(RowSep, lines));
    }

    /// <summary>P|rarity|name|base name|art (base Id or unique name)|item level|implicit lines|explicit lines.</summary>
    static string Preview(string rarity, string name, string baseName, string art, int itemLevel,
        IEnumerable<string> implicits, IEnumerable<string> explicits) =>
        MessagePrefix + string.Join('|', "P", rarity, Clean(name), Clean(baseName), Clean(art),
            itemLevel.ToString(System.Globalization.CultureInfo.InvariantCulture),
            string.Join(RowSep, ImplicitsShown(implicits.ToList(), explicits.ToList()).Select(Clean)),
            string.Join(RowSep, explicits.Take(PreviewExplicits).Select(Clean)));

    /// <summary>The implicit lines the preview has room for: PreviewImplicits, more when the affixes leave lines free (an
    /// anointed Focused Amulet shows five).</summary>
    static IEnumerable<string> ImplicitsShown(List<string> implicits, List<string> explicits) =>
        implicits.Take(Math.Max(PreviewImplicits, PreviewImplicits + PreviewExplicits - Math.Min(explicits.Count, PreviewExplicits)));

    static string Row(string key, string name, string tag, bool selected) =>
        string.Join(FieldSep, key, Clean(name), Clean(tag), selected ? "1" : "0");

    static string List(string name, int page, int total, IEnumerable<string> rows) =>
        MessagePrefix + string.Join('|', "L", name, page.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Math.Max(1, (total + PageSize - 1) / PageSize).ToString(System.Globalization.CultureInfo.InvariantCulture),
            total.ToString(System.Globalization.CultureInfo.InvariantCulture), string.Join(RowSep, rows));
#endif
}
