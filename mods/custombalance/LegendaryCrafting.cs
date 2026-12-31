#if !CUSTOMBALANCE_CLIENT
using GameServer.Core.Protocol.Instance;
using System.Runtime.CompilerServices;
#endif

internal static class LegendaryCrafting
{
    internal const int ShieldRecoveryPercent = 10;
    internal const int BenchPrice = 400;
    /// <summary>Lowest item level the bench accepts (owner, December 18); below it the bench reports code 5.</summary>
    internal const int MinimumItemLevel = 84;
    internal const string BenchMessagePrefix = "CBLEG1|";
    internal const string BenchCommand = "/nm legendary";
    internal const ushort VitalGuardHash = 61001;
    internal const ushort AegisRenewalHash = 61005;
    /// <summary>Lucky Guard: Svalin's "Chance to Block is Lucky" (base_block_luck) on shields.</summary>
    internal const ushort LuckyGuardHash = 61174;
    internal const ushort ReturningVolleyHash = 61015;
    internal const ushort WandRicochetHash = 61016;
    internal const ushort BarrageBeaconHash = 61020;
    internal const ushort SovereignPresenceHash = 61018;
    // Retired: Arcane Discipline, merged into Sovereign Presence on December 18.
    internal const ushort LegacyArcaneDisciplineHash = 61019;
    internal const int SovereignPresenceAuraEffect = 50;
    internal const int SovereignPresenceReservationEfficiency = 24;
    internal const int BarrageBeaconHits = 8;

    // Weapon implicits (owner decision, December 18): one stock stat each, no custom mechanic.
    internal const ushort EndlessQuiverHash = 61031;
    internal const ushort WindborneHasteHash = 61037;
    internal const ushort BlightedArrowsHash = 61039;
    internal const ushort ArcaneBarrageHash = 61040;
    internal const ushort ArcingConduitHash = 61041;
    internal const ushort ElementalBreachHash = 61043;
    internal const ushort LongReachHash = 61045;
    internal const ushort FlurryHash = 61048;
    internal const ushort ExecutionerHash = 61050;
    internal const ushort TitansReachHash = 61055;
    internal const ushort EarthshakerHash = 61059;
    internal const ushort BrutalFortuneHash = 61062;
    internal const ushort ArchmagesFocusHash = 61065;
    internal const ushort QuickenedIncantationHash = 61068;
    // Second pass (owner request, December 18): stronger stock stats for the weapons other than bows.
    internal const ushort RelentlessOnslaughtHash = 61077;
    internal const ushort ArmourBreakerHash = 61089;
    internal const ushort CleavingFuryHash = 61090;
    internal const ushort StormOfBoltsHash = 61096;
    internal const ushort ElementalRuinHash = 61101;
    internal const ushort AscendantMasteryHash = 61105;
    internal const ushort CataclysmHash = 61108;
    internal const int CataclysmChance = 35;
    // Third pass for melee weapons (owner request, December 18).
    internal const ushort RampagingReachHash = 61112;
    internal const ushort SpiritStrikesHash = 61116;
    internal const int RampagingReachPerKill = 20;
    // The stock stat stops at 50; RampagingReach.cs adds the rest on the server, and the client tooltip shows the cap.
    internal const int RampagingReachCap = 300;
    internal const int SpiritStrikesTargets = 3;
    // The same effects on one- and two-handed weapons, and they stack when dual wielding (owner decision, December 18).
    // The one/two-handed split (61120, 61122) was reverted: those implicits are retired but still loaded.
    internal const ushort WindborneHasteOneHandHash = 61120;
    internal const ushort SpiritStrikesTwoHandHash = 61122;
    internal const int Haste = 25;
    internal const ushort EchoingArcanaHash = 61117;
    // Belts (owner request, December 22): the Headhunter, Mageblood and Bisco's Leash effects, with their stock stats.
    internal const ushort HeadhuntersTrophyHash = 61180;
    internal const ushort MagebloodsElixirsHash = 61201;
    internal const ushort BiscosFortuneHash = 61204;
    /// <summary>What the server applies: StolenMods.Seconds is a fixed 60 s; the stat only turns the effect on (its stock
    /// value 20000 is kept, and the item tooltip reads 60 seconds).</summary>
    internal const int HeadhunterSeconds = 60;
    const int HeadhunterStatValue = 20000;
    internal const int MagebloodFlasks = 4;
    internal const int BiscoRampageKills = 15;
    internal const int BiscoQuantity = 5;
    // Helmets (owner request, December 30): links cost nothing, so an aura or link support character can keep its links
    // in maps where nothing regenerates. A stock stat: link skills only cost mana per second while attached.
    internal const ushort EndlessBondHash = 61207;

