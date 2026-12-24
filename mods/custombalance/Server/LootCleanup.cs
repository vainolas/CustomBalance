using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using GameServer.Core.Protocol.Instance;
using Category = LootCleanupShared.Category;

/// <summary>
/// Loot Cleanup (owner, December 21: the player chooses): drops in the categories a character ticked with <c>/cleanup</c>
/// are never created, wherever they drop, so neither the server nor the client's loot filter handles thousands of labels
/// after every pack in a juiced map. Off for every character until it ticks a category. The choices are saved per
/// character in <see cref="SavePath"/>. Items a player dropped are never removed; Custom Balance's ranked orbs are other
/// item types and always drop. Categories are in <see cref="LootCleanupShared.Categories"/>.
/// </summary>
static class LootCleanup
{
    static readonly HashSet<string> EquipmentClasses = new(StringComparer.Ordinal)
    {
        "Amulet", "Ring", "Belt", "Claw", "Dagger", "Rune Dagger", "Wand", "One Hand Sword", "Thrusting One Hand Sword",
        "One Hand Axe", "One Hand Mace", "Sceptre", "Bow", "Staff", "Warstaff", "Two Hand Sword", "Two Hand Axe",
        "Two Hand Mace", "Quiver", "Shield", "Gloves", "Boots", "Body Armour", "Helmet",
        "LifeFlask", "ManaFlask", "HybridFlask", "UtilityFlask",
    };

    static readonly HashSet<string> GemClasses = new(StringComparer.Ordinal) { "Active Skill Gem", "Support Skill Gem" };

    /// <summary>The per-character choices, relative to the server's working directory (the LocalExile install root). Not
    /// under <c>data/mods/</c>: a change there reloads the mods.</summary>
    static readonly string SavePath = Path.Combine("data", "custombalance", "loot-cleanup.json");

    static readonly object Gate = new();
    /// <summary>Character key (<see cref="KeyOf"/>) to (name, enabled category mask). Guarded by <see cref="Gate"/>.</summary>
    static Dictionary<string, (string Name, int Mask)> choices = new(StringComparer.Ordinal);

    /// <summary>What was removed in the area, by category, so the log tells what Loot Cleanup cost. One line is written when
    /// the player leaves the area (not at map end: a map is rarely fully cleared).</summary>
    static readonly ConditionalWeakTable<Player, int[]> RemovedCounts = new();

