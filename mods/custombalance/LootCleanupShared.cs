using System;

/// <summary>
/// Loot Cleanup's shared constants (owner, December 21): each character picks the drop categories it never wants created,
/// with <c>/cleanup</c> (a panel with the client add-on, chat text without it). Nothing is removed until a category is
/// ticked. The client panel talks to the server through the hidden <see cref="Command"/> and reads
/// <see cref="MessagePrefix"/> state lines: <c>CBLC1|mask|code|message</c>, where bit i of the mask is
/// <see cref="Categories"/>[i] and code is 0 (state) or 1 (open the panel).
/// </summary>
internal static class LootCleanupShared
{
    /// <summary>The chat command players type, without the slash.</summary>
    internal const string ChatCommand = "cleanup";
    /// <summary>The client panel's hidden command: <c>state</c>, or <c>set &lt;category id|all&gt; on|off</c>.</summary>
    internal const string Command = "/nm lootcleanup";
    internal const string CommandWord = "lootcleanup";
    internal const string MessagePrefix = "CBLC1|";
    internal const string AllId = "all";

    internal enum Category { NormalGear, MagicGear, RareGear, CheapUniques, PlainGems, JewelsAndTinctures, CheapCurrencies, CheapScarabs, CheapCards }

    /// <summary>The categories in <see cref="Category"/> order: chat id, label and what it removes.</summary>
    internal static readonly (string Id, string Label, string Removes)[] Categories =
    [
        ("normal", "Normal gear", "White weapons, armour, jewellery and flasks."),
        ("magic", "Magic gear", "Magic weapons, armour, jewellery and flasks."),
        ("rare", "Rare gear", "Rare weapons, armour, jewellery and flasks."),
        ("uniques", "Cheap uniques", "Uniques on the junk unique bases (corrupted and Foulborn kept)."),
        ("gems", "Gems without quality", "Not Vaal, Awakened, exceptional or corrupted gems."),
        ("jewels", "Jewels and tinctures", "Non-unique jewels and tinctures (Abyss and Cluster jewels kept)."),
        ("currencies", "Cheap currencies", "Wisdom, Portal, Transmutation, Alchemy and the other cheap orbs."),
        ("scarabs", "Cheap scarabs", "The low-tier scarabs and Allflame Embers in the junk list."),
        ("cards", "Cheap divination cards", "The low-tier divination cards in the junk list."),
    ];

    /// <summary>Gear exceptions shown under the gear categories.</summary>
    internal const string GearNote = "Influenced, fractured, synthesised and six-linked gear is always kept.";

    internal static int AllMask => (1 << Categories.Length) - 1;

    internal static int IndexOf(string id) =>
        Array.FindIndex(Categories, category => category.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
