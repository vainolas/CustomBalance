using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Loot cleanup: in a map with at least +1,000% More Currency, or whose difficulty multiplies monster item quantity by
/// <see cref="BalanceData.LootCleanupDifficultyFactor"/> or more (Risk maps, deadly affixes), drops nobody picks up are never created, so neither the server
/// nor the client's loot filter handles thousands of labels after every pack. Removed: normal, magic and rare weapons,
/// armour, jewellery and flasks (influenced, fractured, synthesised and six-linked ones are kept), plain gems, non-unique
/// jewels (not Abyss or Cluster) and tinctures, uniques whose base is in
/// the junk list (corrupted and Foulborn ones are kept), and the cheap currencies in their junk list.
/// Plain gear (the weapons, armour, jewellery and flasks above), low-tier scarabs and low-tier divination cards in their
/// junk lists go earlier, from a lightly juiced map (<c>LightlyJuiced</c>, plus any card bonus for cards): a juiced Cage
/// made 300 full stacks of cards every 5 seconds, and an alch-and-go Breach T16 1,000-2,000 hidden labels, without
/// reaching the thresholds above. Custom Balance's ranked orbs are other item types and always drop.
/// </summary>
static class LootCleanup
{
    /// <summary>The More Currency factor (×11 = +1,000%) from which drops are cleaned.</summary>
    const double MinimumMoreCurrencyFactor = 11;

    static readonly HashSet<string> EquipmentClasses = new(StringComparer.Ordinal)
    {
        "Amulet", "Ring", "Belt", "Claw", "Dagger", "Rune Dagger", "Wand", "One Hand Sword", "Thrusting One Hand Sword",
        "One Hand Axe", "One Hand Mace", "Sceptre", "Bow", "Staff", "Warstaff", "Two Hand Sword", "Two Hand Axe",
        "Two Hand Mace", "Quiver", "Shield", "Gloves", "Boots", "Body Armour", "Helmet",
        "LifeFlask", "ManaFlask", "HybridFlask", "UtilityFlask",
    };

    /// <summary>Also cleaned (owner, December 21): plain skill gems, non-unique jewels (not Abyss or Cluster) and tinctures.</summary>
    static readonly HashSet<string> GemClasses = new(StringComparer.Ordinal) { "Active Skill Gem", "Support Skill Gem" };

    /// <summary>What was removed in the area, by category, so the log tells what Loot Cleanup cost. One line is written when the
    /// player leaves the area (not at map end: a map is rarely fully cleared).</summary>
    enum Removed { Uniques, Gems, Gear, JewelsAndTinctures, Currencies, Scarabs, Cards }

    static readonly ConditionalWeakTable<Player, int[]> RemovedCounts = new();

