#if !CUSTOMBALANCE_CLIENT
using GameServer.Core.Protocol.Instance;
#endif
using System;

static class CurrencyCrafting
{
    internal const string CurrencyPath = "Metadata/Items/Currency/";
    internal static readonly string[] RankNames = ["I", "II", "III", "IV", "V"];
    /// <summary>Lowest item level a ranked orb accepts (December 18).</summary>
    internal const int MinimumItemLevel = 84;

    /// <summary>A family's level gate is its stock top's required level, capped at 85 (December 19): life, % armour,
    /// evasion, energy shield and their hybrids (stock 86) roll from item level 85.</summary>
    internal const int MaximumFamilyLevel = 85;

    /// <summary>An Elevated series rolls from a ranked orb at its normal family's weight divided by this (December 20:
    /// Elevated on currencies; the divisor is a proposal).</summary>
    const int ElevatedWeightDivisor = 4;
    /// <summary><paramref name="IconFile"/>: the stock icon's file name under <c>Art/2DItems/Currency/</c> when it is not
    /// <paramref name="StockId"/> (the Veiled orbs).</summary>
    internal sealed record CurrencyFamily(string Key, string StockId, string Name, string? IconFile = null);
    internal static readonly CurrencyFamily[] Families =
    [
        new("ChaosOrb", "CurrencyRerollRare", "Chaos Orb"),
        new("AlterationOrb", "CurrencyRerollMagic", "Orb of Alteration"),
        new("AugmentationOrb", "CurrencyAddModToMagic", "Orb of Augmentation"),
        new("RegalOrb", "CurrencyUpgradeMagicToRare", "Regal Orb"),
        new("ExaltedOrb", "CurrencyAddModToRare", "Exalted Orb"),
        new("AlchemyOrb", "CurrencyUpgradeToRare", "Orb of Alchemy"),
        // Veiled orbs (December 20): the only way an orb gives a ranked Jun (unveiled) affix.
        new("VeiledChaosOrb", "CurrencyRerollRareVeiledChaos", "Veiled Chaos Orb", "VeiledChaosOrb"),
        new("VeiledExaltedOrb", "CurrencyRerollRareVeiled", "Veiled Exalted Orb", "VeiledExaltedOrb"),
    ];

    internal static string VariantId(CurrencyFamily family, int rank) => $"{CurrencyPath}CustomBalance{family.Key}{rank}";

    /// <summary>Ranked essences I–V (owner, January 2): an essence's reforge with the rank's affix pool, like a ranked Chaos
    /// Orb, plus the essence's guaranteed modifier for the item class at that rank (its own ranked series, one tier a rank,
    /// built from the essence's best tier: tools/generate-ranked-essences.py). Sold only by the Custom Balance Shop, never
    /// dropped. <paramref name="IconFile"/> is the stock art under <c>Art/2DItems/Currency/</c>; <paramref name="Visuals"/>
    /// are the ranks' ItemVisualIdentity HASH16 values in the client datpatch.</summary>
    internal sealed record EssenceFamily(string Key, string StockId, string Name, string IconFile, ushort[] Visuals);
    internal static readonly EssenceFamily[] EssenceFamilies =
    [
        new("EssenceOfHorror", "CurrencyEssenceHorror1", "Essence of Horror", "Essence/Horror1", [60049, 60071, 60073, 60074, 60075]),
        new("EssenceOfDelirium", "CurrencyEssenceDelirium1", "Essence of Delirium", "Essence/Madness1", [60076, 60077, 60078, 60079, 60080]),
        new("EssenceOfHysteria", "CurrencyEssenceHysteria1", "Essence of Hysteria", "Essence/Terror1", [60081, 60083, 60084, 60086, 60088]),
        new("EssenceOfInsanity", "CurrencyEssenceInsanity1", "Essence of Insanity", "Essence/Insanity1", [60089, 60091, 60092, 60093, 60095]),
        new("EssenceOfDesolation", "CurrencyEssenceFaridun1", "Essence of Desolation", "Essence/EssenceofDesolation", [60096, 60097, 60099, 60100, 60101]),
        new("EssenceOfZeal", "CurrencyEssenceZeal4", "Deafening Essence of Zeal", "Essence/Zeal7", [60102, 60104, 60105, 60106, 60107]),
        // The other Deafening essences (owner, January 2: every most evolved essence), appended so the shop slots above
        // keep their numbers.
        new("EssenceOfGreed", "CurrencyEssenceGreed7", "Deafening Essence of Greed", "Essence/Greed7", [60108, 60109, 60111, 60113, 60116]),
        new("EssenceOfContempt", "CurrencyEssenceContempt7", "Deafening Essence of Contempt", "Essence/Contempt7", [60117, 60118, 60119, 60120, 60121]),
        new("EssenceOfHatred", "CurrencyEssenceHatred7", "Deafening Essence of Hatred", "Essence/Hatred7", [60122, 60123, 60124, 60125, 60126]),
        new("EssenceOfWoe", "CurrencyEssenceWoe7", "Deafening Essence of Woe", "Essence/Woe7", [60127, 60129, 60131, 60134, 60135]),
        new("EssenceOfFear", "CurrencyEssenceFear6", "Deafening Essence of Fear", "Essence/Fear7", [60136, 60137, 60140, 60141, 60143]),
        new("EssenceOfAnger", "CurrencyEssenceAnger6", "Deafening Essence of Anger", "Essence/Anger7", [60144, 60146, 60147, 60148, 60149]),
        new("EssenceOfTorment", "CurrencyEssenceTorment6", "Deafening Essence of Torment", "Essence/Torment7", [60150, 60151, 60152, 60153, 60154]),
        new("EssenceOfSorrow", "CurrencyEssenceSorrow6", "Deafening Essence of Sorrow", "Essence/Sorrow7", [60156, 60157, 60158, 60159, 60160]),
        new("EssenceOfRage", "CurrencyEssenceRage5", "Deafening Essence of Rage", "Essence/Rage7", [60161, 60162, 60163, 60164, 60167]),
        new("EssenceOfSuffering", "CurrencyEssenceSuffering5", "Deafening Essence of Suffering", "Essence/Suffering7", [60168, 60169, 60170, 60171, 60172]),
        new("EssenceOfWrath", "CurrencyEssenceWrath5", "Deafening Essence of Wrath", "Essence/Wrath7", [60173, 60174, 60175, 60176, 60177]),
        new("EssenceOfDoubt", "CurrencyEssenceDoubt5", "Deafening Essence of Doubt", "Essence/Doubt7", [60179, 60180, 60181, 60182, 60183]),
        new("EssenceOfLoathing", "CurrencyEssenceLoathing4", "Deafening Essence of Loathing", "Essence/Loathing7", [60184, 60185, 60186, 60187, 60188]),
        new("EssenceOfAnguish", "CurrencyEssenceAnguish4", "Deafening Essence of Anguish", "Essence/Anguish7", [60189, 60191, 60192, 60193, 60194]),
        new("EssenceOfSpite", "CurrencyEssenceSpite4", "Deafening Essence of Spite", "Essence/Spite7", [60195, 60197, 60198, 60199, 60200]),
        new("EssenceOfScorn", "CurrencyEssenceScorn3", "Deafening Essence of Scorn", "Essence/Scorn7", [60201, 60202, 60204, 60205, 60206]),
        new("EssenceOfEnvy", "CurrencyEssenceEnvy3", "Deafening Essence of Envy", "Essence/Envy7", [60207, 60208, 60209, 60210, 60211]),
        new("EssenceOfMisery", "CurrencyEssenceMisery3", "Deafening Essence of Misery", "Essence/Misery7", [60212, 60214, 60215, 60218, 60220]),
        new("EssenceOfDread", "CurrencyEssenceDread3", "Deafening Essence of Dread", "Essence/Dread7", [60221, 60223, 60224, 60225, 60226]),
    ];

    internal static string EssenceVariantId(EssenceFamily family, int rank) => $"{CurrencyPath}CustomBalance{family.Key}{rank}";

    /// <summary>Ranked synthesis orbs (December 29), shared by the server (SynthesisOrbs), the shop and the client icons:
    /// the Id is <c>Metadata/Items/Currency/{Key}{rank}</c>, <paramref name="Prices"/> are ranks I–V in Divine Orbs (they
    /// set the drop weights; the shop sells at the same price), <paramref name="StockIcon"/> is the plain orb's art.</summary>
    internal sealed record SynthesisOrbFamily(string Key, string Name, int[] Prices, ushort[] Visuals, bool RollsCount, string StockIcon);
    internal static readonly SynthesisOrbFamily[] SynthesisOrbFamilies =
    [
        new("CustomBalanceSynthesisOrb", "Orb of Synthesis", [20, 35, 55, 80, 130], [60052, 60053, 60057, 60058, 60059], true,
            "Art/2DItems/Hideout/Synthesiser.dds"),
        new("CustomBalanceRecollectionOrb", "Orb of Recollection", [12, 22, 35, 50, 80], [60060, 60061, 60064, 60066, 60069], false,
            "Art/2DItems/Pets/SynthesisPet.dds"),
    ];

    /// <summary>Value multiplier of the synthesis implicits of ranks I–V (carte blanche, December 29).</summary>
    internal static readonly double[] SynthesisRankMultipliers = [1.5, 2, 2.5, 3, 4];

    /// <summary>Hidden command: the client asks for the ranked ranges of a synthesised item's implicits
    /// (<c>/nm cbsynth &lt;implicits&gt;</c>, <c>hash16:value,value;…</c>), to show them when Alt is held.</summary>
    internal const string SynthesisRangesCommand = "/nm cbsynth";

    /// <summary>The answer: <c>CBSYNTH1|implicits|min~max&gt;min~max;…</c>, the stock range of each multiplied stat of a
    /// ranked synthesis implicit, then that range multiplied by the implicit's rank.</summary>
    internal const string SynthesisRangesPrefix = "CBSYNTH1|";

