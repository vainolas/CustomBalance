using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// Ground currency stacking (December 19) and grouped drops (December 20).
///
/// A stackable item (currency, ranked orbs, shards, divination cards, splinters…) dropped by a monster or a container is
/// held back while its player keeps killing: once nothing new is held for 1.5 seconds (at the latest 5 seconds after the
/// first, or when the player leaves the area), the held items drop together (at most 40 piles per area frame), merged into full stacks at the spots where
/// they fell. A pack of fifty kills then makes one pile per currency instead of hundreds of labels at once, which froze the
/// client in heavily chiselled maps. Each pile also joins an identical stack already within 5 metres, up to the max stack
/// size. Only identical items merge (the same base, never a ranked orb with its base orb). Loot is unchanged: the same
/// units, only fewer piles, a moment later.
///
/// Piles go back with <see cref="InstanceGround.Redrop"/>: they were prepared and rolled when they first dropped, so
/// nothing prepares them again. Redrop only stores an item: <c>Publish</c> sends its create to the area. A stack that joins a pile is taken off the ground and its removal is sent on the dropping
/// player's next area tick through that player's connection, as a pickup sends it.
/// </summary>
static class GroundStacking
{
    /// <summary>5 metres at 10 cells per metre.</summary>
    const double RadiusCells = 50;
    const long QuietMilliseconds = 1_500;
    const long MaxHoldMilliseconds = 5_000;
    /// <summary>Piles shown per area tick. A juiced map's release can make hundreds of full stacks at once (December 20: 300
    /// stacks of junk cards every 5 seconds held the tick for up to 500 ms); the rest follow on the next ticks.</summary>
    const int PilesPerTick = 40;

    sealed class Pending
    {
        public readonly object Gate = new();
        public readonly List<(Player Viewer, uint Id)> Removals = [];
    }

    sealed class Held
    {
        public readonly object Gate = new();
        public readonly List<WorldItemObject> Drops = [];
        public InstanceGround? Ground;
        public long First, Last;
        /// <summary>Released piles still to show, on <see cref="OutGround"/>. Key null: shown as is, joins no stack.</summary>
        public readonly Queue<(WorldItemObject Pile, string? Key, int MaxStack)> Outgoing = new();
        public InstanceGround? OutGround;
    }

    // The old stacks whose removal is still to be sent, by ground (one per instance).
    static readonly ConditionalWeakTable<InstanceGround, Pending> PendingRemovals = new();
    // The stackable drops each player's kills are holding back.
    static readonly ConditionalWeakTable<Player, Held> HeldDrops = new();

    // Each item's identity text, written once per item (items are immutable): writing it for every nearby stack on every
    // drop slowed frames enough in juiced Breach maps that the projectile backlog closed the connection (December 19).
    static readonly ConditionalWeakTable<Item, string> Keys = new();
    static readonly string Unwritable = "";

    [ThreadStatic] static bool merging;

