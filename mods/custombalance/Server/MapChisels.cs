using System.Globalization;
using System.Numerics;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;

static class AvariceScaling
{
    const string CurrencyPrefix = "Metadata/Items/Currency/CurrencyMapQuality";
    const string CurrencyApplications = "avarice-scaling:applications";
    const string RarityApplications = "avarice-scaling:rarity-applications";
    const string ScarabApplications = "avarice-scaling:scarab-applications";
    const string DivinationApplications = "avarice-scaling:divination-applications";
    const string MechanicApplications = "avarice-scaling:mechanic-applications";
    const string AffixStepsFlag = "avarice-scaling:affix-steps:";
    const string ScarabChiselFlag = "avarice-scaling:scarab-chiselled";
    const string DivinationChiselFlag = "avarice-scaling:divination-chiselled";

    internal static void Register(IModContext mod)
    {
        GameEvents.CurrencyUse.Add(mod.Manifest.Id, UseChisel);
        GameEvents.MapOpening.Add(mod.Manifest.Id, ScaleMap);
        GameEvents.Drops.Add(mod.Manifest.Id, AddOverflowScarabs);
        GameEvents.Drops.Add(mod.Manifest.Id, AddOverflowCards);
        GameEvents.ItemExtraMods.Add(mod.Manifest.Id, ChiselTooltipMods);
        GameEvents.Command(mod.Manifest.Id, "chisel",
            "/chisel <count|max> [avarice|procurement|scarabs|divination|proliferation]: puts that many Maven's Chisels on every map in "
            + "your inventory (up to 200 per map), paid from your inventory and stash", BulkChisel);
    }

    static readonly (string[] Names, string Suffix, string Key, string Label)[] ChiselKinds =
    [
        (["avarice", "currency"], "Currency", CurrencyApplications, "Avarice"),
        (["procurement", "rarity"], "Rarity", RarityApplications, "Procurement"),
        (["scarabs", "scarab"], "Scarabs", ScarabApplications, "Scarabs"),
        (["divination", "cards", "card"], "DivinationCards", DivinationApplications, "Divination"),
        (["proliferation", "mechanic", "league"], "PackSize", MechanicApplications, "Proliferation"),
    ];

    /// <summary>/chisel: the same chisel use as a click (same rules and the 200 cap), for every map in the main inventory at
    /// once. The chisels are paid from the inventory, then the stash, in the same transaction as the maps' changes.</summary>
    static async Task BulkChisel(Player player, string[] args)
    {
        var who = Program.PlayerOf(player);
        string usage = "Usage: /chisel <count|max> [avarice|procurement|scarabs|divination|proliferation] (avarice by default).";
        if (args.Length is < 1 or > 2) { await who.Tell(usage); return; }
        bool fill = args[0].Equals("max", StringComparison.OrdinalIgnoreCase);
        int wanted = MapChiselScaling.MaxChisels;
        if (!fill && (!int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out wanted) || wanted < 1))
        {
            await who.Tell(usage);
            return;
        }
        string kindName = args.Length > 1 ? args[1].ToLowerInvariant() : "avarice";
        if (ChiselKinds.FirstOrDefault(kind => kind.Names.Contains(kindName)) is not { Key: not null } kind)
        {
            await who.Tell(usage);
            return;
        }

        var catalog = Game.ItemsFor(player);
        if (catalog.Find(CurrencyPrefix + kind.Suffix) is not { } chisel)
        {
            await who.Tell($"Maven's Chisel of {kind.Label} is not available.");
            return;
        }
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        long owned = (long)items.Count(PlayerInventories.MainInventory, chisel.Hash) + stash.CountOf(chisel.Hash);

        // Each map takes what it still has room for, in inventory order, while the chisels last.
        var plan = new List<(uint Id, int Count)>();
        long left = owned;
        foreach (var entry in items.Items(PlayerInventories.MainInventory))
        {
            if (left <= 0) break;
            var map = entry.Item;
            if (map is { Corrupted: true } or { Mirrored: true } or { Vestigial: true }
                || catalog.ByHash(map.TypeHash) is not { } type || !CurrencyEffects.IsMap(map, type) || !IsT165(map))
                continue;
            long room = MapChiselScaling.MaxChisels - (long)BigInteger.Min(TotalApplications(map), MapChiselScaling.MaxChisels);
            int count = (int)Math.Min(Math.Min(room, wanted), left);
            if (count <= 0) continue;
            plan.Add((entry.Id, count));
            left -= count;
        }
        if (plan.Count == 0)
        {
            await who.Tell(owned == 0 ? $"You have no Maven's Chisel of {kind.Label} in your inventory or stash."
                : "No map in your inventory can take more chisels (only uncorrupted Tier 16.5 maps below 200 can).");
            return;
        }