    /// <summary>The Orb of Imprinting (Server/SynthesisImprint.cs), here because the shop panel sells it too.</summary>
    internal const string ImprintOrbId = CurrencyPath + "CustomBalanceImprintOrb";
    internal const string ImprintOrbName = "Orb of Imprinting";
    /// <summary>Farm value in Divine Orbs, which sets the drop weight (0.85 / value, like the synthesis orbs) and the
    /// shop price.</summary>
    internal const int ImprintOrbPrice = 4;

    sealed record ExtendedTier(string Id, ushort Hash, string Name, int Min, int Max, int Weight, params (int Min, int Max)[] AdditionalRanges)
    {
        internal (int Min, int Max) Range(int index) => index == 0 ? (Min, Max) : AdditionalRanges[index - 1];
    }
    sealed record AffixFamily(string StockPrefix, string StockTopId, ExtendedTier[] Tiers)
    {
        internal int StockTier(string id) =>
            id.StartsWith(StockPrefix, StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(StockPrefix.Length).TrimEnd('_'), out int tier) ? tier : -1;
    }

    static readonly AffixFamily[] AffixFamilies =
    [
        new("IncreasedLife", "IncreasedLife12",
        [
            new("CustomBalanceIncreasedLife13", 17128, "Enduring - Transcendent", 190, 204, 25),
            new("CustomBalanceIncreasedLife14", 49258, "Unfading - Transcendent", 205, 219, 21),
            new("CustomBalanceIncreasedLife15", 27945, "Evergrowing - Transcendent", 220, 234, 17),
            new("CustomBalanceIncreasedLife16", 49756, "Indomitable - Transcendent", 235, 249, 13),
            new("CustomBalanceIncreasedLife17", 47456, "Imperishable - Transcendent", 250, 264, 10),
            new("CustomBalanceIncreasedLife18", 63338, "Deathless - Transcendent", 265, 279, 7),
            new("CustomBalanceIncreasedLife19", 3069, "Everlasting - Transcendent", 280, 294, 5),
            new("CustomBalanceIncreasedLife20", 48434, "Undying - Transcendent", 295, 309, 3),
        ]),
        new("FireResist", "FireResist8",
        [
            new("CustomBalanceFireResist9", 58837, "of Emberward - Transcendent", 49, 51, 25),
            new("CustomBalanceFireResist10", 65534, "of Cinderwall - Transcendent", 52, 54, 21),
            new("CustomBalanceFireResist11", 43728, "of Flameguard - Transcendent", 55, 57, 17),
            new("CustomBalanceFireResist12", 20846, "of Ashen Bulwark - Transcendent", 58, 60, 13),
            new("CustomBalanceFireResist13", 41856, "of Pyreproof - Transcendent", 61, 63, 10),
            new("CustomBalanceFireResist14", 52534, "of Sunward - Transcendent", 64, 66, 7),
            new("CustomBalanceFireResist15", 18912, "of Inferno Aegis - Transcendent", 67, 69, 5),
            new("CustomBalanceFireResist16", 8716, "of Solar Bastion - Transcendent", 70, 72, 3),
        ]),
        new("ColdResist", "ColdResist8",
        [
            new("CustomBalanceColdResist9", 3480, "of Rimeward - Transcendent", 49, 51, 25),
            new("CustomBalanceColdResist10", 39506, "of Snowmantle - Transcendent", 52, 54, 21),
            new("CustomBalanceColdResist11", 33188, "of Iceguard - Transcendent", 55, 57, 17),
            new("CustomBalanceColdResist12", 22490, "of Winterwall - Transcendent", 58, 60, 13),
            new("CustomBalanceColdResist13", 1010, "of Frostproof - Transcendent", 61, 63, 10),
            new("CustomBalanceColdResist14", 64773, "of Glacierhide - Transcendent", 64, 66, 7),
            new("CustomBalanceColdResist15", 21327, "of Boreal Aegis - Transcendent", 67, 69, 5),
            new("CustomBalanceColdResist16", 55363, "of Polar Bastion - Transcendent", 70, 72, 3),
        ]),
        new("LightningResist", "LightningResist8",
        [
            new("CustomBalanceLightningResist9", 30134, "of Sparkward - Transcendent", 49, 51, 25),
            new("CustomBalanceLightningResist10", 57535, "of Flashguard - Transcendent", 52, 54, 21),
            new("CustomBalanceLightningResist11", 10001, "of Stormwall - Transcendent", 55, 57, 17),
            new("CustomBalanceLightningResist12", 63752, "of Thunderhide - Transcendent", 58, 60, 13),
            new("CustomBalanceLightningResist13", 19640, "of Boltproof - Transcendent", 61, 63, 10),
            new("CustomBalanceLightningResist14", 60935, "of Tempestward - Transcendent", 64, 66, 7),
            new("CustomBalanceLightningResist15", 28014, "of Tempest Aegis - Transcendent", 67, 69, 5),
            new("CustomBalanceLightningResist16", 40517, "of Thunder Bastion - Transcendent", 70, 72, 3),
        ]),
        new("LocalIncreasedPhysicalDamagePercent", "LocalIncreasedPhysicalDamagePercent8",
        [
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent9", 2298, "Honed - Transcendent", 180, 189, 25),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent10", 53534, "Rending - Transcendent", 190, 199, 21),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent11", 1648, "Sundering - Transcendent", 200, 209, 17),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent12", 29439, "Skullbreaking - Transcendent", 210, 219, 13),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent13", 30598, "Ruinous - Transcendent", 220, 229, 10),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent14", 36705, "Cataclysmic - Transcendent", 230, 239, 7),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent15", 23885, "Worldcleaving - Transcendent", 240, 249, 5),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercent16", 36447, "Irresistible - Transcendent", 250, 259, 3),
        ]),
        new("LocalBaseArmourAndLife", "LocalBaseArmourAndLife4",
        [
            new("CustomBalanceLocalBaseArmourAndLife5", 12873, "Resolute Ironheart - Transcendent", 145, 152, 25, (39, 40)),
            new("CustomBalanceLocalBaseArmourAndLife6", 57623, "Rugged Ironheart - Transcendent", 153, 160, 21, (41, 42)),
            new("CustomBalanceLocalBaseArmourAndLife7", 13814, "Tempered Ironheart - Transcendent", 161, 168, 17, (43, 44)),
            new("CustomBalanceLocalBaseArmourAndLife8", 53910, "Stalwart Ironheart - Transcendent", 169, 176, 13, (45, 46)),
            new("CustomBalanceLocalBaseArmourAndLife9", 55527, "Hardened Ironheart - Transcendent", 177, 184, 10, (47, 48)),
            new("CustomBalanceLocalBaseArmourAndLife10", 29080, "Dauntless Ironheart - Transcendent", 185, 192, 7, (49, 50)),
            new("CustomBalanceLocalBaseArmourAndLife11", 23019, "Unyielding Ironheart - Transcendent", 193, 200, 5, (51, 52)),
            new("CustomBalanceLocalBaseArmourAndLife12", 58094, "Invincible Ironheart - Transcendent", 201, 208, 3, (53, 54)),
        ]),
        new("LocalBaseEnergyShieldAndLife", "LocalBaseEnergyShieldAndLife4_",
        [
            new("CustomBalanceLocalBaseEnergyShieldAndLife5", 26003, "Resolute Aetherheart - Transcendent", 31, 32, 25, (39, 40)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife6", 35037, "Rugged Aetherheart - Transcendent", 33, 34, 21, (41, 42)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife7", 54918, "Tempered Aetherheart - Transcendent", 35, 36, 17, (43, 44)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife8", 52652, "Stalwart Aetherheart - Transcendent", 37, 38, 13, (45, 46)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife9", 63353, "Hardened Aetherheart - Transcendent", 39, 40, 10, (47, 48)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife10", 3671, "Dauntless Aetherheart - Transcendent", 41, 42, 7, (49, 50)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife11", 27170, "Unyielding Aetherheart - Transcendent", 43, 44, 5, (51, 52)),
            new("CustomBalanceLocalBaseEnergyShieldAndLife12", 33895, "Invincible Aetherheart - Transcendent", 45, 46, 3, (53, 54)),
        ]),
        new("LocalBaseEnergyShieldAndMana", "LocalBaseEnergyShieldAndMana4",
        [
            new("CustomBalanceLocalBaseEnergyShieldAndMana5", 12138, "Resolute Aetherwell - Transcendent", 31, 32, 25, (26, 27)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana6", 43776, "Rugged Aetherwell - Transcendent", 33, 34, 21, (28, 29)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana7", 18273, "Tempered Aetherwell - Transcendent", 35, 36, 17, (30, 31)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana8", 12154, "Stalwart Aetherwell - Transcendent", 37, 38, 13, (32, 33)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana9", 45692, "Hardened Aetherwell - Transcendent", 39, 40, 10, (34, 35)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana10", 35452, "Dauntless Aetherwell - Transcendent", 41, 42, 7, (36, 37)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana11", 2426, "Unyielding Aetherwell - Transcendent", 43, 44, 5, (38, 39)),
            new("CustomBalanceLocalBaseEnergyShieldAndMana12", 4767, "Invincible Aetherwell - Transcendent", 45, 46, 3, (40, 41)),
        ]),
        new("LocalBaseEvasionRatingAndLife", "LocalBaseEvasionRatingAndLife4",
        [
            new("CustomBalanceLocalBaseEvasionRatingAndLife5", 6214, "Resolute Swiftheart - Transcendent", 121, 126, 25, (39, 40)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife6", 56558, "Rugged Swiftheart - Transcendent", 127, 132, 21, (41, 42)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife7", 63606, "Tempered Swiftheart - Transcendent", 133, 138, 17, (43, 44)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife8", 17415, "Stalwart Swiftheart - Transcendent", 139, 144, 13, (45, 46)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife9", 687, "Hardened Swiftheart - Transcendent", 145, 150, 10, (47, 48)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife10", 48433, "Dauntless Swiftheart - Transcendent", 151, 156, 7, (49, 50)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife11", 64602, "Unyielding Swiftheart - Transcendent", 157, 162, 5, (51, 52)),
            new("CustomBalanceLocalBaseEvasionRatingAndLife12", 9618, "Invincible Swiftheart - Transcendent", 163, 168, 3, (53, 54)),
        ]),
        new("LocalBaseWardAndLife", "LocalBaseWardAndLife4_",
        [
            new("CustomBalanceLocalBaseWardAndLife5", 32352, "Resolute Wardheart - Transcendent", 51, 53, 25, (39, 40)),
            new("CustomBalanceLocalBaseWardAndLife6", 29284, "Rugged Wardheart - Transcendent", 54, 56, 21, (41, 42)),
            new("CustomBalanceLocalBaseWardAndLife7", 21037, "Tempered Wardheart - Transcendent", 57, 59, 17, (43, 44)),
            new("CustomBalanceLocalBaseWardAndLife8", 46295, "Stalwart Wardheart - Transcendent", 60, 62, 13, (45, 46)),
            new("CustomBalanceLocalBaseWardAndLife9", 13684, "Hardened Wardheart - Transcendent", 63, 65, 10, (47, 48)),
            new("CustomBalanceLocalBaseWardAndLife10", 51558, "Dauntless Wardheart - Transcendent", 66, 68, 7, (49, 50)),
            new("CustomBalanceLocalBaseWardAndLife11", 51713, "Unyielding Wardheart - Transcendent", 69, 71, 5, (51, 52)),
            new("CustomBalanceLocalBaseWardAndLife12", 20279, "Invincible Wardheart - Transcendent", 72, 74, 3, (53, 54)),
        ]),
        new("LocalIncreasedArmourAndEnergyShieldAndStunRecovery", "LocalIncreasedArmourAndEnergyShieldAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery7", 5680, "Resolute Runeguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery8", 12712, "Rugged Runeguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery9", 10002, "Tempered Runeguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery10", 7271, "Stalwart Runeguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery11", 53566, "Hardened Runeguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery12", 2646, "Dauntless Runeguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery13", 28746, "Unyielding Runeguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedArmourAndEnergyShieldAndStunRecovery14", 11294, "Invincible Runeguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedArmourAndEvasionAndStunRecovery", "LocalIncreasedArmourAndEvasionAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery7", 1757, "Resolute Fleetguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery8", 38175, "Rugged Fleetguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery9", 45181, "Tempered Fleetguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery10", 3747, "Stalwart Fleetguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery11", 28104, "Hardened Fleetguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery12", 22163, "Dauntless Fleetguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery13", 11552, "Unyielding Fleetguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedArmourAndEvasionAndStunRecovery14", 11018, "Invincible Fleetguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedArmourEvasionEnergyShieldStunRecovery", "LocalIncreasedArmourEvasionEnergyShieldStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery7", 39269, "Resolute Triune Guard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery8", 35177, "Rugged Triune Guard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery9", 30931, "Tempered Triune Guard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery10", 7901, "Stalwart Triune Guard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery11", 53859, "Hardened Triune Guard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery12", 61335, "Dauntless Triune Guard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery13", 52056, "Unyielding Triune Guard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedArmourEvasionEnergyShieldStunRecovery14", 34169, "Invincible Triune Guard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedEnergyShieldPercentAndStunRecovery", "LocalIncreasedEnergyShieldPercentAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery7", 8642, "Resolute Spellguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery8", 33320, "Rugged Spellguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery9", 6498, "Tempered Spellguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery10", 10448, "Stalwart Spellguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery11", 43992, "Hardened Spellguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery12", 31986, "Dauntless Spellguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery13", 8528, "Unyielding Spellguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedEnergyShieldPercentAndStunRecovery14", 14913, "Invincible Spellguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedEvasionAndEnergyShieldAndStunRecovery", "LocalIncreasedEvasionAndEnergyShieldAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery7", 3387, "Resolute Veilguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery8", 40900, "Rugged Veilguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery9", 53681, "Tempered Veilguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery10", 46924, "Stalwart Veilguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery11", 10151, "Hardened Veilguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery12", 4864, "Dauntless Veilguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery13", 50736, "Unyielding Veilguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedEvasionAndEnergyShieldAndStunRecovery14", 47959, "Invincible Veilguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedEvasionRatingPercentAndStunRecovery", "LocalIncreasedEvasionRatingPercentAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery7", 50409, "Resolute Windguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery8", 26311, "Rugged Windguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery9", 3751, "Tempered Windguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery10", 16203, "Stalwart Windguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery11", 19573, "Hardened Windguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery12", 35392, "Dauntless Windguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery13", 37318, "Unyielding Windguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedEvasionRatingPercentAndStunRecovery14", 36783, "Invincible Windguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedPhysicalDamagePercentAndAccuracyRating", "LocalIncreasedPhysicalDamagePercentAndAccuracyRating8",
        [
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating9", 36917, "Resolute Edgecraft - Transcendent", 80, 83, 25, (201, 210)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating10", 5629, "Rugged Edgecraft - Transcendent", 84, 87, 21, (211, 220)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating11", 31990, "Tempered Edgecraft - Transcendent", 88, 91, 17, (221, 230)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating12", 10999, "Stalwart Edgecraft - Transcendent", 92, 95, 13, (231, 240)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating13", 37748, "Hardened Edgecraft - Transcendent", 96, 99, 10, (241, 250)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating14", 13672, "Dauntless Edgecraft - Transcendent", 100, 103, 7, (251, 260)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating15", 30789, "Unyielding Edgecraft - Transcendent", 104, 107, 5, (261, 270)),
            new("CustomBalanceLocalIncreasedPhysicalDamagePercentAndAccuracyRating16", 5791, "Invincible Edgecraft - Transcendent", 108, 111, 3, (271, 280)),
        ]),
        new("LocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery", "LocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery6",
        [
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery7", 3549, "Resolute Steelguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery8", 11044, "Rugged Steelguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery9", 58721, "Tempered Steelguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery10", 24335, "Stalwart Steelguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery11", 25672, "Hardened Steelguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery12", 54548, "Dauntless Steelguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery13", 36888, "Unyielding Steelguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercentAndStunRecovery14", 58410, "Invincible Steelguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("LocalIncreasedWardPercentAndStunRecovery", "LocalIncreasedWardPercentAndStunRecovery6_",
        [
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery7", 53316, "Resolute Glyphguard - Transcendent", 43, 45, 25, (18, 18)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery8", 32625, "Rugged Glyphguard - Transcendent", 46, 48, 21, (19, 19)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery9", 20582, "Tempered Glyphguard - Transcendent", 49, 51, 17, (20, 20)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery10", 47531, "Stalwart Glyphguard - Transcendent", 52, 54, 13, (21, 21)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery11", 33752, "Hardened Glyphguard - Transcendent", 55, 57, 10, (22, 22)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery12", 24752, "Dauntless Glyphguard - Transcendent", 58, 60, 7, (23, 23)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery13", 51288, "Unyielding Glyphguard - Transcendent", 61, 63, 5, (24, 24)),
            new("CustomBalanceLocalIncreasedWardPercentAndStunRecovery14", 56137, "Invincible Glyphguard - Transcendent", 64, 66, 3, (25, 25)),
        ]),
        new("Strength", "Strength9",
        [
            new("CustomBalanceStrength10", 14432, "of Resolute Titan - Transcendent", 56, 58, 25),
            new("CustomBalanceStrength11", 32178, "of Rugged Titan - Transcendent", 59, 61, 21),
            new("CustomBalanceStrength12", 51013, "of Tempered Titan - Transcendent", 62, 64, 17),
            new("CustomBalanceStrength13", 25279, "of Stalwart Titan - Transcendent", 65, 67, 13),
            new("CustomBalanceStrength14", 40163, "of Hardened Titan - Transcendent", 68, 70, 10),
            new("CustomBalanceStrength15", 13670, "of Dauntless Titan - Transcendent", 71, 73, 7),
            new("CustomBalanceStrength16", 32734, "of Unyielding Titan - Transcendent", 74, 76, 5),
            new("CustomBalanceStrength17", 40622, "of Invincible Titan - Transcendent", 77, 79, 3),
        ]),
        new("LocalIncreasedPhysicalDamageReductionRatingPercent", "LocalIncreasedPhysicalDamageReductionRatingPercent8_",
        [
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent9", 59260, "Resolute Ironwall - Transcendent", 111, 116, 25),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent10", 14259, "Rugged Ironwall - Transcendent", 117, 122, 21),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent11", 63451, "Tempered Ironwall - Transcendent", 123, 128, 17),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent12", 36662, "Stalwart Ironwall - Transcendent", 129, 134, 13),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent13", 25693, "Hardened Ironwall - Transcendent", 135, 140, 10),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent14", 64086, "Dauntless Ironwall - Transcendent", 141, 146, 7),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent15", 56114, "Unyielding Ironwall - Transcendent", 147, 152, 5),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRatingPercent16", 50196, "Invincible Ironwall - Transcendent", 153, 158, 3),
        ]),
        new("LocalIncreasedPhysicalDamageReductionRating", "LocalIncreasedPhysicalDamageReductionRating11",
        [
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating12", 42628, "Resolute Steelplate - Transcendent", 501, 525, 25),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating13", 35580, "Rugged Steelplate - Transcendent", 526, 550, 21),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating14", 28142, "Tempered Steelplate - Transcendent", 551, 575, 17),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating15", 54994, "Stalwart Steelplate - Transcendent", 576, 600, 13),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating16", 35618, "Hardened Steelplate - Transcendent", 601, 625, 10),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating17", 64691, "Dauntless Steelplate - Transcendent", 626, 650, 7),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating18", 14205, "Unyielding Steelplate - Transcendent", 651, 675, 5),
            new("CustomBalanceLocalIncreasedPhysicalDamageReductionRating19", 35256, "Invincible Steelplate - Transcendent", 676, 700, 3),
        ]),
        new("LifeRegeneration", "LifeRegeneration11____",
        [
            new("CustomBalanceLifeRegeneration12", 61921, "of Resolute Renewal - Transcendent", 10561, 11088, 25),
            new("CustomBalanceLifeRegeneration13", 56033, "of Rugged Renewal - Transcendent", 11089, 11616, 21),
            new("CustomBalanceLifeRegeneration14", 14268, "of Tempered Renewal - Transcendent", 11617, 12144, 17),
            new("CustomBalanceLifeRegeneration15", 5024, "of Stalwart Renewal - Transcendent", 12145, 12672, 13),
            new("CustomBalanceLifeRegeneration16", 62184, "of Hardened Renewal - Transcendent", 12673, 13200, 10),
            new("CustomBalanceLifeRegeneration17", 48148, "of Dauntless Renewal - Transcendent", 13201, 13728, 7),
            new("CustomBalanceLifeRegeneration18", 22003, "of Unyielding Renewal - Transcendent", 13729, 14256, 5),
            new("CustomBalanceLifeRegeneration19", 30465, "of Invincible Renewal - Transcendent", 14257, 14784, 3),
        ]),
        new("ChaosResist", "ChaosResist6",
        [
            new("CustomBalanceChaosResist7", 50016, "of Resolute Voidward - Transcendent", 36, 37, 25),
            new("CustomBalanceChaosResist8", 46205, "of Rugged Voidward - Transcendent", 38, 39, 21),
            new("CustomBalanceChaosResist9", 51063, "of Tempered Voidward - Transcendent", 40, 41, 17),
            new("CustomBalanceChaosResist10", 15208, "of Stalwart Voidward - Transcendent", 42, 43, 13),
            new("CustomBalanceChaosResist11", 31057, "of Hardened Voidward - Transcendent", 44, 45, 10),
            new("CustomBalanceChaosResist12", 50124, "of Dauntless Voidward - Transcendent", 46, 47, 7),
            new("CustomBalanceChaosResist13", 44725, "of Unyielding Voidward - Transcendent", 48, 49, 5),
            new("CustomBalanceChaosResist14", 32227, "of Invincible Voidward - Transcendent", 50, 51, 3),
        ]),
        new("StunRecovery", "StunRecovery6",
        [
            new("CustomBalanceStunRecovery7", 11725, "of Resolute Resolve - Transcendent", 29, 30, 25),
            new("CustomBalanceStunRecovery8", 31555, "of Rugged Resolve - Transcendent", 31, 32, 21),
            new("CustomBalanceStunRecovery9", 18153, "of Tempered Resolve - Transcendent", 33, 34, 17),
            new("CustomBalanceStunRecovery10", 6563, "of Stalwart Resolve - Transcendent", 35, 36, 13),
            new("CustomBalanceStunRecovery11", 43762, "of Hardened Resolve - Transcendent", 37, 38, 10),
            new("CustomBalanceStunRecovery12", 36593, "of Dauntless Resolve - Transcendent", 39, 40, 7),
            new("CustomBalanceStunRecovery13", 41966, "of Unyielding Resolve - Transcendent", 41, 42, 5),
            new("CustomBalanceStunRecovery14", 18443, "of Invincible Resolve - Transcendent", 43, 44, 3),
        ]),
        new("AttackerTakesDamage", "AttackerTakesDamage4",
        [
            new("CustomBalanceAttackerTakesDamage5", 33903, "Resolute Briar - Transcendent", 51, 53, 25, (0, 0)),
            new("CustomBalanceAttackerTakesDamage6", 2682, "Rugged Briar - Transcendent", 54, 56, 21, (0, 0)),
            new("CustomBalanceAttackerTakesDamage7", 47704, "Tempered Briar - Transcendent", 57, 59, 17, (0, 0)),
            new("CustomBalanceAttackerTakesDamage8", 42811, "Stalwart Briar - Transcendent", 60, 62, 13, (0, 0)),
            new("CustomBalanceAttackerTakesDamage9", 5302, "Hardened Briar - Transcendent", 63, 65, 10, (0, 0)),
            new("CustomBalanceAttackerTakesDamage10", 5218, "Dauntless Briar - Transcendent", 66, 68, 7, (0, 0)),
            new("CustomBalanceAttackerTakesDamage11", 1686, "Unyielding Briar - Transcendent", 69, 71, 5, (0, 0)),
            new("CustomBalanceAttackerTakesDamage12", 8534, "Invincible Briar - Transcendent", 72, 74, 3, (0, 0)),
        ]),
        new("ReducedLocalAttributeRequirements", "ReducedLocalAttributeRequirements2",
        [
            new("CustomBalanceReducedLocalAttributeRequirements3", 45794, "of Resolute Ease - Transcendent", -34, -34, 25),
            new("CustomBalanceReducedLocalAttributeRequirements4", 44927, "of Rugged Ease - Transcendent", -36, -36, 21),
            new("CustomBalanceReducedLocalAttributeRequirements5", 29176, "of Tempered Ease - Transcendent", -38, -38, 17),
            new("CustomBalanceReducedLocalAttributeRequirements6", 51546, "of Stalwart Ease - Transcendent", -40, -40, 13),
            new("CustomBalanceReducedLocalAttributeRequirements7", 16540, "of Hardened Ease - Transcendent", -42, -42, 10),
            new("CustomBalanceReducedLocalAttributeRequirements8", 39053, "of Dauntless Ease - Transcendent", -44, -44, 7),
            new("CustomBalanceReducedLocalAttributeRequirements9", 53660, "of Unyielding Ease - Transcendent", -46, -46, 5),
            new("CustomBalanceReducedLocalAttributeRequirements10", 13484, "of Invincible Ease - Transcendent", -48, -48, 3),
        ]),
        new("AdditionalPhysicalDamageReduction", "AdditionalPhysicalDamageReduction5_",
        [
            new("CustomBalanceAdditionalPhysicalDamageReduction6", 64287, "of Resolute Fortification - Transcendent", 9, 9, 25),
            new("CustomBalanceAdditionalPhysicalDamageReduction7", 13970, "of Rugged Fortification - Transcendent", 10, 10, 21),
            new("CustomBalanceAdditionalPhysicalDamageReduction8", 46425, "of Tempered Fortification - Transcendent", 11, 11, 17),
            new("CustomBalanceAdditionalPhysicalDamageReduction9", 47591, "of Stalwart Fortification - Transcendent", 12, 12, 13),
            new("CustomBalanceAdditionalPhysicalDamageReduction10", 20309, "of Hardened Fortification - Transcendent", 13, 13, 10),
            new("CustomBalanceAdditionalPhysicalDamageReduction11", 23573, "of Dauntless Fortification - Transcendent", 14, 14, 7),
            new("CustomBalanceAdditionalPhysicalDamageReduction12", 29282, "of Unyielding Fortification - Transcendent", 15, 15, 5),
            new("CustomBalanceAdditionalPhysicalDamageReduction13", 63707, "of Invincible Fortification - Transcendent", 16, 16, 3),
        ]),
    ];

    /// <summary>Four tiers per rank in every family (owner, December 29: T4–T1 everywhere, T1 the best and rarest). The
    /// hand-made families above keep their eight rows of data; only tiers 2, 4, 6 and 8 of each (old T7, T5, T3, T1)
    /// roll, as T4–T1 with the weights of the generated families. An old tier still on a saved item becomes the tier
    /// above it (<see cref="RetiredTierOf"/>).</summary>
    internal static readonly int[] KeptTiers = [1, 3, 5, 7];
    static readonly int[] KeptWeights = [46, 30, 17, 8];

    /// <summary>The kept tier a retired tier index (0, 2, 4, 6) turns into: the one just above it.</summary>
    static int RetiredTierOf(int index) => index + 1;

    static readonly (string Series, string Adjective, ushort[] Hashes)[] HigherSeries =
    [
        ("Ascendant", "Ascended",
        [
            26598, 21676, 21250, 33441, 64841, 50353, 22766, 7255, 9902, 63066, 11605, 47724, 14139, 58428, 8260, 864,
            63933, 62259, 51992, 41552, 33659, 39673, 40151, 37737, 1651, 14751, 28826, 35484, 62643, 23298, 35923, 39490,
            63188, 23179, 23710, 35736, 24269, 47960, 51137, 56034, 44961, 55820, 42029, 39670, 48319, 21653, 53535, 20011,
            3502, 55140, 5002, 33281, 52589, 26277, 47891, 19905, 13215, 3354, 49439, 59321, 42753, 33009, 33458, 12613,
            38203, 7801, 42501, 29869, 34992, 1298, 31186, 31290, 39777, 35730, 52261, 38374, 304, 12651, 50197, 15776,
            46488, 41595, 26995, 20404, 46387, 6485, 42837, 60886, 60944, 20442, 56345, 32426, 34611, 15301, 38431, 16883,
            9212, 1883, 48266, 16230, 47452, 1655, 59668, 3830, 25910, 32871, 55086, 24645, 29438, 4334, 17511, 51746,
            16338, 2147, 516, 3818, 48779, 59982, 39098, 31827, 34057, 39507, 44863, 5404, 39073, 11589, 13982, 38019,
            42026, 26059, 4730, 17388, 12938, 24058, 36151, 61266, 40574, 32108, 9410, 7459, 9113, 50462, 7400, 45268,
            52856, 17013, 49326, 45546, 13865, 1257, 4143, 16740, 44395, 30916, 47948, 15311, 6621, 19580, 28325, 43459,
            46136, 23460, 33107, 60418, 53146, 31414, 53369, 42730, 58429, 52804, 55806, 17757, 57624, 48884, 13344, 18547,
            63232, 8039, 888, 41312, 1452, 43421, 23590, 40422, 50641, 29490, 21331, 20850, 35958, 53464, 54033, 1906,
            50050, 5875, 25717, 5368, 2164, 26278, 6736, 60316, 53066, 18626, 51875, 42777, 46443, 27132, 51662, 50767,
            38247, 51112, 57679, 10421, 57852, 23056, 48706, 47064, 51311, 42070, 60574, 32437, 45531, 50570, 48247, 49456,
        ]),
        ("Exalted", "Exalted",
        [
            35308, 44985, 22333, 31245, 61665, 42389, 42701, 42578, 60469, 10434, 30094, 47918, 39568, 15944, 31849, 1281,
            46650, 39154, 53571, 29954, 28208, 2919, 55617, 6151, 16290, 54568, 9100, 33064, 1869, 7160, 6917, 26111,
            22671, 49066, 42778, 38732, 5681, 59007, 58493, 30053, 52290, 63128, 11021, 4319, 24864, 42768, 52818, 21576,
            20441, 46347, 38793, 417, 44727, 17200, 57774, 56252, 29833, 63737, 29708, 37700, 17856, 11941, 50808, 6614,
            33610, 23690, 39004, 63649, 33409, 57279, 49492, 46492, 13178, 28875, 20646, 53737, 55255, 29078, 37849, 45522,
            53588, 37052, 10881, 51683, 10969, 21772, 55043, 1247, 13524, 64046, 46737, 8471, 59445, 31032, 35033, 63086,
            53856, 27301, 43567, 5913, 62615, 52816, 61826, 51000, 56832, 31533, 40296, 44373, 35294, 13012, 19602, 45480,
            15373, 55071, 15509, 47237, 19880, 27845, 11542, 23257, 1115, 56562, 16263, 45659, 30400, 63335, 10659, 54750,
            16933, 35785, 43393, 965, 16709, 30085, 37239, 29644, 64095, 16481, 37015, 63798, 18628, 12868, 21014, 54809,
            54361, 37809, 40623, 8233, 49673, 65117, 25624, 33693, 44850, 16309, 778, 24717, 54499, 16913, 31346, 27765,
            26297, 22913, 37146, 43623, 50737, 64999, 31699, 51106, 41420, 9619, 12817, 52397, 44491, 7964, 23841, 44078,
            4915, 20852, 46940, 56332, 22347, 28680, 33071, 37941, 57415, 27632, 54677, 48039, 28965, 59923, 33268, 7326,
            37679, 59646, 53636, 28232, 55077, 55982, 8417, 19092, 23912, 46854, 26810, 54375, 18931, 22800, 13855, 6227,
            47229, 41226, 5383, 44490, 58268, 58107, 8845, 32626, 33145, 46619, 40873, 19607, 51225, 6157, 19870, 14355,
        ]),
        ("Mythic", "Mythic",
        [
            14322, 6688, 24153, 13838, 17091, 52562, 44574, 39383, 54557, 35586, 11288, 8888, 43958, 48320, 17472, 45762,
            36677, 45215, 9160, 22689, 20134, 61868, 50709, 48885, 15248, 37901, 28546, 48782, 46720, 52236, 39003, 51261,
            18155, 27034, 23120, 48841, 21105, 3497, 4989, 39880, 6534, 22860, 46433, 45969, 7902, 30356, 15187, 19428,
            51588, 23312, 15400, 53283, 63634, 49473, 62381, 23117, 25491, 34853, 38881, 43614, 14402, 32901, 52230, 24891,
            45185, 26398, 28537, 27354, 59983, 55991, 19974, 45909, 39996, 18250, 36688, 19186, 33169, 27880, 60128, 40291,
            40119, 38345, 63044, 27080, 42077, 42353, 32821, 9237, 41175, 12762, 48248, 32548, 54729, 33587, 4726, 22117,
            18932, 23240, 44268, 40931, 37685, 17695, 61785, 29233, 40464, 28850, 41508, 54347, 62932, 11035, 57008, 1721,
            48155, 12945, 14498, 9040, 10422, 32689, 7445, 12321, 5937, 29335, 12493, 44686, 757, 64257, 21225, 17594,
            49582, 16275, 39286, 62390, 17316, 13624, 20018, 19461, 3678, 6591, 28292, 39246, 18739, 20177, 21607, 29782,
            14296, 16938, 25140, 47955, 54680, 59483, 6106, 15146, 43055, 41947, 38711, 1414, 12229, 8031, 13064, 12018,
            39062, 17698, 10609, 47195, 33589, 38983, 62435, 19334, 15527, 57080, 11847, 34300, 1266, 52702, 1369, 13272,
            64484, 13074, 55651, 13817, 30426, 34871, 22964, 60310, 5308, 18621, 44075, 14992, 27551, 46476, 51087, 50815,
            10690, 16282, 13795, 9963, 16125, 48886, 15562, 33511, 13662, 61636, 45675, 28035, 6914, 11162, 53198, 53872,
            16434, 45324, 53767, 23226, 6209, 61915, 47934, 60269, 6069, 9799, 41554, 1016, 9704, 59220, 64294, 20628,
        ]),
        ("Eternal", "Eternal",
        [
            52079, 43925, 60239, 29537, 32832, 36872, 57745, 42267, 53290, 36257, 41678, 60244, 27910, 28943, 42920, 32688,
            14691, 52733, 22070, 24351, 3398, 11343, 3894, 57164, 32925, 25127, 56545, 19726, 43362, 54470, 35738, 16884,
            22089, 43276, 18488, 39222, 41043, 7189, 51612, 36484, 23132, 12954, 55641, 25596, 21909, 15639, 16400, 37775,
            1748, 15732, 12193, 7116, 33363, 2996, 30990, 25430, 10922, 52435, 30387, 28386, 28063, 36657, 9447, 5683,
            6182, 42714, 26168, 33557, 43432, 13989, 42048, 12126, 53516, 42859, 32132, 54932, 37031, 37066, 7033, 21425,
            27865, 54394, 64180, 24159, 25421, 1032, 14919, 1137, 18663, 23867, 5151, 7178, 62283, 15999, 28105, 4435,
            36526, 28045, 65235, 7674, 49374, 12445, 37570, 53873, 14036, 34112, 9425, 22637, 29504, 12214, 21689, 13619,
            50069, 14881, 53994, 32008, 48253, 40499, 37688, 18376, 16495, 57577, 56663, 24349, 61846, 30716, 13681, 17786,
            39198, 55692, 19437, 56999, 8807, 42357, 35866, 34821, 36922, 49322, 23851, 7236, 12694, 64702, 33512, 32214,
            55118, 11690, 45005, 47893, 37117, 27046, 24575, 31383, 59368, 8631, 33021, 55248, 15485, 22755, 17708, 62956,
            41077, 59116, 12429, 45372, 42066, 46087, 29211, 24908, 5055, 46856, 32613, 31881, 37527, 26399, 19390, 60079,
            13920, 2346, 7968, 17114, 12819, 12820, 46198, 57796, 10540, 54486, 33989, 59263, 46113, 17971, 8138, 19107,
            27054, 38623, 31231, 12735, 8290, 5263, 46951, 61667, 50751, 4557, 61761, 36460, 50961, 8717, 27466, 3641,
            62290, 24359, 5022, 24732, 12606, 63670, 28258, 49474, 48713, 43512, 30288, 46822, 53878, 54235, 23461, 12738,
        ]),
    ];