    /// <param name="junkCurrencies">Currencies removed by exact name.</param>
    /// <param name="junkScarabs">Scarabs removed by exact name.</param>
    /// <param name="junkCards">Divination cards removed by exact name.</param>
    internal static void Register(IModContext mod, IReadOnlyCollection<string> junkUniqueBases,
        IEnumerable<string> junkCurrencies, IEnumerable<string> junkScarabs, IEnumerable<string> junkCards)
    {
        Load(mod);
        var junk = new Junk(new(junkUniqueBases, StringComparer.Ordinal), new(junkCurrencies, StringComparer.Ordinal),
            new(junkScarabs, StringComparer.Ordinal), new(junkCards, StringComparer.Ordinal));
        GameEvents.Command(mod.Manifest.Id, LootCleanupShared.ChatCommand,
            $"/{LootCleanupShared.ChatCommand} [<category>|all on|off] (Loot Cleanup: pick the drops never created for this character; /{LootCleanupShared.ChatCommand} alone opens the panel)",
            (player, args) => Run(mod, player, args));
        Client.OnCommand(mod.Manifest.Id, (channel, command) => HandlePanel(mod, channel, command));
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id,
            (player, drop) =>
            {
                if (drop.PlayerDropped || MaskOf(player) is not (> 0 and var mask)
                    || IsJunk(player, drop, junk) is not { } removed || (mask & (1 << (int)removed)) == 0)
                    return false;
                Interlocked.Increment(ref RemovedCounts.GetValue(player,
                    static _ => new int[LootCleanupShared.Categories.Length])[(int)removed]);
                return true;
            });
        GameEvents.PlayerLeaving.Add(mod.Manifest.Id, (player, _) =>
        {
            if (RemovedCounts.TryGetValue(player, out var counts))
            {
                RemovedCounts.Remove(player);
                if (counts.Any(count => count > 0))
                    mod.Log($"Loot Cleanup removed in {player.Layout.Id}: " + string.Join(", ",
                        LootCleanupShared.Categories.Select((category, i) => $"{Volatile.Read(ref counts[i])} {category.Label}")));
            }
            return Task.CompletedTask;
        });
    }

    sealed record Junk(HashSet<string> Uniques, HashSet<string> Currencies, HashSet<string> Scarabs, HashSet<string> Cards);

    /// <summary>The category the drop belongs to, or null when no category covers it (or its exceptions keep it).</summary>
    static Category? IsJunk(Player player, WorldItemObject drop, Junk junk)
    {
        if (Game.ItemsFor(player).ByHash(drop.Item.TypeHash) is not { } type) return null;
        if (type.Class == "DivinationCard") return junk.Cards.Contains(type.Name) ? Category.CheapCards : null;
        if (junk.Scarabs.Contains(type.Name)) return Category.CheapScarabs;
        var item = drop.Item;
        if (EquipmentClasses.Contains(type.Class))
        {
            if (item.Rarity == ItemRarity.Unique)
                return !item.Corrupted && !item.Foulborn && junk.Uniques.Contains(type.Name) ? Category.CheapUniques : null;
            if (Special(item)) return null;
            return item.Rarity switch
            {
                ItemRarity.Normal => Category.NormalGear,
                ItemRarity.Magic => Category.MagicGear,
                ItemRarity.Rare => Category.RareGear,
                _ => null,
            };
        }
        if (GemClasses.Contains(type.Class)) return PlainGem(item, type) ? Category.PlainGems : null;
        if (type.Class is "Jewel" or "Tincture")
            return item.Rarity != ItemRarity.Unique && !type.Name.Contains("Cluster Jewel", StringComparison.Ordinal)
                ? Category.JewelsAndTinctures : null;
        return junk.Currencies.Contains(type.Name) ? Category.CheapCurrencies : null;
    }

    /// <summary>Influenced, fractured, synthesised and six-linked gear is always kept.</summary>
    static bool Special(Item item) =>
        item.Influences != 0 || item.FracturedCount > 0 || item.Synthesised || item.Links?.Any(group => group >= 6) == true;

    /// <summary>A gem nobody picks up: no quality, not corrupted, and not a Vaal, Awakened or exceptional
    /// (Enlighten, Empower, Enhance) gem.</summary>
    static bool PlainGem(Item item, ItemCatalog.BaseType type) =>
        item.Quality == 0 && !item.Corrupted
        && !type.Name.StartsWith("Vaal ", StringComparison.Ordinal)
        && !type.Name.StartsWith("Awakened ", StringComparison.Ordinal)
        && type.Name is not ("Enlighten Support" or "Empower Support" or "Enhance Support");

    // ---- Choices ----

    /// <summary>The character's id when it has one (saved characters do), else its name.</summary>
    static string KeyOf(Player player) =>
        player.Character.Id is { } id ? id.ToString("D") : "name:" + (player.Character.Name ?? "");

    static int MaskOf(Player player)
    {
        string key = KeyOf(player);
        lock (Gate) return choices.TryGetValue(key, out var entry) ? entry.Mask : 0;
    }

    /// <summary>Turns these category bits on or off for the character and saves.</summary>
    static void Change(IModContext mod, Player player, int bits, bool enable)
    {
        string key = KeyOf(player);
        lock (Gate)
        {
            int mask = choices.TryGetValue(key, out var entry) ? entry.Mask : 0;
            mask = enable ? mask | bits : mask & ~bits;
            if (mask == 0) choices.Remove(key);
            else choices[key] = (player.Character.Name ?? "", mask);
            Save(mod);
        }
    }

    /// <summary>Reads the save: <c>{ "characters": { "&lt;key&gt;": { "name": "...", "categories": ["normal", ...] } } }</c>.
    /// Unknown category ids are ignored.</summary>
    static void Load(IModContext mod)
    {
        var loaded = new Dictionary<string, (string Name, int Mask)>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(SavePath))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(SavePath));
                if (document.RootElement.TryGetProperty("characters", out var characters) && characters.ValueKind == JsonValueKind.Object)
                    foreach (var character in characters.EnumerateObject())
                    {
                        int mask = 0;
                        if (character.Value.TryGetProperty("categories", out var categories) && categories.ValueKind == JsonValueKind.Array)
                            foreach (var category in categories.EnumerateArray())
                                if (category.ValueKind == JsonValueKind.String && LootCleanupShared.IndexOf(category.GetString()!) is >= 0 and var index)
                                    mask |= 1 << index;
                        string name = character.Value.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
                        if (mask != 0) loaded[character.Name] = (name, mask);
                    }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            mod.Log($"Loot Cleanup could not read {SavePath} ({ex.Message}); every character starts with nothing removed.");
        }
        lock (Gate) choices = loaded;
    }

    /// <summary>Writes the save atomically (a temporary file, then a replace). Call under <see cref="Gate"/>.</summary>
    static void Save(IModContext mod)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteStartObject("characters");
                foreach (var (key, (name, mask)) in choices.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    writer.WriteStartObject(key);
                    writer.WriteString("name", name);
                    writer.WriteStartArray("categories");
                    for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
                        if ((mask & (1 << i)) != 0) writer.WriteStringValue(LootCleanupShared.Categories[i].Id);
                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            string temporary = SavePath + ".tmp";
            File.WriteAllBytes(temporary, buffer.ToArray());
            File.Move(temporary, SavePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            mod.Log($"Loot Cleanup could not save {SavePath}: {ex.Message}");
        }
    }

    // ---- Commands ----

    /// <summary>The panel's state line: prefix, mask, code (0 state, 1 open the panel) and a message.</summary>
    static string State(Player player, int code, string message) =>
        FormattableString.Invariant($"{LootCleanupShared.MessagePrefix}{MaskOf(player)}|{code}|{message.Replace('|', '/')}");

    static string Listing(Player player)
    {
        int mask = MaskOf(player);
        var text = new StringBuilder("Loot Cleanup: drops in the categories set to ON are never created for this character (saved). Nothing is removed until you turn a category on.");
        for (int i = 0; i < LootCleanupShared.Categories.Length; i++)
        {
            var (id, label, removes) = LootCleanupShared.Categories[i];
            text.Append('\n').Append((mask & (1 << i)) != 0 ? "[ON]  " : "[off] ").Append(id).Append(" - ").Append(label)
                .Append(": ").Append(removes);
        }
        text.Append('\n').Append(LootCleanupShared.GearNote).Append(" Items a player drops are never removed.")
            .Append($"\nType /{LootCleanupShared.ChatCommand} <category> on|off, or /{LootCleanupShared.ChatCommand} all on|off.");
        return text.ToString();
    }

    /// <summary>Applies "&lt;category id, number 1-9 or all&gt; on|off"; returns the reply, or null when the words do not parse.</summary>
    static string? Apply(IModContext mod, Player player, string target, string state)
    {
        bool? on = state.ToLowerInvariant() switch { "on" or "1" or "true" => true, "off" or "0" or "false" => false, _ => null };
        if (on is not { } enable) return null;
        int bits;
        string name;
        if (target.Equals(LootCleanupShared.AllId, StringComparison.OrdinalIgnoreCase))
            (bits, name) = (LootCleanupShared.AllMask, "every category");
        else
        {
            int index = LootCleanupShared.IndexOf(target);
            if (index < 0 && int.TryParse(target, out int number) && number >= 1 && number <= LootCleanupShared.Categories.Length)
                index = number - 1;
            if (index < 0) return null;
            (bits, name) = (1 << index, LootCleanupShared.Categories[index].Label);
        }
        Change(mod, player, bits, enable);
        return $"Loot Cleanup: {name} {(enable ? "on" : "off")}.";
    }

    static async Task Run(IModContext mod, Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        if (args.Length == 0)
        {
            // The client add-on opens its panel on code 1 (and hides this line); without it the listing is the answer.
            await who.Tell(State(player, 1, ""));
            await who.Tell(Listing(player));
            return;
        }
        if (args.Length == 2 && Apply(mod, player, args[0], args[1]) is { } reply)
        {
            await who.Tell(State(player, 0, reply));
            await who.Tell(reply);
            return;
        }
        await who.Tell(Listing(player));
    }

    /// <summary>The panel's hidden commands: <c>/nm lootcleanup state</c> and <c>/nm lootcleanup set &lt;id|all&gt; on|off</c>.</summary>
    static async Task<bool> HandlePanel(IModContext mod, IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase))
            words = words[1..];
        if (words.Length < 2 || !words[0].Equals(LootCleanupShared.CommandWord, StringComparison.OrdinalIgnoreCase)) return false;
        var player = channel.Player;
        if (words is [_, "state"])
        {
            await channel.SendChat(State(player, 0, ""));
            return true;
        }
        if (words.Length == 4 && words[1] == "set")
        {
            await channel.SendChat(State(player, 0, Apply(mod, player, words[2], words[3]) ?? "Unknown category."));
            return true;
        }
        return false;
    }
}
