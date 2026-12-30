using GameServer.Core.Protocol.Instance;

/// <summary>Scarabs whose encounter count the mod sets: the Breach Scarab of Instability, the Legion Scarab and the
/// Essence Scarab, each replacing its catalog amount with the mod's.</summary>
static class BreachScarab
{
    static readonly (string Name, string Id, uint Stat, int PerScarab)[] Counted =
    [
        ("Breach Scarab of Instability", BalanceData.InstabilityScarabId, Stat.MapContainsAdditionalUnstableBreaches, BalanceData.InstabilityBreaches),
        ("Legion Scarab", BalanceData.LegionScarabId, Stat.MapLegionLeagueExtraSpawns, BalanceData.LegionScarabEncounters),
        ("Essence Scarab", BalanceData.EssenceScarabId, Stat.MapExtraMonoliths, BalanceData.EssenceScarabMonsters),
    ];

    internal static void Register(IModContext mod)
    {
        GameEvents.MapOpening.Add(mod.Manifest.Id, request =>
        {
            if (request.Campaign || request.Opening is null)
                return;
            var slots = request.ConsumeSlots is { } consumed
                ? consumed.Where(index => (uint)index < (uint)request.Slots.Count).Select(index => request.Slots[index])
                : request.Slots;
            var deviceSlots = slots.ToArray();
            foreach (var (name, id, stat, perScarab) in Counted)
                Replace(mod, request, deviceSlots, name, id, stat, perScarab);
        });
    }

    static void Replace(IModContext mod, MapOpening request, MapDevice.Slot[] deviceSlots, string name, string id, uint stat, int perScarab)
    {
        if (request.Opening is not { } opening) return;
        var scarabs = deviceSlots.Where(slot => slot.BaseId == id).ToArray();
        if (scarabs.Length == 0)
            return;
        var mapDevice = global::Game.MapDevices;
        var catalog = Program.Items.Mods;
        int catalogValue = mapDevice.ModsOf(scarabs, catalog).Fragments.GetValueOrDefault(stat);
        var otherSlots = deviceSlots.Where(slot => !slot.IsMap && slot.BaseId != id).ToArray();
        int otherFragments = mapDevice.ModsOf(otherSlots, catalog).Fragments.GetValueOrDefault(stat);
        int current = opening.Mods.Fragments.GetValueOrDefault(stat);
        // Replace the amount still present after the preceding map-opening handlers.
        int native = Math.Clamp(current - otherFragments, 0, Math.Max(0, catalogValue));
        int configured = perScarab * scarabs.Length;
        int total = current - native + configured;
        request.Opening = opening with { Mods = opening.Mods.WithFragmentStats(new Dictionary<uint, int> { [stat] = total }) };
        mod.Log($"{name}: {scarabs.Length} scarab(s), catalog scarab {catalogValue}, replaced scarab {native}, configured scarab {configured}, fragments {current} -> {total}");
    }
}

static class AnarchyScarab
{
    const string ScarabId = "Metadata/Items/Scarabs/ScarabAnarchy1";

    internal static void Register(IModContext mod) => GameEvents.MapOpening.Add(mod.Manifest.Id, AddExiles);

    static void AddExiles(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;

        int scarabs = request.ConsumeSlots is { } consumed
            ? consumed.Count(index => (uint)index < (uint)request.Slots.Count && request.Slots[index].BaseId == ScarabId)
            : request.Slots.Count(slot => slot.BaseId == ScarabId);
        if (scarabs == 0) return;

        const uint stat = Stat.MapSpawnExtraExiles;
        var mods = opening.Mods;
        int fragmentExiles = mods.Fragments.GetValueOrDefault(stat) + scarabs * BalanceData.AnarchyExtraExiles;
        request.Opening = opening with { Mods = mods.WithFragmentStat(stat, fragmentExiles) };
    }
}

static class RiskScarab
{
    const string ScarabId = BalanceData.RiskScarabId;

    internal static void Register(IModContext mod, bool scaleWithChisels)
    {
        GameEvents.MapOpening.Add(mod.Manifest.Id, request => AddModifiers(request, scaleWithChisels));
        // The device's limits come from the client's MapFragmentMods table, loaded once into the map device: set Risk's and
        // Wisps' there, again whenever the Game module reloads the device (checked as players change areas).
        RaiseLimit(mod);
        GameEvents.AreaStarted.Add(mod.Manifest.Id, (_, _) => RaiseLimit(mod));
    }

    static object? raisedOn;