        int total = plan.Sum(step => step.Count);
        var changed = new List<InventoryItem>();
        bool paid;
        try
        {
            paid = await Program.WorldOf(player).PayCurrency(chisel.Hash, total, 0, () =>
            {
                changed.Clear();
                foreach (var (id, count) in plan)
                    if (items.Change(PlayerInventories.MainInventory, id, map => AddApplications(map, kind.Key, count)) is { } done)
                        changed.Add(done);
                    else throw new InvalidOperationException("A map left the inventory.");
                return true;
            }, $"Custom Balance /chisel: {total} {kind.Label}");
        }
        catch (InvalidOperationException)
        {
            await who.Tell("A map moved while the chisels were applied. Nothing was spent; try again.");
            return;
        }
        if (!paid)
        {
            await who.Tell($"Not enough Maven's Chisels of {kind.Label}: {total} needed.");
            return;
        }
        if (changed.Count > 0)
            await Program.Send(player, InstanceItems.InventoryChange(PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory), [.. changed.Select(item => item.Id)], changed),
                $"Custom Balance /chisel: {changed.Count} map(s)");
        string capped = !fill && plan.Any(step => step.Count < wanted) ? " Some maps were capped at 200 chisels or the chisels ran out." : "";
        await who.Tell($"Put {total} Maven's Chisel{(total == 1 ? "" : "s")} of {kind.Label} on {plan.Count} map{(plan.Count == 1 ? "" : "s")}.{capped}");
    }

    internal const string T165Only = "Maven's Chisels only work on Tier 16.5 maps (Originator Influenced) and Nightmare Maps.";

    /// <summary>A map the chisels work on: a Tier 16.5 map (a "Map (Tier 16)" key with the Originator's
    /// <c>MapZanaInfluenced</c> implicit, "Area is Influenced by the Originator's Memories", whatever its affixes; or a map
    /// item with an uber affix, <c>MapUber...</c>, scarab-craft content modifiers excluded) or the tier-17 Nightmare Map
    /// key, influenced or not. Chisels are an endgame system and only work on these maps (owner, December 23): on a T16
    /// with two Risk scarabs they paid as much as on a T16.5, while a T16 should earn from its quantity and scarabs, and
    /// the chisels' big profits belong to the hardest maps. Nightmare maps are not balanced apart: their poor layouts and
    /// harder monsters offset what they may pay more.</summary>
    internal static bool IsT165(Item map)
    {
        string? id = Program.Items.ByHash(map.TypeHash)?.Id;
        if (id == "Metadata/Items/Maps/MapKeyNightmareBoss") return true;
        foreach (var mod in map.Mods)
            if (Program.Items.Mods.ByHash(mod.Hash)?.Id is { } modId
                && (modId == "MapZanaInfluenced" && id == "Metadata/Items/Maps/MapKeyTier16"
                    || mod.Section == ModSection.Explicit && modId.StartsWith("MapUber", StringComparison.Ordinal)
                        && !modId.StartsWith("MapUberScarabCraft", StringComparison.Ordinal)))
                return true;
        return false;
    }

    static Item AddApplications(Item map, string key, int count)
    {
        var data = map.ContentData?.ToDictionary() ?? new Dictionary<string, string>();
        data[key] = (Applications(map, key) + count).ToString(CultureInfo.InvariantCulture);
        return map with { ContentData = data };
    }

    /// <summary>The map item's tooltip shows the chisels' own bonus; in the map it adds to the map's own More Currency
    /// affix, the Atlas and the device's other sources (owner, December 23: the tooltip alone did not say what the map
    /// gets). When the device opens, the chat gives the bonuses the map really has, from every source.</summary>
    static void TellApplied(MapOpening context, MapMods mods, BigInteger currency, BigInteger rarity, BigInteger scarabs,
        BigInteger cards, BigInteger mechanic, int mechanicBonus)
    {
        var player = context.Player;
        var parts = new List<string>();
        void Part(bool used, string label, uint stat)
        {
            if (used && mods.Get(stat) is var value and > 0) parts.Add($"{label} +{value.ToString("N0", CultureInfo.InvariantCulture)}%");
        }
        Part(!currency.IsZero, "More Currency", Stat.MapCurrencyDropChancePlusPctFinalFromUberMod);
        Part(!rarity.IsZero, "Item Rarity", Stat.MapItemDropRarityPlusPct);
        Part(!scarabs.IsZero, "More Scarabs", Stat.MapScarabDropChancePlusPctFinalFromUberMod);
        Part(!cards.IsZero, "More Divination Cards", Stat.MapDivinationCardDropChancePlusPct);
        // With an Ambush Scarab the chisels add strongboxes, Proliferation the most; its bonus also goes to the focused
        // league mechanics.
        int boxes = context.Slots.FirstOrDefault(slot => slot.IsMap).SourceItem is { } map ? ChiselStrongboxes.ExtraBoxes(context, map) : 0;
        if (boxes > 0) parts.Add($"+{boxes} Strongboxes");
        if (!mechanic.IsZero)
        {
            var bonuses = MechanicFocus.ChiselBonuses(player, context.Slots.Select(slot => slot.BaseId), mechanicBonus);
            if (bonuses.Count == 0 && boxes == 0)
                parts.Add("Proliferation: no Ambush Scarab or focused league mechanic, no bonus");
            foreach (var (name, percent) in bonuses)
                parts.Add($"{name} rewards +{percent.ToString("N0", CultureInfo.InvariantCulture)}%");
        }
        if (parts.Count == 0) return;
        _ = Program.PlayerOf(player).Tell("This map: " + string.Join(", ", parts) + ".");
    }

    static IReadOnlyList<ItemMod>? ChiselTooltipMods(Item item)
    {
        if (item.ContentData is null ||
            !item.Components.Contains("Map") && !item.Components.Contains("MapKey") || !IsT165(item)) return null;

        List<ItemMod> display = [];
        var total = TotalApplications(item);
        int steps = AffixSteps(total);
        double share = steps > 0 ? DifficultyShare(ItemAffixes(item), steps) : 1;
        // Each kind's bonus goes on its own count line (owner, December 23), not in the map's header.
        int[] bonuses =
        [
            Reward(Applications(item, CurrencyApplications), total, share, BalanceData.QuantityChiselScale),
            Reward(Applications(item, RarityApplications), total, share),
            Reward(Applications(item, ScarabApplications), total, share, BalanceData.ScarabChiselScale),
            Reward(Applications(item, DivinationApplications), total, share, BalanceData.DivinationChiselScale),
            Reward(Applications(item, MechanicApplications), total, share, BalanceData.ProliferationChiselScale),
        ];
        for (int kind = 0; kind < bonuses.Length; kind++)
            if (bonuses[kind] > 0)
                display.Add(new ItemMod(ModSection.Hidden, MapChiselScaling.PreviewHash,
                    [MapChiselScaling.KindBonusMarker - kind * MapChiselScaling.KindBonusStride
                        - Math.Min(bonuses[kind], MapChiselScaling.KindBonusStride - 1)]));
        if (steps > 0)
            display.Add(new ItemMod(ModSection.Hidden, MapChiselScaling.PreviewHash,
                [MapChiselScaling.PreviewMarker - steps]));
        string[] keys = [CurrencyApplications, RarityApplications, ScarabApplications, DivinationApplications, MechanicApplications];
        for (int kind = 0; kind < keys.Length; kind++)
        {
            int count = (int)BigInteger.Min(Applications(item, keys[kind]), MapChiselScaling.MaxChisels);
            if (count > 0)
                display.Add(new ItemMod(ModSection.Hidden, MapChiselScaling.PreviewHash,
                    [MapChiselScaling.KindCountMarker - kind * 1_000 - count]));
        }
        return display.Count > 0 ? display : null;
    }

    static Task UseChisel(CurrencyUseContext context)
    {
        string? key = Program.Items.ByHash(context.Currency.TypeHash)?.Id switch
        {
            CurrencyPrefix + "Currency" => CurrencyApplications,
            CurrencyPrefix + "Rarity" => RarityApplications,
            CurrencyPrefix + "Scarabs" => ScarabApplications,
            CurrencyPrefix + "DivinationCards" => DivinationApplications,
            CurrencyPrefix + "PackSize" => MechanicApplications,
            _ => null,
        };
        if (key is null
            || context.Target is { Corrupted: true } or { Mirrored: true } or { Vestigial: true }
            || Program.Items.ByHash(context.Target.TypeHash) is not { } targetType
            || !CurrencyEffects.IsMap(context.Target, targetType))
            return Task.CompletedTask;

        if (!IsT165(context.Target))
        {
            context.Refusal = T165Only;
            return Task.CompletedTask;
        }
        if (TotalApplications(context.Target) >= MapChiselScaling.MaxChisels)
        {
            context.Refusal = $"This map already holds the maximum of {MapChiselScaling.MaxChisels} chisels.";
            return Task.CompletedTask;
        }

        context.Result = AddApplications(context.Target, key, 1);
        return Task.CompletedTask;
    }

    static BigInteger TotalApplications(Item item) => Applications(item, CurrencyApplications)
        + Applications(item, RarityApplications) + Applications(item, ScarabApplications)
        + Applications(item, DivinationApplications) + Applications(item, MechanicApplications);

    static BigInteger Applications(Item item, string key) =>
        BigInteger.TryParse(item.ContentData?.GetValueOrDefault(key), NumberStyles.None,
            CultureInfo.InvariantCulture, out var count) ? count : BigInteger.Zero;

    static void ScaleMap(MapOpening context)
    {
        if (context.Opening is not { } opening
            || context.Slots.FirstOrDefault(slot => slot.IsMap).SourceItem is not { } map)
            return;
        var currency = Applications(map, CurrencyApplications);
        var rarity = Applications(map, RarityApplications);
        var scarabs = Applications(map, ScarabApplications);
        var cards = Applications(map, DivinationApplications);
        var mechanic = Applications(map, MechanicApplications);
        var count = currency + rarity + scarabs + cards + mechanic;
        if (count.IsZero) return;
        if (!IsT165(map))
        {
            _ = Program.PlayerOf(context.Player).Tell(T165Only + " This map's chisels do nothing.");
            return;
        }

        int steps = AffixSteps(count);
        var mods = opening.Mods;
        var contributions = new Dictionary<uint, int>();
        // The map's affixes decide how much of the chisel reward it earns (owner, December 20): the same chisels on
        // easy affixes pay much less than on deadly ones. Risk's affixes and Wisps count too (owner, December 27): an
        // easy T16.5 must not pay its chisels back; the player adds Risk or Wisps first.
        double share = DifficultyShare(OpeningAffixes(context, mods), steps);
        AddReward(Stat.MapCurrencyDropChancePlusPctFinalFromUberMod, Reward(currency, count, share, BalanceData.QuantityChiselScale));
        AddReward(Stat.MapItemDropRarityPlusPct, Reward(rarity, count, share));
        AddReward(Stat.MapScarabDropChancePlusPctFinalFromUberMod, Reward(scarabs, count, share, BalanceData.ScarabChiselScale));
        AddReward(Stat.MapDivinationCardDropChancePlusPct, Reward(cards, count, share, BalanceData.DivinationChiselScale));

        // Leave room for the server's conversion from a bonus to a percentage of base pack size.
        long packSizeRoom = Math.Max(0L, (long)int.MaxValue - 100 - mods.PackSize);
        int packSizeBonus = (int)Math.Min((long)Math.Round(AffixSteps(count) * BalanceData.PackSizePerChisel), Math.Min(packSizeRoom, int.MaxValue));
        AddBonus(Stat.MapPackSizePlusPct, packSizeBonus);

        var explicitValues = ExplicitAffixValues(mods);
        foreach (var (stat, value) in explicitValues)
            AddBonus(stat, (int)(ScaleAffix(stat, value, steps) - value));
        AddBonus(CompensationStat, CompensationBonus(mods.Get(CompensationStat), 1, CapCompensation(explicitValues, steps)));

        var updated = mods.WithFragmentStats(contributions).WithContentFlags(
            [AffixStepsFlag + AffixSteps(count).ToString(CultureInfo.InvariantCulture)]);
        if (!scarabs.IsZero) updated = updated.WithContentFlags([ScarabChiselFlag]);
        if (!cards.IsZero) updated = updated.WithContentFlags([DivinationChiselFlag]);
        // The mechanic chisels' bonus goes to the map's focused league mechanics (MechanicFocus), not to a stat.
        int mechanicBonus = (int)Math.Round(Reward(mechanic, count, share) * BalanceData.ProliferationChiselScale);
        if (!mechanic.IsZero) updated = updated.WithContentFlags([MechanicFocus.ChiselBonusFlag
            + mechanicBonus.ToString(CultureInfo.InvariantCulture)]);
        context.Opening = opening with { Mods = updated };
        TellApplied(context, updated, currency, rarity, scarabs, cards, mechanic, mechanicBonus);

        void AddReward(uint stat, int bonus)
        {
            long room = Math.Max(0L, (long)BalanceData.MaxRewardBonus - HiddenMapStats.Get(mods, stat));
            AddBonus(stat, (int)Math.Min(bonus, Math.Min(room, int.MaxValue)));
        }

        void AddBonus(uint stat, int bonus)
        {
            if (bonus != 0) contributions[stat] = checked(mods.Fragments.GetValueOrDefault(stat) + bonus);
        }
    }

    static void AddOverflowScarabs(DropRoll roll)
    {
        if (Game.MapModsOf(roll.Player) is not { } mods || !mods.ContentFlags.Contains(ScarabChiselFlag)) return;

        double factor = ScarabFactor(Stat.MapScarabDropChancePlusPctFinalFromUberMod)
            * ScarabFactor(Stat.MapUnscaledScarabDropChancePlusPctFinalFromUberMod)
            * ScarabFactor(Stat.MapScarabDropChancePlusPctFinalFromFaridunWish);
        double expected = Math.Clamp(SystemSettings.Default.Get("drop_scarab_chance_pct"), 0, 100) / 100
            * (factor - 1) * Game.MapScarabQuantity(mods);
        // The native map bonus can already award the first scarab.
        if (expected > 1)
            roll.AddTransform(drops =>
            {
                if (roll.Cancel || roll.Weights.Scarabs <= 0) return;
                var rng = Random.Shared;
                double overflow = expected - 1;
                int count = (int)Math.Min(int.MaxValue - 1, Math.Floor(overflow));
                if (rng.NextDouble() < overflow - count) count++;
                var pool = Game.DropsFor(roll.Player);
                var league = Program.LeagueFor(roll.Player);
                var context = DropContext.MapCurrency(roll.Monster.Rarity, areaId: roll.Player.Layout.Id,
                    leagueId: league.Id, hardMode: league.HardMode);
                for (int i = 0; i < count; i++)
                    if (Game.MapScarab(pool, rng, roll.Monster.Level, mods, roll.Weights, context) is { } scarab)
                        drops.Add(scarab);
            });

        double ScarabFactor(uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);
    }

    /// <summary>The map's card factor can pass one extra card per kill; the native roll awards at most that first card,
    /// so the rest drops here, as for scarabs.</summary>
    static void AddOverflowCards(DropRoll roll)
    {
        if (Game.MapModsOf(roll.Player) is not { } mods || !mods.ContentFlags.Contains(DivinationChiselFlag)) return;

        double factor = CardFactor(Stat.MapDivinationCardDropChancePlusPct)
            * CardFactor(Stat.MapDivinationCardDropChancePlusPctFinalFromQuality)
            * CardFactor(Stat.MapDivinationCardDropChancePlusPctFinalFromFaridunWish);
        double expected = Math.Clamp(SystemSettings.Default.Get("drop_card_chance_pct"), 0, 100) / 100 * (factor - 1);
        if (expected > 1)
            roll.AddTransform(drops =>
            {
                if (roll.Cancel || roll.Weights.Cards <= 0) return;
                var rng = Random.Shared;
                double overflow = expected - 1;
                int count = (int)Math.Min(int.MaxValue - 1, Math.Floor(overflow));
                if (rng.NextDouble() < overflow - count) count++;
                var pool = Game.DropsFor(roll.Player);
                var league = Program.LeagueFor(roll.Player);
                string areaId = roll.Player.Layout.Id;
                int tier = Game.MapRunOf(roll.Player)?.Area.Tier ?? 0;
                var context = DropContext.MapCurrency(roll.Monster.Rarity, areaId: areaId,
                    leagueId: league.Id, hardMode: league.HardMode);
                for (int i = 0; i < count; i++)
                    if (pool.Card(rng, roll.Monster.Level, areaId, tier, roll.Weights, context) is { } card)
                        drops.Add(card);
            });

        double CardFactor(uint stat) => Math.Max(0, 1 + mods.Get(stat) / 100.0);
    }

    public static void ScaleRiskAffixes(Item map, MapMods mods, Dictionary<uint, int> riskStats)
    {
        var count = TotalApplications(map);
        if (count.IsZero || !IsT165(map)) return;

        int steps = AffixSteps(count);
        var existing = ExplicitAffixValues(mods);
        var combined = new Dictionary<uint, long>(existing);
        foreach (var (stat, value) in riskStats) combined[stat] = combined.GetValueOrDefault(stat) + value;
        foreach (uint stat in riskStats.Keys.ToArray())
        {
            long before = existing.GetValueOrDefault(stat);
            long after = before + riskStats[stat];
            riskStats[stat] = checked((int)(ScaleAffix(stat, after, steps) - ScaleAffix(stat, before, steps)));
        }
        // The map already holds the compensation for its own affixes; add what Risk's affixes lost to the caps.
        int compensation = CompensationBonus(mods.Get(CompensationStat), CapCompensation(existing, steps),
            CapCompensation(combined, steps));
        if (compensation != 0) riskStats[CompensationStat] = riskStats.GetValueOrDefault(CompensationStat) + compensation;
    }

    /// <summary>The more-damage stat the stability caps' compensation goes into: the Deadly Atlas keystone's, which the
    /// server applies to every monster of the map as more damage and which creates nothing.</summary>
    const uint CompensationStat = Stat.MapMonsterDamagePlusPctFinalFromDeadlyAtlas;

    static double CapCompensation(Dictionary<uint, long> values, int steps) =>
        MapChiselScaling.CapCompensation(values.Select(entry => (StatId(entry.Key) ?? "", entry.Value)), steps);

    static string? StatId(uint stat) => ClientTables.TableOrEmpty("Stats").Row((int)stat - 1)?.Text("Id");

    /// <summary>The bonus that turns <paramref name="current"/> (percent more damage) already holding the factor
    /// <paramref name="held"/> into one holding <paramref name="wanted"/>.</summary>
    static int CompensationBonus(long current, double held, double wanted)
    {
        if (wanted <= held) return 0;
        double total = (100 + current) * wanted / held - 100;
        return (int)Math.Clamp(Math.Round(total - current), 0, int.MaxValue);
    }

    static Dictionary<uint, long> ExplicitAffixValues(MapMods mods)
    {
        var totals = new Dictionary<uint, long>();
        foreach (var affix in mods.ExplicitMods)
            foreach (var (stat, value) in affix)
                totals[stat] = totals.GetValueOrDefault(stat) + value;
        return totals;
    }

    static int Reward(BigInteger chisels, BigInteger total, double share, double scale = 1) =>
        (int)Math.Round(Math.Min(BalanceData.MaxRewardBonus, BalanceData.ChiselBonus(chisels, total) * scale) * share);

    /// <summary>The affixes that decide the chisel share at opening: the key's own, each affix the Risk scarabs rolled (at
    /// the middle of its range: the scarab stores only which affix it rolled), and for each Wisps scarab
    /// <see cref="BalanceData.WispsChiselShareAffixes"/> of the reference map's affixes.</summary>
    static List<IReadOnlyDictionary<uint, int>> OpeningAffixes(MapOpening context, MapMods mods)
    {
        var affixes = new List<IReadOnlyDictionary<uint, int>>(mods.ExplicitMods);
        foreach (string flag in mods.ContentFlags)
        {
            if (!flag.StartsWith(BalanceData.RiskAffixPrefix, StringComparison.Ordinal)
                || !ushort.TryParse(flag.AsSpan(BalanceData.RiskAffixPrefix.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out ushort hash)
                || Program.Items.Mods.ByHash(hash) is not { } mod)
                continue;
            var stats = new Dictionary<uint, int>();
            for (int i = 0; i < mod.Stats.Count; i++)
            {
                var range = mod.RangeAt(i);
                stats[mod.Stats[i].Id] = stats.GetValueOrDefault(mod.Stats[i].Id) + (range.Min + range.Max) / 2;
            }
            affixes.Add(stats);
        }
        var slots = context.ConsumeSlots is { } consumed
            ? consumed.Where(index => (uint)index < (uint)context.Slots.Count).Select(index => context.Slots[index])
            : context.Slots;
        int wisps = slots.Count(slot => slot.BaseId == BalanceData.WispsScarabId);
        for (int i = 0; i < wisps * BalanceData.WispsChiselShareAffixes; i++)
        {
            var reference = BalanceData.ReferenceMapAffixes[i % BalanceData.ReferenceMapAffixes.Length];
            affixes.Add(reference.ToDictionary(entry => entry.Stat, entry => entry.Value));
        }
        return affixes;
    }

    /// <summary>The map item's explicit affixes as (stat, stock value) lists, for the tooltip.</summary>
    static List<IReadOnlyDictionary<uint, int>> ItemAffixes(Item item)
    {
        var affixes = new List<IReadOnlyDictionary<uint, int>>();
        foreach (var mod in item.Mods)
        {
            if (mod.Section != ModSection.Explicit || Program.Items.Mods.ByHash(mod.Hash) is not { } row) continue;
            var stats = new Dictionary<uint, int>();
            for (int i = 0; i < row.Stats.Count && i < mod.Values.Count; i++)
                stats[row.Stats[i].Id] = stats.GetValueOrDefault(row.Stats[i].Id) + mod.Values[i];
            affixes.Add(stats);
        }
        return affixes;
    }

    /// <summary>The share of the chisel reward a map earns: its affixes' danger (each affix's weight plus the magnitude of
    /// its values once scaled by the chisels, as Map Affix Difficulty scores them) against the typical six-affix T16 map
    /// scaled the same way, squared, from 0.1 (few or easy affixes) to 4 (the deadliest T16.5 rolls).</summary>
    internal static double DifficultyShare(IEnumerable<IReadOnlyDictionary<uint, int>> affixes, int steps)
    {
        double reference = Score(BalanceData.ReferenceMapAffixes.Select(affix =>
            (IReadOnlyDictionary<uint, int>)affix.ToDictionary(entry => entry.Stat, entry => entry.Value)), steps);
        if (reference <= 0) return 1;
        return Math.Clamp(Math.Pow(Score(affixes, steps) / reference, BalanceData.ChiselDifficultyPower),
            BalanceData.MinChiselDifficultyShare, BalanceData.MaxChiselDifficultyShare);

        static double Score(IEnumerable<IReadOnlyDictionary<uint, int>> affixes, int steps)
        {
            double score = 0;
            foreach (var affix in affixes)
            {
                double weight = BalanceData.DefaultMapAffixWeight;
                foreach (var (stat, value) in affix)
                {
                    if (!BalanceData.MapAffixes.TryGetValue(stat, out var danger)) continue;
                    weight = Math.Max(weight, danger.Weight);
                    long scaled = ScaleAffix(stat, value, steps);
                    score += danger.Magnitude((int)Math.Clamp(scaled, int.MinValue, int.MaxValue));
                }
                score += weight;
            }
            return score;
        }
    }

    static int AffixSteps(BigInteger count) => (int)BigInteger.Min(count, MapChiselScaling.MaxChisels);

    static long ScaleAffix(uint stat, long value, int steps)
    {
        if (ClientTables.TableOrEmpty("Stats").Row((int)stat - 1) is not { } row ||
            row.Text("Id") is not { } id ||
            !MapChiselScaling.IsEligible(id, row.Int("Semantics"), row.BoolOrNull("IsScalable") == true))
            return value;
        return MapChiselScaling.Scale(id, value, steps);
    }
}

