#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;

/// <summary>Owner report (December 20): after the mod reloads, a character in game lost the stats of items carrying the mod's
/// affixes (a ring's "+137 to all Attributes") until the item was taken off and worn again: the server had rebuilt the
/// character while the mod's affixes were gone and does not rebuild it when they come back. Each mod load rebuilds every
/// character once, on its first area frame after the load, as re-equipping did.</summary>
static class StatRefreshAfterReload
{
    internal static void Register(IModContext mod)
    {
        var refreshed = new ConditionalWeakTable<Player, object>();
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always((player, seconds) =>
        {
            if (refreshed.TryGetValue(player, out _)) return Task.CompletedTask;
            refreshed.AddOrUpdate(player, refreshed);
            return Program.WorldOf(player).RefreshStats();
        }));
    }
}
#endif
