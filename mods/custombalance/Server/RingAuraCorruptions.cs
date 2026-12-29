/// <summary>
/// Vaal Orb on a ring can roll "&lt;Aura&gt; has (20–30)% increased Aura Effect" again. Old versions of the game had
/// Determination, Discipline and Grace aura-effect corruptions on rings; this version keeps the aura-effect implicits
/// for amulets only (V2IncreasedAuraEffect*Corrupted: Wrath, Anger, Hatred, Determination, Discipline, Grace,
/// Malevolence, Zealotry, Pride, Purity of Elements) while rings already roll the same ten auras' Mana Reservation
/// Efficiency (weight 1000 each). Each aura-effect implicit now also rolls on rings at weight 1000, the amulet's own
/// weight and values; amulets are unchanged.
/// </summary>
static class RingAuraCorruptions
{
    static readonly string[] Auras =
        ["Wrath", "Anger", "Hatred", "Determination", "Discipline", "Grace", "Malevolence", "Zealotry_", "Pride", "PurityOfElements"];
    const int RingWeight = 1000;

    internal static void Register(IModContext mod)
    {
        int added = 0;
        foreach (var aura in Auras)
        {
            string id = $"V2IncreasedAuraEffect{aura.TrimEnd('_')}Corrupted{(aura.EndsWith('_') ? "_" : "")}";
            if (Program.Items.Mods.ById(id) is not { } stock)
            {
                mod.Log($"Ring aura corruptions: missing {id}.");
                continue;
            }
            if (stock.SpawnWeights.Any(w => w.Tag == "ring")) continue;
            // The first matching tag wins: "ring" goes first, the stock list (amulet, then default 0) stays after it.
            ModCatalog.RegisterOverlay(mod.Manifest.Id, stock with
            {
                Row = -1,
                SpawnWeights = [("ring", RingWeight), .. stock.SpawnWeights],
            });
            added++;
        }
        mod.Log($"Ring aura corruptions: {added} aura-effect implicit(s) now roll on rings.");
    }
}
