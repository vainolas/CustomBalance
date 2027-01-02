public sealed class CustomBalance : IMod
{
    public void Load(IModContext mod)
    {
        var settings = mod.Settings<CustomBalanceSettings>();
        // First: the loot rules below size their stacks with BigStacks.Of.
        if (settings.BigStacks) BigStacks.Register(mod);
        // First of the drop handlers: it scales only the rewards the league modules added to a kill.
        HiddenMapStats.Register(mod);
        MechanicLoot.Register(mod, settings.AffixLoot);
        if (settings.MapChisels) MechanicFocus.Register(mod);
        if (settings.Scarabs)
        {
            BreachScarab.Register(mod);
            AnarchyScarab.Register(mod);
            CombinedScarabs.Register(mod);
        }
        if (settings.Scarabs) RiskScarab.Register(mod, settings.MapChisels);
        // After the Risk scarabs: their affixes count toward the chisel reward's difficulty share.
        if (settings.MapChisels) AvariceScaling.Register(mod);
        // After the Risk scarabs, whose modifiers count toward the map's difficulty.
        if (settings.AffixLoot) WombgiftDifficulty.Register(mod);

        if (settings.PantheonTouched)
        {
            PantheonLoot.EnableLevelingTouches(mod.Manifest.Id);
            GameEvents.MapOpening.Add(mod.Manifest.Id, PantheonLoot.BlockAddedTouchedMonsters);
        }
        MapAndMonsterLoot.Register(mod, settings);
        if (settings.AffixLoot || settings.MapChisels) BreachMonsterLoot.Register(mod);
        EncounterLoot.Register(mod, settings);
        if (settings.EncounterRewards) LeagueEncounterRewards.Register(mod);
        ItemQuantityAffix.Register(mod);
        LegacyQuantityUniques.Register(mod);
        if (settings.AdvancedCrafting) CurrencyCrafting.Register(mod);
        if (settings.LegendaryCrafting) LegendaryCrafting.Register(mod);
        if (settings.AdvancedCrafting && settings.RankedHarvest) HarvestRanked.Register(mod);
        if (settings.AdvancedCrafting && settings.RankedShop) RankedShop.Register(mod);
        if (settings.MapLoot) RareJackpots.Register(mod);
        if (settings.MapLoot) AreaCardWeights.Register(mod);
        // Before ground stacking: a discarded drop never joins a stack.
        if (settings.LootCleanup) LootCleanup.Register(mod, settings.JunkUniqueBases,
            settings.JunkCurrencies, settings.JunkScarabs, settings.JunkDivinationCards);
        if (settings.GroundStacking) GroundStacking.Register(mod);
        if (settings.CraftItem) CraftItem.Register(mod);
        GemLevelDisplay.Register(mod);
        StatRefreshAfterReload.Register(mod);
        if (settings.PobImport) PobImport.Register(mod);
        if (settings.AllflameEconomy) AllflameEconomy.Register(mod);
        if (settings.PortalsOnDeath) DeathPortals.Register(mod);
        if (settings.RingAuraCorruptions) RingAuraCorruptions.Register(mod);
        if (settings.RestoredFlaskSuffixes) RestoredFlaskSuffixes.Register(mod);
        if (settings.SynthesisOrbs) SynthesisOrbs.Register(mod);
        if (settings.SynthesisedDrops) SynthesisedDrops.Register(mod);
        // After every added affix: scaled socketed-gem affixes apply their rolls, and item-granted skills are indexed again.
        ScaledSupports.Register(mod);
        if (settings.PetPickup) PetPickup.Register(mod, settings.JunkCurrencies, settings.JunkScarabs);
        // Last of the map-opening changes: it steers the box weights every other change set.
        if (settings.Scarabs && settings.MapChisels) ChiselStrongboxes.Register(mod);
        // Temporary: fog difficulty and its pay on delirious maps, until LocalExile does it.
        DeliriousMaps.Register(mod);
        // Last of the loot changes: lower tiers keep a share of everything the others made.
        TierRewards.Register(mod);

        if (settings.Gems)
            GameEvents.GemLevelStats.Add(mod.Manifest.Id, (effect, _, stats) =>
            {
                if (effect == BalanceData.PenanceBrandEffectId)
                    foreach (var (stat, value) in BalanceData.PenanceBrandStats)
                        stats[stat] = value;
            });
    }
}

public sealed class CustomBalanceSettings
{
    public bool Gems { get; set; }
    public bool Scarabs { get; set; }
    public bool MapChisels { get; set; }
    public bool AffixLoot { get; set; }
    public bool MapLoot { get; set; }
    public bool EncounterRewards { get; set; }
    public bool PantheonTouched { get; set; }
    public bool AdvancedCrafting { get; set; }
    public bool LegendaryCrafting { get; set; }
    public bool RankedHarvest { get; set; }
    public bool RankedShop { get; set; }
    public bool GroundStacking { get; set; }
    public bool LootCleanup { get; set; }
    public List<string> JunkUniqueBases { get; set; } = [];
    public List<string> JunkCurrencies { get; set; } = [];
    public List<string> JunkScarabs { get; set; } = [];
    public List<string> JunkDivinationCards { get; set; } = [];
    public bool CraftItem { get; set; }
    public bool PobImport { get; set; }
    public bool AllflameEconomy { get; set; }
    public bool PortalsOnDeath { get; set; }
    public bool RingAuraCorruptions { get; set; }
    public bool RestoredFlaskSuffixes { get; set; }
    public bool SynthesisOrbs { get; set; }
    public bool SynthesisedDrops { get; set; }
    public bool PetPickup { get; set; }
    public bool BigStacks { get; set; }
}
