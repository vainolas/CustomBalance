/// <summary>
/// Big stacks: one cell of the player inventory, a normal stash tab or a slotted stash tab (the currency, fragment,
/// essence, delve, blight, delirium, ultimatum and divination tabs) holds up to <see cref="Limit"/> of a stackable item,
/// the most a stack can hold on the wire (a u16).
/// <list type="bullet">
/// <item>The inventory and normal tabs go through the server's ItemStackLimit hook (LocalExile 0.10.0 and later; without
/// it only the slotted tabs are raised). The server keeps its catalogue size for what cannot stack, socketed items and
/// items that turn into another one when their stack is full (shards, scroll fragments).</item>
/// <item>Divination cards keep their set size there: the card trade window only exchanges a slot holding exactly one
/// complete set.</item>
/// <item>The slotted tabs go through <see cref="GameEvents.StashStackLimit"/> (10,000 for most currency and 5,000 for
/// the other tabs before), divination cards included. Ctrl + click takes one inventory cell out of them (up to
/// <see cref="Limit"/>); a plain click or a split keeps the catalogue size, the server's rule for slotted tabs.</item>
/// </list>
/// The loot rules that split or cap drops by stack size read <see cref="Of"/>, so a pile or a scaled stack is as large as
/// the cell that takes it. The catalogue itself is not changed: the game's own "full stack" drops (Atlas passives,
/// Breach fruit) stay the normal full stack.
/// </summary>
static class BigStacks
{
    internal const ushort Limit = ushort.MaxValue;

    static bool enabled;

    internal static void Register(IModContext mod)
    {
        GameEvents.StashStackLimit.Add(mod.Manifest.Id, (_, _, limit) => limit < Limit ? Limit : limit);
        // ItemStackLimit came with LocalExile 0.10.0; read by name so the mod still builds for 0.9.1.
        if (typeof(GameEvents).GetField("ItemStackLimit")?.GetValue(null) is not GameEvent<Func<uint, ushort, ushort>> itemStackLimit)
        {
            mod.Log($"Big Stacks: this server has no item stack hook (LocalExile 0.10.0+); only special tab slots hold {Limit}.");
            return;
        }
        enabled = true;
        itemStackLimit.Add(mod.Manifest.Id, (itemType, limit) =>
            limit < Limit && Program.Items.ByHash(itemType) is { } type && Raised(type) ? Limit : limit);
        int raised = Program.Items.All.Count(type => type.MaxStack < Limit && Raised(type));
        mod.Log($"Big Stacks: {raised} item type(s) stack to {Limit} in the inventory and normal tabs; special tab slots hold {Limit}.");
    }

    /// <summary>How many of the item type one inventory or normal stash cell holds: <see cref="Limit"/> for a raised
    /// type while big stacks are on, else the catalogue size.</summary>
    internal static int Of(ItemCatalog.BaseType type) =>
        enabled && Raised(type) ? Limit : type.MaxStack;

    static bool Raised(ItemCatalog.BaseType type) =>
        type.MaxStack > 1 && !type.BecomesWhenFull && type.Class != "DivinationCard" && type.Components.Contains("Stack");
}