#if CUSTOMBALANCE_CLIENT
    internal static System.Collections.Generic.Dictionary<ushort, int> TooltipTiers()
    {
        var ranks = new System.Collections.Generic.Dictionary<ushort, int>();
        int offset = 0;
        foreach (var family in AffixFamilies)
        {
            for (int k = 0; k < KeptTiers.Length; k++)
            {
                int i = KeptTiers[k], tier = KeptTiers.Length - k;
                ranks.Add(family.Tiers[i].Hash, tier);
                foreach (var series in HigherSeries) ranks.Add(series.Hashes[offset + i], tier);
            }
            offset += family.Tiers.Length;
        }
        return ranks;
    }
#else
    const int TierWeightMultiplier = 1;

    /// <summary>World drop weight of ranks I–V for each family, in the units of the world currency table (Chaos 42,
    /// Divine 0.85, Sacred 0.28). Each rank is as rare as a set price in Divine Orbs says (weight = 0.85 / price):
    /// 15, 25, 40, 60 and 100 Divines for ranks I–V (the farm value; the shop sells at the same price). No drop level: a lucky drop can happen anywhere in the game.</summary>
    internal static readonly double[] RankDropWeights = [0.0567, 0.034, 0.02125, 0.01417, 0.0085];

    /// <summary>Every ranked orb with its world drop weight.</summary>
    internal static IEnumerable<(string Id, double Weight)> DropWeights() =>
        Families.SelectMany(family => RankDropWeights.Select((weight, i) => (VariantId(family, i + 1), weight)));

    /// <summary>HASH16 of each variant's ItemVisualIdentity row in the client datpatch (rank icons), family by family in
    /// <see cref="Families"/> order, ranks I–V. Must match <c>advanced-crafting.datpatch.json</c>.</summary>
    static readonly ushort[] IconHashes =
    [
        60000, 60001, 60003, 60004, 60005,
        60006, 60007, 60009, 60010, 60011,
        60012, 60014, 60015, 60017, 60018,
        60019, 60020, 60021, 60022, 60023,
        60025, 60026, 60027, 60028, 60029,
        60030, 60031, 60033, 60034, 60035,
        60036, 60037, 60038, 60039, 60040,
        60041, 60042, 60043, 60044, 60048,
    ];

    /// <summary>The stock pool turned into rank <c>rank</c>'s affixes, as the ranked orbs roll them (null until
    /// <see cref="Register"/> ran). Ranked Harvest crafts use it too.</summary>
    internal static RankedPoolFunc? RankedPool;

    /// <summary>Each ranked affix's tier in its series, 1 the best (Craft Item labels it; tiers of equal values keep
    /// their own number and weight).</summary>
    internal static IReadOnlyDictionary<string, int> RankedTiers = new Dictionary<string, int>();

    /// <summary>The stock affix each generated ranked affix was made from, for the affixes whose effect is a granted skill
    /// or support (ScaledSupports reads the stock numbers there).</summary>
    internal static IReadOnlyDictionary<string, ModCatalog.Mod> GrantTemplates = new Dictionary<string, ModCatalog.Mod>();

    /// <summary>Without <paramref name="craftTags"/> (Harvest) only the normal series roll: Jun's unveiled families need the
    /// Veiled orbs and the Elevated series the ranked orbs (December 19 and 20; the orbs call AdjustPool with
    /// <c>elevated</c>). Craft Item passes
    /// the base's tags (<paramref name="craftTags"/>) and also gets the Elevated series of the families it can roll and
    /// the unveiled families with a spawn weight for those tags.</summary>
    internal delegate (ModCatalog.Mod Mod, int Weight)[] RankedPoolFunc(IReadOnlyList<(ModCatalog.Mod Mod, int Weight)> pool,
        ModCatalog catalog, int rank, int itemLevel, IReadOnlySet<string>? craftTags = null);

    internal static void Register(IModContext mod)
    {
        var catalog = Program.Items;
        var affixes = AffixFamilies.Select(family => (
            Family: family,
            Template: catalog.Mods.ById(family.StockTopId)
                ?? throw new InvalidOperationException($"Missing affix template: {family.StockTopId}.")
        )).ToArray();
        // Hand-made families first (index = AffixFamilies index), then the generated ones from ranked-affixes.json.
        var families = new List<RankedFamily>();
        // Retired tiers (old saves): the retired Id under the kept tier's HASH16, so a saved item loads with the kept tier.
        var retired = new List<ModCatalog.Mod>();
        int tierOffset = 0;
        foreach (var (family, template) in affixes)
        {
            if (family.Tiers.Length != 8) throw new InvalidOperationException($"{family.StockTopId}: eight tiers of data expected.");
            var series = new ModCatalog.Mod[RankNames.Length][];
            for (int rank = 1; rank <= series.Length; rank++)
            {
                series[rank - 1] = KeptTiers.Select(i => CreateRankedMod(template, family.Tiers[i], tierOffset + i, rank)).ToArray();
                for (int i = 0; i < family.Tiers.Length; i++)
                    if (!KeptTiers.Contains(i))
                        retired.Add(series[rank - 1][Array.IndexOf(KeptTiers, RetiredTierOf(i))] with
                        {
                            Row = -1,
                            Id = CreateRankedMod(template, family.Tiers[i], tierOffset + i, rank).Id,
                        });
            }
            families.Add(new(series, [.. KeptWeights]));
            tierOffset += family.Tiers.Length;
        }
        var essenceTops = new Dictionary<string, int>(StringComparer.Ordinal);
        var essenceSlots = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        var generatedMembers = LoadGeneratedFamilies(mod, catalog, families, retired, essenceTops, essenceSlots);
        mod.Log($"Currency Crafting: {retired.Count} retired tiers (eight-tier families before December 29) load as the tier above them.");
        var rankedMods = families.SelectMany(family => family.Series).SelectMany(mods => mods).ToArray();
        var rankedTiers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var series in families.SelectMany(family => family.Series))
            for (int i = 0; i < series.Length; i++) rankedTiers[series[i].Id] = series.Length - i;
        RankedTiers = rankedTiers;
        if (rankedMods.Select(tier => tier.Hash).Distinct().Count() != rankedMods.Length ||
            rankedMods.Any(tier => catalog.Mods.ByHash(tier.Hash) is not null))
            throw new InvalidOperationException("Currency Crafting requires free modifier identifiers.");
        var junHashes = families.Where(f => f.Unveiled is not null).SelectMany(f => f.Series).SelectMany(s => s)
            .Select(m => (uint)m.Hash).ToHashSet();
        RankedPool = (pool, catalog, rank, itemLevel, craftTags) =>
            AdjustPool(pool, catalog, rank, itemLevel, families, generatedMembers, craftTags);

        var variants = new Dictionary<uint, (CurrencyFamily Family, int Rank)>();
        foreach (var family in Families)
        {
            var stock = catalog.Find(CurrencyPath + family.StockId)
                ?? throw new InvalidOperationException($"Missing base currency: {family.Name}.");
            for (int rank = 1; rank <= RankNames.Length; rank++)
            {
                string id = VariantId(family, rank);
                uint hash = ItemCatalog.ComputeHash32(id);
                if (catalog.ByHash(hash) is not null || !variants.TryAdd(hash, (family, rank)))
                    throw new InvalidOperationException($"Currency identifier already in use: {id}.");
                // The server sends each item's ItemVisualIdentity HASH16 and the client draws that icon, so the
                // variant needs its own visual (the datpatch's ItemVisualIdentity row), not the stock orb's.
                int familyIndex = Array.IndexOf(Families, family);
                ushort visual = IconHashes[familyIndex * RankNames.Length + rank - 1];
                string visualId = id[CurrencyPath.Length..];
                ItemCatalog.RegisterVisualOverlay(mod.Manifest.Id, visualId, visual);
                ItemCatalog.RegisterOverlay(mod.Manifest.Id, stock with
                {
                    Row = -1,
                    Id = id,
                    Hash = hash,
                    Name = $"{family.Name} {RankNames[rank - 1]}",
                    VisualIdentity = visual,
                    DropLevel = 1,
                });
            }
        }
        // Ranked essences: registered like the orbs, but never in a drop pool (owner: shop only).
        var essenceVariants = new Dictionary<uint, (EssenceFamily Family, int Rank)>();
        foreach (var family in EssenceFamilies)
        {
            if (catalog.Find(CurrencyPath + family.StockId) is not { } stock || !essenceSlots.ContainsKey(family.Key))
            {
                mod.Log($"Currency Crafting: no ranked {family.Name} (missing stock essence or ranked-affixes.json entry).");
                continue;
            }
            for (int rank = 1; rank <= RankNames.Length; rank++)
            {
                string id = EssenceVariantId(family, rank);
                uint hash = ItemCatalog.ComputeHash32(id);
                if (catalog.ByHash(hash) is not null || variants.ContainsKey(hash) || !essenceVariants.TryAdd(hash, (family, rank)))
                    throw new InvalidOperationException($"Currency identifier already in use: {id}.");
                ushort visual = family.Visuals[rank - 1];
                ItemCatalog.RegisterVisualOverlay(mod.Manifest.Id, id[CurrencyPath.Length..], visual);
                ItemCatalog.RegisterOverlay(mod.Manifest.Id, stock with
                {
                    Row = -1,
                    Id = id,
                    Hash = hash,
                    Name = $"{family.Name} {RankNames[rank - 1]}",
                    VisualIdentity = visual,
                    DropLevel = 1,
                });
            }
        }
        // Retired Ids first: for a HASH16 the last overlay wins, so the hash still names the kept tier.
        foreach (var alias in retired)
            ModCatalog.RegisterOverlay(mod.Manifest.Id, alias);
        foreach (var affix in rankedMods)
            ModCatalog.RegisterOverlay(mod.Manifest.Id, affix);
        // Ranked orbs join every currency drop roll with their own world weights.
        DropPoolOverlays.RegisterRange(mod.Manifest.Id,
            DropWeights().Select(drop => new DropPoolEntry(DropPoolCategory.Currency, drop.Id, drop.Weight)));
        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
        {
            if (essenceVariants.TryGetValue(currency.Hash, out var essence))
                return (target, random) =>
                {
                    if (target.ItemLevel < MinimumItemLevel)
                    {
                        _ = Program.Send(player, InstanceChat.ChatLine(
                            $"{essence.Family.Name} {RankNames[essence.Rank - 1]}: the item level is too low " +
                            $"({target.ItemLevel}; minimum {MinimumItemLevel})."), "0x0017 ranked essence refused: item level");
                        return null;
                    }
                    return RankedEssence(player, essence.Rank, target, random, families, generatedMembers, essenceTops,
                        essenceSlots[essence.Family.Key]);
                };
            if (!variants.TryGetValue(currency.Hash, out var variant)) return null;

            var mods = Game.ItemsFor(player).Mods;
            var rolls = Game.RollsFor(player);
            if (variant.Family.Key is "VeiledChaosOrb" or "VeiledExaltedOrb")
                return (target, random) =>
                {
                    if (target.ItemLevel < MinimumItemLevel)
                    {
                        _ = Program.Send(player, InstanceChat.ChatLine(
                            $"{variant.Family.Name} {RankNames[variant.Rank - 1]}: the item level is too low " +
                            $"({target.ItemLevel}; minimum {MinimumItemLevel})."), "0x0017 ranked orb refused: item level");
                        return null;
                    }
                    return Veiled(player, variant.Family.Key == "VeiledChaosOrb", variant.Rank, target, random, families,
                        generatedMembers, junHashes);
                };
            Func<Item, Random, Item?>? apply = variant.Family.Key switch
            {
                "ChaosOrb" => rolls.Chaos,
                "AlterationOrb" => rolls.Alter,
                "AugmentationOrb" => rolls.Augment,
                "RegalOrb" => rolls.Regal,
                "ExaltedOrb" => rolls.Exalted,
                "AlchemyOrb" => rolls.Alchemy,
                _ => null,
            };
            if (apply is null) return null;
            // The orb keeps its stock action (Chaos rerolls a rare, Alteration rerolls a magic item, Augmentation adds
            // to a magic item ...); only the affix pool changes, to its own series. When the item offers no ranked
            // family, the orb is refused (null: nothing is consumed) rather than rolling an item without explicits.
            return (target, random) =>
            {
                // Ranked orbs refuse items below the minimum item level (December 18): nothing is consumed.
                if (target.ItemLevel < MinimumItemLevel)
                {
                    // Tell the player why nothing happened (the stock refusal is silent).
                    _ = Program.Send(player, InstanceChat.ChatLine(
                        $"{variant.Family.Name} {RankNames[variant.Rank - 1]}: the item level is too low " +
                        $"({target.ItemLevel}; minimum {MinimumItemLevel})."), "0x0017 ranked orb refused: item level");
                    return null;
                }
                bool offered = false;
                var result = ItemRolls.WithAffixFilter(pool =>
                {
                    var adjusted = AdjustPool(pool, mods, variant.Rank, target.ItemLevel, families, generatedMembers, elevated: true);
                    offered |= adjusted.Length > 0;
                    return adjusted;
                }, () => apply(target, random));
                return offered ? result : null;
            };
        });
    }

    /// <summary>A ranked essence, after the stock essence (core EssenceCrafting): a normal or rare item of a class the
    /// essence has a modifier for becomes rare with that modifier's rank-N tier and the rest from the rank's pool (Elevated
    /// series included, as the ranked Chaos Orb). The stock refusals are kept: corrupted or mirrored items, a fractured
    /// modifier of the same family or three fractured ones on that side, meta-crafted items. Refused (nothing consumed)
    /// when the item offers no ranked family.</summary>
    static Item? RankedEssence(Player player, int rank, Item target, Random random, List<RankedFamily> families,
        Dictionary<string, int> generatedMembers, Dictionary<string, int> essenceTops, IReadOnlyDictionary<string, string> slots)
    {
        var catalog = Game.ItemsFor(player);
        var mods = catalog.Mods;
        var rolls = Game.RollsFor(player);
        if (target.Rarity is not (ItemRarity.Normal or ItemRarity.Rare) || !rolls.Modifiable(target) ||
            catalog.ByHash(target.TypeHash) is not { } type || !slots.TryGetValue(type.Class, out var stockMod) ||
            !essenceTops.TryGetValue(stockMod, out int index) ||
            mods.ByHash(families[index].Series[rank - 1][0].Hash) is not { } forced || forced.Domain != type.ModDomain ||
            forced.GenerationType is not (ItemRolls.Prefix or ItemRolls.Suffix)) return null;
        var fractured = target.FracturedIndexes();
        var fixedMods = target.Mods.Where((m, i) => fractured.Contains(i)).Select(m => mods.ByHash(m.Hash)).OfType<ModCatalog.Mod>().ToList();
        if (fixedMods.Any(m => m.Hash == forced.Hash || m.Families.Intersect(forced.Families).Any()) ||
            fixedMods.Count(m => m.GenerationType == forced.GenerationType) >= 3) return null;
        if (target.Mods.Where(m => m.Section == ModSection.Explicit).Any(m => mods.ByHash(m.Hash)?.Stats.Any(s =>
            s.Id is Stat.ItemGenerationCannotChangePrefixes or Stat.ItemGenerationCannotChangeSuffixes or
                Stat.ItemGenerationCannotRollAttackAffixes or Stat.ItemGenerationCannotRollCasterAffixes) == true)) return null;
        bool offered = false;
        var result = ItemRolls.WithAffixFilter(pool =>
        {
            var adjusted = AdjustPool(pool, mods, rank, target.ItemLevel, families, generatedMembers, elevated: true);
            offered |= adjusted.Length > 0;
            return adjusted;
        }, () => ItemRolls.ClearForesee(rolls.Roll(target, ItemRarity.Rare, random, guaranteed: forced) with { Identified = true }));
        return offered ? result : null;
    }

    /// <summary>The ranked Veiled orbs, after the stock ones (core VeiledOrbs): rare items of a class that can have veiled
    /// mods only. Chaos rerolls with the rank's pool and a guaranteed ranked Jun affix of that rank; Exalted removes a random
    /// affix, then adds a ranked Jun affix, and refuses an item that already has one. The Jun affix is unveiled at once.</summary>
    static Item? Veiled(Player player, bool chaos, int rank, Item target, Random random, List<RankedFamily> families,
        Dictionary<string, int> generatedMembers, HashSet<uint> junHashes)
    {
        var catalog = Game.ItemsFor(player);
        var mods = catalog.Mods;
        var rolls = Game.RollsFor(player);
        if (target.Rarity != ItemRarity.Rare || !rolls.Modifiable(target) ||
            catalog.ByHash(target.TypeHash) is not { CanHaveVeiledMods: true } type) return null;
        if (chaos)
        {
            var rules = new MetacraftRules(target, mods);
            var fractured = target.FracturedIndexes();
            var kept = target.Mods.Where((m, i) => m.Section == ModSection.Explicit && (fractured.Contains(i) || rules.Protected(i)))
                .Select(m => mods.ByHash(m.Hash)).OfType<ModCatalog.Mod>().ToList();
            if (JunAffix(mods, families, rank, type.Tags, target.ItemLevel, kept, rolls.RareMaxAffixes(target), random) is not { } jun)
                return null;
            // No Elevated series from the Veiled orbs (December 20).
            return ItemRolls.WithAffixFilter(pool => AdjustPool(pool, mods, rank, target.ItemLevel, families, generatedMembers),
                () => rolls.Roll(target, ItemRarity.Rare, random, guaranteed: jun, respectMetamods: true) with { Identified = true });
        }
        if (target.Mods.Any(m => m.Section == ModSection.Explicit && junHashes.Contains(m.Hash)) ||
            rolls.Annul(target, random) is not { } annulled) return null;
        var have = annulled.Mods.Where(m => m.Section == ModSection.Explicit)
            .Select(m => mods.ByHash(m.Hash)).OfType<ModCatalog.Mod>().ToList();
        return JunAffix(mods, families, rank, type.Tags, target.ItemLevel, have, rolls.RareMaxAffixes(annulled), random) is { } added
            ? rolls.AddExplicit(annulled, added, random) : null;
    }

    /// <summary>A veiled affix's spawn weight on a base with <paramref name="baseTags"/>. A Syndicate member's veiled affix
    /// ("Non-Channelling Skills have -8 to Total Mana Cost") spawns on the tag its veil gives ("elreon_veiled_prefix"), never
    /// on a base's own: it gets its weight for that tag (December 20: Veiled orbs and Craft Item offer them), unless
    /// it would do nothing there (a flask's own stat off a flask, a socketed-gem stat on an item without sockets). The
    /// base's own weight decides first, so an affix the base excludes stays out.</summary>
    internal static int VeiledWeight(ModCatalog.Mod m, IReadOnlySet<string> baseTags)
    {
        int own = m.WeightFor(baseTags);
        if (own > 0 || !m.SpawnWeights.Any(w => VeiledMemberTag(w.Tag))) return own;
        bool flask = baseTags.Contains("flask");
        bool socketless = flask || baseTags.Overlaps(["ring", "amulet", "belt", "jewel", "abyss_jewel"]);
        if (m.Stats.Any(st => Program.Stats.Name(st.Id) is var name
            && (!flask && name.StartsWith("local_flask", StringComparison.Ordinal)
                || socketless && name.StartsWith("local_", StringComparison.Ordinal) && name.Contains("socket", StringComparison.Ordinal))))
            return 0;
        // The first listed tag the item has decides, as in a roll: a weight-0 tag of the base listed before the veil's
        // tag (an item class the member excludes) keeps the affix out.
        foreach (var (tag, weight) in m.SpawnWeights)
            if (baseTags.Contains(tag) || VeiledMemberTag(tag)) return weight;
        return 0;
    }

    static bool VeiledMemberTag(string tag) =>
        tag.EndsWith("_veiled_prefix", StringComparison.Ordinal) || tag.EndsWith("_veiled_suffix", StringComparison.Ordinal);

    /// <summary>A ranked Jun affix of <paramref name="rank"/>: a family weighted by its members' spawn weights for the base,
    /// on a side below its cap, whose family the item does not have yet; then a tier by the family's tier weights.</summary>
    static ModCatalog.Mod? JunAffix(ModCatalog mods, List<RankedFamily> families, int rank, IReadOnlySet<string> tags, int itemLevel,
        IReadOnlyList<ModCatalog.Mod> have, (int Prefix, int Suffix) max, Random random)
    {
        var usedFamilies = have.SelectMany(m => m.Families).ToHashSet();
        var candidates = new List<(RankedFamily Family, long Weight)>();
        foreach (var family in families)
        {
            if (family.Unveiled is not { } members || !family.Offered) continue;
            var series = family.Series[rank - 1];
            int side = series[0].GenerationType;
            if (have.Count(h => h.GenerationType == side) >= (side == ItemRolls.Prefix ? max.Prefix : max.Suffix) ||
                itemLevel < Math.Min(series[0].Level, MaximumFamilyLevel) ||
                series[0].Families.Any(usedFamilies.Contains) || members.Any(m => m.Families.Any(usedFamilies.Contains))) continue;
            long weight = members.Where(m => m.Level <= itemLevel).Sum(m => (long)VeiledWeight(m, tags));
            if (weight > 0) candidates.Add((family, weight));
        }
        long total = candidates.Sum(c => c.Weight);
        if (total <= 0) return null;
        long pick = random.NextInt64(total);
        var chosen = candidates[^1].Family;
        foreach (var c in candidates)
        {
            if (pick < c.Weight) { chosen = c.Family; break; }
            pick -= c.Weight;
        }
        var tiers = chosen.Series[rank - 1];
        int tierPick = random.Next(chosen.Weights.Sum());
        for (int tier = 0; tier < tiers.Length; tier++)
        {
            if (tierPick < chosen.Weights[tier]) return mods.ByHash(tiers[tier].Hash);
            tierPick -= chosen.Weights[tier];
        }
        return mods.ByHash(tiers[^1].Hash);
    }

    /// <summary>One ranked family: <c>Series[rank - 1]</c> holds that rank's tiers, T4 first, and their weights.
    /// <c>Unveiled</c>: the Jun family's stock members. <c>ElevatedOf</c>: for an Elevated series, the stock
    /// members whose presence in the pool offers it (Craft Item only). <c>Offered</c>: false when no orb and no
    /// Craft Item page offers the family (<see cref="Unoffered"/>).</summary>
    sealed record RankedFamily(ModCatalog.Mod[][] Series, int[] Weights, ModCatalog.Mod[]? Unveiled = null,
        IReadOnlySet<string>? ElevatedOf = null, bool Offered = true);

    /// <summary>Stock affixes whose ranked copies no orb and no Craft Item page offers (owner, January 2). LocalExile
    /// summons an item's minions only for the stock affix Ids (LocalExile issue #2895), so a ranked "Trigger Level 10
    /// Summon Spectral Wolf on Kill" would summon nothing. Their tiers stay loaded, so an item that has one keeps it.</summary>
    static readonly HashSet<string> Unoffered = new(StringComparer.Ordinal) { "JunMasterVeiledWolfOnKill___" };

    /// <summary>Adds the generated families (tools/generate-ranked-affixes.py in the repository): every multi-tier base affix family
    /// without a hand-made series, with values and HASH16 matching the client datpatch. Returns stock Id to family index.</summary>
    static Dictionary<string, int> LoadGeneratedFamilies(IModContext mod, ItemCatalog catalog, List<RankedFamily> families,
        List<ModCatalog.Mod> retired, Dictionary<string, int> essenceTops, Dictionary<string, IReadOnlyDictionary<string, string>> essenceSlots)
    {
        var members = new Dictionary<string, int>(StringComparer.Ordinal);
        string path = System.IO.Path.Combine(mod.Folder, "ranked-affixes.json");
        if (!System.IO.File.Exists(path)) return members;
        using var document = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(path));
        int loaded = 0;
        var grantTemplates = new Dictionary<string, ModCatalog.Mod>(StringComparer.Ordinal);
        foreach (var family in document.RootElement.GetProperty("families").EnumerateArray())
        {
            string top = family.GetProperty("stockTop").GetString()!;
            if (catalog.Mods.ById(top) is not { } template)
            {
                mod.Log($"Currency Crafting: skipped generated family {top}, no such affix.");
                continue;
            }
            // The stock top's level gates the family, also when an Elevated row (level up to 90) is the template.
            int level = family.TryGetProperty("level", out var lv) ? lv.GetInt32() : template.Level;
            bool unveiled = family.TryGetProperty("unveiled", out var uv) && uv.ValueKind == System.Text.Json.JsonValueKind.True;
            bool elevated = family.TryGetProperty("elevated", out var ev) && ev.ValueKind == System.Text.Json.JsonValueKind.True;
            // An essence family is reached only through its ranked essence: never a pool member (some of Zeal's
            // modifiers are also natural affixes of another family).
            bool essence = family.TryGetProperty("essence", out var es) && es.ValueKind == System.Text.Json.JsonValueKind.True;
            bool grants = template.GrantedEffectLevels.Count > 0;
            // "Grants Level 22 Hatred", "Supported by Level 20 Faster Attacks": every tier holds one gem level
            // (tools/fix-ranked-levels.py) and grants that level's rows, not the stock level.
            int levelStat = grants ? ScaledSupports.GrantLevelStat(template) : -1;
            var series = family.GetProperty("ranks").EnumerateArray().Select(rank => rank.EnumerateArray().Select(tier =>
            {
                ushort hash = (ushort)tier.GetProperty("hash").GetInt32();
                var ranges = tier.GetProperty("ranges").EnumerateArray()
                    .Select(range => (Min: range[0].GetInt32(), Max: range[1].GetInt32())).ToArray();
                return template with
                {
                    Row = -hash,
                    Level = level,
                    Id = tier.GetProperty("id").GetString()!,
                    Hash = hash,
                    Name = tier.GetProperty("name").GetString()!,
                    SpawnWeights = [],
                    Stats = [.. template.Stats.Select((stat, i) =>
                        i < ranges.Length ? stat with { Min = ranges[i].Min, Max = ranges[i].Max } : stat)],
                    GrantedEffectLevels = levelStat >= 0 && levelStat < ranges.Length
                        ? ScaledSupports.AtLevel(template.GrantedEffectLevels, ranges[levelStat].Min)
                        : template.GrantedEffectLevels,
                };
            }).ToArray()).ToArray();
            if (grants)
                foreach (var ranked in series.SelectMany(s => s)) grantTemplates[ranked.Id] = template;
            // "retired": [old Id, kept Id] of the tiers removed when every family went to four tiers.
            if (family.TryGetProperty("retired", out var gone))
            {
                var byId = series.SelectMany(s => s).ToDictionary(m => m.Id, StringComparer.Ordinal);
                foreach (var pair in gone.EnumerateArray())
                    if (byId.TryGetValue(pair[1].GetString()!, out var kept))
                    {
                        retired.Add(kept with { Row = -1, Id = pair[0].GetString()! });
                        if (grants) grantTemplates[pair[0].GetString()!] = template;
                    }
            }
            int index = families.Count;
            var memberIds = family.GetProperty("members").EnumerateArray().Select(m => m.GetString()!).ToArray();
            families.Add(new(series, [.. family.GetProperty("weights").EnumerateArray().Select(w => w.GetInt32())],
                unveiled ? [.. memberIds.Select(catalog.Mods.ById).OfType<ModCatalog.Mod>()] : null,
                elevated ? memberIds.ToHashSet(StringComparer.Ordinal) : null, Offered: !Unoffered.Contains(top)));
            if (essence)
                essenceTops[top] = index;
            else if (!unveiled && !elevated)
                foreach (string member in memberIds)
                    members[member] = index;
            loaded++;
        }
        // Ranked essences: item class -> the stock modifier the essence guarantees (its family's stockTop).
        if (document.RootElement.TryGetProperty("essences", out var essences))
            foreach (var essence in essences.EnumerateArray())
                essenceSlots[essence.GetProperty("key").GetString()!] = essence.GetProperty("slots").EnumerateObject()
                    .ToDictionary(slot => slot.Name, slot => slot.Value.GetString()!, StringComparer.Ordinal);
        GrantTemplates = grantTemplates;
        mod.Log($"Currency Crafting: {loaded} generated affix families.");
        return members;
    }

    static ModCatalog.Mod CreateRankedMod(ModCatalog.Mod template, ExtendedTier tier, int index, int rank)
    {
        ushort hash = tier.Hash;
        string id = tier.Id;
        string name = tier.Name;
        if (rank > 1)
        {
            var (series, adjective, hashes) = HigherSeries[rank - 2];
            hash = hashes[index];
            id = $"{id}Rank{rank}";
            var baseName = name[..^" - Transcendent".Length];
            name = baseName.StartsWith("of ", StringComparison.Ordinal)
                ? $"of {adjective} {baseName[3..]} - {series}"
                : $"{adjective} {baseName} - {series}";
        }
        return template with
        {
            Row = -hash,
            Id = id,
            Hash = hash,
            Name = name,
            SpawnWeights = [],
            Stats = [.. template.Stats.Select((stat, statIndex) =>
            {
                var (min, max) = tier.Range(statIndex);
                int stride = min == 0 && max == 0 ? 0 : min < 0 ? -16 : (max - min + 1) * 8;
                int offset = stride * (rank - 1);
                return stat with { Min = min + offset, Max = max + offset };
            })],
        };
    }

    /// <summary>The pool of a rank. A covered family the base can roll, on an item at or above its stock T1's required
    /// level, is offered with only that rank's four tiers, T4 to T1, never another rank's. It keeps the summed weight
    /// of its stock tiers (about 1000 each), split by the ranked tier weights. Every stock affix is removed, including
    /// families without a ranked series (owner rule: no base affixes from a ranked orb).</summary>
    static (ModCatalog.Mod Mod, int Weight)[] AdjustPool(
        IReadOnlyList<(ModCatalog.Mod Mod, int Weight)> pool, ModCatalog catalog, int rank, int itemLevel,
        IReadOnlyList<RankedFamily> families, IReadOnlyDictionary<string, int> generatedMembers,
        IReadOnlySet<string>? craftTags = null, bool elevated = false)
    {
        var familyWeights = new long[families.Count];
        // Ranked orbs (December 20) also roll the Elevated series, on an item with the influence (its normal members
        // are in the pool), at a quarter of the weight its normal members bring.
        if (elevated && craftTags is null)
        {
            var poolWeights = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var entry in pool) poolWeights[entry.Mod.Id] = poolWeights.GetValueOrDefault(entry.Mod.Id) + entry.Weight;
            for (int i = 0; i < families.Count; i++)
                if (families[i].ElevatedOf is { } elevatedOf)
                    familyWeights[i] = elevatedOf.Sum(id => poolWeights.GetValueOrDefault(id)) / ElevatedWeightDivisor;
        }
        if (craftTags is not null)
        {
            var poolIds = pool.Select(p => p.Mod.Id).ToHashSet(StringComparer.Ordinal);
            var sides = pool.Select(p => p.Mod.GenerationType).ToHashSet();
            for (int i = 0; i < families.Count; i++)
            {
                if (families[i].Unveiled is { } unveiledMembers && sides.Contains(families[i].Series[0][0].GenerationType))
                    familyWeights[i] = unveiledMembers.Where(m => m.Level <= itemLevel).Sum(m => (long)VeiledWeight(m, craftTags));
                else if (families[i].ElevatedOf is { } elevatedOf && elevatedOf.Any(poolIds.Contains))
                    familyWeights[i] = 1000;
            }
        }
        var adjusted = new List<(ModCatalog.Mod Mod, int Weight)>(pool.Count);
        foreach (var entry in pool)
        {
            if (generatedMembers.TryGetValue(entry.Mod.Id, out int generated))
            {
                familyWeights[generated] += entry.Weight;
                continue;
            }
            for (int i = 0; i < AffixFamilies.Length; i++)
                if (AffixFamilies[i].StockTier(entry.Mod.Id) >= 0)
                {
                    familyWeights[i] += entry.Weight;
                    break;
                }
        }
        for (int i = 0; i < families.Count; i++)
        {
            var series = families[i].Series[rank - 1];
            if (!families[i].Offered || familyWeights[i] <= 0 || itemLevel < Math.Min(series[0].Level, MaximumFamilyLevel)) continue;
            var weights = families[i].Weights;
            long tierTotal = weights.Sum(w => (long)w);
            for (int tier = 0; tier < series.Length; tier++)
                if (catalog.ByHash(series[tier].Hash) is { } extended)
                {
                    long weight = familyWeights[i] * weights[tier] / tierTotal * TierWeightMultiplier;
                    adjusted.Add((extended, (int)Math.Clamp(weight, 1, int.MaxValue)));
                }
        }
        return [.. adjusted];
    }
#endif
}
