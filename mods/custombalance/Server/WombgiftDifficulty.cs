using GameServer.Core.Protocol.Instance;

/// <summary>
/// Breach's Wombgifts grow with the map's difficulty like the other league mechanics' rewards (<see cref="MechanicLoot"/>,
/// owner, December 21): a 2 Risk map dropped as many Wombgifts as an alch-and-go one while its Lifeforce, splinters,
/// essences and tainted currency grew up to three times. The Breach module reads the map's Wombgift quantity stat, so
/// the factor goes there when the map opens, after the Risk scarabs add their modifiers.
/// </summary>
static class WombgiftDifficulty
{
    internal static void Register(IModContext mod) => GameEvents.MapOpening.Add(mod.Manifest.Id, Scale);

    static void Scale(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        // BreachShare brings Breach's alch-and-go Wombgifts down with its monsters' loot.
        double factor = BalanceData.BreachShare * BalanceData.MechanicDifficultyFactor(MapAffixDifficulty.Points(opening.Mods, opening.Mods));
        int bonus = (int)Math.Round((factor - 1) * 100);
        if (bonus == 0) return;
        const uint stat = Stat.MapBreachWombgiftQuantityPlusPct;
        request.Opening = opening with
        {
            Mods = opening.Mods.WithFragmentStats(new Dictionary<uint, int> { [stat] = opening.Mods.Fragments.GetValueOrDefault(stat) + bonus }),
        };
    }
}
