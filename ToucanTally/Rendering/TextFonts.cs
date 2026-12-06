using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ToucanTally.Rendering;

/// <summary>
/// Draws text in the chosen game font and uses Axis for characters that font does not have. Jupiter, MiedingerMid
/// and TrumpGothic only contain Latin characters, so Greek letters in skill names ("Fate Projection β") and all
/// Japanese text would show as "?". Axis contains every character the game uses.
/// </summary>
internal readonly struct TextFonts
{
    private readonly ImFontPtr primary;
    private readonly ImFontPtr fallback;
    private readonly bool hasFallback;

    public TextFonts(ImFontPtr primary, ImFontPtr? fallback)
    {
        this.primary = primary;
        hasFallback = fallback.HasValue;
        this.fallback = fallback ?? primary;
    }

    public static unsafe bool Lacks(ImFontPtr font, string text)
    {
        foreach (var c in text)
        {
            if (!char.IsControl(c) && font.FindGlyphNoFallback(c) == null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Expects the primary font to be pushed, like the rest of DrawLine.</summary>
    public float Width(string text, float size)
    {
        if (!NeedsFallback(text))
        {
            return ImGui.CalcTextSize(text).X * size / ImGui.GetFontSize();
        }

        var width = 0f;
        foreach (var c in text)
        {
            width += Advance(UsesFallback(c) ? fallback : primary, c, size);
        }

        return width;
    }

    /// <summary>Draws the outline copies first, then the text itself on top.</summary>
    public void Draw(ImDrawListPtr drawList, string text, float size, Vector2 position, uint color, ReadOnlySpan<Vector2> outlineOffsets, uint outlineColor)
    {
        if (!NeedsFallback(text))
        {
            foreach (var offset in outlineOffsets)
            {
                drawList.AddText(primary, size, position + offset, outlineColor, text);
            }

            drawList.AddText(primary, size, position, color, text);
            return;
        }

        // Split once and reuse the pieces for all nine copies.
        var runs = Split(text, size);
        foreach (var offset in outlineOffsets)
        {
            DrawRuns(drawList, runs, size, position + offset, outlineColor);
        }

        DrawRuns(drawList, runs, size, position, color);
    }

    private readonly record struct Run(string Text, ImFontPtr Font, Vector2 Offset);

    private bool NeedsFallback(string text)
    {
        if (!hasFallback)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (UsesFallback(c))
            {
                return true;
            }
        }

        return false;
    }

    private unsafe bool UsesFallback(char c)
    {
        return hasFallback && !char.IsControl(c) && primary.FindGlyphNoFallback(c) == null && fallback.FindGlyphNoFallback(c) != null;
    }

    /// <summary>
    /// Splits the text into pieces that each use one font. Axis pieces are moved so they share the primary font's
    /// baseline; the two fonts have different ascents.
    /// </summary>
    private List<Run> Split(string text, float size)
    {
        var baselineShift = (primary.Ascent / primary.FontSize - fallback.Ascent / fallback.FontSize) * size;
        var runs = new List<Run>(4);
        var x = 0f;
        var start = 0;
        if (text.Length == 0) return runs;
        var isFallback = UsesFallback(text[0]);
        var font = isFallback ? fallback : primary;
        var width = Advance(font, text[0], size);
        for (var i = 1; i < text.Length; i++)
        {
            var nextFallback = UsesFallback(text[i]);
            if (nextFallback != isFallback)
            {
                runs.Add(new Run(text[start..i], font, new Vector2(x, isFallback ? baselineShift : 0f)));
                x += width;
                start = i;
                isFallback = nextFallback;
                font = isFallback ? fallback : primary;
                width = 0f;
            }
            width += Advance(font, text[i], size);
        }
        runs.Add(new Run(text[start..], font, new Vector2(x, isFallback ? baselineShift : 0f)));

        return runs;
    }

    private static void DrawRuns(ImDrawListPtr drawList, List<Run> runs, float size, Vector2 position, uint color)
    {
        foreach (var run in runs)
        {
            drawList.AddText(run.Font, size, position + run.Offset, color, run.Text);
        }
    }

    private static unsafe float Advance(ImFontPtr font, char c, float size)
    {
        var glyph = font.FindGlyph(c);
        return glyph == null ? 0f : glyph->AdvanceX * size / font.FontSize;
    }
}
