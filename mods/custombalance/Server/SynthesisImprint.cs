using System.Collections.Concurrent;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// <b>Orb of Imprinting</b> (owner, December 29): a Custom Balance currency that makes an Imprint of a Synthesised item, to
/// refine its synthesis implicits one at a time with the Orb of Recollection. Imprint the item, roll; if the roll is worse,
/// apply the Imprint to put the item back as it was; once it is better, imprint it again and go on.
/// <list type="bullet">
/// <item>It works only on an identified Synthesised item of any rarity but unique, neither corrupted, mirrored nor
/// fractured (the stock Imprint cannot restore a fractured item). The Bestiary's imprint takes only magic items and refuses
/// synthesised ones; the old Eternal Orb took any item but fractured ones.</item>
/// <item>The orb leaves the item as it is and gives a stock <c>Imprint</c> (its tooltip shows the imprinted item). Applying
/// the Imprint to that item, and only that one, restores its rarity, modifiers, name and influences, as the stock Imprint
/// does (<c>BestiaryAltar.UseImprint</c>); this mod restores it too when the Bestiary is not loaded. The ranks of the
/// synthesis implicits (<see cref="SynthesisOrbs.RanksKey"/>) come back with it.</item>
/// <item>The item keeps its imprint id, so each of its Imprints stays usable: several save points are possible.</item>
/// </list>
/// The Imprint goes into the inventory on the next frame, after the use is saved (no hook runs after the commit); with a
/// full inventory and a busy cursor it waits there until a cell is free.
/// </summary>
static class SynthesisImprint
{
    internal const string OrbId = CurrencyCrafting.CurrencyPath + "CustomBalanceImprintOrb";
    internal const string OrbName = "Orb of Imprinting";
    /// <summary>The ItemVisualIdentity row of <c>advanced-crafting.datpatch.json</c> (the Eternal Orb's art).</summary>
    internal const ushort Visual = 60070;
    /// <summary>Price in Divine Orbs, which sets the drop weight (0.85 / price, like the synthesis orbs).</summary>
    internal const int Price = 4;

    const string ImprintType = CurrencyCrafting.CurrencyPath + "CurrencyImprint";
    /// <summary>The stock imprint id key (<c>BestiaryAltar.ImprintIdKey</c>), shared so the Bestiary's handler accepts it.</summary>
    const string ImprintIdKey = "Bestiary/ImprintId";
    /// <summary>Marks an Imprint this mod made, so its restore also brings the synthesis ranks back.</summary>
    const string MarkKey = "CustomBalance.Imprint";

    static readonly ConcurrentDictionary<Player, ConcurrentQueue<Item>> Pending = new();

    internal static (string Id, double Weight) DropWeight() => (OrbId, Math.Round(0.85 / Price, 5));

    internal static void Register(IModContext mod, ItemCatalog.BaseType stock)
    {
        var catalog = Program.Items;
        uint hash = ItemCatalog.ComputeHash32(OrbId);
        if (catalog.ByHash(hash) is not null) throw new InvalidOperationException($"Currency identifier already in use: {OrbId}.");
        if (catalog.Find(ImprintType) is null) throw new InvalidOperationException("Missing base item: Imprint.");
        ItemCatalog.RegisterVisualOverlay(mod.Manifest.Id, OrbId[CurrencyCrafting.CurrencyPath.Length..], Visual);
        ItemCatalog.RegisterOverlay(mod.Manifest.Id, stock with
        {
            Row = -1,
            Id = OrbId,
            Hash = hash,
            Name = OrbName,
            VisualIdentity = Visual,
            DropLevel = 1,
        });
        var drop = DropWeight();
        DropPoolOverlays.RegisterRange(mod.Manifest.Id, [new DropPoolEntry(DropPoolCategory.Currency, drop.Id, drop.Weight)]);

        // The orb's checks (pure, as preview and use must agree); the Imprint is made once the use is real.
        GameEvents.ItemCurrencyEffect.Add(mod.Manifest.Id, (player, currency) =>
            currency.Hash == hash ? (target, _) => Check(player, target) : null);
        GameEvents.CurrencyCrafted.Add(mod.Manifest.Id, context =>
        {
            if (context.Preview) return;
            if (context.CurrencyTypeHash == hash) Imprint(context);
            else if (context.Currency is { } used && used.ContentData?.ContainsKey(MarkKey) == true
                     && used.OriginalItem is { } stored && Game.ItemsFor(context.Player).Find(ImprintType) is { } type
                     && used.TypeHash == type.Hash)
                context.Result = WithStoredRanks(context.Result, stored);
        });
        // Without the Bestiary, nothing restores a stock Imprint: do what its handler does.
        GameEvents.CurrencyUse.Add(mod.Manifest.Id, use =>
        {
            if (use.Currency.ContentData?.ContainsKey(MarkKey) != true) return Task.CompletedTask;
            var items = Game.ItemsFor(use.Player);
            if (items.Find(ImprintType) is not { } type || use.Currency.TypeHash != type.Hash) return Task.CompletedTask;
            if (use.Currency.OriginalItem is not { } stored)
                use.Refusal = "This Imprint holds no item.";
            else if (use.Target.TypeHash != stored.TypeHash || !Game.RollsFor(use.Player).Modifiable(use.Target)
                     || use.Target.Rarity == ItemRarity.Unique
                     || use.Currency.ContentData.GetValueOrDefault(ImprintIdKey) is not { Length: > 0 } token
                     || !string.Equals(use.Target.ContentData?.GetValueOrDefault(ImprintIdKey), token, StringComparison.Ordinal))
                use.Refusal = "This Imprint can only be used on the item it was made from.";
            else
                use.Result = ItemRolls.ClearForesee(use.Target with
                {
                    Rarity = stored.Rarity, Mods = stored.Mods, NameWords = stored.NameWords, FracturedCount = stored.FracturedCount,
                    Identified = true, Influences = stored.Influences,
                });
            return Task.CompletedTask;
        });
        GameEvents.AreaTick.Add(mod.Manifest.Id, GameEvents.Always((player, _) => Deliver(player)));
        GameEvents.PausedTick.Add(mod.Manifest.Id, Deliver);
    }

