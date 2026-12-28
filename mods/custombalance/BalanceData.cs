static class BalanceData
{
#region Shared client and server data

    internal const string InstabilityScarabId = "Metadata/Items/Scarabs/ScarabBreachNew3";
    internal const int InstabilityBreaches = 10;
    /// <summary>Legion and Essence scarabs work like the Breach Scarab of Instability (owner, December 21): ten encounters
    /// each, up to two in the device, so a map can stack several big mechanics.</summary>
    internal const string LegionScarabId = "Metadata/Items/Scarabs/ScarabLegionNew1";
    internal const int LegionScarabEncounters = 10, LegionScarabLimit = 2;
    internal const string EssenceScarabId = "Metadata/Items/Scarabs/ScarabEssence1";
    internal const int EssenceScarabMonsters = 10, EssenceScarabLimit = 2;
    /// <summary>Modifiers each Scarab of Risk adds, and how many fit in the device (owner, December 20): 5 each, up to 2,
    /// so a first scarab makes the map a little harder before the full 10.</summary>
    internal const int RiskModifiersPerScarab = 5;
    internal const int RiskScarabLimit = 2;
    /// <summary>Scarabs of Wisps per map (owner, December 21: 1; the game allows 2), since one already brings 6,000 wisps.</summary>
    internal const int WispsScarabLimit = 1;
    internal const string RiskScarabId = "Metadata/Items/Scarabs/ScarabMapsNew2";
    internal const string WispsScarabId = "Metadata/Items/Scarabs/ScarabMisc8";
    /// <summary>Ambush Scarab of Potency also brings back the old Sextant mod (owner, December 22): strongbox guardians are
    /// Enraged, with 500% increased item quantity and 25% increased attack speed. Corruption stays with the Atlas passive
    /// Tamper-Proof. The device takes one Potency. Owner, December 23: a map without Potency paid about as much as with it, so
    /// it also gives the boxes 30% increased item quantity (with the Ambush Scarab's 75%, about 17% more items).</summary>
    internal const string PotencyScarabId = "Metadata/Items/Scarabs/ScarabStrongboxNew3";
    internal const int PotencyGuardianQuantity = 500, PotencyGuardianAttackSpeed = 25, PotencyBoxQuantity = 30;
    /// <summary>Wildwood Wisps of a stock Scarab of Wisps, for its tooltip.</summary>
    internal const int NativeWildwoodWisps = 2000;
    /// <summary>Wildwood Wisps the mod adds to each Scarab of Wisps (6,000 in all).</summary>
    internal const int ExtraWildwoodWisps = 4000;
    internal const int PenanceBrandIntervalMs = 750;
    internal const int PenanceBrandMoreDamagePerEnergy = 30;

#endregion

#if !CUSTOMBALANCE_CLIENT
#region Gems

    internal const string PenanceBrandEffectId = "PenanceBrandAltX";
    internal static readonly IReadOnlyDictionary<uint, int> PenanceBrandStats = new Dictionary<uint, int>
    {
        [8583] = PenanceBrandIntervalMs,
        [12055] = PenanceBrandMoreDamagePerEnergy,
        [12363] = PenanceBrandMoreDamagePerEnergy,
    };

#endregion

#region Scarabs

    /// <summary>Chisels on an Ambush map (<see cref="ChiselStrongboxes"/>): the most share of the boxes the favoured kinds
    /// reach at the most chisels, the boxes each chisel adds (Proliferation, the box chisel, far more) and the most boxes
    /// added: 50 Avarice and 50 Proliferation give 14 more boxes, 100 and 100 the most (20), 200 Avarice 4 (owner test
    /// December 22: at 0.15 a Proliferation, 50 and 50 only paid back their price).</summary>
    internal const double ChiselBoxMaxShare = 0.9, ChiselBoxesPerChisel = 0.02, ChiselBoxesPerProliferation = 0.25;
    internal const int ChiselBoxMaxExtra = 20;
    /// <summary>Every rare or unique map strongbox's stackable rewards (currency, cards, scarabs...) drop this many times their stack
    /// (December 22: a T16 Ambush map paid about 35 chaos, far under a Breach scarab).</summary>
    internal const double BoxStackFactor = 2;
    /// <summary>How much of a strongbox's gain (<see cref="BoxStackFactor"/> and the chisel growth) it gets by rarity (normal,
    /// magic, rare, unique). Owner, December 22: normal boxes keep their stock contents and magic ones gain less than rare
    /// ones; a corrupted box (Tamper-Proof) counts as its rarity, since corruption only corrupts the items it drops.</summary>
    internal static readonly double[] BoxRarityWeights = [0, 0.35, 1, 1];
    /// <summary>The share of its stackable rewards a strongbox keeps by rarity (normal, magic, rare, unique); a single
    /// Divine Orb stays with that chance. Owner, December 23: a normal box dropped Divine Orbs and rare boxes must really
    /// beat magic and normal ones, so filling a map with normal boxes does not pay.</summary>
    internal static readonly double[] BoxRarityKeep = [0.25, 0.5, 1, 1];
    /// <summary>The share of the map's More Currency (Arcanist's boxes) or divination card bonus (Diviner's boxes) a favoured
    /// box's stacks grow by, and the most full stacks one drop becomes (owner test December 22: at half the bonus, 50 Avarice
    /// and 50 Proliferation filled the 20 boxes but added only about their own price, 20 Divine Orbs).</summary>
    internal const double ChiselBoxContentShare = 1;
    /// <summary>The share of the map's divination card bonus a Diviner's box's cards grow by. December 23: a Dunes T16.5
    /// with 50 Divination and 50 Proliferation chisels (+2,496% More Divination Cards) paid 192 Divine Orbs, about 129 of
    /// them in its area cards (600 The Fortunate), mostly from 7 rare Diviner's boxes of 3,200-4,200 cards each, against
    /// 106 for 50 Avarice and 50 Proliferation. Cards are worth far more than an average currency unit, like scarabs.</summary>
    internal const double DivinerBoxContentShare = 0.3;
    /// <summary>The share of the map's More Scarabs bonus an Operative's box's scarabs grow by, like the currency and card
    /// boxes. It was 0.012 while the Scarab chisels gave about +2,100% More Scarabs (December 23: a rare box went from 60
    /// to 2,666 scarabs); with their factor cut to about +200% the whole bonus applied again, but a T16.5 with 50 Scarab and
    /// 50 Proliferation chisels then paid 234 Divine Orbs, 2,057 of its scarabs from 11 Operative's boxes, against 106 for
    /// 50 Avarice and 50 Proliferation: a scarab is worth about 25 times an average currency unit, so its boxes get a tenth.</summary>
    internal const double ScarabBoxContentShare = 0.1;
    internal const int ChiselBoxMaxStacks = 20;
    internal const int AnarchyExtraExiles = 15;
    internal const int NativeRiskModifiers = 2;
    internal const string RiskAffixPrefix = "risk-scarab:affix:";
    internal static readonly IReadOnlyList<(string Scarab, uint Stat, int Bonus)> ScarabFragmentBonuses =
    [
        ("ScarabStrongboxNew1", Stat.MapNumExtraStrongboxes, 1),
        ("ScarabStrongboxNew3", Stat.MapStrongboxMonstersItemQuantityPlusPct, PotencyGuardianQuantity),
        ("ScarabStrongboxNew3", Stat.MapStrongboxMonstersAttackSpeedPlusPct, PotencyGuardianAttackSpeed),
        ("ScarabStrongboxNew3", Stat.MapDisplayStrongboxMonstersAreEnraged, 1),
        ("ScarabStrongboxNew3", Stat.MapStrongboxItemQuantityPlusPct, PotencyBoxQuantity),
        ("ScarabTormentNew1", Stat.MapSpawnExtraTormentSpirits, 1),
        ("ScarabTormentNew1", Stat.MapTormentedSpiritReleaseChance, 25),
        ("ScarabAbyssNew2", Stat.MapAbyssMonsterSpawnAmountPlusPct, 75),
        ("ScarabTormentNew4", Stat.Map25PctChanceForRareMonstersToBePossessedUpToXTimes, 1),
        ("ScarabDivinationCardsNew2", Stat.MapDivinationCardDropChancePlusPct, 100),
        // December 25 (owner): Beyond paid mostly in rare Volatile Vaal Orbs. Its tainted currency comes from the faction
        // boss, which needed luck (8% a merged portal from the sixth pack): with the Beyond Scarab it comes at the sixth.
        ("ScarabBeyond1", Stat.MapBeyondBossSpawnChancePlusPct, BeyondScarabBossChance),
    ];
    /// <summary>Increased Beyond boss chance with the Beyond Scarab: 8% × 12.5 = 100% at the sixth pack.</summary>
    internal const int BeyondScarabBossChance = 1150;
    /// <summary>Factor on the cheap tainted currencies (see <see cref="MechanicItemFactors"/>).</summary>
    internal const double BeyondCheapTaintedFactor = 3;
    /// <summary>Combined mechanic scarabs (owner, December 21): a scarab may do several things, rarer the more it pays. The
    /// Harvest Scarab's grove always grows high tier crops (Cornucopia's old effect). The Harvest Scarab of Cornucopia
    /// is a whole Harvest in one slot: the grove, high tier crops and doubled Lifeforce. The Beyond Scarab of
    /// Resurgence opens Beyond itself, so it no longer needs the Beyond Scarab beside it.</summary>
    internal static readonly IReadOnlyList<(string Scarab, uint Stat, int Bonus)> CombinedScarabStats =
    [
        ("ScarabHarvest1", Stat.MapHarvestAlwaysHighTierSeeds, 1),
        ("ScarabHarvest3", Stat.MapHarvestLeague, 1),
        ("ScarabHarvest3", Stat.MapChanceForAreaPctToContainHarvest, 100),
        ("ScarabHarvest3", Stat.MapExtraContentWeighting, 1),
        ("ScarabHarvest3", Stat.MapHarvestDoubleLifeforceDropped, 1),
        ("ScarabBeyond4", Stat.MapBeyondRules, 1),
    ];
    /// <summary>Factors on Legion's own rewards (splinters, emblems) per Legion scarab on the map, multiplied together
    /// (December 27, test bot, Legion factor 0.45): one Legion Scarab paid about 4.4 Divine Orbs a map; a second one (twenty
    /// monoliths) 14.8, with Officers 8.3, with Eternal Conflict (every member breaks out again, each time with more
    /// rewards) 14.3, with Treasures 6.3. A second scarab slot pays about 2.5 Divine Orbs a map in the other mechanics, so
    /// the second Legion Scarab keeps half, Officers 0.8 and Eternal Conflict 0.1 (at 0.4 it paid 9.0 and at 0.2 still 8.7: its extra
    /// breakouts add about 5 Divine Orbs of ordinary loot that no factor touches). Checked: second Legion Scarab 10.2, Officers 7.6. The first Legion Scarab counts 1.</summary>
    internal static readonly IReadOnlyList<(string Scarab, double Factor)> LegionScarabFactors =
    [
        ("ScarabLegionNew1", 0.5),
        ("ScarabLegionNew2", 0.8),
        ("ScarabLegionNew5", 0.1),
    ];
    /// <summary>Factor per Atlas focus point (<see cref="MechanicFocus"/>, at most <see cref="MaxFocusPoints"/>) on a
    /// mechanic's own rewards, in <see cref="MechanicFocus.Mechanics"/> order (Harvest, Legion, Essence, Beyond). December
    /// 27, test bot: the Legion Atlas cluster (61 points, 13 focus points) made a Legion map pay 23.7 Divine Orbs, about five
    /// times alch and go, against 1.4-2.6 times for the other clusters (its passives add splinters, members and generals
    /// on top of the focus every cluster gets). The full cluster counts about 2.7 focus points (distinct Legion stats / 4),
    /// so 0.43 per point is about 0.1 there (0.853 still paid 17.5 Divine Orbs a map, 0.62 13.5: about 9.6 of the cluster's
    /// value is ordinary loot from its extra members that no factor touches). Checked at 0.43: 11.8 (×2.7).</summary>
    internal static readonly double[] MechanicAtlasDamping = [1, 0.43, 1, 1];
    internal const string LegionSetupFactorFlag = "custombalance:legion-setup-factor:";

    internal const int LegionEmblemChanceBonus = 30;
    internal const int LegionSplinterDuplicationBonus = 20;

    internal const double GlitteringQuantityFactor = 2;
    internal const double TitanicPackSizeDivisor = 5000.0;
    internal const double TitanicSpecialRewardQuantity = 0.5;
    internal const double BlightInvigorationTargetFactor = 1.625;
    internal const double BlightInvigorationNativeFactor = 1.5;
    internal const int NativeSulphiteQuantityStat = 5000;
    internal const double SulphiteQuantityFactor = 4;
    internal const double WardenQuantityFactor = 1.5;
    internal const double VoodooRarityFactor = 1.5;
    internal const double PrimalCurrencyFactor = 2;

#endregion

#region Map chisels

    /// <summary>Most reward bonus a kind of special chisel adds (percent).</summary>
    internal const int MaxRewardBonus = 30_000;
    /// <summary>Reward of the first chisel on a map (percent). December 28 (owner): 41.4 before; see <see cref="RewardSlope"/>.</summary>
    internal const double RewardFirstChisel = 26;
    /// <summary>How much each chisel already on the map lowers the next one's reward (percent). Owner, December 21: 0.03
    /// (was 0.0976), so the 101st to 200th chisels still pay for themselves instead of adding almost nothing. December 28:
    /// on the hardest maps of the mod (T16.5, 2 Risk + Wisps) bot maps paid about 38 Divine Orbs without chisels, 110 with
    /// 50 Avarice, 137 with 100, 239 with 150 and 387 with 200 (59 Divine Orbs of chisels and scarabs; values without the
    /// items above 200 chaos). Owner: the hardest maps must keep a large profit, 50-70% of what drops (drops about 2-3.3
    /// times the cost). With 26 and 0.06 the bonus at 50, 100, 150 and 200 chisels is 0.58, 0.52, 0.46 and 0.40 of before
    /// (expected about 80, 100, 130 and 160), and the 200th chisel still adds a little. Bot check: 50 chisels about 94, 100
    /// about 150, 150 about 106 (few maps, very spread); over every map before and after, drops follow the More Currency
    /// bonus, which points to about 160 at 200 chisels (200-chisel maps cannot be botted: their monsters stay dormant).</summary>
    internal const double RewardSlope = 0.06;

    /// <summary>The reward bonus from <paramref name="chisels"/> chisels of one kind (Avarice: More Currency, Procurement:
    /// rarity, Scarabs: more scarabs, Divination: more cards) on a map holding <paramref name="total"/> special chisels of
    /// every kind, before the map's affix difficulty (owner, December 20). Each chisel adds 26% − 0.06% × total, tapering
    /// off toward 200 (one kind only: +1,150% at 50, +2,000% at 100, +2,800% at 200). The map's difficulty already pays
    /// through quantity (<see cref="DifficultyQuantityPerPoint"/>), so the chisels only need to pay for themselves: on a
    /// 2 Risk + Wisps T16 dodging the hard affixes (share about 0.7), 100 chisels (185 Div) return about 234 Div against
    /// about 5.5 without chisels; a typical roll about 330, a T16.5 (share 2) about 850. Every kind shows the same
    /// percentage, and a mix pays as much per chisel as one kind.</summary>
    internal static int ChiselBonus(System.Numerics.BigInteger chisels, System.Numerics.BigInteger total)
    {
        double count = (double)System.Numerics.BigInteger.Min(chisels, MapChiselScaling.MaxChisels);
        double ladder = (double)System.Numerics.BigInteger.Min(total, MapChiselScaling.MaxChisels);
        return (int)System.Math.Min(MaxRewardBonus,
            System.Math.Round(count * System.Math.Max(0, RewardFirstChisel - RewardSlope * ladder)));
    }

    /// <summary>Least and most share of the chisel reward a map's affixes give (<c>ChiselDifficulty</c>).</summary>
    internal const double MinChiselDifficultyShare = 0.1, MaxChiselDifficultyShare = 2;
    /// <summary>How many of the reference map's affixes a Wisps scarab counts as in the chisel share: as many as one Risk
    /// scarab rolls (owner, December 27: Risk + Wisps is a step like two Risk).</summary>
    internal const int WispsChiselShareAffixes = RiskModifiersPerScarab;
    /// <summary>Power on the map's danger against the reference (owner, December 20): squared, so hard affixes earn much
    /// more than dodged ones at the same affix count, and T16.5 affixes more still, up to ×2 (owner, December 20).</summary>
    internal const double ChiselDifficultyPower = 2;

    /// <summary>The reference T16 map the chisel reward is measured against: a typical six-affix chaos roll (stat, stock
    /// value; its score is the median of simulated six-affix T16 rolls at every chisel count), scaled by the same chisels as
    /// the map. A map as hard as this one earns the full chisel reward.</summary>
    internal static readonly (uint Stat, int Value)[][] ReferenceMapAffixes =
    [
        [(Stat.MapMonstersLifePlusPct, 49)],
        [(Stat.MapMonstersCriticalStrikeChancePlusPct, 393)],
        [(Stat.MapPlayerHasLevelXElementalWeakness, 15)],
        [(Stat.MapSpawnTwoBosses, 1)],
        [(Stat.MapMonstersAvoidElementalAilmentsPct, 70)],
        [(Stat.MapPacksAreKitava, 1)],
    ];

    /// <summary>Increased pack size per chisel: +500% at 200 chisels (5% gave +1,000%, too many monsters for the server).</summary>
    internal const double PackSizePerChisel = 2.5;

#endregion

#region Map progression and item weights

    // LocalExile 0.8 world currency weights used as references for custom weighting curves.
    // The engine still supplies the available drop pool and applies its own level and league rules.
    internal static readonly IReadOnlyDictionary<string, double> NativeCurrencyWeights =
        new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Metadata/Items/Currency/CurrencyAddModToMagic"] = 240,
        ["Metadata/Items/Currency/CurrencyAddModToRare"] = 2.8,
        ["Metadata/Items/Currency/CurrencyArmourQuality"] = 220,
        ["Metadata/Items/Currency/CurrencyAtlasPassiveRefund"] = 4.5,
        ["Metadata/Items/Currency/CurrencyConvertToNormal"] = 22,
        ["Metadata/Items/Currency/CurrencyCorrupt"] = 18,
        ["Metadata/Items/Currency/CurrencyDuplicate"] = 0.001,
        ["Metadata/Items/Currency/CurrencyEnkindlingOrb"] = 4,
        ["Metadata/Items/Currency/CurrencyFlaskQuality"] = 9,
        ["Metadata/Items/Currency/CurrencyFractureRare"] = 0.06,
        ["Metadata/Items/Currency/CurrencyGemQuality"] = 7.5,
        ["Metadata/Items/Currency/CurrencyHinekorasLock"] = 0.005,
        ["Metadata/Items/Currency/CurrencyIdentification"] = 950,
        ["Metadata/Items/Currency/CurrencyInstillingOrb"] = 9,
        ["Metadata/Items/Currency/CurrencyMapQuality"] = 12,
        ["Metadata/Items/Currency/CurrencyModValues"] = 0.85,
        ["Metadata/Items/Currency/CurrencyPassiveRefund"] = 12,
        ["Metadata/Items/Currency/CurrencyPortal"] = 380,
        ["Metadata/Items/Currency/CurrencyRemoveMod"] = 0.42,
        ["Metadata/Items/Currency/CurrencyRerollDefences"] = 0.28,
        ["Metadata/Items/Currency/CurrencyRerollImplicit"] = 15,
        ["Metadata/Items/Currency/CurrencyRerollMagic"] = 320,
        ["Metadata/Items/Currency/CurrencyRerollRare"] = 42,
        ["Metadata/Items/Currency/CurrencyRerollSocketColours"] = 38,
        ["Metadata/Items/Currency/CurrencyRerollSocketLinks"] = 50,
        ["Metadata/Items/Currency/CurrencyRerollSocketNumbers"] = 140,
        ["Metadata/Items/Currency/CurrencyRerollUnique"] = 0.4,
        ["Metadata/Items/Currency/CurrencyUpgradeMagicToRare"] = 20,
        ["Metadata/Items/Currency/CurrencyUpgradeRandomly"] = 95,
        ["Metadata/Items/Currency/CurrencyUpgradeToMagic"] = 360,
        ["Metadata/Items/Currency/CurrencyUpgradeToRare"] = 80,
        ["Metadata/Items/Currency/CurrencyUpgradeToRareAndSetSockets"] = 14,
        ["Metadata/Items/Currency/CurrencyWeaponQuality"] = 180,
        ["Metadata/Items/DivinationCards/DivinationCardDeck"] = 0.45,
    };

    internal static double MoreCurrencyFactor(MapMods mods) =>
        Math.Max(0, 1 + ((double)mods.Get(Stat.MapCurrencyDropChancePlusPctFinalFromUberMod)
            + mods.Get(Stat.MapUnscaledCurrencyDropChancePlusPctFinalFromUberMod)) / 100)
        * Math.Max(0, 1 + mods.Get(Stat.MapCurrencyDropChancePlusPctFinalFromFaridunWish) / 100.0);

