#if !CUSTOMBALANCE_CLIENT
using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;

/// <summary>Rampaging Reach raises the stock kill-area cap from 50% to LegendaryCrafting.RampagingReachCap.</summary>
/// <remarks>
/// The implicit carries the stock Slayer stat (perKill × enemies killed recently). The server's Slayer
/// computes it up to 50 from the item's value (Slayer.AreaFromKills) and folds it into the base area. This adds the rest,
/// up to the cap at the current per-kill value (items crafted at an older value catch up), into the same base area stat
/// while the implicit is on an equipped weapon. The client takes the player's stats as
/// sent, so the panel and every skill read the total. Cost: one queue per player who has killed with the implicit,
/// and one check per frame for those players only.
/// </remarks>
static class RampagingReach
{
    const int StockCap = 50;

    sealed class State
    {
        public readonly Queue<double> Kills = new();
        public int Applied;
    }

    static readonly ConditionalWeakTable<Player, State> States = new();

    internal static void Register(IModContext mod)
    {
        string id = mod.Manifest.Id;
        GameEvents.Kill.Add(id, OnKill);
        GameEvents.AreaTick.Add(id, GameEvents.Always((player, _) => Tick(player)));
        GameEvents.PlayerStatSources.Add(id, AddArea);
    }

    static void OnKill(KillContext kill)
    {
        if (!kill.PlayerKill || PerKill(kill.Player) <= 0) return;
        States.GetOrCreateValue(kill.Player).Kills.Enqueue(Game.AreaTime(kill.Player));
    }

    static async Task Tick(Player player)
    {
        if (!States.TryGetValue(player, out var state)) return;
        if (!player.Connection.PlayerSent || player.Closed || player.LeavingArea) return;
        double now = Game.AreaTime(player);
        if (player.PlayerLife == 0) state.Kills.Clear();
        while (state.Kills.Count > 0 && now - state.Kills.Peek() >= RecentEvents.WindowSeconds) state.Kills.Dequeue();
        int extra = Extra(PerKill(player), state.Kills.Count);
        if (extra == state.Applied) return;
        state.Applied = extra;
        Game.MarkPlayerStats(player, PlayerStatStep.Sources);
        Game.RecomputePoolsAndSpeed(player);
        await Game.SendCharacterStats(player, PlayerStatChange.Sources);
    }

    static Dictionary<uint, int> AddArea(Player player, Dictionary<uint, int> stats)
    {
        if (States.TryGetValue(player, out var state) && state.Applied != 0)
            stats[SkillArea.BaseIncreased] = (int)Math.Clamp(
                (long)stats.GetValueOrDefault(SkillArea.BaseIncreased) + state.Applied, int.MinValue, int.MaxValue);
        return stats;
    }

    /// <summary>What Slayer does not give: min(cap, current per kill × kills) − min(50, item value × kills).</summary>
    static int Extra(int itemPerKill, int kills)
    {
        if (itemPerKill <= 0 || kills <= 0) return 0;
        long target = Math.Min(LegendaryCrafting.RampagingReachCap, (long)LegendaryCrafting.RampagingReachPerKill * kills);
        long stock = Math.Min(StockCap, (long)itemPerKill * kills);
        return (int)Math.Max(0, target - stock);
    }

    /// <summary>The per-kill value of Rampaging Reach on an equipped weapon (main hand or off hand), or 0.</summary>
    static int PerKill(Player player)
    {
        var items = Game.ItemsOf(player);
        foreach (byte row in (ReadOnlySpan<byte>)[PlayerInventories.Weapon1, PlayerInventories.Offhand1])
            if (items.Items(row).FirstOrDefault()?.Item is { } weapon)
                foreach (var affix in weapon.Mods)
                    if (affix.Section == ModSection.Implicit && affix.Hash == LegendaryCrafting.RampagingReachHash)
                        return affix.Values is [var value, ..] ? value : 0;
        return 0;
    }
}
#endif
