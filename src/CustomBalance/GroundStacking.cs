using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Ground currency stacking (December 19): a stackable currency that drops within 5 metres of an identical stack
/// already on the ground joins that stack instead of lying beside it, so eight Chaos Orbs from eight kills make one label
/// of 8. Up to the currency's max stack size; only identical items merge (the same base, never a ranked orb with its
/// base orb). Loot itself is unchanged: the same units, only fewer piles.
///
/// The new drop is claimed (GroundItemClaiming: it never lies on the ground), the old stack is taken off the ground and the
/// merged stack is dropped again where the old one lay, as a fresh drop (its label and sound, the filter's StackSize rules
/// see the bigger stack). The old stack's removal is sent on the dropping player's next area tick through that player's
/// connection, as a pickup sends it (the area records it, so the other players see it go too).
/// </summary>
static class GroundStacking
{
    /// <summary>5 metres at 10 cells per metre.</summary>
    const double RadiusCells = 50;

    sealed class Pending
    {
        public readonly object Gate = new();
        public readonly List<(Player Viewer, uint Id)> Removals = [];
    }

    // The old stacks whose removal is still to be sent, by ground (one per instance).
    static readonly ConditionalWeakTable<InstanceGround, Pending> PendingRemovals = new();

    // Each item's identity text, written once per item (items are immutable): writing it for every nearby stack on every
    // drop slowed frames enough in juiced Breach maps that the projectile backlog closed the connection (December 19).
    static readonly ConditionalWeakTable<Item, string> Keys = new();
    static readonly string Unwritable = "";

    [ThreadStatic] static bool merging;

    internal static void Register(IModContext mod)
    {
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id, Claim);
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always(SendRemovals));
    }

    static bool Claim(Player player, WorldItemObject drop)
    {
        if (merging || drop.PlayerDropped || player.Instance is not { } instance) return false;
        var type = Game.ItemsFor(player).ByHash(drop.Item.TypeHash);
        if (type is not { Class: "StackableCurrency", Quest: null, MaxStack: > 1 }) return false;
        int maxStack = type.MaxStack;
        var ground = instance.Ground;
        string? key = null;
        uint bestId = 0;
        WorldItemObject? best = null;
        double bestDistance = double.MaxValue;
        foreach (var (id, item) in ground.Within(drop.GridX, drop.GridY, RadiusCells,
                     w => !w.PlayerDropped && w.Item.TypeHash == drop.Item.TypeHash
                          && w.Item.StackSize + drop.Item.StackSize <= maxStack))
        {
            var origin = ground.Origin(id);
            if (!origin.Shared) continue;
            // Never take a stack held for another party member.
            if (ground.AllocationOf(id) is { Released: false } held && !ReferenceEquals(held.Owner, player)) continue;
            // Only a stack this player's client shows: its removal goes through this player's connection.
            if (!Game.IsGroundItemPublishedTo(player, id)) continue;
            key ??= Key(drop.Item);
            if (key.Length == 0 || Key(item.Item) != key) continue;
            double dx = item.GridX - drop.GridX, dy = item.GridY - drop.GridY, distance = dx * dx + dy * dy;
            if (distance >= bestDistance) continue;
            (bestId, best, bestDistance) = (id, item, distance);
        }
        if (best is null) return false;
        var origin0 = ground.Origin(bestId);
        if (ground.Take(bestId, best) is null) return false;
        var merged = new WorldItemObject(best.GridX, best.GridY,
            best.Item with { StackSize = (ushort)(best.Item.StackSize + drop.Item.StackSize) });
        // The merged stack has the same identity: give it the text now, so the next drop does not write it again.
        if (key is not null) Keys.AddOrUpdate(merged.Item, key);
        merging = true;
        try { ground.Add(merged, origin0.By ?? player, shared: true); }
        catch
        {
            // Put the old stack back as it was: the new drop is then not claimed and lies on the ground beside it.
            ground.Restore(bestId, best, origin0.By, origin0.Shared);
            return false;
        }
        finally { merging = false; }
        var pending = PendingRemovals.GetOrCreateValue(ground);
        lock (pending.Gate) pending.Removals.Add((player, bestId));
        return true;
    }

    /// <summary>The item without its stack size, to tell identical currencies apart from look-alikes (another quality,
    /// corrupted, or any property a later item gains). Empty when it cannot be written: then nothing merges.</summary>
    static string Key(Item item) => Keys.GetValue(item, static item =>
    {
        try { return JsonSerializer.Serialize(item with { StackSize = 1 }); }
        catch (Exception) { return Unwritable; }
    });

    static async Task SendRemovals(Player player, double _)
    {
        if (player.Instance is not { } instance || !PendingRemovals.TryGetValue(instance.Ground, out var pending)) return;
        List<uint>? ids = null;
        lock (pending.Gate)
        {
            if (pending.Removals.Count == 0) return;
            // Each removal goes through the connection that showed the old stack; another player's tick leaves it.
            for (int i = pending.Removals.Count - 1; i >= 0; i--)
            {
                var (viewer, id) = pending.Removals[i];
                if (ReferenceEquals(viewer, player)) (ids ??= []).Add(id);
                if (ReferenceEquals(viewer, player) || viewer.Closed || viewer.Instance != player.Instance)
                    pending.Removals.RemoveAt(i);
            }
        }
        if (ids is null) return;
        foreach (uint id in ids)
            await Game.SendWorldRemoval(player, id, $"0x02bd remove world item 0x{id:x} (Custom Balance ground stacking)");
    }
}
