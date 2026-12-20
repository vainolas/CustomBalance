public sealed class CustomBalance : IMod
{
    public void Load(IModContext mod)
    {
        var settings = mod.Settings<CustomBalanceSettings>();
        if (settings.Scarabs)
        {
            BreachScarab.Register(mod);
            AnarchyScarab.Register(mod);
        }
        if (settings.MapChisels) AvariceScaling.Register(mod);
        if (settings.Scarabs) RiskScarab.Register(mod, settings.MapChisels);

        if (settings.PantheonTouched)
        {
            PantheonLoot.EnableLevelingTouches(mod.Manifest.Id);
            GameEvents.MapOpening.Add(mod.Manifest.Id, PantheonLoot.BlockAddedTouchedMonsters);
        }
        MapAndMonsterLoot.Register(mod, settings);
        EncounterLoot.Register(mod, settings);
        // After every map-opening handler that adds More Currency: it multiplies their total.
        if (settings.TierCurrency) TierCurrency.Register(mod);
        if (settings.AdvancedCrafting) CurrencyCrafting.Register(mod);
        if (settings.LegendaryCrafting) LegendaryCrafting.Register(mod);
        if (settings.AdvancedCrafting && settings.RankedHarvest) HarvestRanked.Register(mod);
        if (settings.AdvancedCrafting && settings.RankedShop) RankedShop.Register(mod);
        // Before ground stacking: a discarded drop never joins a stack.
        if (settings.LootCleanup) LootCleanup.Register(mod, settings.JunkUniqueBases,
            settings.JunkCurrencies.Concat(settings.JunkScarabs).Concat(settings.JunkDivinationCards));
        if (settings.GroundStacking) GroundStacking.Register(mod);
        if (settings.CraftItem) CraftItem.Register(mod);
        GemLevelDisplay.Register(mod);
        if (settings.PobImport) PobImport.Register(mod);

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
    public bool TierCurrency { get; set; } = true;
    public List<string> JunkUniqueBases { get; set; } = [];
    public List<string> JunkCurrencies { get; set; } = [];
    public List<string> JunkScarabs { get; set; } = [];
    public List<string> JunkDivinationCards { get; set; } = [];
    public bool CraftItem { get; set; }
    public bool PobImport { get; set; }
}
