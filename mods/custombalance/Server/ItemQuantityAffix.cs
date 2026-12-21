/// <summary>
/// The old "increased Quantity of Items found" suffix (of Collecting 4–8%, of Gathering 9–12%, of Hoarding 13–16%, of
/// Amassment 17–20%) is still in the game data with no spawn weight. Each tier rolls again wherever the matching Item
/// Rarity suffix tier rolls, at its weight: tiers 1–2 on rings, amulets, helmets, gloves and boots, tiers 3–4 on rings,
/// amulets and helmets. Ranked orbs add its series I–V on the same bases (ranked-affixes.json).
/// A new Item Quantity prefix (Collector's 6–9%, Gatherer's 10–14%, Hoarder's 15–18%, Amasser's 19–22%) is the quantity
/// twin of the Item Rarity prefix (Magpie's .. Perandus'): same bases, levels and weights, its own family. Its client rows
/// and ranked series come from artifacts/ranked-all-affixes/quantity_prefix.py (HASH16 values below match them).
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

    const string PrefixType = "CustomBalanceItemFoundQuantityIncreasePrefix";
    const int QuantityFamily = 3143; // ModFamily IncreasedItemQuantity, otherwise only a corruption implicit

    static readonly (string Rarity, ushort Hash, string Name, int Min, int Max)[] Prefixes =
    [
        ("ItemFoundRarityIncreasePrefix1", 65467, "Collector's", 6, 9),
        ("ItemFoundRarityIncreasePrefix2", 65449, "Gatherer's", 10, 14),
        ("ItemFoundRarityIncreasePrefix3", 65420, "Hoarder's", 15, 18),
        ("ItemFoundRarityIncreasePrefix4_", 65413, "Amasser's", 19, 22),
    ];

    internal static void Register(IModContext mod)
    {
        var quantityStat = Program.Items.Mods.ById("ItemFoundQuantityIncrease1")?.Stats[0];
        for (int i = 0; i < Prefixes.Length; i++)
        {
            var (rarity, hash, name, min, max) = Prefixes[i];
            if (quantityStat is null || Program.Items.Mods.ById(rarity) is not { } twin)
            {
                mod.Log($"Item Quantity prefix: missing {rarity}.");
                continue;
            }
            ModCatalog.RegisterOverlay(mod.Manifest.Id, twin with
            {
                Row = -hash,
                Id = $"{PrefixType}{i + 1}",
                Hash = hash,
                Name = name,
                ModType = PrefixType,
                Families = [QuantityFamily],
                Stats = [quantityStat with { Min = min, Max = max }],
            });
        }

        foreach (var (quantity, rarity) in Members)
            if (Program.Items.Mods.ById(quantity) is { } stock && Program.Items.Mods.ById(rarity) is { } twin)
                ModCatalog.RegisterOverlay(mod.Manifest.Id, stock with { Row = -1, SpawnWeights = twin.SpawnWeights });
            else
                mod.Log($"Item Quantity affix: missing {quantity} or {rarity}.");
    }
}
