#if !CUSTOMBALANCE_CLIENT
/// <summary>The gem tooltip's "Levels from Global Modifiers" reads the element's virtual stat
/// (<c>virtual_lightning_skill_gem_level_+</c>), which the server never sets: a "+X to Level of all Lightning Skill Gems"
/// counted in the real level (the skill record) but not in the tooltip (December 20: "Level 38" where the server
/// had 40). The virtual stat gets the element's value; the server reads only the plain stats, so nothing else changes.</summary>
static class GemLevelDisplay
{
    static readonly (uint Plain, uint Virtual)[] Elements =
    [
        (Stat.PhysicalSkillGemLevelPlus, Stat.VirtualPhysicalSkillGemLevelPlus),
        (Stat.ChaosSkillGemLevelPlus, Stat.VirtualChaosSkillGemLevelPlus),
        (Stat.FireSkillGemLevelPlus, Stat.VirtualFireSkillGemLevelPlus),
        (Stat.ColdSkillGemLevelPlus, Stat.VirtualColdSkillGemLevelPlus),
        (Stat.LightningSkillGemLevelPlus, Stat.VirtualLightningSkillGemLevelPlus),
    ];

    internal static void Register(IModContext mod) =>
        GameEvents.PlayerStatSources.Add(mod.Manifest.Id, (_, sources) =>
        {
            foreach (var (plain, virtualStat) in Elements)
                if (sources.TryGetValue(plain, out int value) && value != 0 && !sources.ContainsKey(virtualStat))
                    sources[virtualStat] = value;
            return sources;
        });
}
#endif
