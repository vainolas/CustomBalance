/// <summary>
/// Uniques get back the "increased Quantity of Items found" line they lost when the game removed item quantity from gear.
/// The old mods are still in the game data. Where a new rarity line replaced the quantity line, the quantity line takes
/// its place again; where the line was only removed, it is added after the unique's rarity line. Items that already
/// exist keep their lines; new drops and new copies get the restored unique.
/// </summary>
static class LegacyQuantityUniques
{
    // Unique, the rarity mod that replaced the quantity line (null: the line was only removed), and the old quantity mod.
    static readonly (string Name, string? Replaced, string Quantity, string After)[] Restored =
    [
        ("Thief's Torment", "ItemFoundRarityIncreaseUnique__9", "ItemFoundQuantityIncreaseUniqueRing7", ""),
        ("Perandus Blazon", "ItemFoundRarityIncreaseUnique__4_", "ItemFoundQuantityIncreaseUniqueBelt3", ""),
        ("The Pariah", "ItemRarityPerWhiteSocketUniqueRing39", "ItemQuantityPerWhiteSocketUniqueRing39_", ""),
        ("Sadima's Touch", "ItemFoundRarityIncreaseUnique__7", "ItemFoundQuantityIncreaseUniqueGlovesInt1", ""),
        ("Goldwyrm", "ItemFoundRarityIncreaseUnique__10", "ItemFoundQuantityIncreaseUniqueBootsDex2", ""),
        ("Greed's Embrace", null, "ItemFoundQuantityIncreaseUniqueBodyStr5", "ItemFoundRarityIncreaseUniqueBodyStr5"),
        ("Ventor's Gamble", null, "ItemFoundQuantityIncreaseUniqueRing32", "ItemFoundRarityIncreaseUniqueRing32_"),
    ];

    internal static void Register(IModContext mod)
    {
        foreach (var (name, replaced, quantity, after) in Restored)
        {
            if (Program.Items.Mods.ById(quantity) is null)
            {
                mod.Log($"Legacy quantity uniques: missing mod {quantity}.");
                continue;
            }
            var stock = GameDataCatalog.Uniques.FirstOrDefault(u =>
                string.Equals(UniqueCatalog.NameKey(u.Name), UniqueCatalog.NameKey(name), StringComparison.OrdinalIgnoreCase));
            if (stock is null || stock.Mods.Contains(quantity))
            {
                mod.Log($"Legacy quantity uniques: {name} not found or already restored.");
                continue;
            }
            var mods = stock.Mods.ToList();
            int at = mods.IndexOf(replaced ?? after);
            if (at < 0)
            {
                mod.Log($"Legacy quantity uniques: {name} has no {replaced ?? after}; left unchanged.");
                continue;
            }
            if (replaced is not null) mods[at] = quantity;
            else mods.Insert(at + 1, quantity);
            UniqueCatalog.RegisterOverlay(mod.Manifest.Id, stock with
            {
                Mods = [.. mods],
                Ranges = stock.Ranges?.Where(r => r.Mod != replaced).ToArray(),
            });
        }
    }
}
