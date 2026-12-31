using System;
using System.IO;

namespace ToucanTally.Rendering;

internal readonly record struct BundledFont(string Id, string Label, string FileName);

/// <summary>Stable saved IDs resolve against the installed plugin, not a version-specific path.</summary>
internal static class BundledFonts
{
    internal static readonly BundledFont[] Choices =
    [
        new("bundled:chakra-petch-bold-italic", "FFXIII-inspired (Chakra Petch Bold Italic)", "ChakraPetch-BoldItalic.ttf"),
        new("bundled:orbitron-bold", "Orbitron Bold (upright geometric)", "Orbitron-Bold.ttf"),
        new("bundled:barlow-medium", "FFVII Remake / Rebirth-inspired (Barlow Medium)", "Barlow-Medium.ttf"),
    ];

    public static string? DisplayName(string value)
    {
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal)) return font.Label;
        return null;
    }

    public static bool Exists(string value, string? assemblyDirectory) => File.Exists(Resolve(value, assemblyDirectory));

    public static string Resolve(string value, string? assemblyDirectory)
    {
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal))
                return string.IsNullOrEmpty(assemblyDirectory)
                    ? string.Empty
                    : Path.Combine(assemblyDirectory, "Fonts", "Bundled", font.FileName);
        return value;
    }
}
