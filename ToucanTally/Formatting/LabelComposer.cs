using System.Collections.Generic;
using System.Numerics;
using ToucanTally.Events;

namespace ToucanTally.Formatting;

internal enum SegmentSymbol
{
    None,
    Estimate,
    Regen,
}

internal readonly record struct Segment(string Text, Vector4 Color, SegmentSymbol Symbol = SegmentSymbol.None);

/// <summary>Composes display labels only; never changes the event label or its estimate provenance.</summary>
internal static class LabelComposer
{
    internal static void Append(List<Segment> segments, CombatEvent combatEvent, Vector4 color, bool hideHealingSymbols)
    {
        var label = combatEvent.Label;
        if (label.Length == 0) return;

        var isHeal = combatEvent.Category is EventCategory.IncomingHeal or EventCategory.OutgoingHeal;
        var genericRegen = isHeal && !combatEvent.LabelIsSkill;
        var estimated = label[0] == '~';

        if (isHeal && hideHealingSymbols)
        {
            // The generic Regen glyph has no skill name to preserve. Keep a plain label if
            // there is no amount, so hiding cosmetic symbols cannot produce a blank line.
            if (genericRegen && (combatEvent.Amount > 0 || combatEvent.ShieldAmount > 0)) return;

            if (estimated) label = label[1..].TrimStart();
            if (label.Length > 0) segments.Add(new Segment(Lead(segments) + label, color));
            return;
        }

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

    private static string Lead(List<Segment> segments)
    {
        return segments.Count == 0 ? string.Empty : " ";
    }
}