    internal static void Register(IModContext mod)
    {
        GameEvents.GroundItemClaiming.Add(mod.Manifest.Id, (player, drop) => Hold(player, drop) || MergeNow(player, drop));
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always(Tick));
        GameEvents.PlayerLeaving.Add(mod.Manifest.Id, (player, _) =>
        {
            if (HeldDrops.TryGetValue(player, out var held))
            {
                Release(player, held);
                Show(player, held, int.MaxValue, leaving: true);
            }
            return Task.CompletedTask;
        });
    }

    static ItemCatalog.BaseType? Stackable(Player player, Item item) =>
        Game.ItemsFor(player).ByHash(item.TypeHash) is { Quest: null, MaxStack: > 1 } type && type.Class != "Gold" ? type : null;

    /// <summary>Holds a stackable drop back until its player stops killing (true: claimed).</summary>
    static bool Hold(Player player, WorldItemObject drop)
    {
        if (merging || drop.PlayerDropped || player.Closed || player.LeavingArea || player.Instance is not { } instance
            || Stackable(player, drop.Item) is null)
            return false;
        var held = HeldDrops.GetOrCreateValue(player);
        long now = Environment.TickCount64;
        lock (held.Gate)
        {
            if (held.Outgoing.Count > 0 && !ReferenceEquals(held.OutGround, instance.Ground)) return false;
            if (held.Drops.Count == 0) (held.Ground, held.First) = (instance.Ground, now);
            else if (!ReferenceEquals(held.Ground, instance.Ground)) return false;
            held.Drops.Add(drop);
            held.Last = now;
        }
        return true;
    }

    static async Task Tick(Player player, double _)
    {
        if (HeldDrops.TryGetValue(player, out var held))
        {
            long now = Environment.TickCount64;
            bool due;
            lock (held.Gate)
                due = held.Drops.Count > 0 && (now - held.Last >= QuietMilliseconds || now - held.First >= MaxHoldMilliseconds);
            if (due) Release(player, held);
            Show(player, held, PilesPerTick, leaving: false);
        }
        await SendRemovals(player);
    }

    /// <summary>Queues everything held, merged into full stacks at the spots where the items fell.</summary>
    static void Release(Player player, Held held)
    {
        List<WorldItemObject> drops;
        InstanceGround ground;
        lock (held.Gate)
        {
            if (held.Drops.Count == 0 || held.Ground is null) return;
            drops = [.. held.Drops];
            ground = held.Ground;
            held.Drops.Clear();
            held.Ground = null;
        }
        var piles = new List<(WorldItemObject Pile, string? Key, int MaxStack)>();
        foreach (var group in drops.GroupBy(drop => (drop.Item.TypeHash, Key: Key(drop.Item))))
        {
            var spots = group.ToList();
            int maxStack = Math.Min(ushort.MaxValue, Stackable(player, spots[0].Item) is { } stackable ? BigStacks.Of(stackable) : 1);
            if (group.Key.Key.Length == 0 || maxStack <= 1)
            {
                foreach (var drop in spots) piles.Add((drop, null, maxStack));
                continue;
            }
            long total = spots.Sum(drop => (long)drop.Item.StackSize);
            for (int spot = 0; total > 0; spot++)
            {
                int size = (int)Math.Min(total, maxStack);
                total -= size;
                var at = spots[spot % spots.Count];
                var pile = new WorldItemObject(at.GridX, at.GridY, spots[0].Item with { StackSize = (ushort)size });
                Keys.AddOrUpdate(pile.Item, group.Key.Key);
                piles.Add((pile, group.Key.Key, maxStack));
            }
        }
        // Earlier piles of another ground (the player moved on before they were shown) go down at once.
        if (!ReferenceEquals(held.OutGround, ground)) Show(player, held, int.MaxValue, leaving: true);
        lock (held.Gate)
        {
            held.OutGround = ground;
            foreach (var pile in piles) held.Outgoing.Enqueue(pile);
        }
    }

    /// <summary>Shows up to <paramref name="budget"/> queued piles: each joins an identical stack nearby, or lies on its own.
    /// Leaving, they only lie down (no stack the player sees is taken).</summary>
    static void Show(Player player, Held held, int budget, bool leaving)
    {
        List<(WorldItemObject Pile, string? Key, int MaxStack)> batch;
        InstanceGround? ground;
        lock (held.Gate)
        {
            if (held.Outgoing.Count == 0) return;
            ground = held.OutGround;
            batch = new(Math.Min(budget, held.Outgoing.Count));
            while (budget-- > 0 && held.Outgoing.TryDequeue(out var entry)) batch.Add(entry);
            if (held.Outgoing.Count == 0) held.OutGround = null;
        }
        if (ground is null) return;
        foreach (var (pile, key, maxStack) in batch)
            if (key is null || leaving || !JoinNearby(player, ground, pile, maxStack, key))
                Publish(player, ground.Redrop(pile, player, shared: true, GameEvents.AllocateGroundItem(player, pile)), pile);
    }

    /// <summary>Shows a re-dropped item to the area: <see cref="InstanceGround.Redrop"/> only stores it, and its caller
    /// sends the create, as Heist contraband does (a fresh drop, with its bounce and filter sound).</summary>
    static void Publish(Player player, uint id, WorldItemObject item)
    {
        var create = InstanceEntities.CreateObject(id, InstanceEntities.ObjectTypeHash(WorldItemObject.MetadataPath),
            Game.GroundBlob(player, id, item, justDropped: true), headerU32: uint.MaxValue);
        string name = Game.ItemsFor(player).ByHash(item.Item.TypeHash)?.Name ?? "item";
        player.Area.Delta.Add(id, create,
            $"0x02bb create world item 0x{id:x} {name} x{item.Item.StackSize} (Custom Balance grouped drop)", AreaDelta.Kind.Create);
        player.Area.Delta.Add(id, InstanceProtocol.EnterWakeZone(id));
    }

    /// <summary>Merges <paramref name="pile"/> into the nearest identical stack this player sees within 5 metres.</summary>
    static bool JoinNearby(Player player, InstanceGround ground, WorldItemObject pile, int maxStack, string key)
    {
        if (Nearest(player, ground, pile, maxStack, key) is not { } found) return false;
        var (bestId, best) = found;
        var origin = ground.Origin(bestId);
        var allocation = ground.AllocationOf(bestId);
        if (ground.Take(bestId, best) is null) return false;
        var merged = new WorldItemObject(best.GridX, best.GridY,
            best.Item with { StackSize = (ushort)(best.Item.StackSize + pile.Item.StackSize) });
        Keys.AddOrUpdate(merged.Item, key);
        Publish(player, ground.Redrop(merged, origin.By ?? player, origin.Shared, allocation), merged);
        var pending = PendingRemovals.GetOrCreateValue(ground);
        lock (pending.Gate) pending.Removals.Add((player, bestId));
        return true;
    }

    static (uint Id, WorldItemObject Item)? Nearest(Player player, InstanceGround ground, WorldItemObject drop, int maxStack,
        string? key)
    {
        uint bestId = 0;
        WorldItemObject? best = null;
        double bestDistance = double.MaxValue;
        foreach (var (id, item) in ground.Within(drop.GridX, drop.GridY, RadiusCells,
                     w => !w.PlayerDropped && w.Item.TypeHash == drop.Item.TypeHash
                          && w.Item.StackSize + drop.Item.StackSize <= maxStack))
        {
            if (!ground.Origin(id).Shared) continue;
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
        return best is null ? null : (bestId, best);
    }

    /// <summary>A drop that could not be held (the player is leaving, or another instance's drops are still held) joins a
    /// nearby stack at once, as before grouped drops.</summary>
    static bool MergeNow(Player player, WorldItemObject drop)
    {
        if (merging || drop.PlayerDropped || player.Instance is not { } instance) return false;
        if (Game.ItemsFor(player).ByHash(drop.Item.TypeHash) is not { Class: "StackableCurrency", Quest: null, MaxStack: > 1 } type)
            return false;
        var ground = instance.Ground;
        if (Nearest(player, ground, drop, BigStacks.Of(type), null) is not { } found) return false;
        var (bestId, best) = found;
        string key = Key(drop.Item);
        var origin0 = ground.Origin(bestId);
        if (ground.Take(bestId, best) is null) return false;
        var merged = new WorldItemObject(best.GridX, best.GridY,
            best.Item with { StackSize = (ushort)(best.Item.StackSize + drop.Item.StackSize) });
        // The merged stack has the same identity: give it the text now, so the next drop does not write it again.
        Keys.AddOrUpdate(merged.Item, key);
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

    static async Task SendRemovals(Player player)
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
