using GameServer.Core.Protocol.Instance;

/// <summary>Map portals close only on deaths (owner, December 29): entering and leaving a map costs no portal, and each
/// death in the map closes one, so a party that never dies keeps its six portals and can come back to loot. The server
/// already has this rule (the map stat <c>map_portals_expire_on_death_instead</c>, which also turns off timed portal
/// expiry); the mod gives it to every map opened from a Map Device.</summary>
static class DeathPortals
{
    internal static void Register(IModContext mod) => GameEvents.MapOpening.Add(mod.Manifest.Id, OnDeathOnly);

    static void OnDeathOnly(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        if (opening.Mods.Fragments.GetValueOrDefault(Stat.MapPortalsExpireOnDeathInstead) > 0) return;
        request.Opening = opening with { Mods = opening.Mods.WithFragmentStat(Stat.MapPortalsExpireOnDeathInstead, 1) };
    }
}
