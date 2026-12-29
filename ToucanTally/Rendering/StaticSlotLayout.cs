using System;

namespace ToucanTally.Rendering;

/// <summary>A static vertical line occupies a physical interval, regardless of which stream owns it.</summary>
internal readonly record struct StaticSlot(float Y, float Height);

/// <summary>Pure placement policy shared by preview and live combat. Existing positions never move.</summary>
internal static class StaticSlotLayout
{
    private const float Epsilon = 0.01f;

    public static float Find(ReadOnlySpan<StaticSlot> occupied, float height, float lineHeight, float gap,
        bool up, bool preferFirst, int freeMargin, bool hasPrevious, float previousY, float previousHeight,
        float referencePitch = 0f)
    {
        if (height <= 0f || lineHeight <= 0f) return float.NaN;
        var h = MathF.Min(height, lineHeight);
        var start = up ? height - h : 0f;
        if (occupied.IsEmpty) return start;

        // Margin is a distance in the area's normal slot steps, measured from the
        // starting edge, NOT a count of extra empty incoming-sized lines.
        // At margin 2, the next occupied row may start two normal pitches away.
        var pitch = referencePitch > 0f ? referencePitch : h + gap;
        var margin = Math.Clamp(freeMargin, 0, 20);
        var depth = MathF.Min(height, MathF.Max(h, margin * pitch - gap));
        var firstFree = Free(occupied, height, h, gap, start, 0f, up);
        var runStart = up ? height - depth : 0f;
        if (preferFirst && firstFree && !Overlaps(occupied, runStart, depth, gap))
            return start;

        // While the first row is free but its margin is blocked, do not backfill
        // the reserved run: doing so can keep it blocked forever under steady traffic.
        // Other free space remains usable and existing lines are never moved.
        var reserved = preferFirst && firstFree ? MathF.Min(height, depth + gap) : 0f;
        var preferred = hasPrevious
            ? (up ? previousY - h - gap : previousY + previousHeight + gap)
            : start;
        if (Free(occupied, height, h, gap, preferred, reserved, up))
            return Math.Clamp(preferred, 0f, height - h);

        var best = float.NaN;
        foreach (var slot in occupied)
        {
            var candidate = up ? slot.Y - h - gap : slot.Y + slot.Height + gap;
            Consider(occupied, height, h, gap, up, candidate, reserved, ref best);
        }
        // The reservation itself is a boundary, so free space immediately after
        // it must be considered even when no occupied row ends at that boundary.
        Consider(occupied, height, h, gap, up, up ? height - h - reserved : reserved, reserved, ref best);
        Consider(occupied, height, h, gap, up, up ? 0f : height - h, reserved, ref best);
        return best;
    }

    private static void Consider(ReadOnlySpan<StaticSlot> occupied, float height, float h, float gap,
        bool up, float candidate, float reserved, ref float best)
    {
        if (Free(occupied, height, h, gap, candidate, reserved, up))
        {
            candidate = Math.Clamp(candidate, 0f, height - h);
            if (float.IsNaN(best) || (up ? candidate > best : candidate < best)) best = candidate;
        }
    }

    private static bool Free(ReadOnlySpan<StaticSlot> occupied, float height, float h, float gap,
        float candidate, float reserved, bool up)
    {
        if (candidate < -Epsilon || candidate + h > height + Epsilon) return false;
        candidate = Math.Clamp(candidate, 0f, height - h);
        var edgeDistance = up ? height - candidate - h : candidate;
        if (reserved > 0f && edgeDistance < reserved - Epsilon) return false;
        return !Overlaps(occupied, candidate, h, gap);
    }

    private static bool Overlaps(ReadOnlySpan<StaticSlot> occupied, float y, float h, float gap)
    {
        foreach (var slot in occupied)
            if (y < slot.Y + slot.Height + gap - Epsilon && slot.Y < y + h + gap - Epsilon)
                return true;
        return false;
    }
}
