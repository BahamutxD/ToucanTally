using System.Collections.Generic;
using System.Numerics;
using ToucanTally.Events;
using ToucanTally.Rendering;

namespace ToucanTally.Formatting;

internal enum SegmentSymbol
{
    None,
    Estimate,
    Regen,
}

internal readonly record struct Segment(string Text, Vector4 Color, SegmentSymbol Symbol = SegmentSymbol.None);

/// <summary>
/// This is the actual "UI element" that scrolls the screen and appears, icon, textsize and segments of text.
/// </summary>
internal sealed class ComposedLine
{
    public required List<Segment> Segments { get; init; }

    /// <summary>Smaller second line (used for healer name, if enabled)</summary>
    public Segment? SubLine { get; init; }

    public uint IconId { get; init; }
    public bool IconIsStatus { get; init; }
    public Vector4 IconColor { get; init; } = Vector4.One;
    public uint[]? PeriodicIcons { get; init; }

    /// <summary>True when "Hide icons" is on, so the box draws no icon and leaves no gap for one.</summary>
    public bool HideIcon { get; init; }
    public bool Sticky { get; init; }
    public int? FontSize { get; init; }
    public int FontSizePercent { get; init; } = HitTextScale.MinPercent;

    public float RestSize(float baseSize) => HitTextScale.Resolve(FontSize, baseSize, FontSizePercent);
}