    static readonly string[] OneHandMelee =
        ["Claw", "Dagger", "One Hand Sword", "Thrusting One Hand Sword", "One Hand Axe", "One Hand Mace"];
    static readonly string[] TwoHandMelee = ["Two Hand Sword", "Two Hand Axe", "Two Hand Mace", "Warstaff"];
    static readonly string[] Casters = ["Wand", "Staff", "Sceptre", "Rune Dagger"];

    // What the bench offers, shared by the server and the client: the bench state mask sets bit i for Offers[i].
    // At most 3 offers per item class (LegendaryBenchLayout.Rows).
    internal readonly record struct Offer(ushort Hash, string Name, string Description, string[] Classes);

    internal static readonly Offer[] Offers =
    [
        new(VitalGuardHash, "Vital Guard", $"Recover {ShieldRecoveryPercent}% of maximum Life when you Block", ["Shield"]),
        new(AegisRenewalHash, "Aegis Renewal", $"Recover {ShieldRecoveryPercent}% of maximum Energy Shield when you Block", ["Shield"]),
        new(LuckyGuardHash, "Lucky Guard", "Chance to Block is Lucky", ["Shield"]),
        new(SovereignPresenceHash, "Sovereign Presence",
            $"{SovereignPresenceAuraEffect}% increased Non-Curse Aura effect, " +
            $"{SovereignPresenceReservationEfficiency}% increased Mana Reservation Efficiency", ["Ring"]),
        new(EndlessQuiverHash, "Endless Quiver", "Skills fire 5 additional Projectiles", ["Bow"]),
        new(WindborneHasteHash, "Windborne Haste", $"{Haste}% increased Action Speed",
            ["Bow", .. Casters, .. OneHandMelee, .. TwoHandMelee]),
        new(BlightedArrowsHash, "Blighted Might", "Gain 50% of Physical Damage as Extra Chaos Damage", ["Bow"]),
        new(RampagingReachHash, "Rampaging Reach",
            $"{RampagingReachPerKill}% increased Area of Effect per Enemy killed recently, up to {RampagingReachCap}%", [.. OneHandMelee, .. TwoHandMelee]),
        new(SpiritStrikesHash, "Spirit Strikes",
            $"Non-Vaal Strike Skills target {SpiritStrikesTargets} additional nearby Enemies", [.. OneHandMelee, .. TwoHandMelee]),
        new(EchoingArcanaHash, "Echoing Arcana", "Spells Repeat an additional Time", Casters),
        new(CataclysmHash, "Cataclysm",
            $"Enemies you Kill have a {CataclysmChance}% chance to Explode for a quarter of their Life as Chaos", Casters),
        new(HeadhuntersTrophyHash, "Headhunter's Trophy",
            $"Kill a Rare monster to gain its Modifiers for {HeadhunterSeconds} seconds", ["Belt"]),
        new(MagebloodsElixirsHash, "Mageblood's Elixirs",
            $"Leftmost {MagebloodFlasks} Magic Utility Flasks always apply; they cannot be used", ["Belt"]),
        new(BiscosFortuneHash, "Bisco's Fortune",
            $"Rampage; 1% Item Rarity per {BiscoRampageKills} Rampage Kills; {BiscoQuantity}% Item Quantity", ["Belt"]),
        new(EndlessBondHash, "Endless Bond", "100% less Cost of Link Skills", ["Helmet"]),
    ];

    internal static bool IsCompatible(string? itemClass, ushort hash) =>
        itemClass is not null && System.Array.Exists(Offers, offer => offer.Hash == hash && System.Array.IndexOf(offer.Classes, itemClass) >= 0);

#if !CUSTOMBALANCE_CLIENT
    // Optional second and third stats follow the first in the mod row, in the same order as the client's Mods row.
    readonly record struct Imprint(string Id, string Name, ushort Hash, string Template, uint StatId, int Value,
        uint StatId2 = 0, int Value2 = 0, uint StatId3 = 0, int Value3 = 0)
    {
        (uint Stat, int Value)[] Pairs => new[] { (StatId, Value), (StatId2, Value2), (StatId3, Value3) }
            .Where(pair => pair.Item1 != 0).ToArray();
        internal ModCatalog.ModStat[] Stats => [.. Pairs.Select(pair => new ModCatalog.ModStat(pair.Stat, pair.Value, pair.Value))];
        internal int[] Values => [.. Pairs.Select(pair => pair.Value)];
    }