#endregion

#region Map and monster affix weights

    internal const double DefaultMapAffixWeight = 0.10;
    internal const double MaxMapDifficultyFactor = 1.65;
    internal const double MaxRiskDifficultyBonus = 1.0;
    internal const double RiskDifficultyHalfScore = 4;
    /// <summary>Monster item quantity each point of map difficulty adds (owner, December 20), linear so every affix and
    /// every Risk modifier counts: the map's own affixes and Risk's, scored at their stock values (weight plus magnitude,
    /// as <c>MapAffixDifficulty</c> scores them; the chisels' scaling pays through the chisel reward instead). A typical
    /// six-affix T16 scores about 8.3 (×3.1), with 2 Risk about 22 (×6.5). It adds no rarity (owner, December 21): rarity
    /// comes from the map's own affixes, the character and Procurement chisels. Encounter chests keep the saturating <see cref="MaxMapDifficultyFactor"/> factors.</summary>
    internal const double DifficultyQuantityPerPoint = 0.25;
    /// <summary>Power on a juiced map's loot factors for Breach monsters (<c>BreachMonsterLoot</c>, owner, December 23):
    /// 0.5, the square root, as league rewards already take the difficulty.</summary>
    internal const double BreachMonsterJuicePower = 0.5;
    /// <summary>Breach's alch-and-go share (owner, December 24: every mechanic within 10-20% per hour, Breach brought down
    /// to about 20 Divine Orbs an hour rather than the others up to its 30). Measured by the test bot, T16 Dunes, alch, one
    /// scarab, no Atlas passives: a Breach Scarab of Instability map paid about 4.0 Divine Orbs, 3.4 above a map without
    /// mechanic, in about 8 minutes of play. Breach monsters' item quantity and the map's Wombgifts both take this factor
    /// (about 2.7 Divine Orbs a map).</summary>
    internal const double BreachShare = 0.62;
    /// <summary>The difficulty quantity Breach monsters keep whole: a typical six-affix T16 (about 8.3 points, ×3.1), so
    /// an alch-and-go Breach map pays as before.</summary>
    internal const double BreachMonsterDifficultyFloor = 1 + DifficultyQuantityPerPoint * 8.3;
    /// <summary>League mechanic rewards follow the map's difficulty more slowly than its item quantity: the square root of
    /// the quantity factor, at most <see cref="MaxMechanicDifficultyFactor"/> (owner, December 21: two Risk scarabs scaled
    /// Beyond's tainted currency fourteen times, about 30 Divine Orbs a map). Two Risk scarabs now give about ×3.</summary>
    internal const double MaxMechanicDifficultyFactor = 3;
    internal static double MechanicDifficultyFactor(double points) =>
        System.Math.Min(MaxMechanicDifficultyFactor, System.Math.Sqrt(System.Math.Max(1, 1 + DifficultyQuantityPerPoint * points)));
    /// <summary>Factors on <see cref="ChiselBonus"/> per chisel kind (owner, December 21: every kind should return about the
    /// same per Divine Orb spent, and never more than a fair profit). <see cref="DifficultyQuantityPerPoint"/> went from 0.6
    /// to 0.25 because a 2 Risk + Wisps T16 without chisels paid about 21 Divine Orbs. First calibrated at Faustus's old
    /// live Standard prices, where 100 Avarice on such a map returned about 1.3 times their cost (2.8 times on a T16.5 with
    /// 2 Risk), and Divination the same on a map scried for its area cards (Cage, Cemetery, Vaal Pyramid). Then kept at the
    /// same returns at Allflame mid-league prices (Faustus now trades at them): Avarice costs 0.29 Divine Orb instead of
    /// 1.85 while the currency it multiplies is worth about 1.3 times more in Divine Orbs, Divination 0.28 instead of 0.1
    /// while cards are worth about half the earlier estimate; Scarabs follow Divination by price (52 chaos against 60).
    /// Procurement (20 chaos, about as much in Divine Orbs as before) is not scaled. Avarice went from 0.11 to 0.22 on
    /// December 23: 50 Avarice alone on a T16 with an Ambush Scarab, 2 Risk and Wisps paid about 9 Divine Orbs for 14.4
    /// (owner: on a T16 with little investment Avarice must at least pay for itself, and harder maps must pay more).
    /// Scarabs went from 0.57 to 0.055 the same day, once measured: 50 Scarab chisels gave about +2,100% More Scarabs, and
    /// every kill drops that many more scarabs (worth about 30 chaos each), so a T16 with 50 Scarab and 50 Proliferation
    /// chisels paid about 320 Divine Orbs, mostly from monsters. At 0.055 (about +200%) that map paid 82 Divine Orbs for
    /// 18.7 of chisels, against 64 for 20.9 with 50 Avarice and 50 Proliferation, so Scarabs went to 0.045 to bring both
    /// kinds closer per Divine Orb spent. Then chisels became T16.5 only (owner, December 23), where a 2 Risk map always
    /// reaches the top share: Avarice back to 0.11, which paid about what a Breach T16.5 does (76 against 81 Divine Orbs
    /// gross, December 22), and Scarabs halved with it to 0.022. Divination, first measured the same evening on a Dunes
    /// T16.5 (50 Divination and 50 Proliferation, +2,496% More Divination Cards), paid 82 Divine Orbs of area cards even with
    /// Diviner's boxes at three tenths of the bonus (201 in all, against 106 for the Avarice mix), so it went to 0.3.</summary>
    internal const double QuantityChiselScale = 0.11, DivinationChiselScale = 0.3, ScarabChiselScale = 0.022;
    /// <summary>The difficulty quantity factor from which Loot Cleanup runs (owner, December 20): a 2 Risk + Wisps T16
    /// (about ×14) dropped 10,000 items, mostly gear; about ×8 means at least one Risk scarab or very deadly affixes, so a
    /// plain six-affix T16 (about ×6) keeps all its drops.</summary>
    internal const double LootCleanupDifficultyFactor = 8;
    /// <summary>A lightly juiced map: this difficulty quantity factor (about any rare T16) or this More Currency factor.
    /// Junk divination cards (owner, December 21; also any divination card bonus), junk scarabs and plain gear (December 22:
    /// an alch-and-go Breach T16 left 250-960 gear pieces and 270-420 junk scarabs for the filter to hide) go from there.</summary>
    internal const double LightJuiceDifficultyFactor = 3;
    internal const double LightJuiceMoreCurrencyFactor = 2;
    /// <summary>The share of the stock chance kept for the rare "jackpot" drops (owner, December 22): world.db's GlobalRare
    /// rows (Valdo's Puzzle Box about 1 per 90 T16 maps, Voidborn Reliquary Key about 1 per 200) scale with item quantity,
    /// so a 2 Risk + Wisps T16 dropped 8-12 boxes. A lower weight keeps them a lucky drop on any map, early ones
    /// included, while juicier maps still find more.</summary>
    internal static readonly IReadOnlyDictionary<string, double> JackpotDropShares = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Metadata/Items/Currency/CurrencyValdoPuzzleBox"] = 0.1,
        ["Metadata/Items/MapFragments/VoidbornVaultKey"] = 0.1,
    };
    /// <summary>Factors on single scarab types' weights in the scarab pick (owner, December 21): a T16 with 2 Risk, Wisps
    /// and Breach dropped 22-42 Trarthan Scarabs of Surprising Alliances (174 chaos each) and 33-39 Harvest Scarabs of
    /// Doubling, more than the map's currency. A lower weight makes them rarer among scarabs; Scarab chisels, which add
    /// scarabs, still find more of them.</summary>
    /// <summary>Divination cards dropping far more often than they should, as factors on their drop weight (0: never drops).
    /// Treasures of the Vaal (owner, December 22): a card datamined in 3.16 and never added to the game (poewiki: drop
    /// disabled), yet the server's drop data gives it a weight (0.0032), so it made about 3% of all cards. Luck of the Vaal
    /// and The Devastator were never added either, and Blessing of God is drop disabled since 3.15 (owner, December 22).</summary>
    internal static readonly IReadOnlyDictionary<string, double> CardWeightFactors = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Metadata/Items/DivinationCards/DivinationCardTreasuresOfTheVaal"] = 0,
        ["Metadata/Items/DivinationCards/DivinationCardLuckOfTheVaal"] = 0,
        ["Metadata/Items/DivinationCards/DivinationCardTheDevastator"] = 0,
        ["Metadata/Items/DivinationCards/DivinationCardBlessingOfGod"] = 0,
    };
    internal static readonly IReadOnlyDictionary<string, double> ScarabWeightFactors = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Metadata/Items/Scarabs/ScarabMercenaries4"] = 0.2,
        ["Metadata/Items/Scarabs/ScarabHarvest2"] = 0.2,
        // Combined scarabs pay two to three mechanic scarabs' worth in one slot, so they drop about as rarely as the
        // game's 50 chaos scarabs, about 0.06% of scarab drops (owner, December 21: the more a scarab pays, the rarer).
        // Cornucopia (0.064%) is already there; Resurgence (0.6%) drops a tenth as often.
        ["Metadata/Items/Scarabs/ScarabBeyond4"] = 0.1,
        // Abyss Scarab of Descending always opens the Abyssal Depths (about 100 chaos: a Divine Orb two times in three, four
        // scarabs) for 1 chaos on the market, and dropped in 0.56% of scarabs: now about 0.08%, like the other ~100 chaos ones.
        ["Metadata/Items/Scarabs/ScarabAbyssNew3"] = 0.15,
        // With the Abyss Scarab's three pits and its monsters' larger drops, each crystal (+100% quantity for later Abyss
        // monsters) is worth far more: Crystals drops at 0.2 of its weight. The Bestiary Scarab's missions are all red beasts:
        // Herd's five more red beasts (about 85 chaos of crafts) and Duplicating's copies (about 175) are rarer too.
        ["Metadata/Items/Scarabs/ScarabAbyssNew4"] = 0.2,
        ["Metadata/Items/Scarabs/ScarabBeastsNew2"] = 0.15,
        ["Metadata/Items/Scarabs/ScarabBeastsNew3"] = 0.15,
    };
    /// <summary>League mechanic focus (owner, December 21): each of the mechanic's scarabs in the Map Device is a point,
    /// and every <see cref="AtlasStatsPerFocusPoint"/> Atlas stats that change it another; each point adds
    /// <see cref="FocusBonusPerPoint"/> plus <see cref="FocusBonusPerPointSquared"/> times its points to the mechanic's own
    /// rewards (×1.38 at 2 points, ×2.62 at 6, ×3.48 at 8), up to <see cref="MaxFocusPoints"/> points. The points also share
    /// the Maven's Chisels of Proliferation's bonus between the focused mechanics, and that bonus grows by
    /// <see cref="MixedChiselBonusPerMechanic"/> for each focused mechanic past the first (owner: a mix of both, one
    /// mechanic gives more of it, several give more in total).</summary>
    /// <summary>Factor on the Maven's Chisels of Proliferation's bonus (owner, December 21: every chisel kind should return
    /// about the same per Divine Orb spent). 100 on a T16 with two Risk and Beyond from the Atlas returned about 1.3 times
    /// their cost at Faustus's old prices (157 chaos, 0.2 Divine Orb). At Allflame mid-league prices a chisel costs 0.13
    /// Divine Orb while that map's Beyond rewards (with <see cref="MechanicRewardFactors"/>) are worth about 1.15 times
    /// more, so the factor went from 0.113 to 0.063 for the same return.</summary>
    internal const double ProliferationChiselScale = 0.063;
    /// <summary>Each focus mechanic's own reward multiplier, in <see cref="MechanicFocus.Mechanics"/> order (Harvest, Legion,
    /// Essence, Beyond). A mechanic scarab pays about what the ten breaches of a Breach Scarab of Instability pay in
    /// Wombgifts without Breach Atlas passives: about 36 Wombgifts, 180 chaos at Allflame mid-league exchange prices
    /// (poe.ninja, August 14 to September 4; owner, December 21: never end-of-league prices). At those prices a Legion
    /// encounter's splinters and emblems are worth about 1 chaos (emblems 1.3-10 chaos), an Imprisoned Monster's two
    /// essences about 1.5 chaos (Wailing to Shrieking, 0.4-2 chaos each), a high tier grove's Lifeforce about 50 chaos and a
    /// Beyond Scarab's demons about 81 chaos of tainted currency (Volatile Vaal Orbs at a tenth, see
    /// <see cref="MechanicItemFactors"/>). So Essence monsters drop 7 times the essences (6 before December 24, 12 before December 23: with the
    /// map's difficulty and the encounter quantity on top, one monster dropped about 50 of each essence, so ten were worth
    /// about twice a Breach Scarab), Harvest 4 times the Lifeforce (3.5 before December 24)
    /// and Beyond demons 4 times the tainted currency (2.2 before December 24; the test bot measured Harvest and Essence
    /// about 18 Divine Orbs an hour, Beyond 14, against the owner's 20). Legion's monsters drop 3 times the splinters
    /// and emblems (its chests and hoards drop on the ground, out of reach): about nine emblems' worth of splinters and two
    /// whole emblems a scarab. More would rain emblems (owner, December 21: not 40 emblems from worthless splinters); its
    /// many rare monsters already pay in ordinary loot. December 26: the test bot had often missed the Beyond boss
    /// (it killed only near itself while the demons came out of far portals); once it went to each pack portal the boss
    /// came in 9 maps of 11 and Beyond paid about 24 Divine Orbs an hour against about 18.5 for the others, so its factor
    /// went from 4 to 3. Essence then paid about 23.4 an hour (8 maps) against about 18.5, so its factor went from 7 to 5.5.
    /// December 27: the test bot had run only the first of the Legion Scarab's ten monoliths; with all ten a map paid
    /// about 16.4 Divine Orbs (3 maps, 84% of it splinters, all from monsters) for about 15 minutes of play (5 plus one a
    /// monolith), about 66 an hour against about 18.5, so Legion's factor went from 3 to 0.45.</summary>
    internal static readonly double[] MechanicRewardFactors = [4, 0.45, 5.5, 3];
    /// <summary>Extra power, per mechanic (Harvest, Legion, Essence, Beyond), on a map's difficulty quantity above a typical
    /// T16 (<see cref="BreachMonsterDifficultyFloor"/>), on top of <see cref="MechanicDifficultyFactor"/>. An alch-and-go
    /// map is unchanged. December 25: juiced (T16, scarab, Risk, Wisps) four Harvest maps paid about 7.6 Divine Orbs
    /// against 10-13 for Essence and Breach: Lifeforce took the difficulty only as its square root. December 26: six
    /// juiced Beyond maps paid about 6.7 Divine Orbs (73 an hour) against 92-102 an hour for the other mechanics. 2 Risk +
    /// Wisps is about 4 times a typical T16: at 0.75 the boss's tainted stacks tripled (one map paid 21 Tainted Divine
    /// Teardrops), at 0.3 six maps paid 7.1; at 0.5 six maps paid 8.6 (94 an hour).</summary>
    internal static readonly double[] MechanicJuicePowers = [0.75, 0, 0, 0.5];
    /// <summary>The same factors on a map that does not invest in the mechanic (no scarab, no Atlas passive for it). Owner,
    /// December 23: an essence found in a map without an Essence scarab dropped about 50 of each essence; a mechanic pays
    /// well only when invested in.</summary>
    internal static readonly double[] MechanicUninvestedFactors = [3.5, 3, 1, 2.2];
    /// <summary>Further factors on single mechanic rewards worth far more than the rest (owner, December 21: the more it
    /// pays, the rarer). A Volatile Vaal Orb (Beyond) sold for about 1,300 chaos at Allflame mid-league, six Divine Orbs:
    /// at its own weight it was most of Beyond's value (four in one test map, about 24 Divine Orbs). It stays a lucky drop.
    /// The four corrupted-only essences (Horror, Hysteria, Insanity, Delirium, about 18-23 chaos) skip the essences' own
    /// factor of 7 (6 before December 24; December 23: a T16.5 with Calcification, 2 Risk and Wisps, every monolith corrupted, dropped 191 Essences
    /// of Horror and 192 of Hysteria, 37 of its 149 Divine Orbs); focus, chisels and difficulty still scale them.</summary>
    internal static readonly IReadOnlyDictionary<string, double> MechanicItemFactors = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        // 0.055 since December 24: 0.1 at the old ×2.2 Beyond factor, kept as often with ×4 (0.1 × 2.2 / 4). Halved on
        // December 25 (owner): it was about three quarters of Beyond's value; the Beyond Scarab's boss now pays steadily.
        ["Metadata/Items/Currency/CurrencyHellscapeModValues"] = 0.0275,
        // December 25: the Beyond boss drops one stack of tainted currency, mostly the cheap kinds (1-10 chaos): two bot
        // maps with the boss paid about 0.6 Divine Orbs. Those come three times as many (six paid about 3.4 Divine Orbs, 37 an
        // hour, two maps), the Exalted Orb and the Divine
        // Teardrop stay as rare as they were, so Beyond pays steadily.
        ["Metadata/Items/Currency/CurrencyHellscapeRerollSocketColours"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeRerollSocketLinks"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeRerollSocketNumbers"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeRerollRare"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeUpgradeToUnique"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeArmourQuality"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyHellscapeWeaponQuality"] = BeyondCheapTaintedFactor,
        ["Metadata/Items/Currency/CurrencyEssenceHorror1"] = 1.0 / 7,
        ["Metadata/Items/Currency/CurrencyEssenceHysteria1"] = 1.0 / 7,
        ["Metadata/Items/Currency/CurrencyEssenceInsanity1"] = 1.0 / 7,
        ["Metadata/Items/Currency/CurrencyEssenceDelirium1"] = 1.0 / 7,
    };
    /// <summary>Most of one dropped stack of a jackpot mechanic reward, after every factor (owner, December 27): the Beyond
    /// boss's Tainted Divine Teardrop (about 936 chaos) and Tainted Exalted Orb (about 175 chaos) have no item factor, so
    /// the map's difficulty, focus and chisels multiplied their stack and a juiced map's boss dropped 10 to 20 of them.</summary>
    internal static readonly IReadOnlyDictionary<string, int> MechanicStackCaps = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["Metadata/Items/Currency/CurrencyHellscapeUpgradeModTier"] = 3,
        ["Metadata/Items/Currency/CurrencyHellscapeAddModToRare"] = 5,
    };
    internal const double FocusBonusPerPoint = 0.15, FocusBonusPerPointSquared = 0.02, AtlasStatsPerFocusPoint = 4,
        MaxFocusPoints = 8, MixedChiselBonusPerMechanic = 0.5;
    /// <summary>Area divination cards' weight in a map's card pick (owner, December 21). The server keeps only about a
    /// sixth of the card weight in a map's pool (it leaves out every card listed for some area), so a map's own cards
    /// dropped far too often: 52 The Fortunate in a juiced Dunes, an Apothecary every 3-4 Cage maps without any card
    /// investment. Without card investment they weigh <see cref="AreaCardBaseFactor"/>; the map's divination card bonus
    /// (Divination chisels, quality, scarabs, Atlas) raises it toward <see cref="AreaCardMaxFactor"/>, half way at
    /// <see cref="AreaCardHalfBonus"/>%, so card chisels pay back about 1.1-1.6x on a good card map (Cage, Vaal Pyramid)
    /// at 25-100 chisels, at 200 chaos a Divine. Owner, December 23: 0.02 made The Fortunate too rare in Dunes; 0.05 is
    /// about the real game's rate.</summary>
    internal const double AreaCardBaseFactor = 0.05, AreaCardMaxFactor = 0.4, AreaCardHalfBonus = 200;
    /// <summary>Drop-restricted cards the server's data lists for no area, so it drops them in every map: they drop only in
    /// these maps (as their area cards) and nowhere else in maps (owner, December 23: about 22 The Hive of Knowledge, 47
    /// chaos each, in every juiced map). Areas as the map's id without "MapWorlds".</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> RestrictedCards = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["The Hive of Knowledge"] = ["Maze", "VaalPyramid", "VaalTemple"],
    };
    /// <summary>Further factors on area cards worth far more than their weight suggests (owner, December 21): their maps
    /// (Tower and The Vinktar Square, Primordial Blocks and Relic Chambers) paid 3-4x the chisels' price.</summary>
    internal static readonly IReadOnlyDictionary<string, double> AreaCardExtraFactors = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Energy Sword"] = 1 / 3.0,
        ["Reflection of the Heart"] = 1 / 3.0,
    };
    internal static readonly MonsterAffixLoot.Bonus DefaultMonsterAffixBonus = new(0.15, 0.30);

    // Per-affix increases are additive within a monster.
    internal static readonly IReadOnlyDictionary<string, MonsterAffixLoot.Bonus> MonsterAffixes = new Dictionary<string, MonsterAffixLoot.Bonus>(StringComparer.Ordinal)
    {
        ["MonsterModAbberathTouched"] = new(0.256, 0.544),
        ["MonsterModAccuracyAndCritAura"] = new(0.136, 0.264),
        ["MonsterModAdditionalChain"] = new(0.172, 0.348),
        ["MonsterModAdditionalProjectiles"] = new(0.172, 0.348),
        ["MonsterModAlwaysCrit"] = new(0.196, 0.404),
        ["MonsterModApplyBleed"] = new(0.172, 0.348),
        ["MonsterModApplyBlind"] = new(0.136, 0.264),
        ["MonsterModApplyFreeze"] = new(0.172, 0.348),
        ["MonsterModApplyIgnite"] = new(0.172, 0.348),
        ["MonsterModApplyPoison"] = new(0.172, 0.348),
        ["MonsterModApplyRandomMark"] = new(0.172, 0.348),
        ["MonsterModApplyShock"] = new(0.172, 0.348),
        ["MonsterModApplyStun"] = new(0.172, 0.348),
        ["MonsterModArakaaliTouched"] = new(0.256, 0.544),
        ["MonsterModAreaOfEffect"] = new(0.172, 0.348),
        ["MonsterModAttackBlock"] = new(0.172, 0.348),
        ["MonsterModAttackCastMovementSpeed"] = new(0.166, 0.334),
        ["MonsterModBenevolentGuardian"] = new(0.220, 0.460),
        ["MonsterModBerserker"] = new(0.172, 0.348),
        ["MonsterModBrineKingTouched"] = new(0.256, 0.544),
        ["MonsterModBurningGroundOnDeath"] = new(0.172, 0.348),
        ["MonsterModBurningGroundOnDeathSanctum"] = new(0.172, 0.348),
        ["MonsterModBurningGroundTrail"] = new(0.172, 0.348),
        ["MonsterModCannotBeSlowed"] = new(0.172, 0.348),
        ["MonsterModCannotBeStunned"] = new(0.136, 0.264),
        ["MonsterModCannotLeech"] = new(0.172, 0.348),
        ["MonsterModChilledGroundOnDeath"] = new(0.172, 0.348),
        ["MonsterModChilledGroundTrail"] = new(0.172, 0.348),
        ["MonsterModConsecratedGround"] = new(0.172, 0.348),
        ["MonsterModCorruptedBlood"] = new(0.172, 0.348),
        ["MonsterModDamageLeechedAsLife"] = new(0.172, 0.348),
        ["MonsterModDamagePerMissingLife"] = new(0.172, 0.348),
        ["MonsterModDamageTypeCycling"] = new(0.172, 0.348),
        ["MonsterModDetonateCorpses"] = new(0.232, 0.488),
        ["MonsterModEnduranceChargeGain"] = new(0.136, 0.264),
        ["MonsterModEnergyShieldAura"] = new(0.172, 0.348),
        ["MonsterModEnergyShieldStunNova"] = new(0.220, 0.460),
        ["MonsterModExplodingCrystals"] = new(0.220, 0.460),
        ["MonsterModExtraChaosDamage"] = new(0.184, 0.376),
        ["MonsterModExtraColdDamage"] = new(0.172, 0.348),
        ["MonsterModExtraElementalDamage"] = new(0.172, 0.348),
        ["MonsterModExtraFireDamage"] = new(0.172, 0.348),
        ["MonsterModExtraLightningDamage"] = new(0.172, 0.348),
        ["MonsterModFasterStartOfEnergyShield"] = new(0.136, 0.264),
        ["MonsterModFinalGasp"] = new(0.220, 0.460),
        ["MonsterModFireMortar"] = new(0.220, 0.460),
        ["MonsterModFlameBeacon"] = new(0.172, 0.348),
        ["MonsterModFleeing"] = new(0.136, 0.264),
        ["MonsterModFrenzied"] = new(0.172, 0.348),
        ["MonsterModFrenzyChargeGain"] = new(0.136, 0.264),
        ["MonsterModFrostBeacon"] = new(0.220, 0.460),
        ["MonsterModGainCharges"] = new(0.136, 0.264),
        ["MonsterModGraspingVines"] = new(0.172, 0.348),
        ["MonsterModHealingAura"] = new(0.172, 0.348),
        ["MonsterModHeraldingMinionTotems"] = new(0.220, 0.460),
        ["MonsterModHexingEffigy"] = new(0.220, 0.460),
        ["MonsterModHexproof"] = new(0.136, 0.264),
        ["MonsterModHinderAura"] = new(0.172, 0.348),
        ["MonsterModIcePrison"] = new(0.208, 0.432),
        ["MonsterModIncreasedAccuracy"] = new(0.136, 0.264),
        ["MonsterModIncreasedCriticalStrikeChance"] = new(0.136, 0.264),
        ["MonsterModIncreasedEvasionRating"] = new(0.136, 0.264),
        ["MonsterModIncreasedLife"] = new(0.130, 0.250),
        ["MonsterModInfernoBolt"] = new(0.172, 0.348),
        ["MonsterModInnocenceTouched"] = new(0.256, 0.544),
        ["MonsterModKitavaTouched"] = new(0.256, 0.544),
        ["MonsterModLifeRegeneration"] = new(0.172, 0.348),
        ["MonsterModLightningBeacon"] = new(0.220, 0.460),
        ["MonsterModLightningMirage"] = new(0.208, 0.432),
        ["MonsterModLunarisTouched"] = new(0.256, 0.544),
        ["MonsterModMagmaBarrier"] = new(0.220, 0.460),
        ["MonsterModManaSiphonAura"] = new(0.250, 0.530),
        ["MonsterModMirrorImage"] = new(0.220, 0.460),
        ["MonsterModNoExtraDamageFromCrits"] = new(0.136, 0.264),
        ["MonsterModOverwhelmPDR"] = new(0.172, 0.348),
        ["MonsterModPhysicalDamageAura"] = new(0.172, 0.348),
        ["MonsterModPhysicalDamageReduction"] = new(0.172, 0.348),
        ["MonsterModPowerChargeGain"] = new(0.136, 0.264),
        ["MonsterModPreventRecoveryAura"] = new(0.262, 0.558),
        ["MonsterModProjectilesGainDamage"] = new(0.172, 0.348),
        ["MonsterModReflectHexes"] = new(0.172, 0.348),
        ["MonsterModReflectNonDamagingAilments"] = new(0.172, 0.348),
        ["MonsterModRemoveChargesOnHit"] = new(0.172, 0.348),
        ["MonsterModRemoveFlaskChargeAura"] = new(0.220, 0.460),
        ["MonsterModResistantToChaos"] = new(0.142, 0.278),
        ["MonsterModResistantToCold"] = new(0.130, 0.250),
        ["MonsterModResistantToFire"] = new(0.130, 0.250),
        ["MonsterModResistantToLightning"] = new(0.130, 0.250),
        ["MonsterModRevivesMinions"] = new(0.220, 0.460),
        ["MonsterModShakariTouched"] = new(0.256, 0.544),
        ["MonsterModShockedGroundOnDeath"] = new(0.172, 0.348),
        ["MonsterModShockedGroundTrail"] = new(0.172, 0.348),
        ["MonsterModShroudWalker"] = new(0.220, 0.460),
        ["MonsterModSkeletonZombieSummons"] = new(0.136, 0.264),
        ["MonsterModSnowBolt"] = new(0.172, 0.348),
        ["MonsterModSolarisTouched"] = new(0.256, 0.544),
        ["MonsterModSoulConduit"] = new(0.220, 0.460),
        ["MonsterModSoulEater"] = new(0.268, 0.572),
        ["MonsterModSpeedAura"] = new(0.172, 0.348),
        ["MonsterModSpellResistant"] = new(0.172, 0.348),
        ["MonsterModSpiritWalkers"] = new(0.172, 0.348),
        ["MonsterModStormHerald"] = new(0.220, 0.460),
        ["MonsterModStrongerMinions"] = new(0.136, 0.264),
        ["MonsterModSummonEffigy"] = new(0.220, 0.460),
        ["MonsterModTemporalAura"] = new(0.238, 0.502),
        ["MonsterModToxicVolatiles"] = new(0.214, 0.446),
        ["MonsterModToxicVolatilesSanctum"] = new(0.172, 0.348),
        ["MonsterModTreantHorde"] = new(0.220, 0.460),
        ["MonsterModTukohamaTouched"] = new(0.256, 0.544),
        ["MonsterModUnionOfSouls"] = new(0.220, 0.460),
        ["MonsterModVolatileFlameblood"] = new(0.220, 0.460),
    };

    // A negative reference scores reductions to player stats. A zero reference marks a binary effect.
    internal readonly record struct AffixDanger(double Weight, int Reference = 0, int Cap = 0)
    {
        public double Magnitude(int value)
        {
            double dangerValue = Reference < 0 ? -(double)value : value;
            if (Cap > 0) dangerValue = Math.Min(Cap, dangerValue);
            return Reference != 0 && dangerValue > 0 ? Weight * Math.Log2(1 + dangerValue / Math.Abs(Reference)) : 0;
        }
    }

    internal static readonly IReadOnlyDictionary<uint, AffixDanger> MapAffixes = new Dictionary<uint, AffixDanger>()
    {
        [Stat.MapMonstersLifePlusPct] = new(0.25, 100),
        [Stat.MapNumberOfRarePacksPlusPct] = new(0.60, 50),
        [Stat.MapRareMonsterFractureOnDeathChancePct] = new(0.40, 25, 100),
        [Stat.MapMonstersAdditionalElementalResistance] = new(0.35, 40),
        [Stat.MapMonstersAdditionalPhysicalDamageReduction] = new(0.35, 40),
        [Stat.MapMonstersAreHexproof] = new(0.45),
        [Stat.MapMonstersDamagePlusPct] = new(0.55, 50),
        [Stat.MapMonstersAttackSpeedPlusPct] = new(0.55, 50),
        [Stat.MapMonstersCastSpeedPlusPct] = new(0.55, 50),
        [Stat.MapMonstersCriticalStrikeMultiplierPlus] = new(0.65, 50),
        [Stat.MapMonstersBaseBlockPct] = new(0.65, 40),
        [Stat.MapMonstersAdditionalNumberOfProjecitles] = new(0.85, 2),
        [Stat.MapMonsterSkillsChainXAdditionalTimes] = new(0.90, 2),
        [Stat.MapMonstersMaimOnHitPctChance] = new(0.45, 50, 100),
        [Stat.MapMonstersAddPowerChargeOnHitPct] = new(0.55, 50, 100),
        [Stat.MapMonstersAddFrenzyChargeOnHitPct] = new(0.55, 50, 100),
        [Stat.MapMonstersAddEnduranceChargeOnHitPct] = new(0.40, 50, 100),
        [Stat.MapMonstersStealCharges] = new(0.70),
        [Stat.MapMonstersAlwaysIgnite] = new(0.50),
        [Stat.MapMonstersMovementSpeedCannotBeReducedBelowBase] = new(0.55),
        [Stat.MapMonstersCannotBeTaunted] = new(0.45),
        [Stat.MapPlayerCannotExpose] = new(0.45),
        [Stat.MapRareMonstersHaveNemesisMod] = new(0.80),
        [Stat.MapSpawnTwoBosses] = new(0.60),
        [Stat.MapBossIsPossessed] = new(0.70),
        [Stat.MapMonstersPctPhysicalDamageToAddAsFire] = new(0.65, 80),
        [Stat.MapMonstersPctPhysicalDamageToAddAsCold] = new(0.65, 80),
        [Stat.MapMonstersPctPhysicalDamageToAddAsLightning] = new(0.65, 80),
        [Stat.MapMonstersPctPhysicalDamageToAddAsChaos] = new(0.85, 80),
        [Stat.MapMonstersPenetrateElementalResistancesPct] = new(0.90, 40),
        [Stat.MapMonstersAvoidAilmentsPct] = new(0.90, 40),
        [Stat.MapAdditionalPlayerMaximumResistancesPct] = new(1.10, -10),
        [Stat.MapPlayerNoRegeneration] = new(1.15),
        [Stat.MapPlayersCannotLeech] = new(1.15),
        [Stat.MapPlayersCannotGainFlaskCharges] = new(1.20),
        [Stat.MapPlayersNoRegenerationIncludingEs] = new(1.15),
        [Stat.MapMonstersReflectPctPhysicalDamage] = new(1.30, 20),
        [Stat.MapMonstersReflectPctElementalDamage] = new(1.30, 20),
        [Stat.MapMonsterProjectileChainFromTerrainChancePct] = new(1.05, 50, 100),
        [Stat.MapMonsterMaximumPowerCharges] = new(0.55, 3),
        [Stat.MapMonsterMaximumFrenzyCharges] = new(0.65, 3),
        [Stat.MapMonsterMaximumEnduranceCharges] = new(0.60, 3),
        [Stat.MapMonsterChanceToGainEnduranceChargeWhenHitPct] = new(0.75, 50, 100),
        [Stat.MapMonstersAreaOfEffectPlusPct] = new(0.90, 50),
        [Stat.MapMonstersCriticalStrikeChancePlusPct] = new(0.80, 100),
        [Stat.MapMonstersPoisonOnHit] = new(0.70),
        [Stat.MapMonstersBasePoisonDurationPlusPct] = new(0.80, 50),
        [Stat.MapMonstersAllDamageCanPoison] = new(1.00),
        [Stat.MapMonstersMaximumLifePctToAddToMaximumEnergyShield] = new(1.10, 50),
        [Stat.MapMonstersSpellSuppressionChancePct] = new(1.05, 50, 100),
        [Stat.MapPlayerMaximumLeechRatePlusPct] = new(1.15, -50, 100),
        [Stat.MapRareMonstersPhysicalThornsForXDamage] = new(1.50, 1000),
        [Stat.MapRareMonstersElementalThornsForXDamage] = new(1.50, 1000),
        [Stat.MapPlayerHasLevelXVulnerability] = new(1.00, 10),
        [Stat.MapPlayerHasLevelXTemporalChains] = new(1.15, 10),
        [Stat.MapPlayerHasLevelXElementalWeakness] = new(1.00, 10),
        [Stat.MapPlayersSkillAreaOfEffectPlusPctFinal] = new(0.85, -50, 100),
        [Stat.MapMonstersBaseSelfCriticalStrikeMultiplierMinusPct] = new(0.90, 50, 100),
        [Stat.MapRareMonsterNumAdditionalModifiers] = new(1.30, 2),
        [Stat.MapUniqueMonstersHaveXShrineEffects] = new(1.10, 2),
        [Stat.MapMonsterAddXGraspingVinesOnHit] = new(1.35, 3),
        [Stat.MapRareMonsterVolatileOnDeathPct] = new(1.35, 50, 100),
        [Stat.MapMonstersPhysicalDamagePctToAddAsRandomElement] = new(0.90, 80),
        [Stat.MapMonstersMovementSpeedPlusPct] = new(0.75, 50),
        [Stat.MapUberSawbladesAmbush] = new(2.25),
        // Uber (T16.5 and Nightmare) affixes that had no score (December 23), weighted like the other uber affixes by how
        // much they threaten a build; the weak ground patches share the T16 grounds' stats and stay at the default weight.
        [Stat.MapSupporterUnionOfSouls] = new(1.50),
        [Stat.MapUberMapPlayerDamageCycle] = new(1.20),
        [Stat.MapPetrificiationStatueAmbush] = new(1.60),
        [Stat.MapAreaContainsXAdditionalClustersOfVolatileBarrels] = new(0.90, 35),
        [Stat.MapPlayersCannotGainPowerCharges] = new(1.20),
        [Stat.MapPlayersCannotGainFrenzyCharges] = new(1.20),
        [Stat.MapPlayersCannotGainEnduranceCharges] = new(1.20),
        [Stat.MapPlayerCannotBlock] = new(1.40),
        [Stat.MapPlayerCannotSuppressSpellDamage] = new(1.40),
        [Stat.MapMonsterCurseEffectOnSelfPlusPct] = new(0.80),
        [Stat.MapPlayerActionSpeedPlusPctPerRecentSkillUse] = new(1.20),
        [Stat.MapPlayerDeathMarkOnRareUniqueKillMs] = new(1.10),
        [Stat.MapRareUniqueMonstersRemovePctLifeManaEsOnHit] = new(1.60),
        [Stat.MapUberSirusMeteorAmbush] = new(1.80),
        [Stat.MapGroundOrionMeteor] = new(1.40),
        [Stat.MapNumberOfAdditionalTotemsAllowed] = new(0.40),
        [Stat.MapNumberOfAdditionalTrapsToThrow] = new(0.40),
        [Stat.MapNumberOfAdditionalMinesToPlace] = new(0.40),
        [Stat.MapMinionAttackSpeedPlusPct] = new(0.50),
        [Stat.MapMinionCastSpeedPlusPct] = new(0.50),
        [Stat.MapMinionMovementSpeedPlusPct] = new(0.50),
        [Stat.MapDamageRemovedFromPlayerLifeBeforeTotemLifePct] = new(0.40),
        [Stat.MapDamageTakenPlusPctPerNearbyAlly] = new(0.60),
        [Stat.MapMonstersCannotBeStunned] = new(0.70),
        [Stat.MapMonsterActionSpeedCannotBeReducedBelowBase] = new(1.05),
        [Stat.MapMonsterMovementSpeedCannotBeReducedBelowBase] = new(0.75),
        [Stat.MapPlayerCreateEnemyMeteorDaemonOnFlaskUsePctChance] = new(1.60, 50, 100),
        [Stat.MapPlayerGlobalDefencesPlusPct] = new(1.15, -50, 100),
        [Stat.MapUberDrowningOrbAmbush] = new(1.65),
        [Stat.MapMonstersAdditionalChaosResistance] = new(0.55, 40),
        [Stat.MapMonstersPctChanceToInflictStatusAilments] = new(1.10, 50, 100),
        [Stat.MapMonsterAllDamageCanIgniteFreezeShock] = new(1.20),
        [Stat.MapPlayerBuffTimePassedPlusPctOnlyBuffCategory] = new(1.30, 50),
        [Stat.MapMonsterElderNovaOnDeathPctChance] = new(1.45, 50, 100),
        [Stat.MapPacksHaveUberTentacleFiends] = new(2.10),
        [Stat.MapRareMonstersShaperTouched] = new(2.40),
        [Stat.MapUberMapAdditionalSynthesisBoss] = new(1.50),
        [Stat.MapMonsterDebuffTimePassedPlusPct] = new(0.95, 50),
        [Stat.MapExarchTraps] = new(1.55),
        [Stat.MapSupporterMavenFollower] = new(1.70),
        [Stat.MapPlayerBaseAuraSkillsAffectingAlliesAlsoAffectEnemies] = new(1.25),
        [Stat.MapRareMonstersHaveFinalGasp] = new(1.30),
        [Stat.MapContainsXLabyrinthHazards] = new(1.25, 3),
        [Stat.MapPlayerFlaskEffectPlusPctFinal] = new(1.20, -50, 100),
        [Stat.MapPlayerPeriodicallyAffectedByRandomMarks] = new(1.10),

        [Stat.MapMonstersWitheredOnHitFor2SecondsPctChance] = new(0.90, 50, 100),
        [Stat.MapPlayerLifeAndEsRecoverySpeedPlusPctFinal] = new(1.15, -50, 100),
        [Stat.MapPlayerHasLevelXEnfeeble] = new(0.80, 10),
        [Stat.MapBossDamagePlusPct] = new(0.75, 50),
        [Stat.MapBossAttackAndCastSpeedPlusPct] = new(0.75, 50),
        [Stat.MapBossMaximumLifePlusPct] = new(0.55, 100),
        [Stat.MapBossAreaOfEffectPlusPct] = new(0.70, 50),
        [Stat.MapMonstersCannotBeLeechedFrom] = new(1.15),
        [Stat.MapMonstersAvoidElementalAilmentsPct] = new(0.90, 40, 100),
        [Stat.MapPlayerChargesGainedPlusPct] = new(0.90, -50, 100),
        [Stat.MapMonstersCurseEffectOnSelfPlusPctFinal] = new(0.90, -50, 100),
        [Stat.MapMonstersAvoidPoisonBleedImpalePct] = new(0.90, 40, 100),
        [Stat.MapPlayersBlockChancePlusPct] = new(0.95, -50, 100),
        [Stat.MapPlayersArmourPlusPctFinal] = new(0.90, -50, 100),
        [Stat.MapPlayersSpellDamagePctSuppressed] = new(1.05, -50, 100),
        [Stat.MapMonstersAccuracyRatingPlusPct] = new(0.55, 100),
        [Stat.MapMonstersChanceToImpalePct] = new(0.80, 50, 100),
        [Stat.MapMonstersChanceToBlindOnHitPct] = new(0.75, 50, 100),
        [Stat.MapMonstersSpellsChanceToHinderOnHitPctChance] = new(0.85, 50, 100),
        [Stat.MapPlayerCooldownSpeedPlusPctFinal] = new(1.05, -50, 100),
        [Stat.MapPlayerNonCurseAuraEffectPlusPct] = new(1.05, -50, 100),
        [Stat.MapPlayerAccuracyRatingPlusPctFinal] = new(0.85, -50, 100),
    };

