#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using GameServer.Core.Protocol.Instance;
#endif
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Custom Balance shop (December 19): the ranked orbs I–V (and since December 29 the ranked synthesis orbs) for Divine Orbs, unlimited stock, from a panel that
/// opens beside Faustus's Currency Exchange. Faustus's own window lists only the client's CurrencyExchange rows, so
/// the shop is a CbUi panel (RankedShopClient) that talks to the server through hidden chat commands. The price is paid
/// from the inventory, then the stash, and the orbs go into the inventory in the same transaction.
/// </summary>
internal static class RankedShop
{
    internal const string Command = "/nm cbshop";
    internal const string MessagePrefix = "CBSHOP1|";
    internal const string DivineId = "Metadata/Items/Currency/CurrencyModValues";

    /// <summary>Farm value of one orb of ranks I–V in Divine Orbs (December 19): rank I at least 15 and rank V 100, for
    /// the power they give, with about 1.6 between ranks, rounded. The drop weights follow these values
    /// (CurrencyCrafting.RankDropWeights = 0.85 / value: one orb drops per that many Divine Orbs). The shop sells at
    /// <see cref="ShopMarkup"/> times the value.</summary>
    internal static readonly int[] RankPrices = [15, 25, 40, 60, 100];

    /// <summary>Ranked essences I–V (January 2, shop only, never dropped): a ranked Chaos Orb of the same rank plus a chosen
    /// guaranteed modifier, so its price with a fifth more, rounded.</summary>
    internal static readonly int[] EssenceRankPrices = [18, 30, 48, 72, 120];

    /// <summary>Shop price = farm value × this. Owner, December 29: buying and farming must cost the same (×2 was too
    /// expensive), so it is 1.</summary>
    internal const int ShopMarkup = 1;

    internal static int ShopPrice(ShopFamily family, int rank) => family.Prices[rank - 1] * ShopMarkup;

    /// <summary>The quantity buttons, and the largest quantity one purchase may take.</summary>
    internal static readonly int[] Quantities = [1, 5, 10, 25];
    internal const int MaxQuantity = 100;

    /// <summary>A currency of the panel: its ranks I–V are <see cref="IdPrefix"/> + 1–5, with farm values
    /// <see cref="Prices"/> in Divine Orbs (sold at <see cref="ShopPrice"/>). <paramref name="Multipliers"/>: the ranked synthesis orbs' value multipliers (null for the ranked orbs).
    /// An unranked currency (<paramref name="Ranked"/> false) is <see cref="IdPrefix"/> itself at every rank, sold as rank 1.</summary>
    internal sealed record ShopFamily(string Name, string IdPrefix, int[] Prices, string Description, double[]? Multipliers = null,
        bool Ranked = true)
    {
        internal string Id(int rank) => Ranked ? IdPrefix + rank : IdPrefix;
        internal string NameAt(int rank) => Ranked ? $"{Name} {CurrencyCrafting.RankNames[rank - 1]}" : Name;
    }

    /// <summary>What each orb does, shown in the panel (owner, December 29: without it you had to read the README).</summary>
    static readonly Dictionary<string, string> Descriptions = new(StringComparer.Ordinal)
    {
        ["ChaosOrb"] = "Rerolls every modifier of a rare item, with ranked modifiers of the chosen rank.",
        ["AlterationOrb"] = "Rerolls the modifiers of a magic item, with ranked modifiers of the chosen rank.",
        ["AugmentationOrb"] = "Adds one ranked modifier of the chosen rank to a magic item.",
        ["RegalOrb"] = "Upgrades a magic item to rare and adds one ranked modifier of the chosen rank.",
        ["ExaltedOrb"] = "Adds one ranked modifier of the chosen rank to a rare item.",
        ["AlchemyOrb"] = "Upgrades a normal item to rare with ranked modifiers of the chosen rank.",
        ["VeiledChaosOrb"] = "Rerolls every modifier of a rare item and adds a ranked Jun (veiled) modifier.",
        ["VeiledExaltedOrb"] = "Removes one random modifier of a rare item and adds a ranked Jun (veiled) modifier.",
        ["CustomBalanceSynthesisOrb"] = "Rerolls the number of synthesis implicits (1, 2 or 3) and all of them.",
        ["CustomBalanceRecollectionOrb"] = "Replaces one random synthesis implicit with a new one; the others stay.",
        ["Essence"] = "Reforges a normal or rare item as rare with ranked modifiers of the chosen rank, and its {0} modifier at that rank.",
    };