    // Every legendary implicit the server knows: the offered ones and the retired ones, kept so items that already
    // carry them still load and a new imprint replaces them. Templates are single-stat stock mods with the same stat,
    // matching the client datpatch rows.
    static readonly Imprint[] Implicits =
    [
        new("VitalGuard", "Vital Guard", VitalGuardHash, "SynthesisImplicitLifeOnBlock1_",
            Stat.RecoverPctOfMaximumLifeOnBlock, ShieldRecoveryPercent),
        new("AegisRenewal", "Aegis Renewal", AegisRenewalHash, "SynthesisImplicitEnergyShieldOnBlock1",
            Stat.EnergyShieldPctGainedOnBlock, ShieldRecoveryPercent),
        new("LuckyGuard", "Lucky Guard", LuckyGuardHash, "BlockIsLuckyUnique__1", Stat.BaseBlockLuck, 1),
        new("SovereignPresence", "Sovereign Presence", SovereignPresenceHash, "SynthesisImplicitSelfAuraEffect1_",
            Stat.NonCurseAuraEffectPlusPct, SovereignPresenceAuraEffect,
            Stat.BaseManaReservationEfficiencyPlusPct, SovereignPresenceReservationEfficiency),
        new("EndlessQuiver", "Endless Quiver", EndlessQuiverHash, "AdditionalProjectilesUnique__1__",
            Stat.NumberOfAdditionalProjectiles, 5),
        // action_speed_-% is negated in its text: -25 reads "25% increased Action Speed".
        new("WindborneHaste", "Windborne Haste", WindborneHasteHash, "TalismanEnchantActionSpeedReduction",
            Stat.ActionSpeedMinusPct, -Haste),
        // Retired (one/two-handed split reverted): still loaded for items that carry them.
        new("WindborneHasteOneHand", "Windborne Haste", WindborneHasteOneHandHash, "TalismanEnchantActionSpeedReduction",
            Stat.ActionSpeedMinusPct, -25),
        new("BlightedArrows", "Blighted Might", BlightedArrowsHash, "PhysicalDamageAddedAsChaosImplicitQuiver11New",
            Stat.PhysicalDamagePctToAddAsChaos, 50),
        // Retired from the bench on December 18 (melee third pass); still loaded for items that carry them.
        new("RelentlessOnslaught", "Relentless Onslaught", RelentlessOnslaughtHash, "SynthesisImplicitOnslaught1",
            Stat.BaseShouldHaveOnslaughtFromStat, 1),
        new("ArmourBreaker", "Armour Breaker", ArmourBreakerHash, "TalismanEnchantIgnoreEnemyArmour",
            Stat.HitsIgnoreEnemyMonsterPhysicalDamageReduction, 1),
        new("CleavingFury", "Cleaving Fury", CleavingFuryHash, "VillageMeleeSplash", Stat.MeleeSplash, 1),
        // The Slayer stat is the kill-based area the server computes (Slayer.AreaFromKills); stock caps it at 50.
        new("RampagingReach", "Rampaging Reach", RampagingReachHash, "AreaOfEffectPerEnemyKilledRecentlyUnique__1",
            Stat.SlayerAreaOfEffectPlusPctPerEnemyKilledRecentlyUpTo50Pct, RampagingReachPerKill),
        new("SpiritStrikes", "Spirit Strikes", SpiritStrikesHash, "StrikeSkillsAdditionalTargetInfluence1",
            Stat.MeleeAttackNumberOfSpiritStrikes, SpiritStrikesTargets),
        new("SpiritStrikesTwoHand", "Spirit Strikes", SpiritStrikesTwoHandHash, "StrikeSkillsAdditionalTargetInfluence1",
            Stat.MeleeAttackNumberOfSpiritStrikes, 5),
        new("StormOfBolts", "Storm of Bolts", StormOfBoltsHash, "AdditionalProjectilesUnique__1__",
            Stat.NumberOfAdditionalProjectiles, 4),
        new("ElementalRuin", "Elemental Ruin", ElementalRuinHash, "VillageReturningProjectiles",
            Stat.InflictAllExposureOnHit, 1),
        new("AscendantMastery", "Ascendant Mastery", AscendantMasteryHash, "TalismanEnchantGlobalSkillGemLevel",
            Stat.AllSkillGemLevelPlus, 1),
        // skill_repeat_count: the server's SpellRepeats adds it to every repeatable spell from the player's stats and sends
        // the total in the skill's spell_repeat_count; its stock text says "Skills", rewritten to "Spells" on the client.
        new("EchoingArcana", "Echoing Arcana", EchoingArcanaHash, "VillageReturningProjectiles", Stat.SkillRepeatCount, 1),
        new("Cataclysm", "Cataclysm", CataclysmHash, "ExplodeOnKillChaosUnique__1",
            Stat.ExplodeEnemiesFor25PctLifeAsChaosOnKillChancePct, CataclysmChance),
        // Belts: the server already runs these stock stats (StolenMods, Mageblood, Rampage) from any worn item.
        new("HeadhuntersTrophy", "Headhunter's Trophy", HeadhuntersTrophyHash, "GainRareMonsterModsOnKillUniqueBelt7_",
            Stat.GainRareMonsterModsOnKillMs, HeadhunterStatValue),
        new("MagebloodsElixirs", "Mageblood's Elixirs", MagebloodsElixirsHash, "MagicUtilityFlasksAlwaysApplyUnique__1",
            Stat.NumMagicUtilityFlasksAlwaysApply, MagebloodFlasks, Stat.MagicUtilityFlasksCannotBeUsed, 1,
            Stat.MagicUtilityFlasksCannotBeRemoved, 1),
        new("BiscosFortune", "Bisco's Fortune", BiscosFortuneHash, "SimulatedRampageDexInt6",
            Stat.PlayerGainRampageStacks, 1, Stat.ItemFoundRarityPlus1PctPerXRampageStacks, BiscoRampageKills,
            Stat.BaseItemFoundQuantityPlusPct, BiscoQuantity),
        new("EndlessBond", "Endless Bond", EndlessBondHash, "LinkSkillsCostLifeUnique__1", Stat.LinkSkillCostPlusPctFinal, -100),
        // Retired on December 18 (second pass, too weak for the price); kept so items that carry them still load.
        new("ArcaneBarrage", "Arcane Barrage", ArcaneBarrageHash, "AdditionalProjectilesUnique__1__",
            Stat.NumberOfAdditionalProjectiles, 2),
        new("ArcingConduit", "Arcing Conduit", ArcingConduitHash, "VillageReturningProjectiles",
            Stat.NumberOfAdditionalChainsForProjectiles, 2),
        new("ElementalBreach", "Elemental Breach", ElementalBreachHash, "SynthesisImplicitElementalPenetration1",
            Stat.ReduceEnemyElementalResistancePct, 10),
        // melee_range_+ counts tenths of a metre.
        new("LongReach", "Long Reach", LongReachHash, "SynthesisImplicitWeaponRange1", Stat.MeleeRangePlus, 2),
        new("Flurry", "Flurry", FlurryHash, "IncreasedAttackSpeedImplicitShield1", Stat.AttackSpeedPlusPct, 20),
        new("Executioner", "Executioner", ExecutionerHash, "CullingStrike", Stat.KillEnemyOnHitIfUnder10PctLife, 1),
        new("TitansReach", "Titan's Reach", TitansReachHash, "SynthesisImplicitWeaponRange1", Stat.MeleeRangePlus, 3),
        new("Earthshaker", "Earthshaker", EarthshakerHash, "AreaOfEffectImplicitMarakethTwoHandMace1",
            Stat.BaseSkillAreaOfEffectPlusPct, 40),
        new("BrutalFortune", "Brutal Fortune", BrutalFortuneHash, "DoubleDamageChanceImplicitMace1",
            Stat.ChanceToDealDoubleDamagePct, 15),
        new("ArchmagesFocus", "Archmage's Focus", ArchmagesFocusHash, "GlobalSpellGemsLevelUnique__1",
            Stat.SpellSkillGemLevelPlus, 2),
        new("QuickenedIncantation", "Quickened Incantation", QuickenedIncantationHash, "IncreasedCastSpeedImplicitMarakethWand1",
            Stat.BaseCastSpeedPlusPct, 20),
        // Retired (not offered): Returning Volley, Wand Ricochet, Barrage Beacon (its per-hit mechanic is removed;
        // the implicit stays inert) and Arcane Discipline.
        new("ReturningVolley", "Returning Volley", ReturningVolleyHash, "VillageReturningProjectiles",
            Stat.AttackProjectilesReturn, 1),
        new("WandRicochet", "Wand Ricochet", WandRicochetHash, "VillageReturningProjectiles",
            Stat.AttacksNumOfAdditionalChains, 1),
        new("BarrageBeacon", "Barrage Beacon", BarrageBeaconHash, "VillageReturningProjectiles",
            CustomStat("cb_barrage_beacon_hits", Stat.OldDoNotUseGlobalManaLeechFromPhysicalAttackDamagePctPerBlueSocketOnItem), BarrageBeaconHits),
        new("ArcaneDiscipline", "Arcane Discipline", LegacyArcaneDisciplineHash, "SynthesisImplicitManaReservationEfficiency1",
            Stat.BaseManaReservationEfficiencyPlusPct, 24),
    ];

