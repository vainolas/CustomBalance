using GameServer.Core.Protocol.Instance;

/// <summary>
/// Synthesised items drop again (owner, December 29: this league had none). In the Synthesis memories (the four Distant
/// Memory maps) and in Cortex, part of the equipment monsters drop comes out Synthesised: its base implicits are replaced
/// by 1, 2 or 3 synthesis implicits (weights 70/25/5, the Orb of Synthesis's). Normal, magic and rare items all can;
/// uniques never. The rest of the loot is the server's own, as in the real Synthesised maps.
/// <list type="bullet">
/// <item>Map boss (a unique monster): every equipment drop is Synthesised, plus <see cref="BossExtraItems"/> more.</item>
/// <item>Other monsters: each equipment drop of a rare at <see cref="RareChance"/>, of a magic or normal monster at
/// <see cref="CommonChance"/>.</item>
/// <item>Item level: at most 84 in the memories; 85 in Cortex, the only place item level 85 synthesised items drop.</item>
/// </list>
/// The implicit pools are the item class lists of <c>synthesis-implicits.json</c> (the same as the Synthesis Orbs).
/// </summary>
static class SynthesisedDrops
{
    const string Cortex = "Synthesis_MapBoss";
    static readonly HashSet<string> Memories = new(StringComparer.Ordinal)
        { "Synthesis_MapGuardian1", "Synthesis_MapGuardian2", "Synthesis_MapGuardian3", "Synthesis_MapGuardian4" };

    const double RareChance = 0.30, CommonChance = 0.06;
    const int BossExtraItems = 2;
    const int MemoryLevelCap = 84, CortexLevel = 85;

    internal static void Register(IModContext mod)
    {
        if (SynthesisOrbs.CardPools.Count == 0) SynthesisOrbs.CardPools = SynthesisOrbs.LoadCardPools(mod);
        GameEvents.Drops.Add(mod.Manifest.Id, roll =>
        {
            string area = roll.Player.Layout.Id;
            bool cortex = area == Cortex;
            if (!cortex && !Memories.Contains(area)) return;
            bool boss = roll.Monster.Rarity == MonsterRarity.Unique;
            double chance = boss ? 1 : roll.Monster.Rarity == MonsterRarity.Rare ? RareChance : CommonChance;
            if (boss)
                for (int i = 0; i < BossExtraItems; i++)
                    if (RandomBase(roll.Player, roll.Monster.Level, Random.Shared) is { } extra) roll.RolledItems.Add(extra);
            var player = roll.Player;
            roll.Changes.Add((drop, random) =>
                random.NextDouble() < chance && Synthesise(player, drop, cortex, random) is { } made ? [made] : [drop]);
        });
    }

    /// <summary>A random non-unique base of a class with a synthesis pool that can drop at this level.</summary>
    static string? RandomBase(Player player, int level, Random random)
    {
        var bases = Game.ItemsFor(player).All
            .Where(t => SynthesisOrbs.CardPools.ContainsKey(t.Class) && t.DropLevel >= 1 && t.DropLevel <= level
                && !t.Id.Contains("Unique", StringComparison.Ordinal) && !t.Id.Contains("Talisman", StringComparison.Ordinal))
            .ToList();
        return bases.Count == 0 ? null : bases[random.Next(bases.Count)].Id;
    }

    static ItemDrops.Drop? Synthesise(Player player, ItemDrops.Drop drop, bool cortex, Random random)
    {
        var item = drop.Item;
        if (item.Synthesised || item.Rarity == ItemRarity.Unique || !SynthesisOrbs.CardPools.ContainsKey(drop.Type.Class))
            return null;
        int level = cortex ? CortexLevel : Math.Min((int)item.ItemLevel, MemoryLevelCap);
        var catalog = Game.ItemsFor(player);
        var rolls = Game.RollsFor(player);
        var pool = SynthesisOrbs.Pool(catalog.Mods, drop.Type, rolls.TagsWith(drop.Type, item.Influences), level);
        int count = SynthesisOrbs.WeightedIndex(SynthesisOrbs.CountWeights, random) + 1;
        var chosen = SynthesisOrbs.RollImplicits(catalog.Mods, pool, [], count, random);
        if (chosen.Count == 0) return null;
        return drop with
        {
            Item = item with
            {
                ItemLevel = (byte)level,
                Synthesised = true,
                Mods = [.. chosen.Select(m => m.Roll(ModSection.Implicit, random)),
                    .. item.Mods.Where(m => m.Section != ModSection.Implicit)],
            },
        };
    }
}
