using System;

namespace ToucanTally.Rendering;

/// <summary>A static vertical line occupies a physical interval, regardless of which stream owns it.</summary>
internal readonly record struct StaticSlot(float Y, float Height);

/// <summary>Pure placement policy shared by preview and live combat. Existing positions never move.</summary>
internal static class StaticSlotLayout
{
    private const float Epsilon = 0.01f;

    public static float Find(ReadOnlySpan<StaticSlot> occupied, float height, float lineHeight, float gap,
        bool up, bool preferFirst, int freeMargin, bool hasPrevious, float previousY, float previousHeight)
    {
        if (height <= 0f || lineHeight <= 0f) return float.NaN;
        var h = MathF.Min(height, lineHeight);
        var start = up ? height - h : 0f;
        if (occupied.IsEmpty) return start;

        var margin = Math.Clamp(freeMargin, 0, 20);
        var required = h + margin * (h + gap);
        var runStart = up ? height - required : 0f;
        var restart = preferFirst && required <= height + Epsilon
            && !Overlaps(occupied, runStart, required, gap);
        if (restart && Free(occupied, height, h, gap, start, false, start)) return start;

        // A restart margin is a gate, not just a priority. Neither the previous
        // position nor the fallback scan can place a line inside the first
        // slot until the full contiguous clear run exists.
        var protectFirst = preferFirst && !restart;
        var preferred = hasPrevious
            ? (up ? previousY - h - gap : previousY + previousHeight + gap)
            : start;
        if (Free(occupied, height, h, gap, preferred, protectFirst, start))
            return preferred;

        var best = float.NaN;
        foreach (var slot in occupied)
        {
            var candidate = up ? slot.Y - h - gap : slot.Y + slot.Height + gap;
            Consider(occupied, height, h, gap, up, candidate, protectFirst, start, ref best);
        }
        Consider(occupied, height, h, gap, up, start, protectFirst, start, ref best);
        Consider(occupied, height, h, gap, up, 0f, protectFirst, start, ref best);
        Consider(occupied, height, h, gap, up, height - h, protectFirst, start, ref best);
        return best;
    }

    private static void Consider(ReadOnlySpan<StaticSlot> occupied, float height, float h, float gap,
        bool up, float candidate, bool protectFirst, float start, ref float best)
    {
        if (Free(occupied, height, h, gap, candidate, protectFirst, start) &&
            (float.IsNaN(best) || (up ? candidate > best : candidate < best)))
            best = candidate;
    }

    private static bool Free(ReadOnlySpan<StaticSlot> occupied, float height, float h, float gap,
        float candidate, bool protectFirst, float start)
    {
        if (candidate < 0f || candidate + h > height) return false;
        // Variable-height candidates may start slightly away from the edge but
        // still fill part of the protected first slot.
        if (protectFirst && MathF.Abs(candidate - start) < h - Epsilon) return false;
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
