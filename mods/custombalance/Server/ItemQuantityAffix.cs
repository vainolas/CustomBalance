/// <summary>
/// The old "increased Quantity of Items found" suffix (of Collecting 4–8%, of Gathering 9–12%, of Hoarding 13–16%, of
/// Amassment 17–20%) is still in the game data with no spawn weight. It rolls again on rings and amulets, at the weight
/// of the Item Rarity suffix there; ranked orbs add its series I–V (ranked-affixes.json).
/// </summary>
static class ItemQuantityAffix
{
    static readonly string[] Members =
        ["ItemFoundQuantityIncrease1", "ItemFoundQuantityIncrease2", "ItemFoundQuantityIncrease3", "ItemFoundQuantityIncrease4"];

    internal static void Register(IModContext mod)
    {
        foreach (string id in Members)
            if (Program.Items.Mods.ById(id) is { } stock)
                ModCatalog.RegisterOverlay(mod.Manifest.Id, stock with
                {
                    Row = -1,
                    SpawnWeights = [("ring", 1000), ("amulet", 1000), ("default", 0)],
                });
            else
                mod.Log($"Item Quantity affix: missing {id}.");
    }
}
