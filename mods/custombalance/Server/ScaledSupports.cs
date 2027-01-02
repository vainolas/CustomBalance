using GameServer.Core.Protocol.Instance;

/// <summary>
/// Socketed-gem modifiers that work through a support of their own (an essence's "Socketed Gems have +3.5% Critical Strike
/// Chance", the influence and Delve socketed bonuses, the synthesis reservation and mana multiplier implicits) show a number
/// the server never reads: it lays the support's own stats over the skill, and those equal the stock number. A ranked
/// affix or a ranked synthesis implicit shows a scaled number, so the supports of these modifiers take the item's rolled
/// value in place of the stock one. A support stat held with the opposite sign (reduced reservation shows -30 and applies
/// +30% efficiency) takes the roll with its sign flipped; a mana multiplier shown in percent is the support's cost
/// multiplier. Level stats are left to the gem level.
/// Item-granted skills are indexed when the Game module loads, before this mod registers its ranked affixes, so the index
/// is rebuilt once they are in the catalog (without it a ranked "Grants Level X" affix grants nothing).
/// </summary>
static class ScaledSupports
{
    internal static void Register(IModContext mod)
    {
        GameHooks.Supports.Add(mod.Manifest.Id, (player, host, supports) => Apply(Game.ItemsFor(player).Mods, host, supports));
        Game.LoadWornGrantedSkillsData();
    }

    static IReadOnlyList<GemSupports.Applied> Apply(ModCatalog mods, Item host, IReadOnlyList<GemSupports.Applied> supports)
    {
        List<GemSupports.Applied>? result = null;
        for (int s = 0; s < supports.Count; s++)
        {
            var applied = supports[s];
            if (applied.Gem.ItemModifierId is not { } id || Rescaled(mods, host, id, applied) is not { } rescaled) continue;
            result ??= [.. supports];
            result[s] = rescaled;
        }
        return result ?? supports;
    }

    /// <summary>The support with each stock number of its modifier's display stats replaced by the item's roll, or null
    /// when the modifier on the item is not scaled.</summary>
    static GemSupports.Applied? Rescaled(ModCatalog mods, Item host, string id, GemSupports.Applied applied)
    {
        if (mods.ById(id) is not { } row) return null;
        // A ranked affix keeps its stock numbers in the affix it was made from; a synthesis implicit is the stock row.
        var template = CurrencyCrafting.GrantTemplates.TryGetValue(id, out var stock) ? stock : row;
        ItemMod? rolled = null;
        foreach (var itemMod in host.Mods)
            if (itemMod.Hash == row.Hash) { rolled = itemMod; break; }
        if (rolled is null) return null;
        List<(int Stock, int Rolled)>? pairs = null;
        int? costMultiplier = null;
        for (int i = 0; i < template.Stats.Count && i < rolled.Values.Count; i++)
        {
            var stat = template.Stats[i];
            int value = rolled.Values[i];
            // Only a fixed stock number can be told apart from the support's other numbers.
            if (stat.Min != stat.Max || stat.Min == 0 || value == stat.Min || IsLevel(stat.Name)) continue;
            if (SynthesisOrbs.AroundHundred(stat))
            {
                // Items synthesised before the mana multiplier scaled around 100 carry the multiplied number (384).
                if (value > 100 && stat.Min < 100)
                    value = (int)Math.Round(100 + (stat.Min - 100) * (value / (double)stat.Min), MidpointRounding.AwayFromZero);
                if (applied.CostMultiplier == stat.Min) costMultiplier = value;
                continue;
            }
            (pairs ??= []).Add((stat.Min, value));
        }
        if (pairs is null && costMultiplier is null) return null;
        var stats = new (uint Key, int Value)[applied.Stats.Count];
        bool changed = costMultiplier is not null;
        for (int k = 0; k < stats.Length; k++)
        {
            var (key, value) = applied.Stats[k];
            int scaled = value;
            if (pairs is not null)
            {
                foreach (var (stockValue, roll) in pairs)
                    if (value == stockValue) { scaled = roll; break; }
                if (scaled == value)
                    foreach (var (stockValue, roll) in pairs)
                        if (value == -stockValue) { scaled = -roll; break; }
            }
            changed |= scaled != value;
            stats[k] = (key, scaled);
        }
        return changed ? applied with { Stats = stats, CostMultiplier = costMultiplier ?? applied.CostMultiplier } : null;
    }

    /// <summary>A display stat naming a gem level: the level picks the support's row, its numbers stay.</summary>
    static bool IsLevel(string name) =>
        name.Contains("level", StringComparison.Ordinal) || name.Contains("supported_by", StringComparison.Ordinal);
}