    /// <param name="junkCurrencies">Currencies removed by exact name.</param>
    /// <param name="junkScarabs">Scarabs removed by exact name, from a lightly juiced map on.</param>
    /// <param name="junkCards">Divination cards removed by exact name, from a lightly juiced map on.</param>
    internal static void Register(IModContext mod, bool difficultyLoot, IReadOnlyCollection<string> junkUniqueBases,
        IEnumerable<string> junkCurrencies, IEnumerable<string> junkScarabs, IEnumerable<string> junkCards)
    {
        var junkUniques = new HashSet<string>(junkUniqueBases, StringComparer.Ordinal);
        var junkNames = new HashSet<string>(junkCurrencies, StringComparer.Ordinal);
        var junkScarabNames = new HashSet<string>(junkScarabs, StringComparer.Ordinal);
        var junkCardNames = new HashSet<string>(junkCards, StringComparer.Ordinal);
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id,
            (player, drop) =>
            {
                if (IsJunk(player, drop, difficultyLoot, junkUniques, junkNames, junkScarabNames, junkCardNames) is not { } removed)
                    return false;
                Interlocked.Increment(ref RemovedCounts.GetValue(player, static _ => new int[Enum.GetValues<Removed>().Length])[(int)removed]);
                return true;
            });
        GameEvents.PlayerLeaving.Add(mod.Manifest.Id, (player, _) =>
        {
            if (RemovedCounts.TryGetValue(player, out var counts))
            {
                RemovedCounts.Remove(player);
                if (counts.Any(count => count > 0))
                    mod.Log($"Loot Cleanup removed in {player.Layout.Id}: " + string.Join(", ",
                        Enum.GetValues<Removed>().Select(category => $"{Volatile.Read(ref counts[(int)category])} {category}")));
            }
            return Task.CompletedTask;
        });
    }

    /// <summary>A category claims the drop: it is discarded before it ever lies on the ground. Null keeps it.</summary>
    static Removed? IsJunk(Player player, WorldItemObject drop, bool difficultyLoot, HashSet<string> junkUniques,
        HashSet<string> junkNames, HashSet<string> junkScarabs, HashSet<string> junkCards)
    {
        if (drop.PlayerDropped || Game.MapModsOf(player) is not { } mods
            || Game.ItemsFor(player).ByHash(drop.Item.TypeHash) is not { } type)
            return null;
        if (type.Class == "DivinationCard")
            return junkCards.Contains(type.Name)
                && (mods.Get(Stat.MapDivinationCardDropChancePlusPct) > 0 || LightlyJuiced(player, mods, difficultyLoot))
                ? Removed.Cards : null;
        var item = drop.Item;
        bool equipment = EquipmentClasses.Contains(type.Class);
        bool plainGear = equipment && item.Rarity != ItemRarity.Unique;
        // Only these go from a lightly juiced map; a crowded map is lightly juiced too.
        if ((plainGear || junkScarabs.Contains(type.Name)) && LightlyJuiced(player, mods, difficultyLoot))
            return !plainGear ? Removed.Scarabs : Special(item) ? null : Removed.Gear;
        if (!Crowded(player, mods, difficultyLoot)) return null;

        if (GemClasses.Contains(type.Class)) return PlainGem(item, type) ? Removed.Gems : null;
        if (type.Class is "Jewel" or "Tincture")
            return item.Rarity != ItemRarity.Unique && !type.Name.Contains("Cluster Jewel", StringComparison.Ordinal)
                ? Removed.JewelsAndTinctures : null;
        if (!equipment) return junkNames.Contains(type.Name) ? Removed.Currencies : null;
        return item.Rarity == ItemRarity.Unique && !item.Corrupted && !item.Foulborn && junkUniques.Contains(type.Name)
            ? Removed.Uniques : null;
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

    /// <summary>Whether the map drops enough to clean: More Currency from +1,000%, or (with Map Affix Difficulty on) a
    /// difficulty quantity factor from <see cref="BalanceData.LootCleanupDifficultyFactor"/>.</summary>
    static bool Crowded(Player player, MapMods mods, bool difficultyLoot) =>
        BalanceData.MoreCurrencyFactor(mods) >= MinimumMoreCurrencyFactor
        || difficultyLoot && DifficultyFactor(player, mods) >= BalanceData.LootCleanupDifficultyFactor;

    /// <summary>A lightly juiced map, from which plain gear, junk scarabs and junk divination cards are removed: More
    /// Currency from <see cref="BalanceData.LightJuiceMoreCurrencyFactor"/>, or a difficulty quantity factor from
    /// <see cref="BalanceData.LightJuiceDifficultyFactor"/>.</summary>
    static bool LightlyJuiced(Player player, MapMods mods, bool difficultyLoot) =>
        BalanceData.MoreCurrencyFactor(mods) >= BalanceData.LightJuiceMoreCurrencyFactor
        || difficultyLoot && DifficultyFactor(player, mods) >= BalanceData.LightJuiceDifficultyFactor;

    /// <summary>The map's difficulty quantity factor (1 outside the player's map).</summary>
    static double DifficultyFactor(Player player, MapMods mods) =>
        player.Instance?.Map is { } map && map.Area.Hash16 == player.Layout.Hash
            ? 1 + BalanceData.DifficultyQuantityPerPoint * MapAffixDifficulty.Points(map.Mods, mods) : 1;
}
