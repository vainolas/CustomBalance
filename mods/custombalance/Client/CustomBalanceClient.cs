using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

public sealed class CustomBalanceClient : IClientMod
{
    private static RegexOptions Options => RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // The native property line wraps its value in colour markup ("Limit: <default>{1}").
    private static readonly Regex LimitLine = new(@"(?<=\bLimit:\s*(?:<[^<>{}]+>\{)?)\d+(?=\}|\b)", Options);

    /// <summary>Scarab tooltip lines the mod changes: the item, the stock text and the mod's value.</summary>
    private static readonly (string Item, Regex Line, string Value)[] ScarabLines =
    [
        (BalanceData.InstabilityScarabId, new(@"(?<=\bArea contains )2(?= additional Unstable Breaches\b)", Options),
            BalanceData.InstabilityBreaches.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.LegionScarabId, new(@"\ban additional Legion Encounter\b", Options),
            BalanceData.LegionScarabEncounters.ToString(CultureInfo.InvariantCulture) + " additional Legion Encounters"),
        (BalanceData.LegionScarabId, LimitLine, BalanceData.LegionScarabLimit.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.EssenceScarabId, new(@"(?<=\bArea contains )\d+(?= additional Imprisoned Monsters\b)", Options),
            BalanceData.EssenceScarabMonsters.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.EssenceScarabId, LimitLine, BalanceData.EssenceScarabLimit.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.RiskScarabId, new(@"(?<=\bArea has )\d+(?= additional random Modifiers?\b)", Options),
            BalanceData.RiskModifiersPerScarab.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.RiskScarabId, LimitLine, BalanceData.RiskScarabLimit.ToString(CultureInfo.InvariantCulture)),
        (BalanceData.WispsScarabId, LimitLine, BalanceData.WispsScarabLimit.ToString(CultureInfo.InvariantCulture)),
        // Combined scarabs (BalanceData.CombinedScarabStats): the effects the server adds join the scarab's own blue modifier
        // lines, after its last stock line. The lookahead keeps a redrawn tooltip from getting them twice.
        ("Metadata/Items/Scarabs/ScarabHarvest1", new(@"(?<=\bArea contains the Sacred Grove)(?!\n)", Options),
            "\nHarvest Crops are always high tier"),
        ("Metadata/Items/Scarabs/ScarabHarvest3", new(@"(?<=\bif possible)(?!\n)", Options),
            "\nArea contains the Sacred Grove\nLifeforce dropped by Harvest Monsters is Doubled"),
        ("Metadata/Items/Scarabs/ScarabBeyond4", new(@"(?<=\bchance to spawn a Unique Boss)(?!\n)", Options),
            "\nSlaying Enemies close together can attract monsters from Beyond"),
        (BalanceData.WispsScarabId, new(@"(?<=\bEmpowered by )2,?000(?= Wildwood Wisps\b)", Options),
            (BalanceData.NativeWildwoodWisps + BalanceData.ExtraWildwoodWisps).ToString(CultureInfo.InvariantCulture)),
        (BalanceData.PotencyScarabId, new(@"(?<=\bModifiers on Strongboxes in Area)(?!\n)", Options),
            "\nStrongbox Monsters are Enraged\nStrongbox Monsters have " + BalanceData.PotencyGuardianQuantity.ToString(CultureInfo.InvariantCulture)
            + "% increased Item Quantity\nStrongbox Monsters have " + BalanceData.PotencyGuardianAttackSpeed.ToString(CultureInfo.InvariantCulture)
            + "% increased Attack Speed\nStrongboxes in Area have " + BalanceData.PotencyBoxQuantity.ToString(CultureInfo.InvariantCulture)
            + "% increased Item Quantity"),
    ];

    private const string ProliferationChiselId = "Metadata/Items/Currency/CurrencyMapQualityPackSize";
    /// <summary>Chisel tooltip lines the mod changes: Proliferation boosts league mechanic rewards, not pack size.</summary>
    private static readonly (string Item, Regex Line, string Value)[] ChiselLines =
    [
        (ProliferationChiselId, new(@"\benhancing Pack Size\b", Options), "enhancing League Mechanic rewards"),
    ];

    private static readonly Regex LimitLabel = new(@"^\s*Limit:?\s*$", Options);
    private static readonly Regex SplitLimitValue = new(@"(?<=^\s*(?:<[^<>{}]+>\{)?)\d+(?=\}?\s*$)", Options);
    /// <summary>The scarabs whose map device limit the mod sets, and that limit.</summary>
    private static readonly (string Item, int Limit)[] ScarabLimits =
    [
        (BalanceData.RiskScarabId, BalanceData.RiskScarabLimit),
        (BalanceData.WispsScarabId, BalanceData.WispsScarabLimit),
        (BalanceData.LegionScarabId, BalanceData.LegionScarabLimit),
        (BalanceData.EssenceScarabId, BalanceData.EssenceScarabLimit),
    ];