    static void RaiseLimit(IModContext mod)
    {
        var device = global::Game.MapDevices;
        if (device is null || ReferenceEquals(device, raisedOn)) return;
        raisedOn = device;
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        if (device.GetType().GetField("_runs", Private)?.GetValue(device) is not { } runs
            || runs.GetType().GetField("_fragments", Private)?.GetValue(runs) is not Dictionary<int, MapRunCatalog.Fragment> fragments)
        {
            mod.Log("Scarab limits: the map device's fragment limits were not found; Risk, Wisps, Legion and Essence keep the client's limits.");
            return;
        }
        foreach (var (id, limit) in new[]
        {
            (ScarabId, BalanceData.RiskScarabLimit), (BalanceData.WispsScarabId, BalanceData.WispsScarabLimit),
            (BalanceData.LegionScarabId, BalanceData.LegionScarabLimit), (BalanceData.EssenceScarabId, BalanceData.EssenceScarabLimit),
        })
        {
            if (Program.Items.ById(id) is { } type && fragments.TryGetValue(type.Row, out var fragment))
                fragments[type.Row] = fragment with { Limit = limit };
            else
                mod.Log($"Scarab limits: {id} has no map device limit; it keeps the client's.");
        }
    }

    static void AddModifiers(MapOpening request, bool scaleWithChisels)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        var slots = request.ConsumeSlots is { } consumed
            ? consumed.Where(index => (uint)index < (uint)request.Slots.Count).Select(index => request.Slots[index])
            : request.Slots;
        int scarabs = slots.Count(slot => slot.BaseId == ScarabId);
        if (scarabs == 0 || slots.FirstOrDefault(slot => slot.IsMap).SourceItem is not { } map
            || Program.Items.ByHash(map.TypeHash) is not { } type)
            return;

        var added = RollModifiers(Program.Items.Mods, Program.Rolls, type, map, opening.Area.Level,
            scarabs * BalanceData.RiskModifiersPerScarab, Random.Shared);
        // These are scarab effects, so Atlas bonuses to explicit map modifiers do not scale them.
        var contributions = ItemModStats.Sum([new Item(0, [], 0) { Mods = added }], Program.Items.Mods);
        if (scaleWithChisels) AvariceScaling.ScaleRiskAffixes(map, opening.Mods, contributions);
        foreach (uint stat in contributions.Keys.ToArray())
            contributions[stat] += opening.Mods.Fragments.GetValueOrDefault(stat);

        const uint countStat = Stat.MapNumberOfAdditionalMods;
        contributions[countStat] = contributions.GetValueOrDefault(countStat, opening.Mods.Fragments.GetValueOrDefault(countStat))
            - scarabs * BalanceData.NativeRiskModifiers + added.Count;
        var affixFlags = added.Select(affix => BalanceData.RiskAffixPrefix
            + affix.Hash.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Opening = opening with
        {
            Mods = opening.Mods.WithFragmentStats(contributions).WithContentFlags(affixFlags),
        };
    }

    static List<ItemMod> RollModifiers(ModCatalog mods, ItemRolls rolls, ItemCatalog.BaseType type,
        Item map, int areaLevel, int count, Random random)
    {
        var used = map.Mods.Select(mod => mod.Hash).ToHashSet();
        var families = used.Select(hash => mods.ByHash(hash)).OfType<ModCatalog.Mod>()
            .SelectMany(mod => mod.Families).ToHashSet();
        var pool = rolls.Pool(type, map with { ItemLevel = (byte)Math.Clamp(Math.Max(map.ItemLevel, areaLevel), 1, 100) })
            .Where(entry => !used.Contains(entry.Mod.Hash) && !entry.Mod.Families.Any(families.Contains)).ToList();
        var added = new List<ItemMod>();
        while (added.Count < count && pool.Count > 0)
        {
            long pick = random.NextInt64(pool.Sum(entry => (long)entry.Weight));
            var chosen = pool.First(entry => (pick -= entry.Weight) < 0).Mod;
            added.Add(chosen.With(ModSection.Explicit, [], random));
            pool.RemoveAll(entry => entry.Mod.Hash == chosen.Hash || entry.Mod.Families.Any(chosen.Families.Contains));
        }
        return added;
    }
}

static class OtherScarabEffects
{
    const string ScarabPath = "Metadata/Items/Scarabs/";

