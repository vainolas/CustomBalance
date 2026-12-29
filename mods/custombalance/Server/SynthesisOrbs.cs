using GameServer.Core.Protocol.Instance;

/// <summary>
/// Two Custom Balance currencies for synthesised items (owner, December 29). They work only on an item that is already
/// synthesised (synthesised items come from drops); every other item refuses them and nothing is spent.
/// <list type="bullet">
/// <item><b>Orb of Synthesis</b> (8 Divines): rolls the number of synthesis implicits again, 1, 2 or 3 at weights
/// 70/25/5, then rolls that many implicits.</item>
/// <item><b>Orb of Recollection</b> (5 Divines): keeps the number of synthesis implicits and rolls new ones (mods and
/// values).</item>
/// </list>
/// <b>Ranked orbs</b> (owner, December 29): Orb of Synthesis I–V and Orb of Recollection I–V do the same, then multiply
/// the rolled values of the new synthesis implicits by <see cref="RankMultipliers"/> (×1.5 at I up to ×4 at V). They use
/// the stock synthesis mods (no new mod rows: HASH16 room is short), so the values sit above the mod's range; saves keep
/// them (<c>ModCatalog.Mod.With</c>), and a Blessed Orb rolls them back into the stock range. Like the ranked currencies,
/// they need item level <see cref="CurrencyCrafting.MinimumItemLevel"/> or more. A stat whose stock range is a fixed 1
/// (a flag, or +1 to a count such as gem levels or charges) is not multiplied.
/// The pool is the client's SynthesisImplicit* mods that spawn on the base (its tags and influences) at or below its item
/// level, with distinct families and stats. Explicit mods, the base's own implicits and Legendary Implicits (the
/// CustomBalance* mods) are kept. The orbs are rare: world drop weight 0.85 / price, like the ranked orbs.
/// </summary>
static class SynthesisOrbs
{
    /// <summary><paramref name="Rank"/>: 0 for the plain orbs, 1–5 for the ranked ones.</summary>
    internal sealed record Orb(string Id, string Name, int Price, ushort Visual, bool RollsCount, int Rank = 0);

    /// <summary>Value multiplier of ranks I–V (carte blanche, December 29).</summary>
    internal static readonly double[] RankMultipliers = [1.5, 2, 2.5, 3, 4];

    /// <summary>Visual HASH16 values match the ItemVisualIdentity rows of <c>advanced-crafting.datpatch.json</c>. Prices in
    /// Divine Orbs set the drop weights.</summary>
    internal static readonly Orb[] Orbs =
    [
        new(CurrencyCrafting.CurrencyPath + "CustomBalanceSynthesisOrb", "Orb of Synthesis", 8, 60050, true),
        new(CurrencyCrafting.CurrencyPath + "CustomBalanceRecollectionOrb", "Orb of Recollection", 5, 60051, false),
        .. Ranked("CustomBalanceSynthesisOrb", "Orb of Synthesis", [20, 35, 55, 80, 130], [60052, 60053, 60057, 60058, 60059], true),
        .. Ranked("CustomBalanceRecollectionOrb", "Orb of Recollection", [12, 22, 35, 50, 80], [60060, 60061, 60064, 60066, 60069], false),
    ];

    static IEnumerable<Orb> Ranked(string key, string name, int[] prices, ushort[] visuals, bool rollsCount) =>
        Enumerable.Range(1, CurrencyCrafting.RankNames.Length).Select(rank => new Orb(
            $"{CurrencyCrafting.CurrencyPath}{key}{rank}", $"{name} {CurrencyCrafting.RankNames[rank - 1]}",
            prices[rank - 1], visuals[rank - 1], rollsCount, rank));

    /// <summary>Weights of 1, 2 and 3 synthesis implicits for the Orb of Synthesis (owner: 70/25/5).</summary>
    internal static readonly int[] CountWeights = [70, 25, 5];

    const string StockId = CurrencyCrafting.CurrencyPath + "CurrencyRerollImplicit";
    const string PoolPrefix = "SynthesisImplicit";
    const string LegendaryPrefix = "CustomBalance";

    /// <summary>Each orb with its world drop weight (Divine 0.85 in the same units).</summary>
    internal static IEnumerable<(string Id, double Weight)> DropWeights() =>
        Orbs.Select(orb => (orb.Id, Math.Round(0.85 / orb.Price, 5)));

