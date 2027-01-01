using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GameServer.Core.Protocol.Instance;

/// <summary>
/// With an Ambush Scarab, the map's chisels choose what its strongboxes hold (owner, December 22): Divination chisels make
/// Diviner's boxes, Avarice chisels Arcanist's boxes, Procurement chisels Jeweller's and Ornate boxes, so a player farming
/// one card or currency can aim the boxes at it. The more chisels of one kind, the more its boxes dominate, up to
/// <see cref="BalanceData.ChiselBoxMaxShare"/> of the boxes at <see cref="MapChiselScaling.MaxChisels"/> chisels; several
/// kinds share that room by their chisel counts. Proliferation chisels add many boxes, the others a few, up to
/// <see cref="BalanceData.ChiselBoxMaxExtra"/> more. Not with Containment, whose twenty boxes would pay several times a
/// Breach scarab. Runs after every other map-opening change, so the Atlas passives and the other scarabs are already in
/// the box weights it steers.
/// </summary>
static class ChiselStrongboxes
{
    const string Prefix = "avarice-scaling:";
    const string Ambush = "Metadata/Items/Scarabs/ScarabStrongboxNew1";
    const string Containment = "Metadata/Items/Scarabs/ScarabStrongboxNew4";
    const string Boxes = "Metadata/Chests/StrongBoxes/";

    /// <summary>The chisel kinds that choose boxes: their applications key and the box ids they favour.</summary>
    static readonly (string Key, string[] Boxes)[] Steering =
    [
        ("applications", ["Arcanist"]),
        ("divination-applications", ["StrongboxDivination"]),
        ("rarity-applications", ["Jeweller", "Ornate"]),
        ("scarab-applications", ["StrongboxScarab", "StrongboxScarabHardMode"]),
    ];

    static readonly string[] AllKeys =
        ["applications", "rarity-applications", "scarab-applications", "divination-applications", "mechanic-applications"];

    static bool enabled;

    internal static void Register(IModContext mod)
    {
        enabled = true;
        GameEvents.MapOpening.Add(mod.Manifest.Id, Steer);
        GameEvents.ChestDrops.Add(mod.Manifest.Id, ScaleBoxContents);
    }

