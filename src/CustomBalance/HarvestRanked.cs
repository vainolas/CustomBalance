#if !CUSTOMBALANCE_CLIENT
using System.Threading.Tasks;
using GameServer.Core.Protocol.Instance;
#endif
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Ranked Harvest crafts (owner, December 18) on the item in the Horticrafting Station:
/// <list type="bullet">
/// <item>Augment: add one ranked modifier of a type, never removing one; refused when the item has no room for it.</item>
/// <item>Reforge: the game's tagged reforge, every new modifier from the chosen rank (I–V).</item>
/// <item>Remove: remove one random modifier of a type (any rank or stock); no rank.</item>
/// </list>
/// Ranked affixes come from <c>CurrencyCrafting.RankedPool</c>, as the ranked orbs roll them. The native panel lists only
/// the client's HarvestCraftOptions rows and the Harvest module takes every panel craft before mods see it, so the
/// client add-on draws its own panel (HarvestRankedClient) and talks to the server through hidden chat commands;
/// <c>/rh</c> opens that panel or crafts from the chat. Augments cost the native rows' (HarvestCraftOptions, 3.29.3c)
/// times the rank multiplier, reforges a flat ReforgeLifeforce times it; Remove costs two Hinekora's Locks. Ranked
/// crafts need item level 84.
/// </summary>
internal static class HarvestRanked
{
    internal const string Command = "/nm rharvest";
    internal const string MessagePrefix = "CBHRV2|";

    internal const string Wild = "Metadata/Items/Currency/HarvestSeedRed",
        Vivid = "Metadata/Items/Currency/HarvestSeedGreen",
        Primal = "Metadata/Items/Currency/HarvestSeedBlue",
        Sacred = "Metadata/Items/Currency/HarvestSeedBoss",
        Rancour = "Metadata/Items/Currency/HarvestSeedFaridun",
        HinekorasLock = "Metadata/Items/Currency/CurrencyHinekorasLock";

    /// <summary>The crafts' currencies (five lifeforces and Hinekora's Lock), in the order the state message lists the
    /// player's balances.</summary>
    internal static readonly (string Id, string Name)[] Currencies =
        [(Wild, "Wild"), (Vivid, "Vivid"), (Primal, "Primal"), (Sacred, "Sacred"), (Rancour, "Rancour"), (HinekorasLock, "Hinekora's Lock")];

    /// <summary>Remove costs Hinekora's Locks, not lifeforce (December 19): it can finish a top-tier item, and a
    /// lock-protected removal by hand can take three locks.</summary>
    internal const int RemoveLocks = 2;
    const int LockCurrency = 5;

    /// <summary>What a craft costs: (currency index into <see cref="Currencies"/>, amount).</summary>
    internal static IEnumerable<(int Currency, long Amount)> CostsFor(Mode mode, Recipe recipe, int rank) =>
        mode == Mode.Remove ? new[] { (LockCurrency, (long)RemoveLocks) } : recipe.Costs(rank);

    /// <summary>Cost multiplier of ranks I–V (owner, December 18).</summary>
    internal static readonly int[] RankMultipliers = [2, 3, 4, 6, 10];

    internal enum Mode { Augment, Reforge, Remove }
    internal static readonly string[] ModeNames = ["Augment", "Reforge", "Remove"];

    internal sealed record Recipe(string Tag, string Name, string Lifeforce, int Amount, int SacredCost, int RancourCost)
    {
        /// <summary>Currency index (into <see cref="Currencies"/>) and amount of each cost at this rank (0: no rank, ×1).</summary>
        internal IEnumerable<(int Currency, long Amount)> Costs(int rank)
        {
            int multiplier = rank >= 1 ? RankMultipliers[rank - 1] : 1;
            yield return (Array.FindIndex(Currencies, c => c.Id == Lifeforce), (long)Amount * multiplier);
            if (SacredCost > 0) yield return (3, (long)SacredCost * multiplier);
            if (RancourCost > 0) yield return (4, (long)RancourCost * multiplier);
        }
    }