    // A custom implicit's text comes from a dead stock stat that ClientExtender allocates for the mod's data patch
    // (allocateDeadStat). Its merged content-row map names the row when Waypoint built one; otherwise the mod's own
    // merge gives the first dead slot, the fallback here.
    static uint CustomStat(string key, uint fallback)
    {
        try
        {
            return ContentRowMap.Load()?.Find("Stats", key) is { } entry ? (uint)entry.RowIndex + 1 : fallback;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return fallback;
        }
    }

    // Legendary implicits are applied only at the crafting bench (the owner retired the Orb of Legendary Imprinting).
    internal static void Register(IModContext mod)
    {
        var catalog = Program.Items;
        if (Implicits.Any(implicitMod => catalog.Mods.ByHash(implicitMod.Hash) is not null))
            throw new InvalidOperationException("Legendary Crafting requires free modifier identifiers.");

        Client.OnCommand(mod.Manifest.Id, HandleBenchCommand);
        foreach (var implicitMod in Implicits)
            RegisterImplicit(mod, implicitMod);
        RampagingReach.Register(mod);
    }

    sealed class BenchPreview
    {
        internal Item? Item;
        internal uint Id;
        internal uint Revision;
    }

    static readonly ConditionalWeakTable<Player, BenchPreview> BenchPreviews = new();

