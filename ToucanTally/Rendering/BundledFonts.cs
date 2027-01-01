using System;
using System.IO;

namespace ToucanTally.Rendering;

internal readonly record struct BundledFont(string Id, string Label, string FileName);

/// <summary>Stable saved IDs resolve against the installed plugin, not a version-specific path.</summary>
internal static class BundledFonts
{
    internal const string VI = "bundled:final-fantasy-36";
    internal const string XIII = "bundled:chakra-petch-bold-italic";

    internal static readonly BundledFont[] Choices =
    [
        new(VI, "FFVI-inspired (Final Fantasy 3/6 Font)", "FinalFantasy36-Regular.ttf"),
        new(XIII, "FFXIII-inspired (Chakra Petch Bold Italic)", "ChakraPetch-BoldItalic.ttf"),
    ];

    // Keep old VI selections working; unknown preset IDs fall back to the game font.
    // Actual user-supplied paths are separate and should not be modified.
    public static string NormalizeSelection(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value == "bundled:silkscreen-bold") return VI;
        if (value is VI or XIII) return value;
        if (value.StartsWith("bundled:", StringComparison.Ordinal) ||
            value.StartsWith("local:", StringComparison.Ordinal)) return string.Empty;
        return value;
    }

    public static string? DisplayName(string value)
    {
        value = NormalizeSelection(value);
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal)) return font.Label;
        return null;
    }

    public static bool Exists(string value, string? assemblyDirectory) => File.Exists(Resolve(value, assemblyDirectory));

    public static string Resolve(string value, string? assemblyDirectory)
    {
        value = NormalizeSelection(value);
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal))
                return string.IsNullOrEmpty(assemblyDirectory)
                    ? string.Empty
                    : Path.Combine(assemblyDirectory, "Fonts", "Bundled", font.FileName);
        return value;
    }
}
