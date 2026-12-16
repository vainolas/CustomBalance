using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

internal static class BalanceTooltips
{
    private const string PenanceBrandPath = "Metadata/Items/Gems/SkillGemPenanceBrand";
    private const string DissipationName = "Penance Brand of Dissipation";
    private static readonly Regex Activation = new(
        @"(Activates every\s+)(?:[\d.,]+\s+)?seconds?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex EnergyDamage = new(
        @"\d+(?:[.,]\d+)?%\s+(?:more|increased)\s+(?:Damage with Hits(?: and Ailments)?|Damage with Ailments|Hit Damage|Ailment Damage|Damage)(?=[^\r\n]*(?:per|for each)[^\r\n]*Energy)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static void Register(IClientContext context, Func<bool> gemsEnabled)
    {
        ItemTooltipContext? current = null;
        IDisposable? refresh = null;
        int advancedRefreshFrames = 0;
        void RefreshAdvancedTooltip(float _)
        {
            if (advancedRefreshFrames == 0) return;
            advancedRefreshFrames--;
            AdjustVisibleDissipationPopups(context);
        }
        context.Game.Lifecycle.Frame += RefreshAdvancedTooltip;
        context.TrackDisposable(new FrameSubscription(() =>
            context.Game.Lifecycle.Frame -= RefreshAdvancedTooltip));
        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            if (string.Equals(tooltip.Item.MetadataPath, PenanceBrandPath, StringComparison.OrdinalIgnoreCase) && gemsEnabled())
            {
                current = tooltip;
                ScheduleRefresh();
                return AdjustDissipation(context, tooltip);
            }
            if (tooltip.Item.MetadataPath.StartsWith("Metadata/Items/Maps/", StringComparison.OrdinalIgnoreCase))
            {
                current = tooltip;
                ScheduleRefresh();
                return MapChiselBonuses(context, tooltip);
            }
            current = null;
            return [];
        }));
        context.TrackDisposable(context.Game.Input.OnKey(key =>
        {
            if (key.IsRepeat || key.VirtualKey is not (0x12 or 0xA4 or 0xA5)) return;
            if (current?.Item.MetadataPath.StartsWith("Metadata/Items/Maps/", StringComparison.OrdinalIgnoreCase) == true)
                ScheduleRefresh();
            if (!gemsEnabled()) return;

            // Alt can open a separate comparison popup that never enters the regular item-tooltip callback.
            advancedRefreshFrames = 3;
        }));

        void ScheduleRefresh()
        {
            refresh?.Dispose();
            refresh = context.Scheduler.RunAfter(TimeSpan.FromMilliseconds(60), () =>
            {
                if (current is not { } tooltip || context.Game.Hover.RefreshHoveredItem() is not { } hovered ||
                    hovered.EntityHandle != tooltip.Item.EntityHandle)
                    return;
                if (string.Equals(hovered.MetadataPath, PenanceBrandPath, StringComparison.OrdinalIgnoreCase))
                    AdjustDissipation(context, tooltip);
                else
                    MapChiselBonuses(context, tooltip);
            });
        }
    }

    private sealed class FrameSubscription(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }

    private static IReadOnlyList<TooltipSection> AdjustDissipation(IClientContext context, ItemTooltipContext tooltip)
    {
        if (context.Game.Ui.WrapControl(tooltip.PopupHandle) is not { } popup) return [];
        var controls = TooltipControls(popup);
        bool dissipation = string.Equals(tooltip.Item.BaseName, DissipationName, StringComparison.OrdinalIgnoreCase);
        foreach (var control in controls)
            dissipation |= control.Text.Contains(DissipationName, StringComparison.OrdinalIgnoreCase);
        if (!dissipation) return [];
        return ReplaceDissipationLines(controls);
    }

    private static void AdjustVisibleDissipationPopups(IClientContext context)
    {
        if (context.Game.Ui.GetRootControl() is not { } root) return;
        var visible = new Queue<IUiControl>();
        visible.Enqueue(root);
        for (int inspected = 0; visible.Count > 0 && inspected < 4096; inspected++)
        {
            var control = visible.Dequeue();
            if (!control.Visible) continue;
            if (control.Text.Contains(DissipationName, StringComparison.OrdinalIgnoreCase))
            {
                var parent = control.Parent;
                for (int depth = 0; parent is not null && depth < 6; depth++, parent = parent.Parent)
                {
                    var tooltip = TooltipControls(parent);
                    if (!tooltip.Exists(line => line.Visible && EnergyDamage.IsMatch(line.Text))) continue;
                    ReplaceDissipationLines(tooltip);
                    break;
                }
            }
            foreach (var child in control.Children) visible.Enqueue(child);
        }
    }

    private static IReadOnlyList<TooltipSection> ReplaceDissipationLines(List<IUiControl> controls)
    {
        string seconds = (BalanceData.PenanceBrandIntervalMs / 1000m).ToString(CultureInfo.InvariantCulture);
        string percent = BalanceData.PenanceBrandMoreDamagePerEnergy.ToString(CultureInfo.InvariantCulture);
        var extra = new List<TooltipLine>();
        bool replacedActivation = false;
        bool replacedHits = false;
        bool replacedAilments = false;
        foreach (var control in controls)
        {
            string original = control.Text;
            string revised = Activation.Replace(original, match =>
            {
                replacedActivation = true;
                return $"{match.Groups[1].Value}{seconds} seconds";
            });
            revised = EnergyDamage.Replace(revised, match =>
            {
                bool hit = match.Value.Contains("Hit", StringComparison.OrdinalIgnoreCase);
                bool ailment = match.Value.Contains("Ailment", StringComparison.OrdinalIgnoreCase);
                replacedHits |= hit || !ailment;
                replacedAilments |= ailment;
                string kind = hit && ailment ? "Hits and Ailments" : ailment ? "Ailments" : "Hits";
                return $"{percent}% more Damage with {kind}";
            });
            if (revised != original) control.Text = revised;
        }
        if (!replacedActivation) extra.Add(new TooltipLine($"Activates every {seconds} seconds while Attached"));
        if (!replacedHits) extra.Add(new TooltipLine($"{percent}% more Damage with Hits per additional Energy"));
        if (!replacedAilments) extra.Add(new TooltipLine($"{percent}% more Damage with Ailments per additional Energy"));
        return extra.Count == 0 ? [] : [new TooltipSection(extra)];
    }

    private static IReadOnlyList<TooltipSection> MapChiselBonuses(IClientContext context, ItemTooltipContext tooltip)
    {
        var lines = new List<TooltipLine>();
        var controls = context.Game.Ui.WrapControl(tooltip.PopupHandle) is { } popup
            ? TooltipControls(popup) : [];
        foreach (var mod in context.Game.Inventory.GetItemMods(tooltip.Item.EntityHandle, ItemModKindMask.Hidden))
        {
            if (mod.Values is not [> 0 and var bonus]) continue;
            var (heading, effect) = mod.Hash16 switch
            {
                BalanceData.CurrencyChiselDisplayHash => ("More Currency", "more Currency Items found"),
                BalanceData.ScarabChiselDisplayHash => ("More Scarabs", "more Scarabs found"),
                BalanceData.RarityChiselDisplayHash => ("Item Rarity", "increased Rarity of Items found"),
                _ => ("", ""),
            };
            if (heading.Length == 0) continue;

            string value = bonus.ToString(CultureInfo.InvariantCulture);
            var label = new Regex($@"(?<value>\b{Regex.Escape(heading)}\s*:\s*\+?[\d,.]+%)(?:\s*\(Chisels: \+\d+%\))?",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            bool found = false;
            foreach (var control in controls)
            {
                string text = control.Text;
                string revised = label.Replace(text, match =>
                {
                    found = true;
                    return $"{match.Groups["value"].Value} (Chisels: +{value}%)";
                });
                if (revised != text) control.Text = revised;
            }
            if (!found) lines.Add(new TooltipLine($"{value}% {effect} from Chisels"));
        }
        return lines.Count == 0 ? [] : [new TooltipSection(lines)];
    }

    private static List<IUiControl> TooltipControls(IUiControl popup)
    {
        var controls = new List<IUiControl>();
        var pending = new Queue<IUiControl>();
        pending.Enqueue(popup);
        while (pending.Count > 0 && controls.Count < 128)
        {
            var control = pending.Dequeue();
            controls.Add(control);
            foreach (var child in control.Children) pending.Enqueue(child);
        }
        return controls;
    }
}