    /// <summary>The item unchanged when the orb may imprint it, else null (nothing is spent; the player is told why).</summary>
    static Item? Check(Player player, Item target)
    {
        if (!target.Synthesised) return Refuse(player, "it works only on a Synthesised item");
        if (!target.Identified) return Refuse(player, "identify the item first");
        if (target.Rarity == ItemRarity.Unique) return Refuse(player, "it cannot imprint a unique item");
        if (target.FracturedCount > 0) return Refuse(player, "it cannot imprint a fractured item");
        if (!Game.RollsFor(player).Modifiable(target)) return Refuse(player, "this item cannot be modified (corrupted or mirrored)");
        return target;
    }

    /// <summary>Binds the item to a new Imprint (or its existing imprint id) and queues the Imprint for the inventory.</summary>
    static void Imprint(CurrencyCraftedContext context)
    {
        var item = context.Result;
        if (Game.ItemsFor(context.Player).Find(ImprintType) is not { } type) return;
        string token = item.ContentData?.GetValueOrDefault(ImprintIdKey) is { Length: > 0 } existing
            ? existing : Guid.NewGuid().ToString("N");
        var data = item.ContentData is { } old ? new Dictionary<string, string>(old, StringComparer.Ordinal) : [];
        data[ImprintIdKey] = token;
        var kept = item with { ContentData = data };
        context.Result = kept;
        var imprint = ItemCatalog.Create(type) with
        {
            OriginalItem = ItemRolls.ClearForesee(kept),
            ContentData = new Dictionary<string, string>(StringComparer.Ordinal) { [ImprintIdKey] = token, [MarkKey] = "1" },
        };
        Pending.GetOrAdd(context.Player, _ => new()).Enqueue(imprint);
    }

    /// <summary>The restored item with the synthesis ranks it had when imprinted.</summary>
    static Item WithStoredRanks(Item result, Item stored)
    {
        var data = result.ContentData is { } old ? new Dictionary<string, string>(old, StringComparer.Ordinal) : [];
        foreach (var key in new[] { SynthesisOrbs.RanksKey, SynthesisOrbs.RankKey })
            if (stored.ContentData?.GetValueOrDefault(key) is { } value) data[key] = value;
            else data.Remove(key);
        return result with { ContentData = data.Count > 0 ? data : null };
    }

    /// <summary>Puts the waiting Imprints into the main inventory (else an empty cursor).</summary>
    static async Task Deliver(Player player)
    {
        if (!Pending.TryGetValue(player, out var queue) || queue.IsEmpty) return;
        var items = Game.ItemsOf(player);
        while (queue.TryPeek(out var imprint))
        {
            InventoryItem? placed = null;
            byte row = PlayerInventories.MainInventory;
            Saves.Atomically(() =>
            {
                if (items.FreeCell(PlayerInventories.MainInventory, 1, 1, Game.ShapeOf) is { } cell)
                    placed = items.Add(PlayerInventories.MainInventory, cell.X, cell.Y, imprint);
                else if (items.Items(PlayerInventories.Cursor).Count == 0)
                {
                    row = PlayerInventories.Cursor;
                    placed = items.Add(PlayerInventories.Cursor, 0, 0, imprint);
                }
                return placed;
            });
            if (placed is null)
            {
                if (!Warned.ContainsKey(player) && Warned.TryAdd(player, true))
                    await Program.Send(player, InstanceChat.ChatLine($"{OrbName}: make room in your inventory for the Imprint."),
                        "0x0017 imprint waiting for room");
                return;
            }
            queue.TryDequeue(out _);
            Warned.TryRemove(player, out _);
            await Program.Send(player, InstanceItems.InventoryChange(PlayerInventories.InventoryId(row), items.NextRevision(row), [],
                [placed]), $"{OrbName}: Imprint into inventory row {row}");
        }
    }

    static readonly ConcurrentDictionary<Player, bool> Warned = new();

    static Item? Refuse(Player player, string reason)
    {
        _ = Program.Send(player, InstanceChat.ChatLine($"{OrbName}: {reason}."), "0x0017 imprint orb refused");
        return null;
    }
}
