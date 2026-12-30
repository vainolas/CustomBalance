#if !CUSTOMBALANCE_CLIENT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using GameServer.Core.Accounts;
using GameServer.Core.Protocol.Instance;
using AccountCharacter = GameServer.Core.Accounts.Character;

/// <summary>
/// /pob (December 19): imports a Path of Building build onto the current character, through the server's own
/// character build import (CharacterBuildApi). The link (pobb.in, poe.ninja, pastebin) or the export code is read, then
/// the build becomes a save: class, level, bandit, ascendancy, passives and masteries, the gear of the active item set
/// (each item through ItemImport, so its exact rolls), the skill gems in their items' sockets, and the jewels on the
/// tree. "/pob confirm" applies it: the server takes the old connection down, keeps a backup of the old build, changes
/// the class when the build has another one, and the character comes back with the build when it logs in again.
/// The gear it replaces goes into the main inventory first: nothing is lost.
/// </summary>
internal static class PobImport
{
    sealed class Pending
    {
        public ICharacterBuildPlan? Plan;
        public HashSet<byte> Rows = [];
    }

    static readonly ConditionalWeakTable<Player, Pending> Plans = new();
    static ICharacterBuilds? builds;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>The PoB slot names and the inventory rows (and cells) they are.</summary>
    static readonly Dictionary<string, (byte Row, byte X)> Slots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Body Armour"] = (PlayerInventories.BodyArmour, 0), ["Weapon 1"] = (PlayerInventories.Weapon1, 0),
        ["Weapon 2"] = (PlayerInventories.Offhand1, 0), ["Helmet"] = (PlayerInventories.Helmet, 0),
        ["Amulet"] = (PlayerInventories.Amulet, 0), ["Ring 1"] = (PlayerInventories.Ring1, 0),
        ["Ring 2"] = (PlayerInventories.Ring2, 0), ["Gloves"] = (PlayerInventories.Gloves, 0),
        ["Boots"] = (PlayerInventories.Boots, 0), ["Belt"] = (PlayerInventories.Belt, 0),
        ["Flask 1"] = (PlayerInventories.Flask, 0), ["Flask 2"] = (PlayerInventories.Flask, 1),
        ["Flask 3"] = (PlayerInventories.Flask, 2), ["Flask 4"] = (PlayerInventories.Flask, 3),
        ["Flask 5"] = (PlayerInventories.Flask, 4), ["Weapon 1 Swap"] = (14, 0), ["Weapon 2 Swap"] = (15, 0),
        ["Ring 3"] = (PlayerInventories.Ring3, 0),
    };

    internal static void Register(IModContext mod)
    {
        builds = CharacterBuildApi.For(mod);
        CraftItem.PobAvailable = true;
        GameEvents.Command(mod.Manifest.Id, "pob",
            "/pob <pobb.in or poe.ninja link> (or /pob alone with a PoB code or link copied): import a Path of Building build onto this character; /pob confirm applies it",
            Run);
        GameEvents.PlayerEntered.Add(mod.Manifest.Id, Entered);
    }

    static async Task Run(Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        string text = string.Join(' ', args).Trim();
        if (text.Equals("confirm", StringComparison.OrdinalIgnoreCase)) { await who.Tell(Confirm(player)); return; }
        if (text.Equals("refresh", StringComparison.OrdinalIgnoreCase))
        {
            await Requalify(player);
            await who.Tell("Equipment requirements checked again with all your gear on.");
            return;
        }
        if (text.Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            if (Plans.TryGetValue(player, out var old)) { old.Plan?.Dispose(); Plans.Remove(player); }
            await who.Tell("PoB import cancelled.");
            return;
        }
        if (text.Length == 0)
        {
            // No link: the client reads its clipboard (a PoB code or link) and sends it back (CraftItem's paste).
            await who.Tell(CraftItem.MessagePrefix + "C|pob");
            await who.Tell("Reading the build from your clipboard...");
            return;
        }
        await who.Tell("Reading the build...");
        foreach (string line in await Prepare(player, text)) await who.Tell(line);
    }

    /// <summary>Reads the build and stages it; returns the lines to show (the summary and how to confirm, or why not).</summary>
    internal static async Task<List<string>> Prepare(Player player, string input)
    {
        if (builds is null) return ["The build import is not available."];
        string xml;
        try { xml = Decode(await Fetch(input.Trim())); }
        catch (Exception ex) { return [$"Could not read the build: {ex.Message}"]; }
        Built built;
        try { built = Build(player, xml); }
        catch (Exception ex) { return [$"Could not convert the build: {ex.Message}"]; }
        ICharacterBuildPlan plan;
        try { plan = builds.Prepare(Program.PlayerOf(player), built.Json); }
        catch (Exception ex) { return [$"The build was refused: {ex.Message}"]; }
        if (Plans.TryGetValue(player, out var old)) old.Plan?.Dispose();
        Plans.AddOrUpdate(player, new Pending { Plan = plan, Rows = built.Rows });
        var lines = new List<string> { plan.Summary };
        lines.AddRange(plan.Warnings.Take(12).Select(w => "  - " + w));
        if (plan.Warnings.Count > 12) lines.Add($"  ... {plan.Warnings.Count - 12} more.");
        lines.Add("Type /pob confirm within 5 minutes to apply it: you are disconnected, then log in again with the build. "
            + "The gear it replaces goes into your inventory.");
        return lines;
    }

    static string Confirm(Player player)
    {
        if (!Plans.TryGetValue(player, out var pending) || pending.Plan is not { } plan) return "No build waiting: /pob <link> first.";
        // The replaced gear goes into the main inventory, so the build never destroys an item.
        var inventory = Game.ItemsOf(player);
        var moved = new List<(byte Row, InventoryItem Old, uint Added)>();
        string? full = null;
        foreach (byte row in pending.Rows)
            foreach (var old in inventory.Items(row).ToList())
            {
                if (inventory.Remove(row, old.Id) is null) continue;
                var into = inventory.AddStacked(PlayerInventories.MainInventory, old.Item, Game.ShapeOf);
                if (into.Left != 0 || into.Added.Count == 0)
                {
                    inventory.Put(row, old);
                    full = Game.ItemsFor(player).ByHash(old.Item.TypeHash)?.Name ?? "an item";
                    break;
                }
                moved.Add((row, old, into.Added[0].Id));
            }
        void Undo()
        {
            foreach (var (row, old, added) in Enumerable.Reverse(moved))
            {
                inventory.Remove(PlayerInventories.MainInventory, added);
                inventory.Put(row, old);
            }
        }
        if (full is not null)
        {
            Undo();
            return $"Not enough room in your inventory for your current gear ({full}): make room and type /pob confirm again.";
        }
        if (!plan.Confirm())
        {
            Undo();
            Plans.Remove(player);
            return "The build could not be applied (expired, or you are not standing in an area): /pob <link> again.";
        }
        Plans.Remove(player);
        Requalifying[Program.CharacterName(player)] = 0;
        return "Build accepted: log in again.";
    }

    // The server remembers which worn items fell short of their requirements, and an item it switched off no longer
    // counts its own attributes to come back (ItemModStats.Inactive). A PoB build often meets its requirements only
    // with every piece on (an item's own attributes counting, as Path of Building counts them), so one bad count
    // while the character loads leaves its gear off for good. After an import, the first area entry forgets that
    // memory and counts again with all the gear on; "/pob refresh" does the same by hand.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> Requalifying = new();

    static async Task Entered(Player player)
    {
        if (Requalifying.TryRemove(Program.CharacterName(player), out _)) await Requalify(player);
    }

    static async Task Requalify(Player player)
    {
        Game.InactiveItems.TryRemove(Program.CharacterName(player), out _);
        Game.MarkPlayerStats(player, PlayerStatStep.Sources);
        Game.RecomputePoolsAndSpeed(player);
        await Game.SendCharacterStats(player, PlayerStatChange.Sources);
    }

    // ---- Reading the code ----

    static async Task<string> Fetch(string input)
    {
        string? url = null;
        if (Regex.Match(input, @"pobb\.in/(?:u/[^/\s]+/)?([A-Za-z0-9_-]+)") is { Success: true } pobb) url = $"https://pobb.in/{pobb.Groups[1].Value}/raw";
        else if (Regex.Match(input, @"poe\.ninja/pob/(?:raw/)?([A-Za-z0-9_-]+)") is { Success: true } ninja) url = $"https://poe.ninja/pob/raw/{ninja.Groups[1].Value}";
        else if (Regex.Match(input, @"pastebin\.com/(?:raw/)?([A-Za-z0-9]+)") is { Success: true } paste) url = $"https://pastebin.com/raw/{paste.Groups[1].Value}";
        else if (input.StartsWith("http", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unknown link: use pobb.in, poe.ninja or pastebin, or paste the code.");
        if (url is null) return input;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("LocalExile-CustomBalance/1.0");
        using var response = await Http.SendAsync(request);
        if (!response.IsSuccessStatusCode) throw new InvalidDataException($"{url} answered {(int)response.StatusCode}.");
        return (await response.Content.ReadAsStringAsync()).Trim();
    }

    /// <summary>A PoB code (URL-safe base64 of zlib-compressed XML) as its XML.</summary>
    internal static string Decode(string code)
    {
        code = Regex.Replace(code, @"\s+", "");
        if (code.StartsWith('<')) return code;
        string b64 = code.Replace('-', '+').Replace('_', '/');
        b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
        byte[] data = Convert.FromBase64String(b64);
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(zlib, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    // ---- Converting the build ----

    sealed record Built(string Json, HashSet<byte> Rows);

    static Built Build(Player player, string xml)
    {
        var doc = XDocument.Parse(xml);
        var root = doc.Root ?? throw new InvalidDataException("Empty build.");
        var build = root.Element("Build") ?? throw new InvalidDataException("No <Build> in the code.");
        var warnings = new List<string>();
        var items = Game.ItemsFor(player);
        var tree = Game.PassivesFor(player);

        // Class and level.
        string className = (string?)build.Attribute("className") ?? "";
        if (!Enum.TryParse<CharacterClass>(className, true, out var cls))
            throw new InvalidDataException($"Unknown class '{className}'.");
        int level = Math.Clamp(Int(build, "level", 1), 1, 100);

        // The active tree spec.
        var treeElement = root.Element("Tree");
        var specs = treeElement?.Elements("Spec").ToList() ?? [];
        int activeSpec = Math.Clamp(Int(treeElement, "activeSpec", 1), 1, Math.Max(1, specs.Count));
        var spec = specs.Count > 0 ? specs[activeSpec - 1] : null;
        var nodes = ((string?)spec?.Attribute("nodes") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s, out int n) ? n : -1).Where(n => n >= 0).ToList();
        int clusterNodes = nodes.Count(n => n > ushort.MaxValue);

        // Ascendancy.
        string ascendName = (string?)build.Attribute("ascendClassName") ?? "None";
        AscendancyCatalog.Definition? ascendancy = ascendName is "None" or "" ? null
            : Game.Ascendancies.Find((byte)cls, AscendancyFamily.Normal, ascendName);
        if (ascendName is not ("None" or "") && ascendancy is null) warnings.Add($"Ascendancy {ascendName} is not known here: none chosen.");

        // The bloodline (PoB's second ascendancy): a Descendancy row, found from the nodes it allocates.
        byte descRow = 0;
        var descNodes = new List<ushort>();
        DescendancyCatalog.Definition? DescendancyOf(ushort graphId)
        {
            foreach (var row in Game.Descendancies.Rows)
                if (row.Index != 0 && Game.Descendancies.Tree(row.Index) is { } d && d.Nodes.ContainsKey(graphId)) return d;
            return null;
        }
        // A spec can keep the start nodes of bloodlines tried before (December 29: Farrul's and the Nameless start beside
        // two Lycia passives, and PoB's secondaryAscendClassId "nil"): the bloodline is the one with the most passives,
        // and another bloodline's start node is left out without a warning.
        var bloodlines = nodes.Where(n => n <= ushort.MaxValue).Select(n => (Node: (ushort)n, Desc: DescendancyOf((ushort)n)))
            .Where(x => x.Desc is not null).ToList();
        if (bloodlines.Count > 0)
            descRow = bloodlines.GroupBy(x => x.Desc!.Row)
                .OrderByDescending(g => g.Count(x => !x.Desc!.Nodes[x.Node].IsStart)).ThenBy(g => bloodlines.IndexOf(g.First()))
                .First().Key;
        var ordinary = new List<ushort>();
        var ascNodes = new List<ushort>();
        foreach (int n in nodes.Where(n => n <= ushort.MaxValue))
        {
            if (DescendancyOf((ushort)n) is { } desc)
            {
                bool start = desc.Nodes[(ushort)n].IsStart;
                if (desc.Row != descRow)
                {
                    if (!start) warnings.Add($"Passive {n} belongs to a second bloodline: skipped.");
                    continue;
                }
                if (!start) descNodes.Add((ushort)n);
                continue;
            }
            if (tree.Find((ushort)n) is not { } node) { warnings.Add($"Passive {n} is not on this tree."); continue; }
            if (node.IsAscendancy)
            {
                if (ascendancy is not null && node.GraphId != ascendancy.StartNode && ascendancy.Nodes.ContainsKey(node.GraphId))
                    ascNodes.Add(node.GraphId);
                continue;
            }
            if (node.IsStart) continue;
            // A cluster jewel's socket or passive (a proxy or expansion node): it belongs to the cluster, which the
            // cluster passives below allocate, never to the ordinary tree.
            if (node.IsProxy || node.IsExpansion) continue;
            ordinary.Add(node.GraphId);
        }
        // Masteries: "{node,effect},{node,effect}".
        var masteries = new Dictionary<ushort, ushort>();
        foreach (Match m in Regex.Matches((string?)spec?.Attribute("masteryEffects") ?? "", @"\{(\d+),(\d+)\}"))
        {
            ushort node = ushort.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int effect = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (!ordinary.Contains(node)) continue;
            if (tree.EffectsFor(node).FirstOrDefault(e => e.Hash == effect || e.Row == effect) is { } chosen) masteries[node] = chosen.Hash;
            else warnings.Add($"Mastery effect {effect} of {tree.Find(node)?.Name ?? node.ToString(CultureInfo.InvariantCulture)} is unknown.");
        }
        // A mastery with no effect cannot be allocated.
        ordinary.RemoveAll(n => tree.Find(n)?.IsMastery == true && !masteries.ContainsKey(n));

        // Tattoos and Runegrafts: the spec's <Override dn="Tattoo of ..." nodeId="..."> on allocated nodes. PoB keeps
        // overrides of nodes the spec no longer allocates: those are skipped silently. The checks are the server's
        // own import rules, so a bad one is dropped with a warning instead of refusing the whole build.
        var tattoos = new Dictionary<ushort, string>();
        int tattooLimit = items.Limits.Get("tattoo_total", SystemSettings.Default.TattooTotalLimit);
        foreach (var o in spec?.Element("Overrides")?.Elements("Override") ?? [])
        {
            string dn = ((string?)o.Attribute("dn") ?? "").Trim();
            if (!ushort.TryParse((string?)o.Attribute("nodeId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort node)
                || dn.Length == 0 || !ordinary.Contains(node)) continue;
            if (tree.Find(node) is not { } passive) continue;
            if (TattooCatalogue.All.FirstOrDefault(e => e.Name.Equals(dn, StringComparison.OrdinalIgnoreCase)) is not { } entry)
            { warnings.Add($"{dn} is not known here: not applied."); continue; }
            if (entry.Name == "Journey Tattoo of Makanui" || entry.Forbidden)
            { warnings.Add($"{entry.Name} rolls a random passive: apply it in game."); continue; }
            if (!TattooCatalogue.TargetMatches(passive, entry.Target))
            { warnings.Add($"{entry.Name} cannot replace {passive.Name}: not applied."); continue; }
            if (!entry.GrantsSkill && TattooStats.For(entry.Name) is null)
            { warnings.Add($"{entry.Name} has no server effect yet: not applied."); continue; }
            if (TattooCatalogue.TattooLimitRefusal(tattoos, node, entry, items.Limits) is { } refusal)
            { warnings.Add($"{entry.Name}: {refusal}."); continue; }
            if (!entry.IsRunegraft && tattooLimit > 0
                && tattoos.Values.Count(n => TattooCatalogue.Find(n)?.IsRunegraft != true) >= tattooLimit)
            { warnings.Add($"{entry.Name}: the {tattooLimit}-tattoo limit is reached."); continue; }
            tattoos[node] = entry.Name;
        }

        // Items of the active item set, with the gems of their skill groups.
        var itemsElement = root.Element("Items");
        var texts = itemsElement?.Elements("Item").ToDictionary(e => Int(e, "id", -1), e => e.Value) ?? [];
        var sets = itemsElement?.Elements("ItemSet").ToList() ?? [];
        string activeSet = (string?)itemsElement?.Attribute("activeItemSet") ?? "1";
        var set = sets.FirstOrDefault(s => (string?)s.Attribute("id") == activeSet) ?? sets.FirstOrDefault() ?? itemsElement;
        var gemsBySlot = Gems(player, root, warnings);

        var rows = new Dictionary<byte, List<CharacterSaves.SavedPlacement>>();
        var touched = new HashSet<byte>();
        uint nextId = 1;
        foreach (var slot in set?.Elements("Slot") ?? [])
        {
            string name = (string?)slot.Attribute("name") ?? "";
            int itemId = Int(slot, "itemId", 0);
            if (itemId <= 0 || !texts.TryGetValue(itemId, out string? text)) continue;
            if (!Slots.TryGetValue(name, out var place)) continue;
            var made = ItemImport.Parse(player, text);
            if (made.Item is not { } item) { warnings.Add($"{name}: {made.Error}"); continue; }
            if (made.Unmatched.Count > 0) warnings.Add($"{name} ({made.Name}): {made.Unmatched.Count} line(s) not matched: {string.Join(" / ", made.Unmatched.Take(3))}");
            if (gemsBySlot.TryGetValue(name, out var groups)) item = Socket(items, item, groups, name, warnings);
            item = AbyssSockets(player, item, name, set, texts, warnings);
            Add(rows, touched, place.Row, place.X, item, ref nextId);
        }
        // Jewels: in the tree's sockets, then in the cells cluster jewels open (a large jewel's medium sockets, a
        // medium one's small socket), parents first.
        var cells = new Dictionary<int, Item>();
        var pending = new List<(ushort Node, string Text)>();
        foreach (var socket in spec?.Element("Sockets")?.Elements("Socket") ?? [])
        {
            int nodeId = Int(socket, "nodeId", 0), itemId = Int(socket, "itemId", 0);
            if (itemId <= 0 || nodeId is <= 0 or > ushort.MaxValue || !texts.TryGetValue(itemId, out string? text)) continue;
            pending.Add(((ushort)nodeId, text));
        }
        for (bool placed = true; placed && pending.Count > 0;)
        {
            placed = false;
            foreach (var (node, text) in pending.ToList())
            {
                int? cell = tree.JewelSlotForNode(node);
                if (cell is int treeCell)
                {
                    if (!ordinary.Contains(node)) { pending.Remove((node, text)); continue; } // socket not allocated
                }
                else
                {
                    cell = Enumerable.Range(0, 128).Cast<int?>().FirstOrDefault(c => tree.ClusterNodeForSlot(c!.Value) == node);
                    if (cell is null) { warnings.Add($"Jewel socket {node} is unknown."); pending.Remove((node, text)); continue; }
                    if (tree.ClusterParent(cell.Value) is not int parent || !cells.ContainsKey(parent)) continue; // parent not yet
                }
                pending.Remove((node, text));
                placed = true;
                var made = ItemImport.Parse(player, text);
                if (made.Item is not { } jewel) { warnings.Add($"Jewel {made.Name}: {made.Error}"); continue; }
                if (made.Unmatched.Count > 0) warnings.Add($"Jewel {made.Name}: {made.Unmatched.Count} line(s) not matched: {string.Join(" / ", made.Unmatched.Take(3))}");
                cells[cell.Value] = jewel;
                Add(rows, touched, PlayerInventories.PassiveJewels, (byte)cell.Value, jewel, ref nextId);
            }
        }
        foreach (var (node, _) in pending) warnings.Add($"The jewel in socket {node} has no cluster jewel to sit in.");
        // Cluster passives: PoB numbers them its own way, so every passive of each socketed cluster jewel is
        // allocated (what a build almost always does), in the server's layout ids.
        var clusterPassives = new List<ushort>();
        foreach (var (cell, jewel) in cells)
        {
            if (ClusterJewelLayout.For(cell, jewel) is not { } layout)
            {
                if (items.ByHash(jewel.TypeHash)?.Cluster is not null)
                    warnings.Add($"Cluster jewel in cell {cell}: its passives are not known here, allocate them in game.");
                continue;
            }
            foreach (int offset in layout.ByOffset.Where(e => e.Value != ClusterJewelLayout.Kind.None).Select(e => e.Key).Order())
                if (layout.Base + offset is int id and >= 0 and <= Game.MaxClusterNodeId && !clusterPassives.Contains((ushort)id))
                    clusterPassives.Add((ushort)id);
        }
        if (clusterNodes > 0 && clusterPassives.Count == 0)
            warnings.Add($"{clusterNodes} cluster jewel passive(s) are not imported: allocate them in game.");

        // Passives the server will not let stand: LocalExile 0.9.1 checks an import as new allocations, and a passive a
        // Timeless Jewel conquers cannot be allocated through Impossible Escape (or Intuitive Leap, Thread of Hope)
        // there, though Path of Building allows it. Such passives are left out with a warning instead of the server
        // refusing the whole build; a jewel whose socket goes with them goes to the inventory with the old gear.
        var jewelPlacements = rows.GetValueOrDefault(PlayerInventories.PassiveJewels) ?? [];
        for (int pass = 0; pass < 20; pass++)
        {
            var kept = ordinary.ToHashSet();
            var placed = jewelPlacements.Select(pl => (pl.X, Item: CharacterSaves.FromSaved(pl.Item, Program.Items))).ToArray();
            var bypass = Game.AllocationBypassNodes(kept, placed, Program.Items.Mods, tree, newlyAllocated: kept);
            try
            {
                Game.OrdinaryPassives.Validate((byte)cls, AscendancyFamily.Normal, ordinary, ascNodes, bypass.Keys.ToHashSet(), bypass);
                break;
            }
            catch (AscendancyRuleException e) when (e.Message.Contains("must remain connected", StringComparison.Ordinal))
            {
                var detached = Regex.Matches(e.Message[(e.Message.LastIndexOf(':') + 1)..], @"\d+")
                    .Select(m => ushort.Parse(m.Value, CultureInfo.InvariantCulture)).Where(kept.Contains).ToList();
                if (detached.Count == 0) break;
                foreach (ushort node in detached)
                {
                    ordinary.Remove(node);
                    masteries.Remove(node);
                    tattoos.Remove(node);
                    if (tree.JewelSlotForNode(node) is int slot && jewelPlacements.RemoveAll(pl => pl.X == slot) > 0)
                        warnings.Add($"The jewel in socket {node} is not imported: its socket is left out.");
                }
                warnings.Add($"Left out (a Timeless Jewel conquers them, so this server does not let the jewel allocate them): "
                    + string.Join(", ", detached.Select(n => tree.Find(n)?.Name ?? n.ToString(CultureInfo.InvariantCulture))) + ".");
            }
            catch (AscendancyRuleException) { break; }
        }

        // The save: the current one with the build's parts; rows the build leaves alone keep their items.
        string character = Program.CharacterName(player);
        var current = CharacterSaves.Load(character) ?? new CharacterSaves.Save([]);
        var inventories = new Dictionary<byte, List<CharacterSaves.SavedPlacement>>();
        foreach (byte row in CharacterBuildImports.Replaced)
            inventories[row] = rows.TryGetValue(row, out var placed) ? placed
                : [.. current.Inventories.GetValueOrDefault(row) ?? []];
        // A tree jewel needs its socket: a jewel the new tree no longer reaches goes to the inventory with the gear.
        if (!rows.ContainsKey(PlayerInventories.PassiveJewels) && current.Inventories.GetValueOrDefault(PlayerInventories.PassiveJewels) is { Count: > 0 })
        {
            inventories[PlayerInventories.PassiveJewels] = [];
            touched.Add(PlayerInventories.PassiveJewels);
        }

        var progress = ascendancy is null ? new AscendancyProgress()
            : new AscendancyProgress(ascendancy.Identity, ascNodes, [.. AscendancyRules.AwardKeys]);
        if (descRow != 0)
            try
            {
                Game.Descendancies.Validate(descRow, descNodes, Game.AscendancyRules.SpentPoints((byte)cls, progress),
                    progress.EarnedPoints, DescendancyCatalog.BonusPoints(descRow));
            }
            catch (Exception e)
            {
                warnings.Add($"The bloodline is not imported ({e.Message}): choose it in game.");
                descRow = 0;
                descNodes.Clear();
            }
        // Points: as many as the build spends beyond the level's (the quest points are counted by the server).
        int levelPoints = GameServer.Core.World.Progression.PassivePoints(level);
        // The ascendancy's "Passive Point" nodes (the Ascendant's) already give ordinary points: not counted twice.
        int needed = Math.Max(0, ordinary.Count + clusterPassives.Count - levelPoints - tree.PointsGranted(ordinary)
            - Game.AscendancyRules.OrdinaryPointsGranted((byte)cls, progress));
        var moduleData = new Dictionary<string, string>(current.ModuleData ?? [])
        {
            [ImportedProgress.PointsKey] = needed.ToString(CultureInfo.InvariantCulture),
        };
        string bandit = (string?)build.Attribute("bandit") ?? "None";
        moduleData[ImportedProgress.BanditKey] = bandit switch { "Alira" => "Alira", "Kraityn" => "Kraityn", "Oak" => "Oak", _ => "Eramir" };

        var save = current with
        {
            Inventories = inventories,
            SkillBar = null,
            Experience = CharacterStats.ExperienceFor(level),
            Passives = ordinary,
            MasteryEffects = masteries,
            Tattoos = tattoos.Count > 0 ? tattoos : null,
            TattooKeystones = null,
            ClusterPassives = clusterPassives.Count > 0 ? clusterPassives : null,
            MainAscendancy = progress,
            Descendancy = descRow != 0 ? descRow : null,
            DescendancyNodes = descRow != 0 ? descNodes : null,
            ModuleData = moduleData,
        };

        var record = JsonSerializer.Deserialize<AccountCharacter>(builds!.Capture(Program.PlayerOf(player)))
            ?? throw new InvalidDataException("No character record.");
        record = record with { Class = cls, Level = level };
        int gear = rows.Where(r => r.Key != PlayerInventories.PassiveJewels).Sum(r => r.Value.Count);
        int jewels = rows.GetValueOrDefault(PlayerInventories.PassiveJewels)?.Count ?? 0;
        string summary = $"PoB build: {(ascendancy?.Name ?? cls.ToString())} level {level}, {ordinary.Count} passives"
            + (masteries.Count > 0 ? $" ({masteries.Count} masteries)" : "") + (ascNodes.Count > 0 ? $", {ascNodes.Count} ascendancy passives" : "")
            + (descRow != 0 ? $", bloodline {Game.Descendancies.Rows.FirstOrDefault(r => r.Index == descRow)?.Name} ({descNodes.Count} passives)" : "")
            + $", {gear} items, {jewels} jewels" + (clusterPassives.Count > 0 ? $", {clusterPassives.Count} cluster passives" : "")
            + (tattoos.Count > 0 ? $", {tattoos.Count} tattoos/runegrafts." : ".")
            + (record.Class != (CharacterClass)(int)Game.SkillsFor(player).ClassFor(player.Character.ClassRow).IntegerId
                ? $" Your class becomes {cls}." : "");
        var result = new
        {
            Version = 1,
            Record = record,
            Save = save,
            Summary = summary,
            Warnings = warnings.Select(w => w.Length > 300 ? w[..300] : w).Take(100).ToArray(),
        };
        return new(JsonSerializer.Serialize(result), touched);
    }

    // Abyss jewels: PoB lists them as slots of their own ("Belt Abyssal Socket 1"); they go into the item's abyss
    // sockets (the Stygian Vise's, a Darkness Enthroned's, an abyssal helmet's), in order.
    static Item AbyssSockets(Player player, Item item, string slotName, XElement? set, Dictionary<int, string> texts, List<string> warnings)
    {
        var jewels = new List<(int Index, string Text)>();
        foreach (var slot in set?.Elements("Slot") ?? [])
        {
            var m = Regex.Match((string?)slot.Attribute("name") ?? "", @"^(.+) Abyssal Socket (\d+)$");
            if (!m.Success || m.Groups[1].Value != slotName) continue;
            if (Int(slot, "itemId", 0) is int id and > 0 && texts.TryGetValue(id, out string? text))
                jewels.Add((int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), text));
        }
        if (jewels.Count == 0) return item;
        var sockets = item.Sockets.ToList();
        int filled = 0;
        foreach (var (_, text) in jewels.OrderBy(j => j.Index))
        {
            var made = ItemImport.Parse(player, text);
            if (made.Item is not { } jewel) { warnings.Add($"{slotName} abyss jewel {made.Name}: {made.Error}"); continue; }
            if (made.Unmatched.Count > 0) warnings.Add($"{slotName} abyss jewel {made.Name}: {made.Unmatched.Count} line(s) not matched: {string.Join(" / ", made.Unmatched.Take(3))}");
            int free = sockets.FindIndex(sk => sk.Colour == SocketColour.Abyss && sk.Gem is null);
            if (free < 0) { warnings.Add($"{slotName}: no free abyssal socket for {made.Name}."); continue; }
            sockets[free] = sockets[free] with { Gem = jewel };
            filled++;
        }
        return filled == 0 ? item : item with { Sockets = sockets };
    }

    static void Add(Dictionary<byte, List<CharacterSaves.SavedPlacement>> rows, HashSet<byte> touched, byte row, byte x, Item item, ref uint nextId)
    {
        if (!rows.TryGetValue(row, out var list)) rows[row] = list = [];
        list.RemoveAll(p => p.X == x);
        list.Add(new(nextId++, x, 0, CharacterSaves.ToSaved(item, Program.Items.Mods)));
        touched.Add(row);
    }

    static int Int(XElement? element, string name, int fallback) =>
        int.TryParse((string?)element?.Attribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    // ---- Gems ----

    /// <summary>The gems of each slot's skill groups (the active skill set), one list per group, in PoB's order.</summary>
    static Dictionary<string, List<List<Item>>> Gems(Player player, XElement root, List<string> warnings)
    {
        var items = Game.ItemsFor(player);
        var result = new Dictionary<string, List<List<Item>>>(StringComparer.OrdinalIgnoreCase);
        var skills = root.Element("Skills");
        if (skills is null) return result;
        var sets = skills.Elements("SkillSet").ToList();
        string active = (string?)skills.Attribute("activeSkillSet") ?? "1";
        var set = sets.FirstOrDefault(s => (string?)s.Attribute("id") == active) ?? sets.FirstOrDefault() ?? skills;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var skill in set.Elements("Skill"))
        {
            string slot = (string?)skill.Attribute("slot") ?? "";
            if (slot.Length == 0) continue;
            var group = new List<Item>();
            foreach (var gem in skill.Elements("Gem"))
            {
                string name = (string?)gem.Attribute("nameSpec") ?? "";
                if (name.Length == 0) continue;
                if (FindGem(items, name) is not var (type, variant))
                {
                    // A skill an item grants (Bubonic Trail's Death Walk: PoB's group says source="Item:…"): the item
                    // gives it, there is no gem to make.
                    if (((string?)skill.Attribute("source"))?.StartsWith("Item:", StringComparison.Ordinal) != true)
                        warnings.Add($"Gem {name} is unknown.");
                    continue;
                }
                int level = Math.Max(1, Int(gem, "level", 1));
                int quality = Math.Clamp(Int(gem, "quality", 0), 0, 23);
                // A level above the gem's last one (Determination 21, Enlighten 4) is a corrupted gem: the server stores
                // it as experience -1 (its last level + 1), as the item crafter does (December 30: the aura bot's gems
                // were one level low, and its last auras did not fit). Quality above 20 is corrupted too.
                int max = items.Gem(type)?.MaxLevel ?? 20;
                bool above = level > max;
                int experience = above ? -1 : items.Gem(type)?.ExperienceFor(level) ?? 0;
                group.Add(ItemCatalog.Create(type) with { GemVariant = variant.Index, Quality = (byte)quality, GemExperience = experience,
                    Corrupted = above || quality > 20 });
            }
            if (group.Count == 0) continue;
            string key = slot + "|" + string.Join(",", skill.Elements("Gem").Select(g => (string?)g.Attribute("nameSpec")));
            if (!seen.Add(key)) continue; // the same group twice (a copy kept for another setup)
            if (!result.TryGetValue(slot, out var groups)) result[slot] = groups = [];
            groups.Add(group);
        }
        return result;
    }

    static (ItemCatalog.BaseType, ItemCatalog.GemVariant)? FindGem(ItemCatalog items, string name)
    {
        // Exact names first ("Added Fire Damage" is the gem "Added Fire Damage Support").
        foreach (string candidate in new[] { name, name + " Support" })
            if (items.FindGem(candidate) is { } hit && items.GemName(ItemCatalog.Create(hit.Type) with { GemVariant = hit.Variant.Index })
                    .Equals(candidate, StringComparison.OrdinalIgnoreCase))
                return hit;
        return items.FindGem(name) is { } any ? any : null;
    }

    /// <summary>The item with the groups' gems in linked sockets of their colours (a group per link group), as far as
    /// the base takes sockets.</summary>
    static Item Socket(ItemCatalog items, Item item, List<List<Item>> groups, string slot, List<string> warnings)
    {
        if (items.ByHash(item.TypeHash) is not { } type) return item;
        var gems = groups.SelectMany(g => g).ToList();
        string Letter(Item gem) => items.Gem(items.ByHash(gem.TypeHash)!)?.Colour switch { 1 => "R", 2 => "G", 3 => "B", _ => "W" };
        // Most gems first, so the main group is never the one cut.
        var words = new List<string>();
        var ordered = new List<Item>();
        int room = SocketLayout.MaximumSockets;
        foreach (var group in groups.OrderByDescending(g => g.Count))
        {
            var take = group.Take(room).ToList();
            if (take.Count == 0) break;
            words.Add(string.Concat(take.Select(Letter)));
            ordered.AddRange(take);
            room -= take.Count;
        }
        for (int cut = words.Count; cut > 0; cut--)
        {
            var tryWords = words.Take(cut).ToList();
            if (SocketLayout.Parse(tryWords, out _) is not var (colours, links)) continue;
            var empty = item with { Sockets = [] , Links = null };
            if (SocketLayout.Apply(empty, type, colours, links, out _, SocketLayout.CapacityOverride) is not { } socketed) continue;
            int count = tryWords.Sum(w => w.Length);
            var sockets = socketed.Sockets.Select((s, i) => i < count ? s with { Gem = ordered[i] } : s).ToList();
            if (count < gems.Count) warnings.Add($"{slot}: {gems.Count - count} gem(s) did not fit its sockets.");
            // The item's abyssal sockets stay, unlinked, after the gems' (December 30: rebuilt from none, Bubonic Trail
            // lost its abyssal socket and its abyss jewel had no socket).
            var abyss = item.Sockets.Where(s => s.Colour == SocketColour.Abyss).ToList();
            return socketed with { Sockets = [.. sockets, .. abyss], Links = [.. socketed.Links ?? [], .. abyss.Select(_ => (byte)1)] };
        }
        warnings.Add($"{slot}: its gems did not fit.");
        return item;
    }
}
#endif
