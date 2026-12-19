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
    private static readonly Regex EffectLine = new(
        @"(?<=\bArea contains )2(?= additional Unstable Breaches\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public void Load(IClientContext context)
    {
        CurrencyCraftingClient.Register(context);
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
        MapChiselPreview.Register(context);
        BalanceTooltips.Register(context, () => settings.Enabled("gems", "penanceBrand"));
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            if (!string.Equals(tooltip.Item.MetadataPath, BalanceData.InstabilityScarabId, StringComparison.OrdinalIgnoreCase) ||
                !settings.Enabled("scarabs", "breachScarab") ||
                context.Game.Ui.WrapControl(tooltip.PopupHandle) is not { } popup)
                return [];

            var pending = new Queue<IUiControl>();
            pending.Enqueue(popup);
            for (int visited = 0; pending.Count > 0 && visited < 128; visited++)
            {
                var control = pending.Dequeue();
                string original = control.Text;
                string revised = EffectLine.Replace(original,
                    BalanceData.InstabilityBreaches.ToString(CultureInfo.InvariantCulture), 1);
                if (revised != original)
                {
                    control.Text = revised;
                    return [];
                }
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
        private readonly string savedSettings = Path.Combine(root, "data", "mods", "CustomBalance.json");
        private readonly string declarations = Path.Combine(root, "Mods", "Binaries", "CustomBalance", "settings.json");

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
                        if (words is [var id, var enabled] && id.Equals("CustomBalance", StringComparison.OrdinalIgnoreCase)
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