    /// <summary>The ranked orbs, then the ranked synthesis orbs (owner, December 29: in this panel), then the Orb of
    /// Imprinting (owner, December 29: at the value its drop rate gives).</summary>
    internal static readonly ShopFamily[] Families =
    [
        .. CurrencyCrafting.Families.Select(family => new ShopFamily(family.Name,
            $"{CurrencyCrafting.CurrencyPath}CustomBalance{family.Key}", RankPrices, Descriptions.GetValueOrDefault(family.Key, ""))),
        .. CurrencyCrafting.SynthesisOrbFamilies.Select(family => new ShopFamily(family.Name,
            CurrencyCrafting.CurrencyPath + family.Key, family.Prices, Descriptions.GetValueOrDefault(family.Key, ""),
            CurrencyCrafting.SynthesisRankMultipliers)),
        new ShopFamily(CurrencyCrafting.ImprintOrbName, CurrencyCrafting.ImprintOrbId,
            [.. Enumerable.Repeat(CurrencyCrafting.ImprintOrbPrice, CurrencyCrafting.RankNames.Length)],
            "Creates an Imprint of a Synthesised item; using the Imprint restores the item to that state.", Ranked: false),
        // Ranked essences last, so the slots of the currencies above keep their numbers.
        .. CurrencyCrafting.EssenceFamilies.Select(family => new ShopFamily(family.Name,
            $"{CurrencyCrafting.CurrencyPath}CustomBalance{family.Key}", EssenceRankPrices,
            string.Format(Descriptions["Essence"], family.Name.Replace("Deafening ", "")))),
    ];

    internal static int Slots => Families.Length * CurrencyCrafting.RankNames.Length;

    internal static int Slot(int family, int rank) => family * CurrencyCrafting.RankNames.Length + rank - 1;

#if !CUSTOMBALANCE_CLIENT
    /// <summary>Faustus's Currency Exchange window owner (the CurrencyExchange module).</summary>
    const string ExchangeWindow = "currency-exchange";

    static readonly ConditionalWeakTable<Player, StrongBox<bool>> WindowSeen = new();

