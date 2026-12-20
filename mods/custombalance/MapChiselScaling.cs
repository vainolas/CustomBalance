using System;
using System.Text.RegularExpressions;

internal static class MapChiselScaling
{
    // InitialNumWaveMonsters uses dummy_stat_display_nothing. The marker distinguishes preview data.
    internal const ushort PreviewHash = 23020;
    internal const int PreviewMarker = -20_000;
    /// <summary>Hidden marker for one chisel kind's count on a map: <c>KindCountMarker - kind × 1,000 - count</c>, kind as in
    /// <see cref="ChiselKindNames"/>.</summary>
    internal const int KindCountMarker = -30_000;
    internal static readonly string[] ChiselKindNames = ["Avarice", "Procurement", "Scarabs", "Divination"];

    internal const int DefaultAffixCap = 10_000;
    /// <summary>Most special chisels a map takes, all kinds together. Every scaled affix reaches its cap at this count,
    /// so each chisel up to it makes the map harder and the next one is refused.</summary>
    internal const int MaxChisels = 200;

    internal static int Cap(string stat) => stat switch
    {
        "map_monsters_movement_speed_+%" => 300,
        // Ranged monsters past +150% attack or cast speed fire so often that the game freezes. The speed they lose comes
        // back as more damage (CapCompensation).
        "map_monsters_attack_speed_+%" or "map_monsters_cast_speed_+%" => 150,
        // Each charge is a buff with its own stats: thousands of them lag or crash the game, and frenzy charges add speed.
        // Charges past 10 come back as more damage (CapCompensation).
        "map_monster_maximum_power_charges" or "map_monster_maximum_frenzy_charges"
            or "map_monster_maximum_endurance_charges" => 10,
        "map_monsters_add_power_charge_on_hit_%" or "map_monsters_add_frenzy_charge_on_hit_%"
            or "map_monsters_add_endurance_charge_on_hit_%" or "map_monster_chance_to_gain_endurance_charge_when_hit_%" => 100,
        "map_monsters_%_physical_damage_to_add_as_fire" or "map_monsters_%_physical_damage_to_add_as_cold"
            or "map_monsters_%_physical_damage_to_add_as_lightning" or "map_monsters_%_physical_damage_to_add_as_chaos"
            or "map_monsters_physical_damage_%_to_add_as_random_element" => 1_000,
        "map_monsters_penetrate_elemental_resistances_%" => 75,
        "map_monsters_base_block_%" or "map_monsters_base_spell_block_%"
            or "map_monsters_avoid_freeze_and_chill_%" or "map_monsters_avoid_ignite_%"
            or "map_monsters_avoid_shock_%" or "map_monsters_avoid_elemental_ailments_%"
            or "map_monsters_avoid_poison_bleed_impale_%" or "map_monsters_avoid_ailments_%" => 90,
        "map_monsters_reflect_%_physical_damage" or "map_monsters_reflect_%_elemental_damage" => 100,
        "map_rare_monsters_physical_thorns_for_x_damage" or "map_rare_monsters_elemental_thorns_for_x_damage" => 100_000,
        // Stats that create objects (projectiles, chains, vines, monsters, shrine buffs): past these counts the
        // server and the client stall on every pack, so they stop well before the generic cap.
        "map_monster_skills_chain_X_additional_times" => 6,
        "map_monsters_additional_number_of_projecitles" => 8,
        "map_monster_add_x_grasping_vines_on_hit" => 4,
        "map_rare_monsters_possessed_with_touched_minions_num" => 10,
        "map_rare_monster_num_additional_modifiers" => 6,
        "map_unique_monsters_have_X_shrine_effects" => 5,
        _ => DefaultAffixCap,
    };

    /// <summary>The cap an affix grew toward before the stability caps: what the capped stats would have reached.</summary>
    static int UncappedCap(string stat) => stat switch
    {
        "map_monsters_attack_speed_+%" or "map_monsters_cast_speed_+%" => 300,
        "map_monster_maximum_power_charges" or "map_monster_maximum_frenzy_charges"
            or "map_monster_maximum_endurance_charges" => DefaultAffixCap,
        _ => Cap(stat),
    };

    /// <summary>Most more damage (percent) given back for charges past their cap.</summary>
    internal const double MaxChargeCompensation = 200;
    /// <summary>More damage (percent) given back per charge past its cap, like a hostile frenzy charge's.</summary>
    internal const double DamagePerMissingCharge = 4;

    /// <summary>The more-damage factor that gives monsters back what the stability caps took (owner, December 20): the
    /// attack or cast speed lost to the +150% cap exactly (same damage per second), and 4% per charge lost to the cap of
    /// 10, at most +200%. <paramref name="values"/> are the map's stock affix totals by stat id.</summary>
    internal static double CapCompensation(System.Collections.Generic.IEnumerable<(string Id, long Value)> values, int chisels)
    {
        double speed = 1, charges = 0;
        foreach (var (id, value) in values)
        {
            if (value <= 0 || chisels <= 0) continue;
            long capped = Scale(id, value, chisels), uncapped = ScaleTo(value, UncappedCap(id), chisels);
            if (uncapped <= capped) continue;
            if (id is "map_monsters_attack_speed_+%" or "map_monsters_cast_speed_+%")
                speed = Math.Max(speed, (100.0 + uncapped) / (100.0 + capped));
            else if (id is "map_monster_maximum_power_charges" or "map_monster_maximum_frenzy_charges"
                or "map_monster_maximum_endurance_charges")
                charges += (uncapped - capped) * DamagePerMissingCharge;
        }
        return speed * (1 + Math.Min(MaxChargeCompensation, charges) / 100);
    }

    static readonly Regex MonsterStatName = new(
        @"^map_(?:(?:normal|magic|rare|unique|non_unique)_)?(?:monsters?|boss)_",
        RegexOptions.CultureInvariant);
    static readonly Regex RewardOrMetadata = new(
        @"_(?:drop|drops|reward|rewards|experience|quantity|rarity|hash|index|id)(?:_|$)",
        RegexOptions.CultureInvariant);

    internal static bool IsEligible(string id, int semantics, bool scalable) =>
        scalable && semantics is 1 or 3 or 6 or 7 && MonsterStatName.IsMatch(id) && !RewardOrMetadata.IsMatch(id);

    /// <summary>The affix value after <paramref name="chisels"/> chisels: it grows geometrically from its rolled value to its
    /// cap, reached at <see cref="MaxChisels"/> whatever the roll, so every map is as hard at the same chisel count.</summary>
    internal static long Scale(string id, long value, int chisels) => ScaleTo(value, Cap(id), chisels);

    static long ScaleTo(long value, int cap, int chisels)
    {
        long magnitude = Math.Abs(value);
        if (magnitude == 0 || magnitude >= cap || chisels <= 0) return value;
        double progress = Math.Min(chisels, MaxChisels) / (double)MaxChisels;
        double scaled = magnitude * Math.Pow((double)cap / magnitude, progress);
        return (long)Math.Min(Math.Floor(scaled + 1e-9), cap) * Math.Sign(value);
    }
}
