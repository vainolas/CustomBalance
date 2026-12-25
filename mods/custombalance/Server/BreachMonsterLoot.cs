using GameServer.Core.Protocol.Instance;

/// <summary>
/// Breach monsters take a juiced map's loot bonuses more slowly (owner, December 23): a Breach Scarab of Instability
/// brings hundreds of monsters, so the chisels and the difficulty past a typical T16 multiplied far more loot on a
/// Breach map than on any other (T16.5, 2 Breach Instability, 2 Risk, Wisps, 100 Avarice: about 320 Divine Orbs net,
/// three times any other juiced setup). A Breach monster gets <see cref="BalanceData.BreachMonsterJuicePower"/> of each
/// factor (a square root): the difficulty quantity above <see cref="BalanceData.BreachMonsterDifficultyFloor"/>, and the
/// map's More Currency, More Scarabs and More Divination Cards (its affixes and the chisels). An alch-and-go T16 keeps
/// its Breach loot apart from <see cref="BalanceData.BreachShare"/>, and the map's own monsters keep every bonus.
/// </summary>
static class BreachMonsterLoot
{
    const string BreachMonsters = "Metadata/Monsters/Breach/";
    static readonly HashSet<string> OrdinaryCurrency = ItemDrops.Currency.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);

    internal static void Register(IModContext mod) => GameEvents.Drops.Add(mod.Manifest.Id, Apply);

    static void Apply(DropRoll roll)
    {
        if (!roll.Monster.VarietyId.StartsWith(BreachMonsters, StringComparison.Ordinal)) return;
        var player = roll.Player;
        if (player.Instance?.Map is not { } map || map.Area.Hash16 != player.Layout.Hash) return;
        var mods = Game.MapModsOf(player) ?? map.Mods;
        double difficulty = 1 + BalanceData.DifficultyQuantityPerPoint * MapAffixDifficulty.Points(map.Mods, mods);
        roll.Quantity *= BalanceData.BreachShare * Keep(difficulty / BalanceData.BreachMonsterDifficultyFloor);
        double currency = Keep(BalanceData.MoreCurrencyFactor(mods));
        double scarabs = Keep(Factor(mods, Stat.MapScarabDropChancePlusPctFinalFromUberMod, Stat.MapUnscaledScarabDropChancePlusPctFinalFromUberMod));
        double cards = Keep(Factor(mods, Stat.MapDivinationCardDropChancePlusPct));
        if (currency >= 1 && scarabs >= 1 && cards >= 1) return;
        roll.Changes.Add((drop, rng) =>
        {
            double keep = drop.Type.Class == "DivinationCard" ? cards
                : drop.Type.Id.StartsWith("Metadata/Items/Scarabs/", StringComparison.Ordinal) ? scarabs
                : OrdinaryCurrency.Contains(drop.Type.Id) ? currency : 1;
            return keep >= 1 || rng.NextDouble() < keep ? [drop] : [];
        });
    }

    static double Factor(MapMods mods, params uint[] ids)
    {
        double factor = 1;
        foreach (uint id in ids) factor *= Math.Max(0, 100 + mods.Get(id)) / 100.0;
        return factor;
    }

    /// <summary>The share of a factor a Breach monster keeps, so that it gets the factor to <see cref="BalanceData.BreachMonsterJuicePower"/>.</summary>
    static double Keep(double factor) => factor > 1 ? Math.Pow(factor, BalanceData.BreachMonsterJuicePower - 1) : 1;
}
