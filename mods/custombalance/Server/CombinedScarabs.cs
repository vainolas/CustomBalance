using GameServer.Core.Protocol.Instance;

/// <summary>Scarabs that do several things (owner, December 21): each adds the other effects listed in
/// <see cref="BalanceData.CombinedScarabStats"/> on top of its own.</summary>
static class CombinedScarabs
{
    const string ScarabPath = "Metadata/Items/Scarabs/";

    internal static void Register(IModContext mod) => GameEvents.MapOpening.Add(mod.Manifest.Id, Combine);

    static void Combine(MapOpening request)
    {
        if (request.Campaign || request.Opening is not { } opening) return;
        var slots = request.ConsumeSlots is { } consumed
            ? consumed.Where(index => (uint)index < (uint)request.Slots.Count).Select(index => request.Slots[index])
            : request.Slots;
        var deviceSlots = slots.ToArray();
        var additions = new Dictionary<uint, int>();
        foreach (var (scarab, stat, bonus) in BalanceData.CombinedScarabStats)
        {
            int count = deviceSlots.Count(slot => slot.BaseId == ScarabPath + scarab);
            if (count == 0) continue;
            int current = additions.TryGetValue(stat, out int added) ? added : opening.Mods.Fragments.GetValueOrDefault(stat);
            additions[stat] = current + bonus * count;
        }
        if (additions.Count > 0) request.Opening = opening with { Mods = opening.Mods.WithFragmentStats(additions) };
    }
}
