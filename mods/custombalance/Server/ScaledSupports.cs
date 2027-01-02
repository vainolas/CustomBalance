using GameServer.Core.Protocol.Instance;

/// <summary>
/// Socketed-gem modifiers that work through a support of their own (an essence's "Socketed Gems have +3.5% Critical Strike
/// Chance", the influence and Delve socketed bonuses, the synthesis reservation and mana multiplier implicits) show a number
/// the server never reads: it lays the support's own stats over the skill, and those equal the stock number. A ranked
/// affix or a ranked synthesis implicit shows a scaled number, so the supports of these modifiers take the item's rolled
/// value in place of the stock one. A support stat held with the opposite sign (reduced reservation shows -30 and applies
/// +30% efficiency) takes the roll with its sign flipped; a mana multiplier shown in percent is the support's cost
/// multiplier. Level stats are left to the gem level.
/// A modifier that grants a gem at the level one of its stats shows ("Grants Level 22 Hatred", "Supported by Level 20
/// Faster Attacks") grants the level of its rows, whatever the item shows: <see cref="GrantLevelStat"/> finds that stat, the
/// ranked copies hold one level per tier and grant that level's rows, and ranked synthesis keeps the stock level.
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

    /// <summary>The stat of a granting modifier that shows the granted gem's level, or -1: named for a level, not a trigger
    /// chance, with a fixed value equal to the level of every row the modifier grants. tools/fix-ranked-levels.py applies
    /// the same rule to the ranked data.</summary>
    internal static int GrantLevelStat(ModCatalog.Mod mod)
    {
        var levels = Levels.Value;
        int level = -1;
        foreach (int row in mod.GrantedEffectLevels)
        {
            if (row < 0 || row >= levels.Rows.Count || level >= 0 && levels.Rows[row].Level != level) return -1;
            level = levels.Rows[row].Level;
        }
        int found = -1;
        for (int i = 0; level > 0 && i < mod.Stats.Count; i++)
        {
            var stat = mod.Stats[i];
            if (stat.Min != level || stat.Max != level || !IsLevel(stat.Name)
                || stat.Name.StartsWith("local_display_trigger_", StringComparison.Ordinal)) continue;
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }

    /// <summary>A modifier's granted rows at another level of the same effects. A row whose effect lacks that level stays.</summary>
    internal static IReadOnlyList<int> AtLevel(IReadOnlyList<int> rows, int level)
    {
        var levels = Levels.Value;
        return [.. rows.Select(row => row >= 0 && row < levels.Rows.Count
            && levels.ByLevel.TryGetValue((levels.Rows[row].Effect, level), out int moved) ? moved : row)];
    }

    sealed record LevelRows(List<(int Effect, int Level)> Rows, Dictionary<(int Effect, int Level), int> ByLevel);

    /// <summary>GrantedEffectsPerLevel: each row's effect and level, and the first row of each effect at each level.</summary>
    static readonly Lazy<LevelRows> Levels = new(() =>
    {
        var rows = new List<(int Effect, int Level)>();
        var byLevel = new Dictionary<(int Effect, int Level), int>();
        foreach (var row in GameServer.Core.ClientTables.TableOrEmpty("GrantedEffectsPerLevel"))
        {
            (int Effect, int Level) key = (row.IntOrNull("GrantedEffect") ?? -1, row.IntOrNull("Level") ?? 0);
            byLevel.TryAdd(key, rows.Count);
            rows.Add(key);
        }
        return new(rows, byLevel);
    });
}