    // HarvestCraftOptions remove_type_and_add_type_mod rows ("ANY FOR <tag> noinfluence"); Remove uses their types.
    internal static readonly Recipe[] Augments =
    [
        new("fire", "Fire", Wild, 15000, 1, 0), new("cold", "Cold", Vivid, 15000, 1, 0),
        new("lightning", "Lightning", Primal, 15000, 1, 0), new("physical", "Physical", Vivid, 15000, 1, 0),
        new("life", "Life", Wild, 17500, 1, 0), new("defences", "Defence", Primal, 17500, 1, 0),
        new("chaos", "Chaos", Vivid, 17500, 1, 0), new("attack", "Attack", Wild, 17500, 1, 0),
        new("caster", "Caster", Primal, 17500, 1, 0), new("speed", "Speed", Vivid, 20000, 1, 0),
        new("critical", "Critical", Primal, 20000, 1, 0),
    ];

    /// <summary>Lifeforce of a ranked reforge before the rank multiplier, the same for every type:
    /// 75% of the Fire augment (15,000), so a reforge always costs a little less than any augment of its rank (22,500 to
    /// 112,500 for ranks I–V). The stock reforge costs (50–200) were far too cheap for ranked modifiers.</summary>
    internal const int ReforgeLifeforce = 11250;

    // HarvestCraftOptions reroll_with_mod rows ("<tag> ON rare"); ReforgeDrop is left out (no ranked drop families). The
    // lifeforce colour and the Rancour cost are the stock ones; the amount is ReforgeLifeforce.
    internal static readonly Recipe[] Reforges =
    [
        new("fire", "Fire", Wild, ReforgeLifeforce, 0, 0), new("cold", "Cold", Vivid, ReforgeLifeforce, 0, 0),
        new("lightning", "Lightning", Primal, ReforgeLifeforce, 0, 0), new("physical", "Physical", Vivid, ReforgeLifeforce, 0, 0),
        new("life", "Life", Wild, ReforgeLifeforce, 0, 0), new("defences", "Defence", Primal, ReforgeLifeforce, 0, 0),
        new("chaos", "Chaos", Vivid, ReforgeLifeforce, 0, 0), new("attack", "Attack", Wild, ReforgeLifeforce, 0, 0),
        new("caster", "Caster", Primal, ReforgeLifeforce, 0, 0), new("speed", "Speed", Vivid, ReforgeLifeforce, 0, 0),
        new("critical", "Critical", Primal, ReforgeLifeforce, 0, 0), new("minion", "Minion", Primal, ReforgeLifeforce, 0, 3),
        new("elemental", "Elemental", Wild, ReforgeLifeforce, 0, 1), new("attribute", "Attribute", Vivid, ReforgeLifeforce, 0, 2),
        new("mana", "Mana", Primal, ReforgeLifeforce, 0, 2),
    ];

    internal static Recipe[] RecipesOf(Mode mode) => mode == Mode.Reforge ? Reforges : Augments;
    internal static bool Ranked(Mode mode) => mode != Mode.Remove;

    internal static Recipe? Find(Mode mode, string tag) =>
        RecipesOf(mode).FirstOrDefault(r => r.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));

