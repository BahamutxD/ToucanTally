using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ToucanTally.Rendering;

/// <summary>
/// Draws text in the chosen game font and uses Axis for missing characters. Numeric Jupiter and Meidinger
/// use their digit glyphs while text missing from those fonts is rendered in Axis. Latin-only fonts likewise
/// borrow unsupported characters such as Japanese or Greek letters when the fallback has them.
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

    /// <summary>Visible numeral bounds relative to the same origin used by AddText.
    /// Custom symbols align to the digit ink, not the font's em box or baseline.</summary>
    public unsafe (float Center, float Height) DigitBounds(float size)
    {
        var useFallback = UsesFallback('0');
        var font = useFallback ? fallback : primary;
        var glyph = font.FindGlyphNoFallback('0');
        if (glyph == null || font.FontSize <= 0f || glyph->Y1 <= glyph->Y0)
            return (size * 0.5f, size * 0.7f);

        var scale = size / font.FontSize;
        var shift = useFallback ? BaselineShift(size) : 0f;
        return ((glyph->Y0 + glyph->Y1) * 0.5f * scale + shift,
            (glyph->Y1 - glyph->Y0) * scale);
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
        // ImGui independently truncates AddText origins. Snap the shared origin
        // and each relative offset so the fill, outline and glow move together.
        position = TextPixelAlignment.Origin(position);
        if (!NeedsFallback(text))
        {
            foreach (var offset in outlineOffsets)
            {
                drawList.AddText(primary, size, position + TextPixelAlignment.Offset(offset), outlineColor, text);
            }

            drawList.AddText(primary, size, position, color, text);
            return;
        }

        // Split once and reuse the pieces for all nine copies. The pieces are slices of the text, kept on the stack.
        Span<TextRun> runs = text.Length <= StackRuns ? stackalloc TextRun[StackRuns] : new TextRun[text.Length];
        var used = runs[..TextRunSplitter.Split(text, runs, new Glyphs(this, size))];
        var baselineShift = BaselineShift(size);
        foreach (var offset in outlineOffsets)
        {
            DrawRuns(drawList, text, used, size, baselineShift, position + TextPixelAlignment.Offset(offset), outlineColor);
        }

        DrawRuns(drawList, text, used, size, baselineShift, position, color);
    }

    private const int StackRuns = 32;

    /// <summary>Lets the splitter ask this font pair about characters and advances.</summary>
    private readonly struct Glyphs(TextFonts fonts, float size) : IGlyphSource
    {
        public bool UsesFallback(char c) => fonts.UsesFallback(c);

        public float Advance(bool fallback, char c) => TextFonts.Advance(fallback ? fonts.fallback : fonts.primary, c, size);
    }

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

    /// <summary>Axis pieces are moved so they share the primary font's baseline; the two fonts have different ascents.</summary>
    private float BaselineShift(float size) => (primary.Ascent / primary.FontSize - fallback.Ascent / fallback.FontSize) * size;

    private void DrawRuns(ImDrawListPtr drawList, string text, ReadOnlySpan<TextRun> runs, float size, float baselineShift, Vector2 position, uint color)
    {
        foreach (var run in runs)
        {
            drawList.AddText(run.IsFallback ? fallback : primary, size, position + TextPixelAlignment.Origin(new Vector2(run.X, run.IsFallback ? baselineShift : 0f)), color, text.AsSpan(run.Start, run.Length));
        }
    }

    private static unsafe float Advance(ImFontPtr font, char c, float size)
    {
        var glyph = font.FindGlyph(c);
        return glyph == null ? 0f : glyph->AdvanceX * size / font.FontSize;
    }
}