    internal static void ApplyMapOpening(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;

        var slots = request.ConsumeSlots is { } consumed
            ? consumed.Where(index => (uint)index < (uint)request.Slots.Count).Select(index => request.Slots[index])
            : request.Slots;
        var scarabs = slots.Where(slot => slot.BaseId?.StartsWith(ScarabPath, StringComparison.Ordinal) == true)
            .GroupBy(slot => slot.BaseId![ScarabPath.Length..], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        int Count(string id) => scarabs.GetValueOrDefault(id);

        // Loot tuning: applied like the map's modifiers but not listed with them (HiddenMapStats).
        var additions = new Dictionary<uint, int>();
        void Add(uint stat, int amount)
        {
            if (amount > 0) additions[stat] = additions.GetValueOrDefault(stat) + amount;
        }

        foreach (var (scarab, stat, bonus) in BalanceData.ScarabFragmentBonuses)
            Add(stat, bonus * Count(scarab));

        // Restore the missing 0.3 percentage points of Emblematic on scarab maps,
        // and give those Legion encounters a bonus to both chest and monster splinters.
        if (scarabs.Keys.Any(id => id.StartsWith("ScarabLegion", StringComparison.Ordinal)))
        {
            Add(Stat.MapReplaceLegionSplinterWithLegionFragmentChancePermyriad, BalanceData.LegionEmblemChanceBonus);
            Add(Stat.MapLegionMonsterChestSplinterDropsDuplicatedChancePct, BalanceData.LegionSplinterDuplicationBonus);
        }

        // Two additional wisp rolls per scarab alongside the current native roll.
        Add(Stat.MapMonstersCanBeEmpoweredByXWildwoodWisps, BalanceData.ExtraWildwoodWisps * Count("ScarabMisc8"));

        // Each Legion scarab past the first Legion Scarab lowers Legion's own rewards (MechanicLoot reads the flag).
        double legion = 1;
        foreach (var (scarab, factor) in BalanceData.LegionScarabFactors)
            legion *= Math.Pow(factor, scarab == "ScarabLegionNew1" ? Math.Max(0, Count(scarab) - 1) : Count(scarab));
        string[] flags = legion < 1
            ? [BalanceData.LegionSetupFactorFlag + legion.ToString("R", System.Globalization.CultureInfo.InvariantCulture)]
            : [];

        if (additions.Count == 0 && flags.Length == 0) return;
        request.Opening = opening with { Mods = HiddenMapStats.Add(opening.Mods, "scarabs", additions).WithContentFlags(flags) };
    }

    internal static void ApplyDrops(DropRoll roll, MapMods mods, SpawnedMonster? monster)
    {
        if (mods.Get(Stat.MapPlayersHaveDecayQuantRarityBuff) > 0) roll.Quantity *= BalanceData.GlitteringQuantityFactor;

        if (roll.Monster.Rarity == MonsterRarity.Unique)
        {
            int titanic = mods.Get(Stat.MapUniqueMonsterItemQuantityPlusPctPermyriadPerPackSize);
            double factor = 1 + Math.Max(0, mods.PackSize) * titanic / BalanceData.TitanicPackSizeDivisor;
            roll.Quantity *= factor;
            roll.Rarity *= factor;
            roll.Quantity *= 1 + Math.Max(0, mods.Get(Stat.MapUniqueMonsterXSpecialRewards)) * BalanceData.TitanicSpecialRewardQuantity;
        }

        if (monster is null) return;
        if (monster.TemporaryStats.ContainsKey("blight_invigoration"))
        {
            roll.Quantity *= BalanceData.BlightInvigorationTargetFactor / BalanceData.BlightInvigorationNativeFactor;
            roll.Rarity *= BalanceData.BlightInvigorationTargetFactor / BalanceData.BlightInvigorationNativeFactor;
        }

        if (mods.Get(Stat.MapEnragingSulphite) > 0 &&
            monster.EncounterStats?.GetValueOrDefault(Stat.FromLeagueItemQuantityPlusPctPermyriad) == BalanceData.NativeSulphiteQuantityStat)
            roll.Quantity *= BalanceData.SulphiteQuantityFactor;

        if (monster.Effects[Stat.HasXAzmeriDustBuffWarden] > 0) roll.Quantity *= BalanceData.WardenQuantityFactor;
        if (monster.Effects[Stat.HasXAzmeriDustBuffVoodoo] > 0) roll.Rarity *= BalanceData.VoodooRarityFactor;
        if (monster.Effects[Stat.HasXAzmeriDustBuffPrimal] > 0) roll.Weights.Currency *= BalanceData.PrimalCurrencyFactor;
    }
}