#if !CUSTOMBALANCE_CLIENT
    /// <summary>The client's HarvestCraftingItem inventory row (the Harvest module's slot).</summary>
    const byte Slot = 43;
    /// <summary>The Harvest module's window owner while the Horticrafting Station is open.</summary>
    const string StationWindow = "harvest";

    static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["phys"] = "physical", ["defence"] = "defences", ["defense"] = "defences", ["spell"] = "caster",
        ["crit"] = "critical", ["attributes"] = "attribute",
    };

    const string Help =
        "Ranked Harvest crafts, on the item in the Horticrafting Station. Open the station and use the Ranked Harvest panel, or type:\n" +
        "/rh augment <type> <I-V>: add a ranked <type> modifier (magic or rare, needs room). " +
        "Types: fire, cold, lightning, physical, life, defences, chaos, attack, caster, speed, critical.\n" +
        "/rh reforge <type> <I-V>: reforge a rare item with that rank's modifiers, including a <type> modifier. " +
        "Types: the augment types plus minion, elemental, attribute, mana.\n" +
        "/rh remove <type>: remove a random <type> modifier, for 2 Hinekora's Locks.\n" +
        "Ranked crafts need item level 84. Augments cost the game's Harvest cost times 2, 3, 4, 6 or 10 for ranks I to V; " +
        "reforges cost 22,500 to 112,500 lifeforce (any type).";

    internal static void Register(IModContext mod)
    {
        GameEvents.Command(mod.Manifest.Id, "rh",
            "/rh [augment|reforge <type> <I-V> | remove <type>] (Ranked Harvest crafts in the Horticrafting Station; /rh alone opens the panel)", Run);
        Client.OnCommand(mod.Manifest.Id, HandlePanel);
        // The client cannot see the Horticrafting window (no SDK panel for it): tell it when the station opens or closes.
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always(async (player, _) =>
        {
            bool open = StationOpen(player);
            var seen = StationSeen.GetOrCreateValue(player);
            if (seen.Value == open) return;
            seen.Value = open;
            await Program.PlayerOf(player).Tell(State(player, 4, ""));
        }));
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, System.Runtime.CompilerServices.StrongBox<bool>> StationSeen = new();

    sealed record Outcome(bool Done, string Message);

    static Mode? ParseMode(string word) => word.ToLowerInvariant() switch
    {
        "augment" => Mode.Augment, "reforge" => Mode.Reforge, "remove" => Mode.Remove, _ => null,
    };

    /// <summary>Codes of the state message: 0 state, 1 crafted, 2 refused, 3 open the panel, 4 the station opened or closed.</summary>
    static async Task<bool> HandlePanel(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase))
            words = words[1..];
        if (words.Length < 2 || !words[0].Equals("rharvest", StringComparison.OrdinalIgnoreCase)) return false;
        var player = channel.Player;
        if (words is [_, "state"])
        {
            await channel.SendChat(State(player, 0, ""));
            return true;
        }
        // craft <augment|reforge|remove> <tag> <rank, 0 for remove> <item id>
        if (words.Length == 6 && words[1] == "craft" && ParseMode(words[2]) is { } mode &&
            int.TryParse(words[4], out int rank) && uint.TryParse(words[5], out uint itemId))
        {
            var outcome = !StationOpen(player) ? new Outcome(false, "Open the Horticrafting Station.")
                : Program.WorldOf(player).ItemIdIn(Slot) != itemId ? new Outcome(false, "The item in the station changed.")
                : await Craft(player, mode, words[3], rank);
            await channel.SendChat(State(player, outcome.Done ? 1 : 2, outcome.Message));
            return true;
        }
        return false;
    }

    static bool StationOpen(Player player) => Program.WorldOf(player).OpenWindowOwner == StationWindow;

    /// <summary>station|item id|item level|rarity|influenced|possible|room|removable|wild|vivid|primal|sacred|rancour|code|message.
    /// The three masks set bit i for <see cref="Augments"/>[i] (possible: for Reforges[i]): the base can roll a ranked
    /// modifier of that type at all; the item has room for one now; the item has a removable modifier of that type.</summary>
    static string State(Player player, int code, string message)
    {
        var catalog = Game.ItemsFor(player);
        var rolls = Game.RollsFor(player);
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        var slot = items.Items(Slot).SingleOrDefault();
        var item = slot?.Item;
        bool influenced = item is not null && (item.Influences != ItemInfluence.None || rolls.HasEldritchImplicit(item));
        long possible = 0, room = 0, removable = 0;
        if (item is not null && CurrencyCrafting.RankedPool is not null)
        {
            try
            {
                var bare = item with { Mods = [.. item.Mods.Where(m => m.Section != ModSection.Explicit)] };
                (int Prefix, int Suffix) max = item.Rarity == ItemRarity.Magic ? (1, 1) : rolls.RareMaxAffixes(item);
                for (int i = 0; i < Reforges.Length; i++)
                    if (RankedChoices(bare, catalog, rolls, Reforges[i].Tag, 1, (9, 9)).Length > 0) possible |= 1L << i;
                for (int i = 0; i < Augments.Length; i++)
                {
                    if (RankedChoices(item, catalog, rolls, Augments[i].Tag, 1, max).Length > 0) room |= 1L << i;
                    if (Removable(item, catalog, Augments[i].Tag).Length > 0) removable |= 1L << i;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException)
            {
                // A base the pools cannot read: every type stays unavailable rather than failing the state message.
            }
        }
        var balances = Currencies.Select(c => catalog.Find(c.Id) is { } type
            ? (long)items.Count(PlayerInventories.MainInventory, type.Hash) + stash.CountOf(type.Hash) : 0);
        string fields = string.Join('|', new long[] { StationOpen(player) ? 1 : 0, slot?.Id ?? 0, item?.ItemLevel ?? 0,
            (int)(item?.Rarity ?? ItemRarity.Normal), influenced ? 1 : 0, possible, room, removable }.Concat(balances)
            .Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return $"{MessagePrefix}{fields}|{code}|{message.Replace('|', '/')}";
    }

    static async Task Run(Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        if (args.Length == 0)
        {
            // The client add-on opens its panel on code 3; without it the help is the answer.
            await who.Tell(State(player, 3, ""));
            await who.Tell(Help);
            return;
        }
        if (ParseMode(args[0]) is not { } mode || args.Length < (Ranked(mode) ? 3 : 2))
        {
            await who.Tell(Help);
            return;
        }
        string tag = Aliases.TryGetValue(args[1], out var alias) ? alias : args[1];
        int rank = 0;
        if (Ranked(mode))
        {
            rank = Array.FindIndex(CurrencyCrafting.RankNames, name => name.Equals(args[2], StringComparison.OrdinalIgnoreCase)) + 1;
            if (rank == 0 && int.TryParse(args[2], out int number)) rank = number;
        }
        var outcome = await Craft(player, mode, tag, rank);
        await who.Tell(outcome.Message);
    }

    static async Task<Outcome> Craft(Player player, Mode mode, string tag, int rank)
    {
        if (!Ranked(mode)) rank = 0;
        if (Find(mode, tag) is not { } recipe || Ranked(mode) && rank is < 1 or > 5)
            return new(false, "Unknown type or rank. " + Help);
        if (CurrencyCrafting.RankedPool is null)
            return new(false, "Ranked Harvest crafts need the Currency Crafting setting.");
        var world = Program.WorldOf(player);
        if (world.ItemIdIn(Slot) == 0)
            return new(false, "Put an item in the Horticrafting Station first.");

        var catalog = Game.ItemsFor(player);
        var rolls = Game.RollsFor(player);
        var costs = new List<(uint Currency, int Amount)>();
        foreach (var (currency, amount) in CostsFor(mode, recipe, rank))
            if (catalog.Find(Currencies[currency].Id)?.Hash is uint hash) costs.Add((hash, (int)amount));
        string Price() => string.Join(", ", CostsFor(mode, recipe, rank).Select(c => $"{c.Amount} {Currencies[c.Currency].Name}"));

        string name = $"{ModeNames[(int)mode]} {recipe.Name}{(rank > 0 ? " " + CurrencyCrafting.RankNames[rank - 1] : "")}";
        string? refusal = null;
        var random = Random.Shared;
        var crafted = await world.CraftInSlot(Slot, item =>
        {
            refusal = Refusal(item, catalog, rolls, mode);
            if (refusal is not null) return null;
            Item? result = mode switch
            {
                Mode.Augment => Augment(item, catalog, rolls, recipe, rank, random, out refusal),
                Mode.Reforge => Reforge(item, catalog, rolls, recipe, rank, random, out refusal),
                _ => Remove(item, catalog, recipe, random, out refusal),
            };
            return result is null ? null : new CraftResult(ItemRolls.ClearForesee(result with { Identified = true }), costs);
        }, $"Ranked Harvest craft {name}");
        // No 0x0276 here: the client answers it only for a craft its own panel sent, and an unexpected one with the item id
        // crashed the client (owner, December 18). CraftInSlot already sent the slot's new item and the payments.
        return crafted is null
            ? new(false, $"{name}: refused, {refusal ?? $"not enough currency ({Price()})"}. Nothing was spent.")
            : new(true, $"{name}: done ({Price()}).");
    }

    /// <summary>Why the craft rules (and the ranked item level) refuse this item, or null when it fits.</summary>
    static string? Refusal(Item item, ItemCatalog catalog, ItemRolls rolls, Mode mode)
    {
        if (Ranked(mode) && item.ItemLevel < CurrencyCrafting.MinimumItemLevel)
            return $"the item level is too low ({item.ItemLevel}; minimum {CurrencyCrafting.MinimumItemLevel})";
        if (item.Corrupted || item.Mirrored || !item.Identified || item.Rarity == ItemRarity.Unique || !rolls.Modifiable(item))
            return "the item cannot be modified";
        if (catalog.ByHash(item.TypeHash) is not { } type || type.ModDomain is not (1 or 10 or 13 or 21)
            || string.Equals(type.Class, "HiddenItem", StringComparison.OrdinalIgnoreCase))
            return "this kind of item cannot be crafted here";
        return mode switch
        {
            Mode.Reforge when item.Rarity != ItemRarity.Rare => "reforges need a rare item",
            Mode.Augment or Mode.Remove when item.Rarity is not (ItemRarity.Magic or ItemRarity.Rare) =>
                $"{ModeNames[(int)mode].ToLowerInvariant()} needs a magic or rare item",
            _ => null,
        };
    }

    /// <summary>The ranked affixes of this type the item could take within <paramref name="max"/> affixes per side.</summary>
    static (ModCatalog.Mod Mod, int Weight)[] RankedChoices(Item item, ItemCatalog catalog, ItemRolls rolls, string tag, int rank,
        (int Prefix, int Suffix) max)
    {
        var stock = rolls.AffixesToAdd(item, max, respectMetamods: true, requiredTag: tag);
        return [.. CurrencyCrafting.RankedPool!(stock, catalog.Mods, rank, item.ItemLevel)
            .Where(p => p.Weight > 0 && p.Mod.Tags.Contains(tag))];
    }

    /// <summary>Explicit modifiers of this type a craft may remove: not fractured, not on a locked side.</summary>
    static int[] Removable(Item item, ItemCatalog catalog, string tag)
    {
        var rules = new MetacraftRules(item, catalog.Mods);
        return [.. Enumerable.Range(0, item.Mods.Count).Where(i => item.Mods[i].Section == ModSection.Explicit &&
            !rules.Protected(i) && catalog.Mods.ByHash(item.Mods[i].Hash) is { } mod && mod.Tags.Contains(tag))];
    }

    /// <summary>Adds one ranked modifier of this type within the item's limits; never removes one (owner, December 18).</summary>
    static Item? Augment(Item item, ItemCatalog catalog, ItemRolls rolls, Recipe recipe, int rank, Random random, out string? refusal)
    {
        refusal = null;
        (int Prefix, int Suffix) max = item.Rarity == ItemRarity.Magic ? (1, 1) : rolls.RareMaxAffixes(item);
        var pool = RankedChoices(item, catalog, rolls, recipe.Tag, rank, max);
        if (pool.Length == 0)
        {
            var bare = item with { Mods = [.. item.Mods.Where(m => m.Section != ModSection.Explicit)] };
            refusal = RankedChoices(bare, catalog, rolls, recipe.Tag, rank, (9, 9)).Length == 0
                ? $"this item cannot have a {recipe.Name} modifier"
                : $"no room for a new {recipe.Name} modifier (its prefixes or suffixes are full, or its {recipe.Name} modifiers are already there)";
            return null;
        }
        long at = (long)(random.NextDouble() * pool.Sum(p => (long)p.Weight));
        var added = pool[^1].Mod;
        foreach (var (mod, weight) in pool)
        {
            if (at < weight) { added = mod; break; }
            at -= weight;
        }
        return rolls.AddExplicit(item, added, random);
    }

    /// <summary>The native tagged reforge (ItemRolls.RollRequiredTag) with every new explicit from the rank's pool.</summary>
    static Item? Reforge(Item item, ItemCatalog catalog, ItemRolls rolls, Recipe recipe, int rank, Random random, out string? refusal)
    {
        bool offered = false;
        var result = ItemRolls.WithAffixFilter(pool =>
        {
            var adjusted = CurrencyCrafting.RankedPool!(pool, catalog.Mods, rank, item.ItemLevel);
            offered |= adjusted.Length > 0;
            return adjusted;
        }, () => rolls.RollRequiredTag(item, ItemRarity.Rare, random, recipe.Tag));
        refusal = offered && result is not null ? null : $"this item cannot have a {recipe.Name} modifier";
        return offered ? result : null;
    }

    /// <summary>Removes one random explicit of this type that is not fractured or on a locked side.</summary>
    static Item? Remove(Item item, ItemCatalog catalog, Recipe recipe, Random random, out string? refusal)
    {
        var open = Removable(item, catalog, recipe.Tag);
        if (open.Length == 0)
        {
            refusal = $"the item has no {recipe.Name} modifier that can be removed";
            return null;
        }
        refusal = null;
        int removed = open[random.Next(open.Length)];
        return item with { Mods = [.. item.Mods.Where((_, i) => i != removed)] };
    }
#endif
}
