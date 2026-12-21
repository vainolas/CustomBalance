/// <summary>
/// The old "increased Quantity of Items found" suffix (of Collecting 4–8%, of Gathering 9–12%, of Hoarding 13–16%, of
/// Amassment 17–20%) is still in the game data with no spawn weight. Each tier rolls again wherever the matching Item
/// Rarity suffix tier rolls, at its weight: tiers 1–2 on rings, amulets, helmets, gloves and boots, tiers 3–4 on rings,
/// amulets and helmets. Ranked orbs add its series I–V on the same bases (ranked-affixes.json).
/// </summary>
static class ItemQuantityAffix
{
    static readonly (string Quantity, string Rarity)[] Members =
    [
        ("ItemFoundQuantityIncrease1", "ItemFoundRarityIncrease1"),
        ("ItemFoundQuantityIncrease2", "ItemFoundRarityIncrease2"),
        ("ItemFoundQuantityIncrease3", "ItemFoundRarityIncrease3"),
        ("ItemFoundQuantityIncrease4", "ItemFoundRarityIncrease4"),
    ];

    internal static void Register(IModContext mod)
    {
        foreach (var (quantity, rarity) in Members)
            if (Program.Items.Mods.ById(quantity) is { } stock && Program.Items.Mods.ById(rarity) is { } twin)
                ModCatalog.RegisterOverlay(mod.Manifest.Id, stock with { Row = -1, SpawnWeights = twin.SpawnWeights });
            else
                mod.Log($"Item Quantity affix: missing {quantity} or {rarity}.");
    }
}
