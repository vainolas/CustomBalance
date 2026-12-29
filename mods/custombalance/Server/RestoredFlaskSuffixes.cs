/// <summary>
/// Utility flasks can roll four "during effect" suffixes again that older versions of the game had and this one keeps in
/// its data with no spawn weight: increased Attack Speed (of the Falcon, Eagle, Dove), increased Cast Speed (of the
/// Albatross, Hummingbird, Horsefly), increased Accuracy Rating (of the Monkey, Raccoon, Crow) and reduced Mana Cost of
/// Skills (of the Pupil, Initiate, Mage, Arcanist, Sorcerer) during the flask effect. Each tier keeps its own values and
/// item level and rolls on utility flasks at weight 600, the weight of the live critical strike chance suffix; they share
/// the live suffixes' families, so a flask still gets one of them. The server already grants these stats while the
/// effect runs (UtilityFlasks.DuringEffect). Life and mana flasks are unchanged.
/// </summary>
static class RestoredFlaskSuffixes
{
    static readonly string[] Ids =
    [
        "FlaskBuffAttackSpeedWhileHealing1", "FlaskBuffAttackSpeedWhileHealing2_____", "FlaskBuffAttackSpeedWhileHealing3_",
        "FlaskBuffCastSpeedWhileHealing1", "FlaskBuffCastSpeedWhileHealing2", "FlaskBuffCastSpeedWhileHealing3",
        "FlaskBuffAccuracyWhileHealing1__", "FlaskBuffAccuracyWhileHealing2", "FlaskBuffAccuracyWhileHealing3",
        "FlaskBuffReducedManaCostWhileHealing1_", "FlaskBuffReducedManaCostWhileHealing2__", "FlaskBuffReducedManaCostWhileHealing3",
        "FlaskBuffReducedManaCostWhileHealing4", "FlaskBuffReducedManaCostWhileHealing5",
    ];
    const int Weight = 600;

    internal static void Register(IModContext mod)
    {
        int added = 0;
        foreach (var id in Ids)
        {
            if (Program.Items.Mods.ById(id) is not { } stock)
            {
                mod.Log($"Restored flask suffixes: missing {id}.");
                continue;
            }
            if (stock.SpawnWeights.Any(w => w.Tag == "utility_flask" && w.Weight > 0)) continue;
            // The first matching tag wins: Expedition flasks stay out, utility flasks roll it, the stock list follows.
            ModCatalog.RegisterOverlay(mod.Manifest.Id, stock with
            {
                Row = -1,
                SpawnWeights = [("expedition_flask", 0), ("utility_flask", Weight), .. stock.SpawnWeights],
            });
            added++;
        }
        mod.Log($"Restored flask suffixes: {added} suffix tier(s) now roll on utility flasks.");
    }
}
