using GameServer.Core.Protocol.Instance;

/// <summary>
/// Two Custom Balance currencies for synthesised items (owner, December 29). They work only on an item that is already
/// synthesised (synthesised items come from drops); every other item refuses them and nothing is spent.
/// <list type="bullet">
/// <item><b>Orb of Synthesis</b> (8 Divines): rolls the number of synthesis implicits again, 1, 2 or 3 at weights
/// 70/25/5, then rolls that many implicits.</item>
/// <item><b>Orb of Recollection</b> (5 Divines): replaces one synthesis implicit, picked at random, with a new one (mod
/// and values); the others stay as they are (owner, December 29: refine one implicit at a time, not all three).</item>
/// </list>
/// <b>Ranked orbs</b> (owner, December 29): Orb of Synthesis I–V and Orb of Recollection I–V do the same, then multiply
/// the rolled values of the new synthesis implicits by <see cref="CurrencyCrafting.SynthesisRankMultipliers"/> (×1.5 at I
/// up to ×4 at V). They use the stock synthesis mods (no new mod rows: HASH16 room is short), so the values sit above the
/// mod's range; saves keep them (<c>ModCatalog.Mod.With</c>). The item remembers the rank in its
/// <see cref="Item.ContentData"/>, per implicit (<see cref="RanksKey"/>, saved with it; <see cref="RankKey"/> is the
/// older whole-item form): a Blessed Orb then rolls the synthesis implicits' values again in the stock range and
/// multiplies each by its own rank (owner, December 29: bless toward the
/// stock maximum, the rank multiplies it). A plain orb clears the rank. Like the ranked currencies,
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

    /// <summary>The <see cref="Item.ContentData"/> key holding the rank (1–5) of the item's synthesis implicits.</summary>
    internal const string RankKey = "CustomBalance.SynthesisRank";

    /// <summary>The <see cref="Item.ContentData"/> key holding the rank of each synthesis implicit, as
    /// <c>modHash:rank;modHash:rank</c> (an implicit rolled by a plain orb or a drop is absent).</summary>
    internal const string RanksKey = "CustomBalance.SynthesisRanks";

    /// <summary>Visual HASH16 values match the ItemVisualIdentity rows of <c>advanced-crafting.datpatch.json</c>. Prices in
    /// Divine Orbs set the drop weights.</summary>
    internal static readonly Orb[] Orbs =
    [
        new(CurrencyCrafting.CurrencyPath + "CustomBalanceSynthesisOrb", "Orb of Synthesis", 8, 60050, true),
        new(CurrencyCrafting.CurrencyPath + "CustomBalanceRecollectionOrb", "Orb of Recollection", 5, 60051, false),
        .. CurrencyCrafting.SynthesisOrbFamilies.SelectMany(family => Enumerable.Range(1, CurrencyCrafting.RankNames.Length)
            .Select(rank => new Orb($"{CurrencyCrafting.CurrencyPath}{family.Key}{rank}",
                $"{family.Name} {CurrencyCrafting.RankNames[rank - 1]}", family.Prices[rank - 1], family.Visuals[rank - 1],
                family.RollsCount, rank))),
    ];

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
        SynthesisImprint.Register(mod, stock);
        Client.OnCommand(mod.Manifest.Id, AnswerRanges);
        CardPools = LoadCardPools(mod);
        mod.Log($"Synthesis orbs: {Orbs.Length} currencies; implicit lists for {string.Join(", ",
            CardPools.Select(p => $"{p.Key} ({p.Value.Length} implicits)"))}.");
        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
            byHash.TryGetValue(currency.Hash, out var orb)
                ? (target, random) => Apply(player, orb, target, random)
                : null);
        // A Blessed Orb on a ranked synthesised item: the stock reroll put the synthesis implicits back in the stock range;
        // multiply them by the item's rank again.
        uint blessed = stock.Hash;
        GameEvents.CurrencyCrafted.Add(mod.Manifest.Id, context =>
        {
            if (context.CurrencyTypeHash != blessed || !context.Result.Synthesised) return;
            var ranks = RanksOf(context.Result);
            if (ranks.Count == 0) return;
            var mods = Game.ItemsFor(context.Player).Mods;
            // Only the implicits the orb rolled again (new objects): an unchanged one already carries the multiplier.
            var untouched = new HashSet<ItemMod>(context.Before.Mods, ReferenceEqualityComparer.Instance);
            context.Result = context.Result with
            {
                Mods = [.. context.Result.Mods.Select(m => m.Section == ModSection.Implicit && !untouched.Contains(m)
                    && ranks.TryGetValue(m.Hash, out int rank) && mods.ByHash(m.Hash) is { } row && IsSynthesisImplicit(row)
                        ? Scaled(row, m, rank) : m)],
            };
        });
    }

    static bool ValidRank(int rank) => rank >= 1 && rank <= CurrencyCrafting.RankNames.Length;

    /// <summary>Answers <see cref="CurrencyCrafting.SynthesisRangesCommand"/>: the client names the item by its implicits
    /// (<c>hash16:value,value;…</c>, the client's inventory ids are its own), and the server looks for a synthesised item
    /// of the player's inventories or stash with exactly those implicits.</summary>
    static async Task<bool> AnswerRanges(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase)) words = words[1..];
        if (words.Length != 2 || !words[0].Equals("cbsynth", StringComparison.OrdinalIgnoreCase)) return false;
        string signature = words[1];
        var player = channel.Player;
        var entries = new List<string>();
        if (FindBySignature(player, signature) is { } item)
        {
            var mods = Game.ItemsFor(player).Mods;
            var ranks = RanksOf(item);
            foreach (var m in item.Mods.Where(m => m.Section == ModSection.Implicit))
                if (ranks.TryGetValue(m.Hash, out int rank) && mods.ByHash(m.Hash) is { } row && IsSynthesisImplicit(row))
                {
                    double factor = CurrencyCrafting.SynthesisRankMultipliers[rank - 1];
                    int level = ScaledSupports.GrantLevelStat(row);
                    for (int i = 0; i < row.Stats.Count; i++)
                    {
                        var (min, max) = row.RangeAt(i);
                        if (min == max && Math.Abs(max) <= 1 || i == level) continue;
                        entries.Add($"{min}~{max}>{ScaleValue(row.Stats[i], min, factor)}~{ScaleValue(row.Stats[i], max, factor)}");
                    }
                }
        }
        await channel.SendChat($"{CurrencyCrafting.SynthesisRangesPrefix}{signature}|{string.Join(';', entries)}");
        return true;
    }

    /// <summary>The implicits of an item as the client sends them: <c>hash16:value,value</c> sorted, joined by <c>;</c>.</summary>
    internal static string Signature(Item item) => string.Join(';', item.Mods.Where(m => m.Section == ModSection.Implicit)
        .Select(m => $"{m.Hash}:{string.Join(',', m.Values)}").Order(StringComparer.Ordinal));

    static Item? FindBySignature(Player player, string signature)
    {
        // An entry without values (the client could not read them) matches on the mod alone. The client reads some
        // values wrong (a ranked "Reflects 40 Physical Damage" came as 2), so a signature that matches no item exactly
        // falls back to the implicits' mods alone.
        var wanted = signature.Split(';', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal).ToArray();
        bool Matches(Item item, bool exact)
        {
            if (!item.Synthesised) return false;
            var have = item.Mods.Where(m => m.Section == ModSection.Implicit).ToList();
            if (have.Count != wanted.Length) return false;
            var full = have.Select(m => $"{m.Hash}:{string.Join(',', m.Values)}").ToHashSet(StringComparer.Ordinal);
            var bare = have.Select(m => m.Hash.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToHashSet(StringComparer.Ordinal);
            return wanted.All(w => exact && w.Contains(':') ? full.Contains(w) : bare.Contains(w.Split(':')[0]));
        }
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        foreach (bool exact in new[] { true, false })
        {
            for (uint inventory = 1; PlayerInventories.Row(inventory) is byte row; inventory++)
                if (items.Items(row).FirstOrDefault(i => Matches(i.Item, exact)) is { } found) return found.Item;
            if (stash is not null)
                for (int tab = 0; tab < stash.Count; tab++)
                    if (stash.Inventory(tab).Items.FirstOrDefault(i => Matches(i.Item, exact)) is { } found) return found.Item;
        }
        return null;
    }

    /// <summary>The older whole-item rank (<see cref="RankKey"/>), 0 when absent.</summary>
    static int LegacyRankOf(Item item) =>
        item.ContentData?.GetValueOrDefault(RankKey) is { } text && int.TryParse(text, out int rank) && ValidRank(rank) ? rank : 0;

    /// <summary>The rank (1–5) of each ranked synthesis implicit on the item, by mod HASH16. An item with only the older
    /// whole-item rank gives that rank to each of its synthesis implicits.</summary>
    internal static Dictionary<ushort, int> RanksOf(Item item)
    {
        var ranks = new Dictionary<ushort, int>();
        if (item.ContentData?.GetValueOrDefault(RanksKey) is { Length: > 0 } text)
        {
            foreach (var entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
                if (entry.Split(':') is [var hash, var rank] && ushort.TryParse(hash, out ushort h)
                    && int.TryParse(rank, out int r) && ValidRank(r))
                    ranks[h] = r;
            return ranks;
        }
        if (LegacyRankOf(item) is > 0 and var legacy)
            foreach (var m in item.Mods.Where(m => m.Section == ModSection.Implicit))
                ranks[m.Hash] = legacy;
        return ranks;
    }

    /// <summary>The item with these implicit ranks (only those of implicits it still has), replacing the older key.</summary>
    static Item WithRanks(Item item, IReadOnlyDictionary<ushort, int> ranks)
    {
        var data = item.ContentData is { } old ? new Dictionary<string, string>(old, StringComparer.Ordinal) : [];
        data.Remove(RankKey);
        var present = item.Mods.Where(m => m.Section == ModSection.Implicit).Select(m => m.Hash).ToHashSet();
        var kept = ranks.Where(p => present.Contains(p.Key) && ValidRank(p.Value)).OrderBy(p => p.Key)
            .Select(p => $"{p.Key}:{p.Value}").ToList();
        if (kept.Count > 0) data[RanksKey] = string.Join(';', kept);
        else data.Remove(RanksKey);
        return item with { ContentData = data.Count > 0 ? data : null };
    }

    static bool IsSynthesisImplicit(ModCatalog.Mod m) => m.Id.StartsWith(PoolPrefix, StringComparison.Ordinal);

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
        var ranks = RanksOf(target);
        // Orb of Recollection: one synthesis implicit, at random, makes way; the others stay with their values and ranks.
        if (!orb.RollsCount && replaced.Count > 1)
        {
            var gone = replaced[random.Next(replaced.Count)];
            keptImplicits = [.. implicits.Where(m => !ReferenceEquals(m, gone))];
            replaced = [gone];
        }
        int count = orb.RollsCount ? WeightedIndex(CountWeights, random) + 1 : 1;
        if (orb.RollsCount) ranks.Clear();
        foreach (var m in replaced) ranks.Remove(m.Hash);

        var tags = rolls.TagsWith(type, target.Influences);
        int level = Math.Max((int)target.ItemLevel, 1);
        var pool = Pool(mods, type, tags, level);
        if (pool.Count == 0) return Refuse(player, orb, "no synthesis implicit can roll on this base");

        var chosen = RollImplicits(mods, pool, keptImplicits, count, random);
        if (chosen.Count == 0) return Refuse(player, orb, "no synthesis implicit can roll on this base");
        var rolled = chosen.Select(m => Scaled(m, m.Roll(ModSection.Implicit, random), orb.Rank)).ToList();
        foreach (var m in rolled)
            if (orb.Rank > 0) ranks[m.Hash] = orb.Rank;
            else ranks.Remove(m.Hash);
        // The new implicit takes the old one's place in the list.
        var newMods = new List<ItemMod>();
        int at = 0;
        foreach (var m in implicits)
            if (replaced.Contains(m, ReferenceEqualityComparer.Instance)) { if (at == 0) newMods.AddRange(rolled); at++; }
            else newMods.Add(m);
        if (at == 0) newMods.InsertRange(0, rolled);
        return WithRanks(target with
        {
            Mods = [.. newMods, .. target.Mods.Where(m => m.Section != ModSection.Implicit)],
        }, ranks);
    }

    /// <summary>The rolled implicit with its values multiplied by the rank's multiplier (rank 0: unchanged), rounded away
    /// from zero. A stat with a fixed stock value of 1 or -1 stays as it is, and so does a granted gem's level: the server
    /// grants the implicit's own level ("Grants Level 10 Anger").</summary>
    internal static ItemMod Scaled(ModCatalog.Mod mod, ItemMod rolled, int rank)
    {
        if (rank <= 0) return rolled;
        double factor = CurrencyCrafting.SynthesisRankMultipliers[rank - 1];
        int level = ScaledSupports.GrantLevelStat(mod);
        return rolled with
        {
            Values = [.. rolled.Values.Select((value, i) =>
            {
                var (min, max) = mod.RangeAt(i);
                return min == max && Math.Abs(max) <= 1 || i == level ? value
                    : i < mod.Stats.Count ? ScaleValue(mod.Stats[i], value, factor)
                    : (int)Math.Round(value * factor, MidpointRounding.AwayFromZero);
            })],
        };
    }

    /// <summary>A value times a rank's multiplier. A percentage where 100 means unchanged (socketed skills' mana multiplier)
    /// scales its distance to 100 instead: 96% becomes 84% at x4, not 384%.</summary>
    internal static int ScaleValue(ModCatalog.ModStat stat, int value, double factor) =>
        (int)Math.Round(AroundHundred(stat) ? 100 + (value - 100) * factor : value * factor, MidpointRounding.AwayFromZero);

    /// <summary>A multiplier in percent, 100 meaning unchanged (the client spells the stat "multplier").</summary>
    internal static bool AroundHundred(ModCatalog.ModStat stat) =>
        stat.Name.Contains("mana_multplier_%", StringComparison.Ordinal) || stat.Name.Contains("mana_multiplier_%", StringComparison.Ordinal);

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