    internal static void Register(IModContext mod)
    {
        GameEvents.Command(mod.Manifest.Id, "cbshop",
            "/cbshop (opens the Custom Balance shop while Faustus's Currency Exchange is open)", Run);
        Client.OnCommand(mod.Manifest.Id, HandlePanel);
        // The client cannot tell which NPC window is open: tell it when the Currency Exchange opens or closes.
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always(async (player, _) =>
        {
            bool open = ExchangeOpen(player);
            var seen = WindowSeen.GetOrCreateValue(player);
            if (seen.Value == open) return;
            seen.Value = open;
            await Program.PlayerOf(player).Tell(State(player, 4, ""));
        }));
    }

    static bool ExchangeOpen(Player player) => Program.WorldOf(player).OpenWindowOwner == ExchangeWindow;

    /// <summary>open|divines|owned × <see cref="Slots"/>|code|message. Codes: 0 state, 1 bought, 2 refused, 3 open the
    /// panel, 4 the Currency Exchange opened or closed. Counts are the inventory's plus the stash's.</summary>
    static string State(Player player, int code, string message)
    {
        var catalog = Game.ItemsFor(player);
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        long Held(string id) => catalog.Find(id) is { } type
            ? (long)items.Count(PlayerInventories.MainInventory, type.Hash) + stash.CountOf(type.Hash) : 0;
        var owned = Families.SelectMany(family => Enumerable.Range(1, CurrencyCrafting.RankNames.Length)
            .Select(rank => Held(family.Id(rank))));
        var fields = new long[] { ExchangeOpen(player) ? 1 : 0, Held(DivineId) }.Concat(owned)
            .Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return $"{MessagePrefix}{string.Join('|', fields)}|{code}|{message.Replace('|', '/')}";
    }

    static async Task Run(Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        if (!ExchangeOpen(player))
        {
            await who.Tell("Talk to Faustus and open the Currency Exchange first.");
            return;
        }
        // The client add-on opens its panel on code 3.
        await who.Tell(State(player, 3, ""));
    }

    static async Task<bool> HandlePanel(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase))
            words = words[1..];
        if (words.Length < 2 || !words[0].Equals("cbshop", StringComparison.OrdinalIgnoreCase)) return false;
        var player = channel.Player;
        if (words is [_, "state"])
        {
            await channel.SendChat(State(player, 0, ""));
            return true;
        }
        // buy <family index> <rank 1-5> <quantity>
        if (words.Length == 5 && words[1] == "buy" && int.TryParse(words[2], out int family) &&
            int.TryParse(words[3], out int rank) && int.TryParse(words[4], out int quantity))
        {
            var (done, message) = await Buy(player, family, rank, quantity);
            await channel.SendChat(State(player, done ? 1 : 2, message));
            return true;
        }
        return false;
    }

    static async Task<(bool Done, string Message)> Buy(Player player, int family, int rank, int quantity)
    {
        if ((uint)family >= Families.Length || rank is < 1 or > 5 || quantity is < 1 or > MaxQuantity)
            return (false, "Unknown orb or quantity.");
        if (!ExchangeOpen(player)) return (false, "Open Faustus's Currency Exchange.");
        var catalog = Game.ItemsFor(player);
        var orbFamily = Families[family];
        if (!orbFamily.Ranked) rank = 1;
        string name = orbFamily.NameAt(rank);
        if (catalog.Find(DivineId) is not { } divine || catalog.Find(orbFamily.Id(rank)) is not { } orb)
            return (false, $"{name} is not available (its setting is off: Currency Crafting or Synthesis Orbs).");
        int price = ShopPrice(orbFamily, rank) * quantity;
        var items = Game.ItemsOf(player);
        IReadOnlyList<PlayerInventories.Stacking> stacks = [];
        bool paid;
        try
        {
            // Paid from the inventory, then the stash; the orbs go into the inventory inside the same transaction, so a
            // purchase that does not fit throws and nothing is spent.
            paid = await Program.WorldOf(player).PayCurrency(divine.Hash, price, 0, () =>
            {
                var (placed, added) = ItemMoves.ReceiveCurrency(items, ItemCatalog.Create(orb), quantity, Game.ShapeOf,
                    count => count == quantity);
                if (placed != quantity) throw new InvalidOperationException("The bought orbs do not fit in the inventory.");
                stacks = added;
                return true;
            }, $"Custom Balance shop: {quantity} {name}");
        }
        catch (InvalidOperationException)
        {
            return (false, $"Not enough room in the inventory for {quantity} {name}. Nothing was spent.");
        }
        if (!paid) return (false, $"Not enough Divine Orbs: {price} needed for {quantity} {name}.");
        foreach (var stack in stacks)
            await Program.Send(player, InstanceItems.InventoryChange(PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory), stack.RemovedIds, stack.AddedItems),
                $"Custom Balance shop: {quantity} {name} into the inventory");
        return (true, $"Bought {quantity} {name} for {price} Divine Orb{(price == 1 ? "" : "s")}.");
    }
#endif
}
