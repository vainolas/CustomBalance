#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;

/// <summary>Owner report (December 20): after the mod reloads, a character in game lost the stats of items carrying the mod's
/// affixes (a ring's "+137 to all Attributes") until the item was taken off and worn again: the server had rebuilt the
/// character while the mod's affixes were gone and does not rebuild it when they come back. A plain stat refresh is not
/// enough (owner test, December 21): the server keeps the stats it read from the unchanged equipped items. So each mod load
/// swaps every equipped item for an identical copy once, on the character's first area frame after the load, as
/// re-equipping did; the server then reads their affixes again.</summary>
static class StatRefreshAfterReload
{
    internal static void Register(IModContext mod)
    {
        var refreshed = new ConditionalWeakTable<Player, object>();
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always((player, seconds) =>
        {
            if (refreshed.TryGetValue(player, out _)) return Task.CompletedTask;
            refreshed.AddOrUpdate(player, refreshed);
            var items = Game.ItemsOf(player);
            foreach (byte row in ItemModStats.EquipmentRows)
                foreach (var entry in items.Items(row).ToList())
                    items.Change(row, entry.Id, item => item with { });
            return Program.WorldOf(player).RefreshStats();
        }));
    }
}
#endif