/// <summary>
/// Turns a combat event into the actual ComposedLine.
/// </summary>
internal static class LineComposer
{
    public static ComposedLine Compose(CombatEvent combatEvent, EventSetting setting, Configuration configuration)
    {
        var segments = new List<Segment>(5);
        var color = setting.Color;
        var sticky = setting.Sticky;
        ModifierSetting? modifier = null;
        var isShield = combatEvent.Category is EventCategory.OutgoingShield or EventCategory.IncomingShield;
        var shieldGreen = new Vector4(0.45f, 1f, 0.55f, 1f);
        var isHeal = combatEvent.Category is EventCategory.IncomingHeal or EventCategory.OutgoingHeal;

        if (combatEvent.Modifier is { } kind && configuration.Modifiers.TryGetValue(kind, out var candidate) && candidate.Enabled)
        {
            modifier = candidate;
            sticky |= candidate.Sticky;
        }

        // A crit heal stays in the heal colour (green by default) instead of taking the gold crit colour. It still
        // gets the crit word and the sticky zoom.
        var modifierColor = modifier == null ? color : isHeal && combatEvent.IsCrit ? color : modifier.Color;

        // Crit marks: "!" after the number instead of the word, like the game's own text.
        var mark = string.Empty;
        if (configuration.ShowCritMarks && modifier != null)
        {
            mark = combatEvent.Modifier switch
            {
                Modifier.Crit => configuration.CritMark,
                Modifier.DirectHit => configuration.DirectHitMark,
                Modifier.CritDirectHit => configuration.CritDirectHitMark,
                _ => string.Empty,
            };
        }

        if (combatEvent.Amount > 0)
        {
            var sign = combatEvent.Category switch
            {
                EventCategory.OutgoingShield or EventCategory.IncomingShield => "+",
                EventCategory.IncomingDamage or EventCategory.MpLoss => "-",
                EventCategory.IncomingHeal or EventCategory.OutgoingHeal or EventCategory.MpGain => "+",
                _ => string.Empty,
            };
            if (isShield) segments.Add(new Segment("[", color));
            segments.Add(new Segment(NumberFormatter.Format(combatEvent.Amount, configuration.Numbers, sign, mark), isShield ? shieldGreen : modifierColor));
            if (isShield) segments.Add(new Segment("]", color));
        }

        if (combatEvent.ShieldAmount > 0)
        {
            var shieldCategory = combatEvent.Category == EventCategory.IncomingHeal ? EventCategory.IncomingShield : EventCategory.OutgoingShield;
            var bracket = configuration.Events.TryGetValue(shieldCategory, out var shieldSetting) ? shieldSetting.Color : new Vector4(0.38f, 0.72f, 1f, 1f);
            segments.Add(new Segment(" [", bracket));
            segments.Add(new Segment(NumberFormatter.Format(combatEvent.ShieldAmount, configuration.Numbers), shieldGreen));
            segments.Add(new Segment("]", bracket));
        }
        if (isShield && !configuration.HideSkillNames)
            segments.Add(new Segment(" Shield", shieldGreen));

        var plainAuto = combatEvent.IsAutoAttack && configuration.AutoAttacks == AutoAttackDisplay.Plain;
        var hideLabel = (configuration.HideSkillNames || plainAuto) && (combatEvent.Amount > 0 || combatEvent.ShieldAmount > 0) && combatEvent.LabelIsSkill;
        if (combatEvent.Label.Length > 0 && !hideLabel)
        {
            // Only the presentation changes: the original label remains intact for filters,
            // attribution, capture and logs. A leading "~" is the existing estimate convention.
            var label = combatEvent.Label;
            var genericRegen = isHeal && !combatEvent.LabelIsSkill;
            var estimated = label[0] == '~';
            if (!estimated && !genericRegen)
            {
                segments.Add(new Segment(Lead(segments) + label, color));
            }
            else
            {
                var lead = Lead(segments);
                if (lead.Length > 0) segments.Add(new Segment(lead, color));
                if (estimated)
                {
                    segments.Add(new Segment(string.Empty, color, SegmentSymbol.Estimate));
                    label = label[1..];
                }

                if (genericRegen)
                {
                    if (estimated && label.StartsWith(' '))
                        segments.Add(new Segment(" ", color));
                    segments.Add(new Segment(string.Empty, color, SegmentSymbol.Regen));
                }
                else if (label.Length > 0)
                {
                    segments.Add(new Segment(label, color));
                }
            }
        }

        var overhealShownAsAmount = combatEvent.Modifier == Modifier.Overheal && configuration.ShowOverhealAmount;
        if (modifier != null && modifier.Text.Length > 0 && !overhealShownAsAmount && !configuration.HideModifierText && !(mark.Length > 0 && combatEvent.Amount > 0))
        {
            segments.Add(new Segment(" " + modifier.Text, modifierColor));
        }

        if (combatEvent.Overheal > 0 && configuration.ShowOverhealAmount)
        {
            segments.Add(new Segment(NumberFormatter.Format(combatEvent.Overheal, configuration.Numbers, " (", " over)"), color));
        }

        if (combatEvent.Hits > 1)
        {
            var hits = configuration.ShortThrottleText ? $" {combatEvent.Hits}++" : $" ({combatEvent.Hits} hits)";
            segments.Add(new Segment(hits, color));
        }

        var isIncomingAttack = combatEvent.Category is EventCategory.IncomingDamage or EventCategory.IncomingMiss;
        Segment? subLine = null;
        if (combatEvent.Actor.Length > 0
            && (!(isHeal || isShield) || configuration.ShowNamesOnHeals)
            && (!isIncomingAttack || configuration.ShowNamesOnIncomingDamage))
        {
            var actorColor = configuration.ColorNamesByRole ? RoleColor(combatEvent.ActorRole, configuration, color) : color;
            subLine = new Segment(combatEvent.Actor, actorColor);
        }

        return new ComposedLine
        {
            Segments = segments,
            SubLine = subLine,
            IconId = combatEvent.IconId,
            IconIsStatus = combatEvent.IconIsStatus,
            IconColor = setting.Color,
            PeriodicIcons = combatEvent.PeriodicIcons,
            HideIcon = configuration.HideIcons || plainAuto,
            Sticky = sticky,
            FontSize = setting.FontSize,
            // Honor the same enabled modifier used for color, labels and sticky behavior.
            FontSizePercent = HitTextScale.ForModifier(modifier == null ? null : combatEvent.Modifier,
                configuration.CritSizePercent, configuration.DirectHitSizePercent, configuration.CritDirectHitSizePercent),
        };
    }

    private static string Lead(List<Segment> segments)
    {
        return segments.Count == 0 ? string.Empty : " ";
    }

    private static Vector4 RoleColor(Role role, Configuration configuration, Vector4 fallback)
    {
        return role switch
        {
            Role.Tank => configuration.TankColor,
            Role.Healer => configuration.HealerColor,
            Role.Dps => configuration.DpsColor,
            _ => fallback,
        };
    }
}