    static async Task<bool> HandleBenchCommand(IClientChannel channel, string command)
    {
        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && words[0].Equals(Client.CommandPrefix, StringComparison.OrdinalIgnoreCase))
            words = words[1..];
        if (words.Length == 0 || !words[0].Equals("legendary", StringComparison.OrdinalIgnoreCase)) return false;

        var player = channel.Player;
        bool ui = words.Length >= 2 && words[1] is "state" or "commit";
        if (!player.BenchOpen || player.CraftingBenchObject == 0 || !Program.LeagueFor(player).Rules.CraftingBench)
        {
            if (ui) await channel.SendChat(BenchMessagePrefix + "0|0|0|0|0|4");
            else await channel.SendChat("Open the Crafting Bench to use Legendary Implicits.");
            return true;
        }

        var catalog = Game.ItemsFor(player);
        if (catalog.Find(CurrencyEffects.DivineOrb) is not { } divine) return true;
        var items = Game.ItemsOf(player);
        var stash = Game.PersonalStashOf(player);
        long Balance() => (long)items.Count(PlayerInventories.MainInventory, divine.Hash) + stash.CountOf(divine.Hash);

        const byte row = PlayerInventories.CraftingBench;
        var target = items.Items(row).SingleOrDefault();
        var preview = BenchPreviews.GetOrCreateValue(player);
        if (words is [_, "state"])
        {
            await ReplyState(0);
            return true;
        }

        if (words is [_, "balance"])
        {
            await channel.SendChat($"Legendary Implicits: {Balance()} / {BenchPrice} Divine Orbs available.");
            return true;
        }

        bool commit = words.Length == 5 && words[1] == "commit";
        bool manual = words.Length == 4 && words[1] == "apply";
        if ((!commit && !manual) || !uint.TryParse(words[2], out uint itemId) ||
            !ushort.TryParse(words[3], out ushort hash))
        {
            await Refuse(3, "Usage: /nm legendary apply <bench item ID> <implicit ID>");
            return true;
        }

        if (target is not null && target.Item.ItemLevel < MinimumItemLevel)
        {
            await Refuse(5, $"The item level is too low: Legendary Implicits need item level {MinimumItemLevel}.");
            return true;
        }

