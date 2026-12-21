using System;
using System.Collections.Generic;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Loot cleanup: in a map with at least +1,000% More Currency, or whose difficulty multiplies monster item quantity by
/// <see cref="BalanceData.LootCleanupDifficultyFactor"/> or more (Risk maps, deadly affixes), drops nobody picks up are never created, so neither the server
/// nor the client's loot filter handles thousands of labels after every pack. Removed: normal, magic and rare weapons,
/// armour, jewellery and flasks (influenced, fractured, synthesised and six-linked ones are kept), plain gems, non-unique
/// jewels (not Abyss or Cluster) and tinctures, uniques whose base is in
/// the junk list (corrupted and Foulborn ones are kept), and the cheap currencies and low-tier scarabs in their junk lists.
/// Low-tier divination cards in their junk list go earlier, from a lightly juiced map (<c>CardJuiced</c>): a juiced Cage
/// made 300 full stacks of them every 5 seconds without reaching the thresholds above (December 20). Custom Balance's
/// ranked orbs are other item types and always drop.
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

    /// <param name="junkStackables">Currencies and scarabs removed by exact name.</param>
    /// <param name="junkCards">Divination cards removed by exact name, from a lightly juiced map on.</param>
    internal static void Register(IModContext mod, bool difficultyLoot, IReadOnlyCollection<string> junkUniqueBases,
        IEnumerable<string> junkStackables, IEnumerable<string> junkCards)
    {
        var junkUniques = new HashSet<string>(junkUniqueBases, StringComparer.Ordinal);
        var junkNames = new HashSet<string>(junkStackables, StringComparer.Ordinal);
        var junkCardNames = new HashSet<string>(junkCards, StringComparer.Ordinal);
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id,
            (player, drop) => IsJunk(player, drop, difficultyLoot, junkUniques, junkNames, junkCardNames));
    }

    /// <summary>True claims the drop: it is discarded before it ever lies on the ground.</summary>
    static bool IsJunk(Player player, WorldItemObject drop, bool difficultyLoot, HashSet<string> junkUniques,
        HashSet<string> junkNames, HashSet<string> junkCards)
    {
        if (drop.PlayerDropped || Game.MapModsOf(player) is not { } mods
            || Game.ItemsFor(player).ByHash(drop.Item.TypeHash) is not { } type)
            return false;
        if (type.Class == "DivinationCard")
            return junkCards.Contains(type.Name) && CardJuiced(player, mods, difficultyLoot);
        if (!Crowded(player, mods, difficultyLoot)) return false;

        if (GemClasses.Contains(type.Class)) return PlainGem(drop.Item, type);
        if (type.Class is "Jewel" or "Tincture")
            return drop.Item.Rarity != ItemRarity.Unique && !type.Name.Contains("Cluster Jewel", StringComparison.Ordinal);
        if (!EquipmentClasses.Contains(type.Class)) return junkNames.Contains(type.Name);

        var item = drop.Item;
        if (item.Rarity == ItemRarity.Unique)
            return !item.Corrupted && !item.Foulborn && junkUniques.Contains(type.Name);
        bool special = item.Influences != 0 || item.FracturedCount > 0 || item.Synthesised
            || item.Links?.Any(group => group >= 6) == true;
        return !special;
    }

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

    /// <summary>A lightly juiced map, from which junk divination cards are removed: any divination card bonus, More
    /// Currency from <see cref="BalanceData.JunkCardMoreCurrencyFactor"/>, or a difficulty quantity factor from
    /// <see cref="BalanceData.JunkCardDifficultyFactor"/>.</summary>
    static bool CardJuiced(Player player, MapMods mods, bool difficultyLoot) =>
        mods.Get(Stat.MapDivinationCardDropChancePlusPct) > 0
        || BalanceData.MoreCurrencyFactor(mods) >= BalanceData.JunkCardMoreCurrencyFactor
        || difficultyLoot && DifficultyFactor(player, mods) >= BalanceData.JunkCardDifficultyFactor;

    /// <summary>The map's difficulty quantity factor (1 outside the player's map).</summary>
    static double DifficultyFactor(Player player, MapMods mods) =>
        player.Instance?.Map is { } map && map.Area.Hash16 == player.Layout.Hash
            ? 1 + BalanceData.DifficultyQuantityPerPoint * MapAffixDifficulty.Points(map.Mods, mods) : 1;
}
