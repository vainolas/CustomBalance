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
    // The mod's GrantedEffectStatSets overlay (patches/advanced-crafting.datpatch.json) already gives the client these
    // values, so the gem text is native and needs no rewrite. The rewrite below is only a fallback for a client
    // without that table: on an Alt press the game resets the gem text after the frame callback, so it can flicker.
    private static readonly Regex Activation = new(
        @"(Activates every\s+)(?:[\d.,]+\s+)?seconds?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex EnergyDamage = new(
        @"\d+(?:[.,]\d+)?%\s+(?:more|increased)\s+(?:Damage with Hits(?: and Ailments)?|Damage with Ailments|Hit Damage|Ailment Damage|Damage)(?=[^\r\n]*(?:per|for each)[^\r\n]*Energy)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private enum Rewrite { None, Dissipation, MapChisels }

    // Alt (Advanced Mod Descriptions) and cached popups can be rebuilt without the tooltip callback. Every rewrite
    // below is idempotent, so after an Alt press or release the hovered item's rewrite runs at once and again on each
    // of the next frames: a stock line is corrected on the frame after it reappears instead of after a delay.
    private const int AltRefreshFrames = 30;

    internal static void Register(IClientContext context, Func<bool> gemsEnabled)
    {
        var tracked = Rewrite.None;
        nint trackedEntity = 0;
        nint trackedPopup = 0;
        string trackedBase = "";
        int refreshFrames = 0;

        Rewrite Classify(nint entity, string metadataPath)
        {
            if (string.Equals(metadataPath, PenanceBrandPath, StringComparison.OrdinalIgnoreCase))
                return gemsEnabled() ? Rewrite.Dissipation : Rewrite.None;
            if (metadataPath.StartsWith("Metadata/Items/Maps/", StringComparison.OrdinalIgnoreCase))
                return Rewrite.MapChisels;
            return Rewrite.None;
        }

        IReadOnlyList<TooltipSection> Apply(bool scanVisible) => tracked switch
        {
            Rewrite.Dissipation => AdjustDissipation(context, trackedPopup, trackedBase, scanVisible),
            Rewrite.MapChisels => MapChiselBonuses(context, trackedEntity, trackedPopup),
            _ => [],
        };

        void RefreshFrame(float _)
        {
            if (refreshFrames == 0) return;
            refreshFrames--;
            if (tracked != Rewrite.None) Apply(scanVisible: true);
        }
        context.Game.Lifecycle.Frame += RefreshFrame;
        context.TrackDisposable(new FrameSubscription(() => context.Game.Lifecycle.Frame -= RefreshFrame));

        context.TrackDisposable(context.Game.Tooltips.RegisterItemTooltipAugmenter(tooltip =>
        {
            tracked = Classify(tooltip.Item.EntityHandle, tooltip.Item.MetadataPath);
            trackedEntity = tooltip.Item.EntityHandle;
            trackedPopup = tooltip.PopupHandle;
            trackedBase = tooltip.Item.BaseName;
            if (tracked == Rewrite.None) return [];
            // Text set later in the same rebuild may overwrite a line, so check again over the next few frames.
            refreshFrames = Math.Max(refreshFrames, 3);
            return Apply(scanVisible: false);
        }));

        context.TrackDisposable(context.Game.Input.OnKey(key =>
        {
            if (key.IsRepeat || key.VirtualKey is not (0x12 or 0xA4 or 0xA5)) return;
            // PoE reuses a cached popup when the pointer returns to an item, without the tooltip callback, so the
            // tracked item can be the previous one: ask which item is hovered right now.
            if (context.Game.Hover.RefreshHoveredItem() is { } hovered && hovered.EntityHandle != trackedEntity)
            {
                tracked = Classify(hovered.EntityHandle, hovered.MetadataPath);
                trackedEntity = hovered.EntityHandle;
                trackedPopup = 0;
                trackedBase = hovered.BaseName;
            }
            if (tracked == Rewrite.None) return;
            Apply(scanVisible: true);
            refreshFrames = AltRefreshFrames;
        }));
    }

    private sealed class FrameSubscription(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }

    private static IReadOnlyList<TooltipSection> AdjustDissipation(IClientContext context, nint popupHandle, string baseName,
        bool scanVisible)
    {
        if (scanVisible) AdjustVisibleDissipationPopups(context);
        if (popupHandle == 0 || context.Game.Ui.WrapControl(popupHandle) is not { } popup) return [];
        var controls = TooltipControls(popup);
        bool dissipation = string.Equals(baseName, DissipationName, StringComparison.OrdinalIgnoreCase);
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

    private static IReadOnlyList<TooltipSection> MapChiselBonuses(IClientContext context, nint entity, nint popupHandle)
    {
        var lines = new List<TooltipLine>();
        var controls = popupHandle != 0 && context.Game.Ui.WrapControl(popupHandle) is { } popup
            ? TooltipControls(popup) : [];
        foreach (var mod in context.Game.Inventory.GetItemMods(entity, ItemModKindMask.Hidden))
        {
            if (mod.Values is not [> 0 and var bonus]) continue;
            var (heading, effect) = mod.Hash16 switch
            {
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

    private static List<IUiControl> TooltipControls(IUiControl popup, int limit = 128)
    {
        var controls = new List<IUiControl>();
        var pending = new Queue<IUiControl>();
        pending.Enqueue(popup);
        while (pending.Count > 0 && controls.Count < limit)
        {
            var control = pending.Dequeue();
            controls.Add(control);
            foreach (var child in control.Children) pending.Enqueue(child);
        }
        return controls;
    }
}