    public void Load(IClientContext context)
    {
        CbUiEscape.Register(context);
        CurrencyCraftingClient.Register(context);
        SynthesisRangesClient.Register(context);
        var installation = new DirectoryInfo(context.ModDirectory).Parent?.Parent?.Parent;
        if (installation is null) return;
        var settings = new LocalSettings(installation.FullName);
        LegendaryBenchClient.Register(context, () => settings.Enabled("legendaryCrafting", "legendaryCrafting"));
        HarvestRankedClient.Register(context, () =>
            settings.Enabled("advancedCrafting", "advancedCrafting") && settings.Enabled("rankedHarvest", "rankedHarvest"));
        // Craft Item's button sits beside the shop's at Faustus, so it needs the shop on.
        CraftItemClient.Register(context, () => settings.Enabled("advancedCrafting", "advancedCrafting")
            && settings.Enabled("rankedShop", "rankedShop") && settings.Enabled("craftItem", "craftItem"));
        RankedShopClient.Register(context, () =>
            settings.Enabled("advancedCrafting", "advancedCrafting") && settings.Enabled("rankedShop", "rankedShop"));
        LootCleanupClient.Register(context, () => settings.Enabled("lootCleanup", "lootCleanup"));
        MapChiselPreview.Register(context);
        BalanceTooltips.Register(context, () => settings.Enabled("gems", "penanceBrand"));
        EssenceTooltips.Register(context);
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            string item = tooltip.Item.MetadataPath;
            bool chisel = string.Equals(item, ProliferationChiselId, StringComparison.OrdinalIgnoreCase);
            var lines = Array.FindAll(chisel ? ChiselLines : ScarabLines,
                line => string.Equals(line.Item, item, StringComparison.OrdinalIgnoreCase));
            if (lines.Length == 0 || !(chisel ? settings.Enabled("mapChisels", "mapChisels") : settings.Enabled("scarabs", "breachScarab")) ||
                context.Game.Ui.WrapControl(tooltip.PopupHandle) is not { } popup)
                return [];

            var pending = new Queue<IUiControl>();
            pending.Enqueue(popup);
            bool limitLabel = false;
            for (int visited = 0; pending.Count > 0 && visited < 128; visited++)
            {
                var control = pending.Dequeue();
                string original = control.Text, revised = original;
                foreach (var (_, line, value) in lines)
                    revised = line.Replace(revised, value, 1);
                // A property whose label and value are separate controls: the value right after "Limit:".
                if (limitLabel && Array.Find(ScarabLimits, entry =>
                        string.Equals(entry.Item, item, StringComparison.OrdinalIgnoreCase)) is { Item: not null } limit)
                    revised = SplitLimitValue.Replace(revised, limit.Limit.ToString(CultureInfo.InvariantCulture), 1);
                if (!string.IsNullOrWhiteSpace(original))
                    limitLabel = LimitLabel.IsMatch(original);
                if (revised != original)
                    control.Text = revised;
                foreach (var child in control.Children)
                    pending.Enqueue(child);
            }
            return [];
        }));
    }

    public void Unload() { }

    private sealed class LocalSettings(string root)
    {
        private readonly string serverMods = Path.Combine(root, "Mods", "Binaries");
        private readonly string savedSettings = Path.Combine(root, "data", "mods", "custombalance.json");
        private readonly string declarations = Path.Combine(root, "Mods", "Binaries", "custombalance", "settings.json");

        internal bool Enabled(string key, string legacyKey)
        {
            try
            {
                if (!File.Exists(declarations)) return false;
                string state = Path.Combine(serverMods, "mod-state.txt");
                if (File.Exists(state))
                    foreach (string line in File.ReadLines(state))
                    {
                        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        if (words is [var id, var enabled] && id.Equals("custombalance", StringComparison.OrdinalIgnoreCase)
                            && enabled.Equals("off", StringComparison.OrdinalIgnoreCase))
                            return false;
                    }
                if (File.Exists(savedSettings))
                {
                    using var saved = JsonDocument.Parse(File.ReadAllText(savedSettings));
                    bool? current = ReadSwitch(saved.RootElement, key)
                        ?? ReadSwitch(saved.RootElement, legacyKey);
                    if (current is { } enabled) return enabled;
                }
                using var defaults = JsonDocument.Parse(File.ReadAllText(declarations));
                return defaults.RootElement.TryGetProperty("settings", out var settings) &&
                    settings.TryGetProperty(key, out var declaration) &&
                    ReadSwitch(declaration, "default") == true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException)
            {
                return false;
            }
        }
        private static bool? ReadSwitch(JsonElement values, string name)
        {
            foreach (var property in values.EnumerateObject())
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    return property.Value.GetBoolean();
            return null;
        }
    }
}