    /// <summary>A map strongbox drops up to <see cref="BalanceData.BoxStackFactor"/> times its stackable rewards, and one of a kind the chisels favour holds more of its own reward: an Arcanist's box's currency stacks and a Diviner's
    /// box's cards and an Operative's box's scarabs grow by <see cref="BalanceData.ChiselBoxContentShare"/> of the map's More
    /// Currency, divination card or More Scarabs
    /// bonus (most of it from the chisels), while its other stackables (a Diviner's currency, an Arcanist's cards) keep their
    /// stock count. The encounter rewards' own stack bonus saturates, so without this the boxes barely followed the chisels
    /// (December 22 test: 13 Arcanist's boxes under 100 Chisels of Avarice, about 5 chaos each). The box's rarity weighs that
    /// gain (<see cref="BalanceData.BoxRarityWeights"/>, owner December 22: normal boxes do not gain, magic ones gain less
    /// than rare ones), and normal and magic boxes keep only part of their stackables (<see cref="BalanceData.BoxRarityKeep"/>,
    /// owner December 23: a normal box dropped Divine Orbs, so only rare boxes should be worth opening); a corrupted box gains as much as an uncorrupted one, since corruption only corrupts its
    /// items).</summary>
    static void ScaleBoxContents(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        if (drops.Count == 0 || !kind.Contains("strongbox", StringComparison.Ordinal) || Game.MapModsOf(player) is not { } mods) return;
        int rarity = OpeningRarity(player, id);
        (uint Stat, string Class, double Share) reward = id switch
        {
            Boxes + "Arcanist" => (Stat.MapCurrencyDropChancePlusPctFinalFromUberMod, "StackableCurrency", BalanceData.ChiselBoxContentShare),
            Boxes + "StrongboxDivination" => (Stat.MapDivinationCardDropChancePlusPct, "DivinationCard", BalanceData.DivinerBoxContentShare),
            Boxes + "StrongboxScarab" or Boxes + "StrongboxScarabHardMode" => (Stat.MapScarabDropChancePlusPctFinalFromUberMod, "MapFragment", BalanceData.ScarabBoxContentShare),
            _ => (0, "", 0),
        };
        var before = Tally(drops);
        double weight = BalanceData.BoxRarityWeights[Math.Clamp(rarity, 0, 3)];
        double keep = BalanceData.BoxRarityKeep[Math.Clamp(rarity, 0, 3)];
        {
            int bonus = reward.Stat == 0 ? 0 : Math.Max(0, mods.Get(reward.Stat));
            double favoured = 1 + reward.Share * bonus / 100.0;
            var rng = Random.Shared;
            int count = drops.Count;
            var empty = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var drop = drops[i];
                if (drop.Type.MaxStack <= 1 || drop.Item.Corrupted || drop.Item.Mirrored || drop.Type.Quest is not null) continue;
                double full = reward.Stat == 0 ? BalanceData.BoxStackFactor
                    : drop.Type.Class == reward.Class ? BalanceData.BoxStackFactor * favoured : 1;
                double factor = keep * (1 + weight * (full - 1));
                if (factor == 1) continue;
                double scaled = Math.Max(1, (int)drop.Item.StackSize) * factor;
                long total = Math.Min((long)Math.Floor(scaled) + (rng.NextDouble() < scaled - Math.Floor(scaled) ? 1 : 0), BalanceData.ChiselBoxMaxStacks * (long)BigStacks.Of(drop.Type));
                if (total <= 0) { empty.Add(i); continue; }
                int step = BigStacks.Of(drop.Type);
                drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(total, step) } };
                for (long left = total - step; left > 0; left -= step)
                    drops.Add(drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(left, step) } });
            }
            for (int j = empty.Count - 1; j >= 0; j--) drops.RemoveAt(empty[j]);
        }
        Console.WriteLine($"[custombalance] {kind} {id[Boxes.Length..]} rarity {rarity} keep {keep:0.##} weight {weight:0.##}: {before} -> {Tally(drops)}");
    }

    /// <summary>Stackable units by item class, then the other items, for the strongbox log line.</summary>
    static string Tally(List<ItemDrops.Drop> drops) =>
        string.Join(", ", drops.GroupBy(d => d.Type.MaxStack > 1 ? d.Type.Class : "other")
            .Select(g => $"{g.Key} {g.Sum(d => d.Type.MaxStack > 1 ? Math.Max(1, (int)d.Item.StackSize) : 1)}"));

    /// <summary>The boxes whose drops this mod already scaled, by instance (box id, open cycle).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, HashSet<(uint, int)>> Scaled = new();

    /// <summary>The rarity (0 normal, 1 magic, 2 rare, 3 unique) of the <paramref name="id"/> box being opened: the
    /// strongboxes module marks it opened (phase 2) just before rolling its drops. Rare when it cannot tell.</summary>
    static int OpeningRarity(Player player, string id)
    {
        var state = new System.Text.Json.Nodes.JsonObject();
        MapStrongboxes.Describe(player, state);
        if (state["strongboxes"] is not System.Text.Json.Nodes.JsonArray boxes) return 2;
        var seen = Scaled.GetValue(player.Instance, _ => []);
        lock (seen)
            foreach (var node in boxes)
            {
                if (node is null || (string?)node["Type"] != id || (int?)node["Phase"] != 2) continue;
                if (!seen.Add(((uint)node["Id"]!, (int)node["Cycle"]!))) continue;
                return (int?)node["Rarity"] ?? 2;
            }
        return 2;
    }

    static int Chisels(Item map, string key) =>
        int.TryParse(map.ContentData?.GetValueOrDefault(Prefix + key), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            ? Math.Min(count, MapChiselScaling.MaxChisels) : 0;

    /// <summary>The strongboxes the chisels add to a map opened with an Ambush Scarab and no Ambush Scarab of Containment.</summary>
    static int ExtraBoxes(Item map, int total)
    {
        // Proliferation is the box chisel: the other kinds add a few boxes, so half Proliferation and half Avarice
        // pays more than 200 Avarice (owner, December 22: more boxes must never pay less).
        int proliferation = Math.Min(Chisels(map, "mechanic-applications"), total);
        return Math.Min(BalanceData.ChiselBoxMaxExtra, (int)Math.Round((total - proliferation) * BalanceData.ChiselBoxesPerChisel
            + proliferation * BalanceData.ChiselBoxesPerProliferation));
    }

    /// <summary>The strongboxes the chisels add to this map (0 without an Ambush Scarab), for the chat when it opens.</summary>
    internal static int ExtraBoxes(MapOpening request, Item map)
    {
        if (!enabled || request.Campaign || !AvariceScaling.IsT165(map) || !request.Slots.Any(slot => slot.BaseId == Ambush)
            || request.Slots.Any(slot => slot.BaseId == Containment))
            return 0;
        return ExtraBoxes(map, Math.Min(AllKeys.Sum(key => Chisels(map, key)), MapChiselScaling.MaxChisels));
    }

    static void Steer(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening
            || request.Slots.FirstOrDefault(slot => slot.IsMap).SourceItem is not { } map || !AvariceScaling.IsT165(map))
            return;
        int total = Math.Min(AllKeys.Sum(key => Chisels(map, key)), MapChiselScaling.MaxChisels);
        if (total == 0) return;
        // Loot tuning: applied like the map's modifiers but not listed with them (HiddenMapStats), so each entry is the
        // change to make; the map read here includes the other handlers' hidden stats.
        var stats = new Dictionary<uint, int>();
        var mods = HiddenMapStats.WithHidden(opening.Mods);

        // The chisels' larger packs already bring many more box guardians: a guardian item quantity bonus (Ambush Scarab of
        // Potency) shrinks by the same factor, or both multiply (December 22 estimate: T16.5 with 2 Risk and Wisps paid
        // about 1,700 Divine Orbs a map). Without chisels it stays whole.
        int quantity = mods.Get(Stat.MapStrongboxMonstersItemQuantityPlusPct);
        if (quantity > 0)
        {
            double pack = 1 + total * BalanceData.PackSizePerChisel / 100;
            int wanted = Math.Max(0, (int)Math.Round((100 + quantity) / pack) - 100);
            if (wanted != quantity) stats[Stat.MapStrongboxMonstersItemQuantityPlusPct] = wanted - quantity;
        }

        if (request.Slots.Any(slot => slot.BaseId == Ambush) && !request.Slots.Any(slot => slot.BaseId == Containment))
        {
            int extra = ExtraBoxes(map, total);
            if (extra > 0) stats[MapStrongboxes.CountStat] = extra;
            var weights = SteeredWeights(request, opening, mods, map);
            if (weights is not null) foreach (var (stat, value) in weights) stats[stat] = value;
        }
        if (stats.Count > 0) request.Opening = opening with { Mods = HiddenMapStats.Add(opening.Mods, "chisel-boxes", stats) };
    }

    /// <summary>The stat changes that give each favoured box kind its share: the rare-box multiplier raises Jeweller's and
    /// Ornate boxes (they have no weight stat of their own), and each box kind with a weight stat is set to the weight it
    /// should have under that multiplier. The plain boxes have neither, so they keep their weight and anchor the rest.</summary>
    static Dictionary<uint, int>? SteeredWeights(MapOpening request, MapDevice.Opening opening, MapMods mods, Item map)
    {
        var counts = Steering.Select(kind => Chisels(map, kind.Key)).ToArray();
        int steering = counts.Sum();
        if (steering == 0) return null;
        int level = opening.Area.Level;
        bool hardMode = Program.LeagueFor(request.Player).HardMode;
        var types = StrongboxCatalog.All.Select(type => (Type: type, Weight: (double)StrongboxCatalog.Weight(type, level, hardMode, mods)))
            .Where(entry => entry.Weight > 0).ToArray();
        int Group(StrongboxCatalog.Definition type)
        {
            for (int i = 0; i < Steering.Length; i++)
                if (counts[i] > 0 && Steering[i].Boxes.Any(box => type.Id == Boxes + box)) return i;
            return -1;
        }
        double all = types.Sum(entry => entry.Weight);
        double others = types.Where(entry => Group(entry.Type) < 0).Sum(entry => entry.Weight);
        if (all <= 0 || others <= 0) return null;

        // The favoured kinds together go from their share now to the most share, faster at first: half the chisels give
        // three quarters of the way.
        double share = 1 - others / all;
        double reach = 1 - Math.Pow(1 - (double)Math.Min(steering, MapChiselScaling.MaxChisels) / MapChiselScaling.MaxChisels, 2);
        double target = share + Math.Max(0, BalanceData.ChiselBoxMaxShare - share) * reach;
        var factors = new double[Steering.Length];
        for (int i = 0; i < Steering.Length; i++)
        {
            double weight = types.Where(entry => Group(entry.Type) == i).Sum(entry => entry.Weight);
            factors[i] = counts[i] == 0 || weight <= 0 ? 1 : target * counts[i] / steering / (1 - target) * others / weight;
        }

        var result = new Dictionary<uint, int>();
        // Operative's boxes (the scarab box) have no spawn weight: only map_strongboxes_chance_to_be_operatives_% places one,
        // before the weighted roll. Their share of the favoured boxes becomes that chance; the other kinds' factors already
        // give their share of the boxes that remain.
        int operative = Array.FindIndex(Steering, kind => kind.Key == "scarab-applications");
        if (counts[operative] > 0)
        {
            int chance = (int)Math.Round(100 * target * counts[operative] / steering);
            if (chance > 0) result[Stat.MapStrongboxesChanceToBeOperativesPct] = chance;
        }
        int gear = Array.FindIndex(Steering, kind => kind.Key == "rarity-applications");
        int multiplier = Math.Max(1, mods.Get(Stat.MapStrongboxRareBoxesWeightingMultiplier));
        int newMultiplier = Math.Max(1, (int)Math.Round(multiplier * factors[gear]));
        if (newMultiplier != multiplier) result[Stat.MapStrongboxRareBoxesWeightingMultiplier] = newMultiplier - Math.Max(0, mods.Get(Stat.MapStrongboxRareBoxesWeightingMultiplier));
        double rareChange = (double)newMultiplier / multiplier;
        foreach (var stat in types.Where(entry => entry.Type.RareType && entry.Type.WeightStat is not null).Select(entry => entry.Type.WeightStat!.Value).Distinct())
        {
            var type = types.First(entry => entry.Type.WeightStat == stat).Type;
            int group = Group(type);
            double factor = (group >= 0 ? factors[group] : 1) / rareChange;
            long now = 100L + mods.Get(stat);
            long wanted = (long)Math.Round(Math.Max(0, now) * factor) - 100;
            if (wanted != now - 100) result[stat] = (int)Math.Clamp(wanted - (now - 100), int.MinValue / 2, int.MaxValue / 2);
        }
        return result;
    }
}