    internal static void Register(IModContext mod)
    {
        var catalog = Program.Items;
        var stock = catalog.Find(StockId) ?? throw new InvalidOperationException("Missing base currency: Blessed Orb.");
        var byHash = new Dictionary<uint, Orb>();
        foreach (var orb in Orbs)
        {
            uint hash = ItemCatalog.ComputeHash32(orb.Id);
            if (catalog.ByHash(hash) is not null || !byHash.TryAdd(hash, orb))
                throw new InvalidOperationException($"Currency identifier already in use: {orb.Id}.");
            // The client draws the visual the server sends with each item, so each orb sends its own datpatch row.
            ItemCatalog.RegisterVisualOverlay(mod.Manifest.Id, orb.Id[CurrencyCrafting.CurrencyPath.Length..], orb.Visual);
            ItemCatalog.RegisterOverlay(mod.Manifest.Id, stock with
            {
                Row = -1,
                Id = orb.Id,
                Hash = hash,
                Name = orb.Name,
                VisualIdentity = orb.Visual,
                DropLevel = 1,
            });
        }
        DropPoolOverlays.RegisterRange(mod.Manifest.Id,
            DropWeights().Select(drop => new DropPoolEntry(DropPoolCategory.Currency, drop.Id, drop.Weight)));
        CardPools = LoadCardPools(mod);
        mod.Log($"Synthesis orbs: {Orbs.Length} currencies; implicit lists for {string.Join(", ",
            CardPools.Select(p => $"{p.Key} ({p.Value.Length} implicits)"))}.");
        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
            byHash.TryGetValue(currency.Hash, out var orb)
                ? (target, random) => Apply(player, orb, target, random)
                : null);
    }

    /// <summary>Item class → synthesis implicits (synthesis-implicits.json, from poedb's item class pages: this client no
    /// longer ships ItemSynthesisMods).</summary>
    internal static IReadOnlyDictionary<string, string[]> CardPools = new Dictionary<string, string[]>();

    internal static Dictionary<string, string[]> LoadCardPools(IModContext mod)
    {
        var pools = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string path = System.IO.Path.Combine(mod.Folder, "synthesis-implicits.json");
        if (!System.IO.File.Exists(path)) return pools;
        using var document = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(path));
        foreach (var itemClass in document.RootElement.GetProperty("classes").EnumerateObject())
            pools[itemClass.Name] = [.. itemClass.Value.EnumerateArray().Select(id => id.GetString()!)];
        return pools;
    }

    /// <summary>The synthesis implicits that may roll on the item, with weights: the client's spawn weights when any is
    /// above zero; otherwise (this version has none) the class's list (synthesis-implicits.json), all at the same
    /// weight, as Bestiary's synthesis reroll does.</summary>
    internal static List<(ModCatalog.Mod Mod, int Weight)> Pool(ModCatalog mods, ItemCatalog.BaseType type, IReadOnlySet<string> tags, int level)
    {
        var weighted = mods.All.Where(m => m.Id.StartsWith(PoolPrefix, StringComparison.Ordinal) && m.Level <= level)
            .Select(m => (Mod: m, Weight: m.WeightFor(tags))).Where(p => p.Weight > 0).ToList();
        if (weighted.Count > 0) return weighted;
        var listed = (CardPools.GetValueOrDefault(type.Class) ?? []).Select(mods.ById).OfType<ModCatalog.Mod>();
        return [.. listed.Where(m => m.Level <= level && m.Stats.Count > 0).DistinctBy(m => m.Id)
            .OrderBy(m => m.Id, StringComparer.Ordinal).Select(m => (m, 1))];
    }

    /// <summary>The changed item, or null when the orb is refused (nothing is consumed; the player is told why).</summary>
    static Item? Apply(Player player, Orb orb, Item target, Random random)
    {
        var catalog = Game.ItemsFor(player);
        var mods = catalog.Mods;
        var rolls = Game.RollsFor(player);
        if (!target.Synthesised) return Refuse(player, orb, "it works only on a Synthesised item");
        if (!target.Identified) return Refuse(player, orb, "identify the item first");
        if (!rolls.Modifiable(target) || catalog.ByHash(target.TypeHash) is not { } type)
            return Refuse(player, orb, "this item cannot be modified (corrupted or mirrored)");
        if (orb.Rank > 0 && target.ItemLevel < CurrencyCrafting.MinimumItemLevel)
            return Refuse(player, orb, $"ranked orbs need item level {CurrencyCrafting.MinimumItemLevel} or more ({target.ItemLevel})");

        bool IsSynthesis(ModCatalog.Mod? m) => m is not null && !m.Id.StartsWith(LegendaryPrefix, StringComparison.Ordinal);
        var implicits = target.Mods.Where(m => m.Section == ModSection.Implicit).ToList();
        var replaced = implicits.Where(m => IsSynthesis(mods.ByHash(m.Hash))).ToList();
        var keptImplicits = implicits.Except(replaced).ToList();
        int count = orb.RollsCount ? WeightedIndex(CountWeights, random) + 1 : Math.Clamp(replaced.Count, 1, 3);

        var tags = rolls.TagsWith(type, target.Influences);
        int level = Math.Max((int)target.ItemLevel, 1);
        var pool = Pool(mods, type, tags, level);
        if (pool.Count == 0) return Refuse(player, orb, "no synthesis implicit can roll on this base");

        var chosen = RollImplicits(mods, pool, keptImplicits, count, random);
        if (chosen.Count == 0) return Refuse(player, orb, "no synthesis implicit can roll on this base");
        return target with
        {
            Mods = [.. chosen.Select(m => Scaled(m, m.Roll(ModSection.Implicit, random), orb.Rank)), .. keptImplicits,
                .. target.Mods.Where(m => m.Section != ModSection.Implicit)],
        };
    }

    /// <summary>The rolled implicit with its values multiplied by the rank's multiplier (rank 0: unchanged), rounded away
    /// from zero; a stat with a fixed stock value of 1 or -1 stays as it is.</summary>
    internal static ItemMod Scaled(ModCatalog.Mod mod, ItemMod rolled, int rank)
    {
        if (rank <= 0) return rolled;
        double factor = RankMultipliers[rank - 1];
        return rolled with
        {
            Values = [.. rolled.Values.Select((value, i) =>
            {
                var (min, max) = mod.RangeAt(i);
                return min == max && Math.Abs(max) <= 1 ? value : (int)Math.Round(value * factor, MidpointRounding.AwayFromZero);
            })],
        };
    }

    /// <summary>Up to <paramref name="count"/> implicits from the pool, with distinct families and stats, also against
    /// the implicits that stay.</summary>
    internal static List<ModCatalog.Mod> RollImplicits(ModCatalog mods, List<(ModCatalog.Mod Mod, int Weight)> pool,
        IEnumerable<ItemMod> keptImplicits, int count, Random random)
    {
        var families = new HashSet<int>();
        var stats = new HashSet<uint>();
        foreach (var kept in keptImplicits)
            if (mods.ByHash(kept.Hash) is { } keptMod)
            {
                families.UnionWith(keptMod.Families);
                foreach (var stat in keptMod.Stats) stats.Add(stat.Id);
            }
        var chosen = new List<ModCatalog.Mod>();
        for (int i = 0; i < count; i++)
        {
            var allowed = pool.Where(p => !p.Mod.Families.Any(families.Contains) && !p.Mod.Stats.Any(s => stats.Contains(s.Id)))
                .ToList();
            if (allowed.Count == 0) break;
            var pick = allowed[WeightedIndex(allowed.Select(p => p.Weight).ToArray(), random)].Mod;
            chosen.Add(pick);
            families.UnionWith(pick.Families);
            foreach (var stat in pick.Stats) stats.Add(stat.Id);
        }
        return chosen;
    }

    internal static int WeightedIndex(IReadOnlyList<int> weights, Random random)
    {
        int roll = random.Next(weights.Sum());
        for (int i = 0; i < weights.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0) return i;
        }
        return weights.Count - 1;
    }

    static Item? Refuse(Player player, Orb orb, string reason)
    {
        _ = Program.Send(player, InstanceChat.ChatLine($"{orb.Name}: {reason}."), "0x0017 synthesis orb refused");
        return null;
    }
}