#endregion

#region Encounter rewards
    /// <summary>Map stats every map opens with, for league encounters that do not pay in kills
    /// (<see cref="LeagueEncounterRewards"/>): Ritual tribute and a chance for Ultimatum to duplicate each banked reward.</summary>
    internal static readonly IReadOnlyList<(uint Stat, int Bonus)> EncounterMapStats =
    [
        // December 28: bot Ritual maps with the Atlas cluster: a favour page was worth 0.1-1.2 Divine Orbs in all, about
        // 2.9 chaos per 1,000 tribute, so Ritual paid about a tenth of a Divine Orb from 10,000 tribute (+250% then):
        // tribute +2000%, twice the offers and three more rerolls. Bot check (cluster, buying the best offers per tribute,
        // rerolling): about 2.4-4 Divine Orbs bought a map, ~4.9 a map in all without the rare card jackpots, like the
        // other clusters' ~4.5-5. The tribute bonus is large because the favour shop pays only ~6 chaos per 1,000 tribute.
        (Stat.MapRitualTributePlusPct, 2000),
        (Stat.MapRitualRewardCountPlusPct, RitualRewardCountBonus),
        (Stat.MapRitualAdditionalRewardRerolls, RitualAdditionalRerolls),
        (Stat.MapUltimatumRewardDuplicatedChancePct, 100),
        // December 25 (owner): Ultimatum's own rewards were mostly gear, gems and maps worth nothing; these categories
        // are rolled four times as often. Unique items and Inscribed Ultimatums keep their weight.
        (Stat.MapUltimatumRewardCurrencyItemsChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardCatalystChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardDivinationCardsChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardFragmentsChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardBreachChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardLegionChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardEssenceChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardDeliriumChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardFossilsChancePlusPct, UltimatumValuableCategoryBonus),
        (Stat.MapUltimatumRewardBlightChancePlusPct, UltimatumValuableCategoryBonus),
    ];
    /// <summary>Extra chance, in percent, of the Ultimatum reward categories that pay in currency-like stacks.</summary>
    internal const int UltimatumValuableCategoryBonus = 300;
    /// <summary>Extra Ritual favours on a page, in percent, and extra rerolls of the page (<see cref="EncounterMapStats"/>).
    /// December 28: bot Ritual maps with the Atlas cluster bought 0.03-0.9 Divine Orbs of favours with about 10,000
    /// tribute; the server's favour prices are its own model and a mod cannot change the offers, so Ritual pays through
    /// more offers, more pages and more tribute.</summary>
    internal const int RitualRewardCountBonus = 100;
    internal const int RitualAdditionalRerolls = 3;
    /// <summary>Blight chests drop this many times their stackable rewards (<see cref="LeagueEncounterRewards"/>).</summary>
    internal const double BlightChestStackFactor = 24;
    /// <summary>Power on a juiced map's difficulty quantity above a typical T16 (<see cref="BreachMonsterDifficultyFloor"/>)
    /// that Blight chest stacks also take, as monster league rewards do (<see cref="MechanicJuicePowers"/>); an alch-and-go
    /// map is unchanged. December 28: juiced (T16, Blight Scarab, Risk, Wisps) three bot maps paid about 10.5 Divine Orbs,
    /// about 70 an hour with Blight's nine minutes, against about 100-125 for the other mechanics: the chests paid the same
    /// on a juiced map as on an alch-and-go one. At power 1 three maps paid about 10.9 (lost in the noise); at 1.5 five maps
    /// paid 20.5, 14.4, 7.8, 18.2 and 17.2 (about 15.6, some 100 an hour).</summary>
    internal const double BlightChestJuicePower = 1.5;
    /// <summary>Scarab stacks from Blight chests grow by this instead (December 25 evening: at ×24 scarabs were 2.5 of the
    /// 4.3 Divine Orbs of a bot Blight map and one stack of a 53c scarab paid 7 Divine Orbs; Blight ran 28.7 an hour over
    /// 7 maps against about 19.5 for the others).</summary>
    internal const double BlightScarabStackFactor = 10;
    /// <summary>Chance that a Blight gear chest (armour, weapons, trinkets, gems, maps, generic) drops the loot of one of
    /// <see cref="BlightSwapLanes"/> instead (December 25: bot Blight maps paid almost only gear).</summary>
    internal const double BlightGearChestSwapChance = 0.6;
    /// <summary>The lanes a swapped gear chest rolls, by the game's own lane weights.</summary>
    internal static readonly IReadOnlyList<(string Lane, int Weight)> BlightSwapLanes =
    [
        ("Currency", 14), ("Blight", 10), ("DivinationCards", 6), ("Essences", 6),
        ("Scarabs", 5), ("Fossils", 5), ("Fragments", 5), ("Breach", 4),
    ];
    /// <summary>With an Ambush Scarab (once per map): more of the boxes rare, with more items. The box kinds stay the game's
    /// own (owner, December 23: Arcanist's and Diviner's boxes must come from investment, the Atlas passives or the chisels,
    /// not from the scarab alone; the earlier +900% Diviner, +400% Arcanist, +300% Cartographer and rare-box weighting x25
    /// made about 87% of the boxes specific kinds). No duplication: the Atlas passives Backup Cache, Vault of Mysteries
    /// and Concealed Logistics do that, so the tree stays worth taking (owner, December 22). Not with Containment, whose
    /// twenty boxes would pay several times a Breach scarab (entries marked true would apply with it).</summary>
    internal static readonly IReadOnlyList<(uint Stat, int Bonus, bool WithContainment)> AmbushScarabStats =
    [
        (Stat.MapStrongboxesChanceToBeRarePlusPct, 100, false),
        // December 25: with the paying box kinds below, six bot maps at +250% paid about 2.3 Divine Orbs (25 an hour).
        // December 26: at +190% seven maps paid about 1.35 Divine Orbs (14.7 an hour against about 18.5).
        (Stat.MapStrongboxItemQuantityPlusPct, 210, false),
        // December 25: five bot maps at +250% box quantity alone paid about 0.9 Divine Orbs (10 an hour against 20).
        (Stat.MapStrongboxMonstersItemQuantityPlusPct, 300, false),
        // December 25 (owner): alch-and-go boxes were almost all plain gear boxes. A light push toward the paying kinds,
        // about a quarter of the boxes (5% before); the Atlas passives add on top and stay the way to the most.
        (Stat.MapStrongboxesPlusPctChanceToBeArcanist, 300, false),
        (Stat.MapStrongboxesPlusPctChanceToBeCartographers, 300, false),
        (Stat.MapStrongboxesPlusPctChanceToBeDiviners, 300, false),
        (Stat.MapStrongboxesChanceToBeOperativesPct, 10, false),
    ];
    /// <summary>Abyss Scarab, once per map: 2 more Abysses, every arm magic, 4 more rares in each Abyss's wave and no Abyssal
    /// Depths. n scarabs give the game's 2n-1 Abysses plus these 2: 3, 5, 7, 9, 11 (owner, December 22: one or two scarabs
    /// must be enough, more still comes from investment), plus the Atlas passives' extra pit chances. Only 4 rares, not
    /// more: each rare costs the server a stat rebuild, and 12 made the map freeze (owner's test, December 22, 16:50).</summary>
    internal const int AbyssExtraPits = 2;
    internal static readonly IReadOnlyList<(uint Stat, int Bonus)> AbyssScarabStats =
    [
        (Stat.MapAbyssNumAdditionalRareMonsters, 4),
        (Stat.MapAbyssPctChancePathSpawnsAtLeastMagicMonsters, 100),
        (Stat.MapAbyssDepthsChancePlusPct, -100),
    ];
    /// <summary>Abyss monsters' item quantity, gear kept as it was. At 10 a T16 alch map with one Abyss Scarab paid about
    /// 6.9 Divine Orbs (2 measured runs, December 24), about twice a Breach Scarab of Instability map (about 3.8) for less
    /// time. At 4.5 three maps paid 1.1-3.1 (about 1.9, 16 an hour against the owner's 20); at 5.5 five maps paid about
    /// 1.6 (14 an hour, 18 with small jackpots); at 6.5 eight maps paid about 1.85 (16 an hour), at 7.5 seven paid 1.91: each Abyss Scarab map has about 75 magic and
    /// 13 rare Abyss monsters, so one more step adds only about 0.06; 9 aims at about 2.3 (20 an hour).
    /// December 25: at 9 six maps averaged 24.6 an hour (median 21.4), 40% above Harvest's 17.5 (owner: within 10-20%);
    /// 8 aims at about 21.</summary>
    internal const double AbyssMonsterQuantity = 8;
    /// <summary>Item quantity on the Delirium mirror's own monsters (the LeagueAffliction ones), with the same amount of gear,
    /// and the Abyss monsters' juice rules. The mirror's reward items do not go through a mod hook on this server.
    /// December 26: four bot Delirium maps (alch and go) paid about 1.0 Divine Orb each, about 10 an hour against about 18.5
    /// for the other mechanics, the value spread thin over scarabs, cards and splinters; 4 aims at about 1.85.</summary>
    internal const double DeliriumMonsterQuantity = 4;
    /// <summary>The share of a map's loot kept below T16 (<see cref="TierRewards"/>): T1 keeps
    /// <see cref="TierRewardFloor"/>, rising evenly to all of it at T16 (T5 0.56, T9 0.72, T10 0.76). December 27:
    /// a T5 Dunes with one mechanic scarab paid about what a T16 does (Essence 23.9, Ambush 20.2, Blight 17.9 Divine Orbs
    /// an hour; no scarab 4.9 against 5.3 at T16); owner: lower tiers must pay less than T16. With a 0.3 floor, three bot
    /// passes per tier paid about 0.35 of T16 at T5 and 0.6 at T10, below the nominal 0.49 and 0.72, so the floor is 0.4.
    /// Searing Exarch altars on a T9 Jungle Valley (about 10.5 an hour) stay above alch and go on a T16 (5.3).</summary>
    /// <summary>More monster item quantity on a 100% delirious map, scaled by the map's delirious percentage
    /// (<see cref="DeliriousMaps"/>, temporary). It pays back the time the fog difficulty costs: assumed +50% map time at
    /// 100% (monsters take 80-96% less damage). Without the difficulty 5 Delirium Orbs paid about +22% on a juiced map,
    /// so +35% keeps an orb map near ×1.1 the plain juiced map per hour. December 28: on the hardest maps (T16.5, 2 Risk +
    /// Wisps, 150 Avarice) 5 Fine Delirium Orbs multiplied every drop by about 2.7 (the installed server pays delirious
    /// maps itself, about ×2 on top of the mod), far past the fog's time; owner: orbs should give about ×1.5 a map, the
    /// same an hour. A negative value lowers the map's own monsters' quantity. At −40% orbs maps paid 160 / 136 / 171
    /// against 156 / 136 / 106 without orbs (×1.17), so −25% (about ×1.5).</summary>
    internal const int DeliriousMapQuantityBonusPct = -25;

    internal const double TierRewardFloor = 0.4;
    internal static double TierRewardFactor(int tier) =>
        tier <= 0 || tier >= 16 ? 1 : TierRewardFloor + (1 - TierRewardFloor) * (tier - 1) / 15.0;
    /// <summary>Power on a juiced map's difficulty quantity above a typical T16 (<see cref="BreachMonsterDifficultyFloor"/>)
    /// and on its More Currency, More Scarabs and More Divination Cards for Abyss monsters, as for Breach monsters
    /// (<see cref="BreachMonsterJuicePower"/>). December 25: juiced (T16, Abyss Scarab, Risk, Wisps) four Abyss maps paid
    /// about 18.7 Divine Orbs, Breach 13.4, Essence 10.1, Harvest 7.6 (owner: juiced at most about 1.2 times the others);
    /// 0.4 still paid about 16.2 (two maps), so 0.2, and <see cref="AbyssWispsShare"/>.
    internal const double AbyssMonsterJuicePower = 0.2;
    /// <summary>Abyss monsters' item quantity on a map with a Scarab of Wisps: its wisps empower many of the hundreds of
    /// Abyss monsters (more quantity and rarity on each), which the difficulty power does not see. December 28: at 0.85
    /// seven juiced (T16, Abyss Scarab, Risk, Wisps) bot maps paid about 16.7 Divine Orbs (about 143 an hour with Abyss's
    /// seven minutes) against about 115 for the other juiced mechanics, so 0.7 (expected about 13.8, 118 an hour). At 0.7
    /// one clean map paid 17.4 and eight maps that lost packet-log lines at least 7.7-23.5 (mean of the lower bounds 14.8).</summary>
    internal const double AbyssWispsShare = 0.7;
    /// <summary>Incursion Scarab: every room's monsters magic (Champions' 35% made certain) and 15% larger packs: about 190
    /// magic monsters a room, about 120 chaos for three rooms at area 83.</summary>
    internal static readonly IReadOnlyList<(uint Stat, int Bonus)> IncursionScarabStats =
    [
        (Stat.MapIncursionAllMonsterPacksMagicAndAllowRareChancePct, 100),
        (Stat.MapIncursionPackSizePlusPct, 15),
    ];

    internal const int EncounterRewardMinimumAreaLevel = 68;
    internal const double EncounterUpgradeChanceCap = 0.35;
    internal const double EncounterUpgradeChanceFactor = 0.20;
    internal const double EncounterPlayerRarityHalfScore = 400;
    internal const double EncounterPlayerQuantityShare = 0.15;
    internal const double EncounterMapDifficultyShare = 0.70;
    internal const double EncounterDifficultyQuantityShare = 0.30;
    internal const double EncounterMapRarityHalfScore = 300;
    internal const double EncounterMapRarityShare = 0.75;
    internal const double EncounterMapQuantityHalfScore = 250;
    internal const double EncounterMapQuantityShare = 0.45;
    internal const double EncounterExtraDropChanceCap = 0.65;
    internal const double EncounterCurrencyStackShare = 0.30;
    internal const double EncounterScarabStackShare = 0.45;
    internal const double EncounterCardStackShare = 0.35;
    internal const double EncounterCategoryHalfScore = 150;
    internal const double MinimumAltarFactor = 0.1;

    internal static readonly IReadOnlyDictionary<string, string> OilUpgrades = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Mushrune1"] = "Mushrune2",
        ["Mushrune2"] = "Mushrune3",
        ["Mushrune3"] = "Mushrune4",
        ["Mushrune4"] = "Mushrune5",
        ["Mushrune5"] = "Mushrune6",
        ["Mushrune6"] = "Mushrune6b",
        ["Mushrune6b"] = "Mushrune7",
        ["Mushrune7"] = "Mushrune8",
        ["Mushrune8"] = "Mushrune9",
        ["Mushrune9"] = "Mushrune10",
        ["Mushrune10"] = "Mushrune11",
        ["Mushrune11"] = "Mushrune12",
    };

    internal static readonly IReadOnlySet<string> EndgameRewardAreas = new HashSet<string>(StringComparer.Ordinal)
    {
        "HarvestLeagueBoss", "ChayulaLeague", "ChayulaLeagueTower", "ChayulaLeagueTowerBoss",
        "DeliriumLeague", "LegionTemple", "IncursionTemple", "SanctumFloor1", "SanctumFloor2",
        "SanctumFloor3", "SanctumFloor4", "Delve_Main",
    };

