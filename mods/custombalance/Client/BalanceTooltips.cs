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

    [Flags]
    private enum Rewrite { None = 0, Dissipation = 1, MapChisels = 2, Legendary = 4, AilmentChance = 8 }

    // Ranked series push chance to Freeze, Shock and Ignite past 100%, where the client's stat description switches to
    // "Always Freeze". Only a hit with enough elemental damage applies the ailment, so show the rolled percentage instead.
    private static readonly (string Marker, string Verb, Regex Always)[] AilmentChances =
    [
        ("ChanceToFreeze", "Freeze", new(@"\bAlways Freeze\b(?!s)", RegexOptions.CultureInvariant)),
        ("ChanceToShock", "Shock", new(@"\bAlways Shock\b(?!s)", RegexOptions.CultureInvariant)),
        ("ChanceToIgnite", "Ignite", new(@"\bAlways Ignite\b(?!s)", RegexOptions.CultureInvariant)),
    ];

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
            return (HasLegendaryImplicit(context, entity) ? Rewrite.Legendary : Rewrite.None)
                | (HasRankedAilmentChance(context, entity) ? Rewrite.AilmentChance : Rewrite.None);
        }

        IReadOnlyList<TooltipSection> Apply(bool scanVisible)
        {
            if (tracked.HasFlag(Rewrite.Dissipation)) return AdjustDissipation(context, trackedPopup, trackedBase, scanVisible);
            if (tracked.HasFlag(Rewrite.MapChisels)) return MapChiselBonuses(context, trackedEntity, trackedPopup);
            if (tracked.HasFlag(Rewrite.AilmentChance)) ShowAilmentChances(context, trackedEntity, trackedPopup, scanVisible);
            if (tracked.HasFlag(Rewrite.Legendary)) return ColorLegendaryLines(context, trackedEntity, trackedPopup, scanVisible);
            return [];
        }

        // A popup or item entity can be freed at any time (item put down, picked up, tooltip closed). Native memory
        // read through a stale handle crashed the client (December 18), so every deferred pass first checks that the
        // tracked item is still the hovered one and stops otherwise. An Alt press drops the popup handle (Alt rebuilds the
        // popup), so only the visible-label scan runs after it.
        void Forget()
        {
            tracked = Rewrite.None;
            trackedEntity = 0;
            trackedPopup = 0;
            refreshFrames = 0;
        }

        void RefreshFrame(float _)
        {
            if (refreshFrames == 0) return;
            refreshFrames--;
            if (tracked == Rewrite.None) return;
            if (context.Game.Hover.RefreshHoveredItem() is not { } hovered || hovered.EntityHandle != trackedEntity)
            {
                Forget();
                return;
            }
            Apply(scanVisible: true);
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
            if (context.Game.Hover.RefreshHoveredItem() is not { } hovered)
            {
                Forget();
                return;
            }
            // Always classify again: the same entity handle can come back after the item was put down and picked up.
            tracked = Classify(hovered.EntityHandle, hovered.MetadataPath);
            trackedEntity = hovered.EntityHandle;
            trackedPopup = 0;
            trackedBase = hovered.BaseName;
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
                BalanceData.CurrencyChiselDisplayHash => ("More Currency", "more Currency found"),
                BalanceData.ScarabChiselDisplayHash => ("More Scarabs", "more Scarabs found"),
                BalanceData.RarityChiselDisplayHash => ("Item Rarity", "increased Rarity of Items found"),
                BalanceData.DivinationChiselDisplayHash => ("More Divination Cards", "more Divination Cards found"),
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

    // Legendary implicits are drawn in red so they stand apart from native and Synthesis implicits.
    private const uint LegendaryRgba = 0xE63C3CFFu;
    private static readonly (ushort Hash, Regex Line)[] LegendaryLines =
    [
        (LegendaryCrafting.VitalGuardHash, new(@"\bLife\b.*\bBlock", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.AegisRenewalHash, new(@"\bEnergy Shield\b.*\bBlock", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.LuckyGuardHash, new(@"\bChance to Block is Lucky\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ReturningVolleyHash, new(@"\bProjectiles\b.*\bReturn", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.WandRicochetHash, new(@"\bChain", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.BarrageBeaconHash, new(@"\bBow Hits on the same Rare or Unique Enemy\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.SovereignPresenceHash, new(@"\bNon-Curse Auras from your Skills\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.SovereignPresenceHash, new(@"\bMana Reservation Efficiency of Skills\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.EndlessQuiverHash, new(@"\bSkills fire \d+ additional Projectiles\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ArcaneBarrageHash, new(@"\bSkills fire \d+ additional Projectiles\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.WindborneHasteHash, new(@"\bincreased Action Speed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.BlightedArrowsHash, new(@"\bPhysical Damage as Extra Chaos Damage\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ArcingConduitHash, new(@"\bProjectiles Chain\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ElementalBreachHash, new(@"\bPenetrates \d+% Elemental Resistances\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.LongReachHash, new(@"\bto Melee Strike Range\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.TitansReachHash, new(@"\bto Melee Strike Range\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.FlurryHash, new(@"\bincreased Attack Speed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ExecutionerHash, new(@"\bCulling Strike\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.EarthshakerHash, new(@"\bincreased Area of Effect\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.BrutalFortuneHash, new(@"\bchance to deal Double Damage\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ArchmagesFocusHash, new(@"\bLevel of all Spell Skill Gems\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.QuickenedIncantationHash, new(@"\bincreased Cast Speed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.RelentlessOnslaughtHash, new(@"\bOnslaught\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ArmourBreakerHash, new(@"\bignore Enemy Physical Damage Reduction\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.CleavingFuryHash, new(@"\bSplash Damage\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.StormOfBoltsHash, new(@"\bSkills fire \d+ additional Projectiles\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.ElementalRuinHash, new(@"\bExposure on Hit\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.AscendantMasteryHash, new(@"\bLevel of all Skill Gems\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.CataclysmHash, new(@"\bchance to Explode\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.RampagingReachHash, new(@"\bArea of Effect per Enemy killed recently\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.SpiritStrikesHash, new(@"\bStrike Skills target \d+ additional nearby Enem", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.EchoingArcanaHash, new(@"\bRepeat an additional Time\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.WindborneHasteOneHandHash, new(@"\bincreased Action Speed\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        (LegendaryCrafting.SpiritStrikesTwoHandHash, new(@"\bStrike Skills target \d+ additional nearby Enem", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
    ];

    // Custom mechanics borrow a dead stock stat (the client does not load the mod's own stat descriptions), so the
    // client draws that stat's stock text. No current item can roll these stats, so their text is replaced outright.
    private static readonly (ushort Hash, Regex Stock, string Text)[] LegendaryTexts =
    [
        (LegendaryCrafting.BarrageBeaconHash,
            new(@"[\d.,]+% of Physical Attack Damage Leeched as Mana per Blue Socket", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            $"Every {LegendaryCrafting.BarrageBeaconHits} Bow Hits on the same Rare or Unique Enemy fire 6 Arrows at it"),
        // Rampaging Reach: the stock text names the item's value and the stock cap; the server applies the current
        // per-kill value up to the raised cap (RampagingReach.cs), so show those. Markup between the parts is kept.
        (LegendaryCrafting.RampagingReachHash,
            new(@"\d+(?<mid>%[^\n]*?\bArea of Effect per Enemy killed recently, up to )50(?=%)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            FormattableString.Invariant($"{LegendaryCrafting.RampagingReachPerKill}${{mid}}{LegendaryCrafting.RampagingReachCap}")),
        // Echoing Arcana carries skill_repeat_count ("Skills Repeat…"); the server repeats spells only.
        (LegendaryCrafting.EchoingArcanaHash, new(@"\bSkills(?= Repeat an additional Time\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Spells"),
    ];
    // The stock stat's reminder text, shown with Alt, describes Mana Leech: drop it.
    private static readonly Regex LeechReminder = new(@"\n?[^\n]*\bMana Leech\b[^\n]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Tooltip lines carry PoE markup such as <augmented>{text}; that colour overrides the label's own colour.
    private static readonly Regex MarkupSpan = new(@"<(?<tag>[A-Za-z_]+(?:\([^)]*\))?)>\{(?<body>[^{}]*)\}",
        RegexOptions.CultureInvariant);
    private static bool HasLegendaryImplicit(IClientContext context, nint entity)
    {
        if (entity == 0) return false;
        foreach (var mod in context.Game.Inventory.GetItemMods(entity, ItemModKindMask.Implicit))
            foreach (var (hash, _) in LegendaryLines)
                if (mod.Hash16 == hash) return true;
        return false;
    }

    private static IReadOnlyList<TooltipSection> ColorLegendaryLines(IClientContext context, nint entity, nint popupHandle,
        bool scanVisible = false)
    {
        var controls = popupHandle != 0 && context.Game.Ui.WrapControl(popupHandle) is { } popup
            ? TooltipControls(popup, 1024) : [];
        if (scanVisible) controls.AddRange(VisibleLabels(context));
        foreach (var mod in context.Game.Inventory.GetItemMods(entity, ItemModKindMask.Implicit))
        {
            foreach (var (hash, stock, replacement) in LegendaryTexts)
            {
                if (mod.Hash16 != hash) continue;
                foreach (var control in controls)
                {
                    string text = control.Text;
                    if (!stock.IsMatch(text)) continue;
                    string revised = LeechReminder.Replace(stock.Replace(text, replacement), "");
                    if (revised != text) control.Text = revised;
                }
            }
            foreach (var (hash, line) in LegendaryLines)
            {
                if (mod.Hash16 != hash) continue;
                // Implicits are drawn above explicits, so the first matching line of a popup is the implicit one.
                // The visible scan also covers the separate Alt popup, so it recolors every line not yet red.
                foreach (var control in controls)
                {
                    string text = control.Text;
                    if (!line.IsMatch(text)) continue;
                    string revised = RedMarkup(text, line);
                    if (revised != text)
                    {
                        control.Text = revised;
                        if (control is ILabel label) label.SetForegroundColorRgba(LegendaryRgba);
                    }
                    if (!scanVisible) break;
                }
            }
        }
        return [];
    }

    private static IEnumerable<(Regex Always, string Text)> RankedAilmentChances(IClientContext context, nint entity)
    {
        if (entity == 0) yield break;
        foreach (var mod in context.Game.Inventory.GetItemMods(entity, ItemModKindMask.Explicit))
        {
            if (!mod.Id.StartsWith("CustomBalance", StringComparison.Ordinal) || mod.Values is not [>= 100 and var value, ..])
                continue;
            foreach (var (marker, verb, always) in AilmentChances)
                if (mod.Id.Contains(marker, StringComparison.Ordinal))
                    yield return (always, $"{value.ToString(CultureInfo.InvariantCulture)}% chance to {verb}");
        }
    }

    private static bool HasRankedAilmentChance(IClientContext context, nint entity)
    {
        foreach (var _ in RankedAilmentChances(context, entity)) return true;
        return false;
    }

    private static void ShowAilmentChances(IClientContext context, nint entity, nint popupHandle, bool scanVisible)
    {
        var chances = new List<(Regex Always, string Text)>(RankedAilmentChances(context, entity));
        if (chances.Count == 0) return;
        var controls = popupHandle != 0 && context.Game.Ui.WrapControl(popupHandle) is { } popup
            ? TooltipControls(popup, 1024) : [];
        // The visible scan also covers the separate Alt popup.
        if (scanVisible) controls.AddRange(VisibleLabels(context));
        foreach (var control in controls)
        {
            string text = control.Text;
            string revised = text;
            foreach (var (always, replacement) in chances) revised = always.Replace(revised, replacement);
            if (revised != text) control.Text = revised;
        }
    }

    private static List<IUiControl> VisibleLabels(IClientContext context)
    {
        var labels = new List<IUiControl>();
        if (context.Game.Ui.GetRootControl() is not { } root) return labels;
        var visible = new Queue<IUiControl>();
        visible.Enqueue(root);
        for (int inspected = 0; visible.Count > 0 && inspected < 4096; inspected++)
        {
            var control = visible.Dequeue();
            if (!control.Visible) continue;
            if (control is ILabel) labels.Add(control);
            foreach (var child in control.Children) visible.Enqueue(child);
        }
        return labels;
    }

    // A label can hold several tooltip lines: without Alt, "<augmented>{...}" per modifier; with Alt, a grey header line
    // followed by the plain effect text and a grey "<italic>{ — Unscalable Value}" suffix. Only the effect line turns red.
    private static string RedMarkup(string text, Regex line)
    {
        var rows = text.Split('\n');
        for (int i = 0; i < rows.Length; i++)
        {
            string row = rows[i];
            if (!line.IsMatch(row) || row.Contains("<red>{", StringComparison.Ordinal)) continue;
            string revised = RedRow(row, line);
            if (revised == row) continue;
            rows[i] = revised;
            return string.Join('\n', rows);
        }
        return text;
    }

    private static string RedRow(string row, Regex line)
    {
        // Recolor the markup span that holds the effect text; keep the others (such as the grey "Unscalable Value").
        foreach (Match span in MarkupSpan.Matches(row))
        {
            if (!line.IsMatch(span.Groups["body"].Value)) continue;
            var tag = span.Groups["tag"];
            return row[..tag.Index] + "red" + row[(tag.Index + tag.Length)..];
        }
        // Plain effect text: wrap the part before any trailing markup.
        int markup = row.IndexOf('<');
        string plain = (markup < 0 ? row : row[..markup]).TrimEnd('\r');
        if (!line.IsMatch(plain) || plain.Contains('{') || plain.Contains('}')) return row;
        string trimmed = plain.TrimEnd();
        return $"<red>{{{trimmed}}}" + row[trimmed.Length..];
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
