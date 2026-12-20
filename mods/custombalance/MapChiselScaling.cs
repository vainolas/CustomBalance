using System;
using System.Text.RegularExpressions;

internal static class MapChiselScaling
{
    // InitialNumWaveMonsters uses dummy_stat_display_nothing. The marker distinguishes preview data.
    internal const ushort PreviewHash = 23020;
    internal const int PreviewMarker = -20_000;

    internal const int DefaultAffixCap = 10_000;
    internal const int MaxChiselScalingSteps = 121;
    internal const decimal MonsterAffixMultiplierPerChisel = 1.10m;

    internal static int Cap(string stat) => stat switch
    {
        "map_monsters_movement_speed_+%" or "map_monsters_attack_speed_+%"
            or "map_monsters_cast_speed_+%" => 300,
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

    static readonly Regex MonsterStatName = new(
        @"^map_(?:(?:normal|magic|rare|unique|non_unique)_)?(?:monsters?|boss)_",
        RegexOptions.CultureInvariant);
    static readonly Regex RewardOrMetadata = new(
        @"_(?:drop|drops|reward|rewards|experience|quantity|rarity|hash|index|id)(?:_|$)",
        RegexOptions.CultureInvariant);

    internal static bool IsEligible(string id, int semantics, bool scalable) =>
        scalable && semantics is 1 or 3 or 6 or 7 && MonsterStatName.IsMatch(id) && !RewardOrMetadata.IsMatch(id);

    internal static decimal Multiplier(int steps)
    {
        decimal result = 1;
        for (int step = 0; step < steps; step++)
            result *= MonsterAffixMultiplierPerChisel;
        return result;
    }

    internal static long Scale(string id, long value, decimal multiplier)
    {
        long magnitude = Math.Abs(value);
        int cap = Cap(id);
        if (magnitude == 0 || magnitude >= cap) return value;
        return (long)Math.Min(magnitude * multiplier, cap) * Math.Sign(value);
    }
}
