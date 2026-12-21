/// <summary>
/// Uniques get back the "increased Quantity of Items found" line they lost when the game removed item quantity from gear.
/// The old mods are still in the game data. Where a new rarity line replaced the quantity line, the quantity line takes
/// its place again; where the line was only removed, it is added after the unique's rarity line. Items that already
/// exist keep their lines; new drops and new copies get the restored unique.
/// </summary>
static class LegacyQuantityUniques
{
    // Unique, its rarity line, the old quantity mod, and whether the quantity line replaces the rarity line (false: it
    // follows it).
    static readonly (string Name, string Line, string Quantity, bool Replaces)[] Restored =
    [
        ("Thief's Torment", "ItemFoundRarityIncreaseUnique__9", "ItemFoundQuantityIncreaseUniqueRing7", true),
        ("Perandus Blazon", "ItemFoundRarityIncreaseUnique__4_", "ItemFoundQuantityIncreaseUniqueBelt3", true),
        ("The Pariah", "ItemRarityPerWhiteSocketUniqueRing39", "ItemQuantityPerWhiteSocketUniqueRing39_", true),
        ("Sadima's Touch", "ItemFoundRarityIncreaseUnique__7", "ItemFoundQuantityIncreaseUniqueGlovesInt1", true),
        ("Goldwyrm", "ItemFoundRarityIncreaseUnique__10", "ItemFoundQuantityIncreaseUniqueBootsDex2", true),
        ("Greed's Embrace", "ItemFoundRarityIncreaseUniqueBodyStr5", "ItemFoundQuantityIncreaseUniqueBodyStr5", false),
        ("Ventor's Gamble", "ItemFoundRarityIncreaseUniqueRing32_", "ItemFoundQuantityIncreaseUniqueRing32", false),
    ];

    internal static void Register(IModContext mod)
    {
        foreach (var (name, line, quantity, replaces) in Restored)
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
            int at = mods.IndexOf(line);
            if (at < 0)
            {
                mod.Log($"Legacy quantity uniques: {name} has no {line}; left unchanged.");
                continue;
            }
            if (replaces) mods[at] = quantity;
            else mods.Insert(at + 1, quantity);
            UniqueCatalog.RegisterOverlay(mod.Manifest.Id, stock with
            {
                Mods = [.. mods],
                Ranges = replaces ? stock.Ranges?.Where(r => r.Mod != line).ToArray() : stock.Ranges,
            });
        }
    }
}