#endregion

#region Pantheon-touched spawns and conversion

    internal const int PantheonFirstMonsterLevel = 20;
    internal const double PantheonReferenceWeight = 400;
    internal const double PantheonCommonWeight = 80;
    internal const double PantheonCommonPreference = 0.45;
    internal const int PantheonLateBonusStart = 40;
    internal const double PantheonLateBonusSpan = 30.0;
    internal const int PantheonCommonStackMinExtra = 1;
    internal const int PantheonCommonStackMaxExtra = 2;
    internal const int PantheonWeightThresholdSlope = 15;
    internal const int PantheonWeightRampLevels = 12;
    internal const int ChaosPerDivine = 100;
    internal const double PantheonRareEquipmentChaos = 1;
    internal const double PantheonMagicEquipmentChaos = 0.25;
    internal const double PantheonNormalEquipmentChaos = 0.10;
    internal const double PantheonFallbackItemChaos = 0.25;

    internal static readonly CampaignPantheonLoot.RewardFloor PantheonBaselineReward =
        new(CurrencyEffects.ChaosOrb, PantheonFirstMonsterLevel, 25);
    internal static readonly (int Min, int Max, double Preference) PantheonUniqueRoll = (3, 5, 1.0);
    internal static readonly (int Min, int Max, double Preference) PantheonRareRoll = (2, 3, 0.85);
    internal static readonly (int Min, int Max, double Preference) PantheonMagicRoll = (1, 2, 0.45);
    internal static readonly (int Min, int Max, double Preference) PantheonNormalRoll = (1, 1, 0.0);

    internal static readonly IReadOnlySet<string> PantheonAffixes = new HashSet<string>(StringComparer.Ordinal)
    {
        "MonsterModLunarisTouched", "MonsterModSolarisTouched", "MonsterModArakaaliTouched",
        "MonsterModBrineKingTouched", "MonsterModTukohamaTouched", "MonsterModAbberathTouched",
        "MonsterModShakariTouched", "MonsterModInnocenceTouched", "MonsterModKitavaTouched",
    };

    // Covens softcore, poe.ninja stash economy, 2026-12-08.
    // Every quoted variant must be below one Divine and have at least five listings.
    static readonly HashSet<string> ConfirmedBelowOneDivine = new(Names.Select(UniqueCatalog.NameKey),
        StringComparer.OrdinalIgnoreCase);

    internal static bool IsInexpensive(string name) => ConfirmedBelowOneDivine.Contains(UniqueCatalog.NameKey(name)) || InexpensiveHighTiers.ContainsKey(UniqueCatalog.NameKey(name));

    // Keep an explicit list for the two rarest tiers. A tier change requires reviewing the entry.
    static readonly Dictionary<string, string> InexpensiveHighTiers = new Dictionary<string, string>
    {
        ["Bloodseeker"] = "T0",
        ["Varunastra"] = "T0",
        ["Abberath's Hooves"] = "T1",
        ["Arakaali's Fang"] = "T1",
        ["Eclipse Solaris"] = "T1",
        ["Garukhan's Flight"] = "T1",
        ["Gruthkul's Pelt"] = "T1",
        ["Kitava's Feast"] = "T1",
        ["Light of Lunaris"] = "T1",
        ["Malachai's Mark"] = "T1",
        ["Manastorm"] = "T1",
        ["Martyr of Innocence"] = "T1",
        ["Ralakesh's Impatience"] = "T1",
        ["Ryslatha's Coil"] = "T1",
        ["Shade of Solaris"] = "T1",
        ["Sin's Rebirth"] = "T1",
        ["Soul Ascension"] = "T1",
        ["The Brine Crown"] = "T1",
        ["Tidebreaker"] = "T1",
        ["Tukohama's Fortress"] = "T1",
        ["Wraithlord"] = "T1",
        ["Yoke of Suffering"] = "T1",
        ["Zerphi's Last Breath"] = "T1",
    }.ToDictionary(entry => UniqueCatalog.NameKey(entry.Key), entry => entry.Value, StringComparer.OrdinalIgnoreCase);

    internal static bool CanConvert(string name, string tier) => tier switch
    {
        "T0" or "T1" => InexpensiveHighTiers.GetValueOrDefault(UniqueCatalog.NameKey(name)) == tier,
        "T2" or "T3" or "T4" or "T5" => IsInexpensive(name),
        _ => false,
    };

    // Values are in Chaos before the kill multiplier. Use base ids so localization cannot affect conversion.
    static readonly Dictionary<string, double> CurrencyValues = new(StringComparer.Ordinal)
    {
        ["Metadata/Items/Currency/CurrencyIdentification"] = 0.10,
        ["Metadata/Items/Currency/CurrencyPortal"] = 0.10,
        [CurrencyEffects.OrbOfTransmutation] = 0.10,
        [CurrencyEffects.OrbOfAugmentation] = 0.10,
        [CurrencyEffects.OrbOfAlteration] = 0.10,
        [CurrencyEffects.ArmourersScrap] = 0.10,
        [CurrencyEffects.BlacksmithsWhetstone] = 0.10,
        [CurrencyEffects.GlassblowersBauble] = 0.10,
        [CurrencyEffects.ChromaticOrb] = 0.10,
        [CurrencyEffects.JewellersOrb] = 0.10,
        [CurrencyEffects.OrbOfChance] = 0.10,
        [CurrencyEffects.OrbOfAlchemy] = 0.10,
        [CurrencyEffects.OrbOfFusing] = 0.10,
        [CurrencyEffects.ChaosOrb] = 1,
        [CurrencyEffects.DivineOrb] = 10,
        [CurrencyEffects.MirrorOfKalandra] = 100,
    };

    internal static double BaseChaosForOtherItem(string id) => CurrencyValues.GetValueOrDefault(id, PantheonFallbackItemChaos);

    internal static int BaseChaosForTier(string? tier) => tier switch
    {
        "T5" => 10,
        "T4" => 20,
        "T3" => 40,
        "T2" => 80,
        "T1" => 160,
        "T0" => 320,
        _ => 0,
    };

    static string[] Names =>
    [
        "Abberath's Horn",
        "Abhorrent Interrogation",
        "Abyssus",
        "Actum",
        "Advancing Fortress",
        "Aegis Aurora",
        "Agnerod East",
        "Agnerod North",
        "Agnerod South",
        "Agnerod West",
        "Ahkeli's Mountain",
        "Ahkeli's Valley",
        "Ahn's Contempt",
        "Ahn's Heritage",
        "Ahn's Might",
        "Ahuana's Bite",
        "Akoya's Gaze",
        "Al Dhih",
        "Alberon's Warpath",
        "Algor Mortis",
        "Allelopathy",
        "Allure",
        "Alpha's Howl",
        "Amanamu's Gaze",
        "Ambu's Charge",
        "Anathema",
        "Ancestral Vision",
        "Ancient Skull",
        "Andvarius",
        "Annihilation's Approach",
        "Apep's Rage",
        "Apep's Slumber",
        "Apep's Supremacy",
        "Araku Tiki",
        "Architect's Hand",
        "Arn's Anguish",
        "Ascent From Flesh",
        "Asenath's Gentle Touch",
        "Asenath's Mark",
        "Ashcaller",
        "Ashes of the Stars",
        "Ashrend",
        "Asphyxia's Wrath",
        "Assailum",
        "Astral Projector",
        "Astramentis",
        "Atziri's Foible",
        "Atziri's Promise",
        "Atziri's Reflection",
        "Atziri's Reign",
        "Atziri's Rule",
        "Atziri's Step",
        "Augyre",
        "Aukuna's Will",
        "Aul's Uprising",
        "Aurseize",
        "Aurumvorax",
        "Auxium",
        "Axiom Perpetuum",
        "Azadi Crest",
        "Badge of the Brotherhood",
        "Balefire",
        "Bated Breath",
        "Beacon of Madness",
        "Bear's Girdle",
        "Beauty",
        "Belly of the Beast",
        "Belt of the Deceiver",
        "Beltimber Blade",
        "Berek's Grip",
        "Berek's Pass",
        "Berek's Respite",
        "Betrayal's Sting",
        "Binds of Bloody Vengeance",
        "Bisco's Leash",
        "Bitter Instinct",
        "Bitterbind Point",
        "Bitterdream",
        "Black Sun Crest",
        "Black Zenith",
        "Blackflame",
        "Blackgleam",
        "Blackheart",
        "Blasphemer's Grasp",
        "Blightwell",
        "Blood of Corruption",
        "Blood of the Karui",
        "Blood Price",
        "Bloodbond",
        "Bloodgrip",
        "Bloodnotch",
        "Bloodplay",
        "Bloodsoaked Medallion",
        "Bonemeld",
        "Bones of Ullr",
        "Bound By Destiny",
        "Bound Fate",
        "Brain Rattler",
        "Bramblejack",
        "Breath of the Council",
        "Breathstealer",
        "Brightbeak",
        "Brinerot Flag",
        "Brinerot Mark",
        "Brinerot Whalers",
        "Broken Faith",
        "Bronn's Lithe",
        "Brutal Restraint",
        "Brute Force Solution",
        "Brutus' Lead Sprinkler",
        "Cadigan's Authority",
        "Cadigan's Crown",
        "Calamitous Visions",
        "Call of the Brotherhood",
        "Call of the Void",
        "Callinellus Malleus",
        "Cameria's Avarice",
        "Cameria's Maul",
        "Cane of Unravelling",
        "Carcass Jack",
        "Careful Planning",
        "Carnage Heart",
        "Ceaseless Feast",
        "Ceinture of Benevolence",
        "Cerberus Limb",
        "Chain of Endurance",
        "Chains of Command",
        "Chains of Emancipation",
        "Chalice of Horrors",
        "Chernobog's Pillar",
        "Cherrubim's Maleficence",
        "Chill of Corruption",
        "Chin Sol",
        "Chitus' Apex",
        "Chober Chaber",
        "Choir of the Storm",
        "Circle of Ambition",
        "Circle of Anguish",
        "Circle of Fear",
        "Circle of Guilt",
        "Circle of Nostalgia",
        "Circle of Regret",
        "Clayshaper",
        "Cloak of Defiance",
        "Cloak of Flame",
        "Coiling Whisper",
        "Cold Iron Point",
        "Combat Focus",
        "Command of the Pit",
        "Coralito's Signature",
        "Corpse Rose",
        "Corpsewalker",
        "Coruscating Elixir",
        "Cospri's Malice",
        "Cospri's Will",
        "Coward's Chains",
        "Coward's Legacy",
        "Cowards' Wail",
        "Cowl of the Ceraunophile",
        "Craghead",
        "Craiceann's Chitin",
        "Craiceann's Pincers",
        "Craiceann's Tracks",
        "Crest of Desire",
        "Crest of Perandus",
        "Crown of Eyes",
        "Crown of the Inward Eye",
        "Crown of the Pale King",
        "Crown of Thorns",
        "Crystallised Omniscience",
        "Curio of Absorption",
        "Curio of Consumption",
        "Curio of Decay",
        "Curio of Potential",
        "Curiosity",
        "Curtain Call",
        "Cybil's Paw",
        "Cyclopean Coil",
        "Dance of the Offered",
        "Daresso's Courage",
        "Daresso's Defiance",
        "Daresso's Passion",
        "Daresso's Salute",
        "Darkness Enthroned",
        "Darkray Vectors",
        "Darkscorn",
        "Dawnbreaker",
        "Dawnstrider",
        "Dead Reckoning",
        "Death Rush",
        "Death's Hand",
        "Death's Harp",
        "Death's Oath",
        "Debeon's Dirge",
        "Deerstalker",
        "Deidbell",
        "Demon Stitcher",
        "Dendrobate",
        "Devoto's Devotion",
        "Divination Distillate",
        "Doedre's Damning",
        "Doedre's Elixir",
        "Doedre's Scorn",
        "Doedre's Skin",
        "Doedre's Tenure",
        "Doedre's Tongue",
        "Doomfletch",
        "Doomsower",
        "Doon Cuebiyari",
        "Doryani's Catalyst",
        "Doryani's Delusion",
        "Doryani's Fist",
        "Dreadarc",
        "Dreadmaidens' Sacrament",
        "Dream Fragments",
        "Dreamfeather",
        "Drillneck",
        "Dusktoe",
        "Dyadian Dawn",
        "Dyadus",
        "Dying Breath",
        "Earendel's Embrace",
        "Eber's Unification",
        "Echoes of Creation",
        "Edge of Madness",
        "Efficient Training",
        "Elegant Hubris",
        "Elevore",
        "Emberwake",
        "Emperor's Vigilance",
        "Empire's Grasp",
        "Energised Armour",
        "Energy From Within",
        "Entropic Devastation",
        "Esh's Mirror",
        "Esh's Visage",
        "Essence Worm",
        "Eternal Damnation",
        "Ewar's Mirage",
        "Extractor Mentis",
        "Eye of Chayula",
        "Eye of Innocence",
        "Eye of Malice",
        "Ezomyte Peak",
        "Facebreaker",
        "Fairgraves' Tricorne",
        "Faminebind",
        "Farrul's Bite",
        "Farrul's Chase",
        "Farrul's Fur",
        "Farrul's Pounce",
        "Fate of the Vaal",
        "Fated End",
        "Feastbind",
        "Femurs of the Saints",
        "Fencoil",
        "Fenumus' Spinnerets",
        "Fenumus' Toxins",
        "Fenumus' Weave",
        "Fertile Mind",
        "Fevered Mind",
        "Fidelitas' Spike",
        "Firesong",
        "Flamesight",
        "Flesh and Spirit",
        "Flesh-Eater",
        "Fleshcrafter",
        "Fluid Motion",
        "Font of Thunder",
        "Forbidden Flame",
        "Forbidden Flesh",
        "Forbidden Shako",
        "Forbidden Taste",
        "Foulborn Abyssus",
        "Foulborn Al Dhih",
        "Foulborn Alberon's Warpath",
        "Foulborn Alpha's Howl",
        "Foulborn Apep's Rage",
        "Foulborn Asenath's Gentle Touch",
        "Foulborn Asenath's Mark",
        "Foulborn Ashcaller",
        "Foulborn Astral Projector",
        "Foulborn Astramentis",
        "Foulborn Aurseize",
        "Foulborn Auxium",
        "Foulborn Belt of the Deceiver",
        "Foulborn Berek's Grip",
        "Foulborn Berek's Pass",
        "Foulborn Bronn's Lithe",
        "Foulborn Call of the Brotherhood",
        "Foulborn Chalice of Horrors",
        "Foulborn Cherrubim's Maleficence",
        "Foulborn Choir of the Storm",
        "Foulborn Cospri's Malice",
        "Foulborn Crown of the Pale King",
        "Foulborn Cybil's Paw",
        "Foulborn Darkray Vectors",
        "Foulborn Death Rush",
        "Foulborn Death's Hand",
        "Foulborn Devoto's Devotion",
        "Foulborn Doedre's Scorn",
        "Foulborn Doon Cuebiyari",
        "Foulborn Doryani's Fist",
        "Foulborn Dream Fragments",
        "Foulborn Drillneck",
        "Foulborn Dyadian Dawn",
        "Foulborn Edge of Madness",
        "Foulborn Esh's Mirror",
        "Foulborn Esh's Visage",
        "Foulborn Eye of Chayula",
        "Foulborn Facebreaker",
        "Foulborn Flesh and Spirit",
        "Foulborn Frostbreath",
        "Foulborn Gang's Momentum",
        "Foulborn Gifts from Above",
        "Foulborn Goldrim",
        "Foulborn Goldwyrm",
        "Foulborn Great Old One's Ward",
        "Foulborn Greed's Embrace",
        "Foulborn Heartbound Loop",
        "Foulborn Heatshiver",
        "Foulborn Hinekora's Sight",
        "Foulborn Intuitive Leap",
        "Foulborn Kalisa's Grace",
        "Foulborn Kaom's Roots",
        "Foulborn Kaom's Spirit",
        "Foulborn Khatal's Weeping",
        "Foulborn Kikazaru",
        "Foulborn Kiloava's Bluster",
        "Foulborn Kitava's Thirst",
        "Foulborn Kongming's Stratagem",
        "Foulborn Lightning Coil",
        "Foulborn Lioneye's Fall",
        "Foulborn Lioneye's Remorse",
        "Foulborn Lioneye's Vision",
        "Foulborn Maata's Teaching",
        "Foulborn Malachai's Loop",
        "Foulborn Maligaro's Restraint",
        "Foulborn Maligaro's Virtuosity",
        "Foulborn Maloney's Mechanism",
        "Foulborn Matua Tupuna",
        "Foulborn Meginord's Girdle",
        "Foulborn Meginord's Vise",
        "Foulborn Midnight Bargain",
        "Foulborn Mind of the Council",
        "Foulborn Ming's Heart",
        "Foulborn Mokou's Embrace",
        "Foulborn Moonbender's Wing",
        "Foulborn Null and Void",
        "Foulborn Piscator's Vigil",
        "Foulborn Prism Guardian",
        "Foulborn Pyre",
        "Foulborn Razor of the Seventh Sun",
        "Foulborn Rearguard",
        "Foulborn Rebuke of the Vaal",
        "Foulborn Repentance",
        "Foulborn Reverberation Rod",
        "Foulborn Rigwald's Command",
        "Foulborn Rigwald's Quills",
        "Foulborn Rigwald's Savagery",
        "Foulborn Rime Gaze",
        "Foulborn Rise of the Phoenix",
        "Foulborn Rive",
        "Foulborn Sadima's Touch",
        "Foulborn Saffell's Frame",
        "Foulborn Saresh's Darkness",
        "Foulborn Scold's Bridle",
        "Foulborn Severed in Sleep",
        "Foulborn Shadows and Dust",
        "Foulborn Singularity",
        "Foulborn Sire of Shards",
        "Foulborn Skyforth",
        "Foulborn Snakebite",
        "Foulborn Soul Mantle",
        "Foulborn Soul Strike",
        "Foulborn Soul Tether",
        "Foulborn Soulthirst",
        "Foulborn Starkonja's Head",
        "Foulborn Sunblast",
        "Foulborn The Anticipation",
        "Foulborn The Aylardex",
        "Foulborn The Baron",
        "Foulborn The Bringer of Rain",
        "Foulborn The Consuming Dark",
        "Foulborn The Dancing Dervish",
        "Foulborn The Embalmer",
        "Foulborn The Formless Flame",
        "Foulborn The Formless Inferno",
        "Foulborn The Green Dream",
        "Foulborn The Green Nightmare",
        "Foulborn The Halcyon",
        "Foulborn The Infinite Pursuit",
        "Foulborn The Magnate",
        "Foulborn The Pandemonius",
        "Foulborn The Poet's Pen",
        "Foulborn The Red Trail",
        "Foulborn The Surrender",
        "Foulborn Thief's Torment",
        "Foulborn Thunderfist",
        "Foulborn Timeclasp",
        "Foulborn Tulborn",
        "Foulborn Tulfall",
        "Foulborn Umbilicus Immortalis",
        "Foulborn United in Dream",
        "Foulborn Vaal Caress",
        "Foulborn Veil of the Night",
        "Foulborn Ventor's Gamble",
        "Foulborn Veruso's Battering Rams",
        "Foulborn Victario's Flight",
        "Foulborn Victario's Influence",
        "Foulborn Voice of the Storm",
        "Foulborn Voidbringer",
        "Foulborn Voll's Devotion",
        "Foulborn Voll's Vision",
        "Foulborn Warped Timepiece",
        "Foulborn Windscream",
        "Foulborn Wyrmsign",
        "Foulborn Xoph's Heart",
        "Foulborn Ylfeban's Trickery",
        "Fractal Thoughts",
        "Fragility",
        "Frostbreath",
        "Fury Valve",
        "Galesight",
        "Gamblesprint",
        "Gang's Momentum",
        "Geofri's Baptism",
        "Geofri's Crest",
        "Geofri's Sanctuary",
        "Ghostwrithe",
        "Giantsbane",
        "Gifts from Above",
        "Gloomfang",
        "Glorious Vanity",
        "Gluttony",
        "Goblinedge",
        "Goldrim",
        "Goldwyrm",
        "Gorebreaker",
        "Goredrill",
        "Gorgon's Gaze",
        "Grace of the Goddess",
        "Grasping Nightshade",
        "Grattus Signet",
        "Gravebind",
        "Graven's Secret",
        "Great Old One's Tentacles",
        "Great Old One's Ward",
        "Greed's Embrace",
        "Grelwood Shank",
        "Grip of the Council",
        "Haemophilia",
        "Hale Negator",
        "Hand of Heresy",
        "Hand of the Fervent",
        "Hand of the Lords",
        "Hand of Thought and Motion",
        "Hand of Wisdom and Action",
        "Hands of the High Templar",
        "Haunting Memories",
        "Healthy Mind",
        "Heartbound Loop",
        "Heartbreaker",
        "Heatshiver",
        "Hegemony's Era",
        "Heretic's Veil",
        "Hezmana's Bloodlust",
        "Hidden Potential",
        "Hiltless",
        "Hinekora's Sight",
        "Honourhome",
        "Howlcrack",
        "Hrimnor's Hymn",
        "Hrimnor's Resolve",
        "Hrimsorrow",
        "Hyaon's Fury",
        "Hyperboreus",
        "Hyrri's Bite",
        "Hyrri's Truth",
        "Icefang Orbit",
        "Icetomb",
        "Ichimonji",
        "Ikiaho's Promise",
        "Immortal Flesh",
        "Immutable Force",
        "Impossible Escape",
        "Impresence",
        "Incandescent Heart",
        "Indigon",
        "Inertia",
        "Inextricable Fate",
        "Infernal Mantle",
        "Infractem",
        "Innsbury Edge",
        "Inpulsa's Broken Heart",
        "Inspired Learning",
        "Intuitive Leap",
        "Invictus Solaris",
        "Inya's Epiphany",
        "Iron Commander",
        "Jack, the Axe",
        "Jaws of Agony",
        "Jorrhast's Blacksteel",
        "Kahuturoa's Certainty",
        "Kalisa's Grace",
        "Kaltenhalt",
        "Kaom's Binding",
        "Kaom's Command",
        "Kaom's Heart",
        "Kaom's Primacy",
        "Kaom's Roots",
        "Kaom's Sign",
        "Kaom's Spirit",
        "Karui Ward",
        "Khatal's Geyser",
        "Khatal's Weeping",
        "Kiara's Determination",
        "Kikazaru",
        "Kiloava's Bluster",
        "Kingsguard",
        "Kintsugi",
        "Kitava's Teachings",
        "Kitava's Thirst",
        "Kondo's Pride",
        "Kongming's Stratagem",
        "Kongor's Undying Rage",
        "Kurgal's Gaze",
        "Lakishu's Blade",
        "Last Resort",
        "Lavianga's Spirit",
        "Lavianga's Wisdom",
        "Law of the Wilds",
        "Le Heup of All",
        "Leash of Oblation",
        "Leer Cast",
        "Legacy of Fury",
        "Leper's Alms",
        "Lethal Pride",
        "Lifesprig",
        "Lightbane Raiment",
        "Lightning Coil",
        "Lightpoacher",
        "Limbsplit",
        "Lion's Roar",
        "Lioneye's Fall",
        "Lioneye's Paws",
        "Lioneye's Remorse",
        "Lioneye's Vision",
        "Lochtonial Caress",
        "Lori's Lantern",
        "Lycosidae",
        "Maata's Teaching",
        "Machina Mitts",
        "Magna Eclipsis",
        "Malachai's Artifice",
        "Malachai's Loop",
        "Malachai's Simula",
        "Maligaro's Cruelty",
        "Maligaro's Lens",
        "Maligaro's Restraint",
        "Maligaro's Virtuosity",
        "Maloney's Mechanism",
        "Maloney's Nightfall",
        "March of the Legion",
        "Mark of Submission",
        "Mark of the Doubting Knight",
        "Mark of the Elder",
        "Mark of the Red Covenant",
        "Mark of the Shaper",
        "Marylene's Fallacy",
        "Mask of the Spirit Drinker",
        "Mask of the Tribunal",
        "Matua Tupuna",
        "Maw of Conquest",
        "Maw of Mischief",
        "Medved's Challenge",
        "Megalomaniac",
        "Meginord's Girdle",
        "Meginord's Vise",
        "Memory Vault",
        "Mercenary's Lot",
        "Midnight Bargain",
        "Might of the Meek",
        "Mightblood Ire",
        "Mightflay",
        "Militant Faith",
        "Mind of the Council",
        "Mindspiral",
        "Ming's Heart",
        "Mistwall",
        "Mj\u00c3\u00b6lner",
        "Mokou's Embrace",
        "Mon'tregul's Grasp",
        "Moonbender's Wing",
        "Moonsorrow",
        "Mortem Morsu",
        "Mother's Embrace",
        "Mutewind Pennant",
        "Mutewind Seal",
        "Mutewind Whispersteps",
        "Mystic Refractor",
        "Nametaker",
        "Natural Hierarchy",
        "Nebulis",
        "Nebuloch",
        "Nevalius Inheritance",
        "Ngamahu's Flame",
        "Ngamahu's Sign",
        "Night's Hold",
        "Nomic's Storm",
        "Null and Void",
        "Null's Inclination",
        "Nuro's Harp",
        "Nycta's Lantern",
        "Obliteration",
        "Obscurantis",
        "Offering to the Serpent",
        "Olesya's Delight",
        "Omeyocan",
        "Ondar's Clasp",
        "One With Nothing",
        "Orbala's Stand",
        "Ordered Fate",
        "Ornament of the East",
        "Oro's Sacrifice",
        "Oskarm",
        "Pacifism",
        "Painseeker",
        "Paradoxica",
        "Perandus Blazon",
        "Perandus Signet",
        "Perepiteia",
        "Perfidy",
        "Perquil's Toe",
        "Perseverance",
        "Pillar of the Caged God",
        "Piscator's Vigil",
        "Plume of Pursuit",
        "Polaric Devastation",
        "Powerlessness",
        "Pragmatism",
        "Praxis",
        "Presence of Chayula",
        "Primordial Eminence",
        "Primordial Harmony",
        "Primordial Might",
        "Prism Guardian",
        "Prismatic Eclipse",
        "Prismweave",
        "Profane Proxy",
        "Prospero's Protection",
        "Pure Talent",
        "Putembo's Meadow",
        "Putembo's Valley",
        "Putrid Seed",
        "Pyre",
        "Pyroshock Clasp",
        "Qotra's Regulator",
        "Quecholli",
        "Queen of the Forest",
        "Queen's Decree",
        "Quill Rain",
        "Rain of Splinters",
        "Rainbowstride",
        "Rashkaldor's Patience",
        "Rat's Nest",
        "Rathpith Globe",
        "Ravenous Passion",
        "Razor of the Seventh Sun",
        "Reach of the Council",
        "Realmshaper",
        "Reaper's Pursuit",
        "Rearguard",
        "Rebuke of the Vaal",
        "Reckless Defence",
        "Redbeak",
        "Redblade Band",
        "Redblade Banner",
        "Redblade Tramplers",
        "Refuge in Isolation",
        "Relentless Fury",
        "Relic of the Pact",
        "Repentance",
        "Replica Abyssus",
        "Replica Advancing Fortress",
        "Replica Allelopathy",
        "Replica Allure",
        "Replica Alpha's Howl",
        "Replica Atziri's Acuity",
        "Replica Atziri's Foible",
        "Replica Badge of the Brotherhood",
        "Replica Bated Breath",
        "Replica Bitterdream",
        "Replica Blood Thorn",
        "Replica Bloodplay",
        "Replica Bones of Ullr",
        "Replica Cold Iron Point",
        "Replica Doedre's Damning",
        "Replica Dragonfang's Flight",
        "Replica Dreamfeather",
        "Replica Earendel's Embrace",
        "Replica Emberwake",
        "Replica Fencoil",
        "Replica Fragility",
        "Replica Frostbreath",
        "Replica Gifts from Above",
        "Replica Grip of the Council",
        "Replica Harvest",
        "Replica Heartbreaker",
        "Replica Heatshiver",
        "Replica Hinekora's Sight",
        "Replica Hyrri's Truth",
        "Replica Infractem",
        "Replica Innsbury Edge",
        "Replica Inya's Epiphany",
        "Replica Kalisa's Grace",
        "Replica Kaom's Heart",
        "Replica Karui Ward",
        "Replica Last Resort",
        "Replica Lavianga's Spirit",
        "Replica Leer Cast",
        "Replica Lioneye's Paws",
        "Replica Malachai's Artifice",
        "Replica Maloney's Mechanism",
        "Replica Midnight Bargain",
        "Replica Mistwall",
        "Replica Nebulis",
        "Replica Pacifism",
        "Replica Paradoxica",
        "Replica Powerlessness",
        "Replica Primordial Might",
        "Replica Prismweave",
        "Replica Reckless Defence",
        "Replica Red Trail",
        "Replica Rumi's Concoction",
        "Replica Siegebreaker",
        "Replica Sorrow of the Divine",
        "Replica Soul Strike",
        "Replica Soul Tether",
        "Replica Stampede",
        "Replica Tasalio's Sign",
        "Replica Tempestuous Steel",
        "Replica Three-step Assault",
        "Replica Tukohama's Fortress",
        "Replica Tulfall",
        "Replica Twyzel",
        "Replica Ungil's Gauche",
        "Replica Veil of the Night",
        "Replica Victario's Charity",
        "Replica Voideye",
        "Replica Voidwalker",
        "Replica Volkuur's Guidance",
        "Replica Winterheart",
        "Replica Witchfire Brew",
        "Retaliation Charm",
        "Reverberation Rod",
        "Rigwald's Charge",
        "Rigwald's Command",
        "Rigwald's Crest",
        "Rigwald's Curse",
        "Rigwald's Hunt",
        "Rigwald's Quills",
        "Rigwald's Savagery",
        "Rime Gaze",
        "Rise of the Phoenix",
        "Rive",
        "Romira's Banquet",
        "Rotblood Promise",
        "Rotgut",
        "Roth's Reach",
        "Rumi's Concoction",
        "Sacrificial Heart",
        "Sadima's Touch",
        "Saemus' Gift",
        "Saffell's Frame",
        "Sap of the Seasons",
        "Saqawal's Flock",
        "Saqawal's Talons",
        "Saqawal's Winds",
        "Saresh's Darkness",
        "Scaeva",
        "Scold's Bridle",
        "Scornflux",
        "Scorpion's Call",
        "Screams of the Desiccated",
        "Seething Fury",
        "Self-Flagellation",
        "Sentari's Answer",
        "Seven-League Step",
        "Severed in Sleep",
        "Shackles of the Wretched",
        "Shadows and Dust",
        "Shaper's Seed",
        "Shaper's Touch",
        "Shattershard",
        "Shavronne's Pace",
        "Shavronne's Revelation",
        "Shimmeron",
        "Shiversting",
        "Sibyl's Lament",
        "Sidhebreath",
        "Siegebreaker",
        "Sign of the Sin Eater",
        "Silverbranch",
        "Sin Trek",
        "Singularity",
        "Sinvicta's Mettle",
        "Sire of Shards",
        "Skirmish",
        "Skullhead",
        "Skyforth",
        "Slavedriver's Hand",
        "Slitherpinch",
        "Slivertongue",
        "Snakebite",
        "Snakepit",
        "Solaris Lorica",
        "Solerai's Radiance",
        "Solstice Vigil",
        "Song of the Sirens",
        "Soul Mantle",
        "Soul Ripper",
        "Soul Strike",
        "Soul Tether",
        "Soulbound",
        "Soulthirst",
        "Soulwrest",
        "Southbound",
        "Speaker's Wreath",
        "Spinehail",
        "Spinesnatch",
        "Split Personality",
        "Springleaf",
        "Squirming Terror",
        "Starkonja's Head",
        "Steelworm",
        "Steppan Eard",
        "Stone of Lazhwar",
        "Storm Cloud",
        "Storm Prison",
        "Storm Secret",
        "Storm's Gift",
        "Stormcharger",
        "Stormfire",
        "Stormseeker",
        "Story of the Vaal",
        "Subsume the Source",
        "Sudden Dawn",
        "Sunblast",
        "Sundance",
        "Surgebinders",
        "Survivor's Guilt",
        "Tabula Rasa",
        "Tainted Pact",
        "Tanu Ahi",
        "Taproot",
        "Taryn's Shiver",
        "Tasalio's Sign",
        "Taste of Hate",
        "Tavukai",
        "Tawhanuku's Timing",
        "Tear of Purity",
        "Tecrod's Gaze",
        "Tempered Flesh",
        "Tempered Mind",
        "Tempered Spirit",
        "Temptation Step",
        "Terminus Est",
        "The Adorned",
        "The Anima Stone",
        "The Anticipation",
        "The Anvil",
        "The Arkhon's Tools",
        "The Aylardex",
        "The Balance of Terror",
        "The Bandit Lord's Band",
        "The Baron",
        "The Battle Within",
        "The Beast Fur Shawl",
        "The Black Cane",
        "The Blood Dance",
        "The Blood Reaper",
        "The Blood Thorn",
        "The Blue Dream",
        "The Blue Nightmare",
        "The Brass Dome",
        "The Bringer of Rain",
        "The Broken Crown",
        "The Burden of Truth",
        "The Caged Mammoth",
        "The Coming Calamity",
        "The Consuming Dark",
        "The Dancing Dervish",
        "The Dark Monarch",
        "The Deep One's Hide",
        "The Desecrated Chalice",
        "The Devourer of Minds",
        "The Devouring Diadem",
        "The Druggery",
        "The Embalmer",
        "The Ephemeral Bond",
        "The Eternal Apple",
        "The Eternal Struggle",
        "The Felbog Fang",
        "The Flame of Hope",
        "The Flawed Refuge",
        "The Fledgling",
        "The Formless Flame",
        "The Formless Inferno",
        "The Front Line",
        "The Ghastly Theatre",
        "The Gluttonous Tide",
        "The Goddess Bound",
        "The Goddess Scorned",
        "The Golden Rule",
        "The Green Dream",
        "The Green Nightmare",
        "The Grey Spire",
        "The Grey Wind",
        "The Gull",
        "The Halcyon",
        "The Hallowed Monarch",
        "The Hand of Phrecia",
        "The Harvest",
        "The Hateful Accuser",
        "The Hidden Blade",
        "The Highwayman",
        "The Hungry Loop",
        "The Ignomon",
        "The Immortal Will",
        "The Infinite Pursuit",
        "The Interrogation",
        "The Iron Mass",
        "The Ivory Tower",
        "The Jinxed Juju",
        "The Light of Meaning",
        "The Living Blade",
        "The Magnate",
        "The Monastery Bell",
        "The Oppressor",
        "The Overflowing Chalice",
        "The Pandemonius",
        "The Pariah",
        "The Perfect Form",
        "The Poet's Pen",
        "The Poised Prism",
        "The Primordial Chain",
        "The Princess",
        "The Queller of Minds",
        "The Rat Cage",
        "The Red Dream",
        "The Red Nightmare",
        "The Red Trail",
        "The Restless Ward",
        "The Retch",
        "The Sacred Chalice",
        "The Sands of Time",
        "The Scales of Justice",
        "The Scourge",
        "The Screaming Eagle",
        "The Searing Touch",
        "The Selfish Shepherd",
        "The Shattered Divinity",
        "The Siege",
        "The Sorrow of the Divine",
        "The Stormheart",
        "The Supreme Truth",
        "The Surging Thoughts",
        "The Surrender",
        "The Taming",
        "The Tempest Rising",
        "The Tempest's Liberation",
        "The Tempestuous Steel",
        "The Three Dragons",
        "The Torrent's Reclamation",
        "The Trickster's Smile",
        "The Unseen Hue",
        "The Untouched Soul",
        "The Vertex",
        "The Warden's Brand",
        "The Wasp Nest",
        "The Whispering Ice",
        "The Will of Esh",
        "The Will of Tul",
        "The Will of Uul-Netol",
        "The Will of Xoph",
        "The Wise Oak",
        "The Writhing Jar",
        "The Yielding Mortality",
        "Thief's Torment",
        "Thousand Teeth Temu",
        "Thread of Hope",
        "Three-step Assault",
        "Thrillsteel",
        "Thunderfist",
        "Thundersight",
        "Timeclasp",
        "Tinkerskin",
        "Titucius' Span",
        "To Dust",
        "Tombfist",
        "Torchoak Step",
        "Touch of Anguish",
        "Tremor Rod",
        "Triad Grip",
        "Triumvirate Authority",
        "Trolltimber Spire",
        "Trypanon",
        "Tulborn",
        "Tulfall",
        "Twyzel",
        "Ulaman's Gaze",
        "Umbilicus Immortalis",
        "Unending Hunger",
        "Ungil's Gauche",
        "Ungil's Harmony",
        "United in Dream",
        "Unlight Extant",
        "Unwilling Embrace",
        "Unyielding Flame",
        "Usurper's Penance",
        "Utula's Hunger",
        "Vaal Caress",
        "Valako's Sign",
        "Valyrium",
        "Veil of Flesh",
        "Veil of the Night",
        "Venarius' Astrolabe",
        "Venopuncture",
        "Ventor's Gamble",
        "Veruso's Ambition",
        "Veruso's Battering Rams",
        "Vessel of Vinktar",
        "Victario's Acuity",
        "Victario's Charity",
        "Victario's Flight",
        "Victario's Influence",
        "Viridi's Veil",
        "Vis Mortis",
        "Vivinsect",
        "Vix Lunaris",
        "Vixen's Entrapment",
        "Voice of the Storm",
        "Void Battery",
        "Voidbringer",
        "Voideye",
        "Voidfletcher",
        "Voidhome",
        "Voidwalker",
        "Volkuur's Guidance",
        "Voll's Devotion",
        "Voll's Protector",
        "Voll's Vision",
        "Vorana's March",
        "Vorana's Preparation",
        "Vulconus",
        "Wake of Destruction",
        "Wanderlust",
        "Warped Timepiece",
        "Warrior's Legacy",
        "Watcher's Eye",
        "Waxen Soul",
        "Wellwater Phylactery",
        "Wheel of the Stormsail",
        "Whispers of Infinity",
        "White Wind",
        "Wideswing",
        "Widowhail",
        "Widowmaker",
        "Wildfire Phloem",
        "Wildslash",
        "Willclash",
        "Willowgift",
        "Wilma's Requital",
        "Windripper",
        "Winds of Change",
        "Windscream",
        "Wings of Entropy",
        "Winterheart",
        "Winterweave",
        "Witchbane",
        "Witchfire Brew",
        "Witchhunter's Judgment",
        "Woespike",
        "Wondertrap",
        "Wreath of Phrecia",
        "Wurm's Molt",
        "Wyrmsign",
        "Xoph's Blood",
        "Xoph's Heart",
        "Xoph's Nurture",
        "Yaomac's Accord",
        "Ylfeban's Trickery",
        "Yriel's Fostering",
        "Zahndethus' Cassock",
        "Zana's Ingenuity",
        "Zeel's Amplifier",
        "Zerphi's Heart",
    ];

#endregion
#endif
}
