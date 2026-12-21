#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;

/// <summary>Owner report (December 20): after the mod reloads, a character in game lost the stats of items carrying the mod's
/// affixes (a ring's "+137 to all Attributes") until the item was taken off and worn again. While the mod was unloaded the
/// ring gave no attributes, so the server switched off the worn items whose requirements then fell short, and it
/// remembers them: a switched-off item no longer counts its own attributes to come back (ItemModStats.Inactive), so
/// items that meet their requirements only together stay off for good (owner test, December 21: a plain stat refresh,
/// and re-reading the items, both left the gear off). Each mod load forgets that memory once per character, on its first
/// area frame after the load, and counts again with all the gear on, as re-equipping and "/pob refresh" do.</summary>
static class StatRefreshAfterReload
{
    internal static void Register(IModContext mod)
    {
        var refreshed = new ConditionalWeakTable<Player, object>();
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always((player, seconds) =>
        {
            if (refreshed.TryGetValue(player, out _)) return Task.CompletedTask;
            refreshed.AddOrUpdate(player, refreshed);
            Game.InactiveItems.TryRemove(Program.CharacterName(player), out _);
            Game.MarkPlayerStats(player, PlayerStatStep.Sources);
            Game.RecomputePoolsAndSpeed(player);
            return Game.SendCharacterStats(player, PlayerStatChange.Sources);
        }));
    }
}
#endif
