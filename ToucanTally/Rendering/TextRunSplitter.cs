using System;

namespace ToucanTally.Rendering;

/// <summary>One piece of a text that is drawn in a single font, as a slice of the original string.</summary>
internal readonly record struct TextRun(int Start, int Length, bool IsFallback, float X);

/// <summary>What the splitter needs to know about the fonts, so it can be tested without a running game.</summary>
internal interface IGlyphSource
{
    /// <summary>True for a character the primary font lacks and the fallback font has.</summary>
    bool UsesFallback(char c);

    /// <summary>The horizontal advance of a character in the fallback or primary font.</summary>
    float Advance(bool fallback, char c);
}

internal static class TextRunSplitter
{
    /// <summary>
    /// Splits the text into runs that each use one font and records where each run starts horizontally. Needs room
    /// for one run per character in the worst case. Returns how many runs were written.
    /// </summary>
    public static int Split<T>(string text, Span<TextRun> runs, in T source) where T : struct, IGlyphSource
    {
        if (text.Length == 0) return 0;
        var count = 0;
        var x = 0f;
        var start = 0;
        var isFallback = source.UsesFallback(text[0]);
        var width = source.Advance(isFallback, text[0]);
        for (var i = 1; i < text.Length; i++)
        {
            var nextFallback = source.UsesFallback(text[i]);
            if (nextFallback != isFallback)
            {
                runs[count++] = new TextRun(start, i - start, isFallback, x);
                x += width;
                start = i;
                isFallback = nextFallback;
                width = 0f;
            }
            width += source.Advance(isFallback, text[i]);
        }
        runs[count++] = new TextRun(start, text.Length - start, isFallback, x);

        return count;
    }
}
