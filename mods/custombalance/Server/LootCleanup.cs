using System;
using System.Collections.Generic;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Loot cleanup: in a map with at least +1,000% More Currency, drops nobody picks up are never created, so neither the server
/// nor the client's loot filter handles thousands of labels after every pack. Removed: normal, magic and rare weapons,
/// armour, jewellery and flasks (influenced, fractured, synthesised and six-linked ones are kept), uniques whose base is in
/// the junk list (corrupted and Foulborn ones are kept), and six low currencies. Custom Balance's ranked orbs are other
/// item types and always drop.
/// </summary>
static class LootCleanup
{
    /// <summary>The More Currency factor (×11 = +1,000%) from which drops are cleaned.</summary>
    const double MinimumMoreCurrencyFactor = 11;

    static readonly HashSet<string> LowCurrencies = new(StringComparer.Ordinal)
    {
        "Metadata/Items/Currency/CurrencyIdentification",      // Scroll of Wisdom
        "Metadata/Items/Currency/CurrencyPortal",              // Portal Scroll
        "Metadata/Items/Currency/CurrencyUpgradeToMagic",      // Orb of Transmutation
        "Metadata/Items/Currency/CurrencyAddModToMagic",       // Orb of Augmentation
        "Metadata/Items/Currency/CurrencyUpgradeRandomly",     // Orb of Chance
        "Metadata/Items/Currency/CurrencyUpgradeMagicToRare",  // Regal Orb
    };

    static readonly HashSet<string> EquipmentClasses = new(StringComparer.Ordinal)
    {
        "Amulet", "Ring", "Belt", "Claw", "Dagger", "Rune Dagger", "Wand", "One Hand Sword", "Thrusting One Hand Sword",
        "One Hand Axe", "One Hand Mace", "Sceptre", "Bow", "Staff", "Warstaff", "Two Hand Sword", "Two Hand Axe",
        "Two Hand Mace", "Quiver", "Shield", "Gloves", "Boots", "Body Armour", "Helmet",
        "LifeFlask", "ManaFlask", "HybridFlask", "UtilityFlask",
    };

    internal static void Register(IModContext mod, IReadOnlyCollection<string> junkUniqueBases)
    {
        var junkUniques = new HashSet<string>(junkUniqueBases, StringComparer.Ordinal);
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id, (player, drop) => IsJunk(player, drop, junkUniques));
    }

    /// <summary>True claims the drop: it is discarded before it ever lies on the ground.</summary>
    static bool IsJunk(Player player, WorldItemObject drop, HashSet<string> junkUniques)
    {
        if (drop.PlayerDropped || Game.MapModsOf(player) is not { } mods
            || BalanceData.MoreCurrencyFactor(mods) < MinimumMoreCurrencyFactor
            || Game.ItemsFor(player).ByHash(drop.Item.TypeHash) is not { } type)
            return false;

        if (LowCurrencies.Contains(type.Id)) return true;
        if (!EquipmentClasses.Contains(type.Class)) return false;

        var item = drop.Item;
        if (item.Rarity == ItemRarity.Unique)
            return !item.Corrupted && !item.Foulborn && junkUniques.Contains(type.Name);
        bool special = item.Influences != 0 || item.FracturedCount > 0 || item.Synthesised
            || item.Links?.Any(group => group >= 6) == true;
        return !special;
    }
}