        if (target is null || target.Id != itemId || !Compatible(target.Item, hash) ||
            commit && (!uint.TryParse(words[4], out uint revision) || revision != preview.Revision ||
                !ReferenceEquals(target.Item, preview.Item) || target.Id != preview.Id))
        {
            await Refuse(3, "The bench item changed or the implicit is incompatible.");
            return true;
        }

        if (Balance() < BenchPrice)
        {
            await InsufficientFunds();
            return true;
        }

        var crafted = await Program.WorldOf(player).CraftInSlot(row, item =>
            player.BenchOpen && items.Items(row).SingleOrDefault()?.Id == itemId &&
            ReferenceEquals(item, target.Item) && Compatible(item, hash) && ApplyImprint(item, hash) is { } result
                ? new CraftResult(result, [(divine.Hash, BenchPrice)]) : null, "legendary implicit");
        if (crafted is not null)
        {
            await Game.RefreshBenchBalance(player);
            await Refuse(1, $"Legendary implicit applied for {BenchPrice} Divine Orbs.");
        }
        else if (Balance() < BenchPrice) await InsufficientFunds();
        else await Refuse(3, "Legendary craft refused. Check the item in the bench and the selected implicit.");
        return true;

        bool Compatible(Item item, ushort effect) =>
            item.Rarity is ItemRarity.Rare or ItemRarity.Unique && item.ItemLevel >= MinimumItemLevel &&
            // Corrupted, mirrored and split items are accepted: only the base must take modifiers.
            item.Components.Contains("Mods") && catalog.ByHash(item.TypeHash) is { Supported: true, Unmodifiable: false } type &&
            type.Components.Contains("Mods") && IsCompatible(type.Class, effect);

        Task Refuse(int code, string message) => ui ? ReplyState(code) : channel.SendChat(message);
        Task InsufficientFunds() => Refuse(2,
            $"Not enough Divine Orbs. You need {BenchPrice}; you have {Balance()} in your inventory and stash.");

        Task ReplyState(int code)
        {
            var current = items.Items(row).SingleOrDefault();
            uint currentId = current?.Id ?? 0;
            if (!ReferenceEquals(preview.Item, current?.Item) || preview.Id != currentId)
            {
                preview.Item = current?.Item;
                preview.Id = currentId;
                preview.Revision++;
            }

            int mask = 0;
            ushort existing = 0;
            if (code == 0 && current is not null && current.Item.ItemLevel < MinimumItemLevel) code = 5;
            if (current is not null)
            {
                for (int i = 0; i < Offers.Length; i++)
                    if (Compatible(current.Item, Offers[i].Hash)) mask |= 1 << i;
                existing = current.Item.Mods.FirstOrDefault(affix => affix.Section == ModSection.Implicit &&
                    Implicits.Any(implicitMod => implicitMod.Hash == affix.Hash))?.Hash ?? 0;
            }
            return channel.SendChat(FormattableString.Invariant(
                $"{BenchMessagePrefix}{Balance()}|{currentId}|{mask}|{existing}|{preview.Revision}|{code}"));
        }
    }

    static void RegisterImplicit(IModContext mod, Imprint implicitMod)
    {
        var template = Program.Items.Mods.ById(implicitMod.Template)
            ?? throw new InvalidOperationException($"Missing legendary implicit template: {implicitMod.Template}.");
        ModCatalog.RegisterOverlay(mod.Manifest.Id, template with
        {
            Row = -implicitMod.Hash,
            Id = "CustomBalance" + implicitMod.Id,
            Hash = implicitMod.Hash,
            Name = implicitMod.Name,
            Ranges = null,
            Stats = implicitMod.Stats,
            SpawnWeights = [],
            GenerationWeights = [],
        });
    }

    internal static Item? ApplyImprint(Item target, ushort hash)
    {
        var chosen = Array.Find(Implicits, mod => mod.Hash == hash);
        if (chosen.Hash == 0 || target.Mods.Any(affix => affix.Section == ModSection.Implicit && affix.Hash == hash))
            return null;
        return target with
        {
            Mods = [.. target.Mods.Where(affix => affix.Section != ModSection.Implicit ||
                !Implicits.Any(mod => mod.Hash == affix.Hash)),
                new ItemMod(ModSection.Implicit, hash, chosen.Values)],
        };
    }
#endif
}
