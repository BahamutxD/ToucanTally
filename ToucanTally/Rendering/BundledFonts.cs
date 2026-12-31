using System;
using System.IO;

namespace ToucanTally.Rendering;

internal readonly record struct BundledFont(string Id, string Label, string FileName);

/// <summary>Stable saved IDs resolve against the installed plugin, not a version-specific path.</summary>
internal static class BundledFonts
{
    internal static readonly BundledFont[] Choices =
    [
        new("bundled:silver-latin", "FF Pixel Remaster-inspired (Silver, Latin subset)", "Silver-Latin.ttf"),
        new("bundled:silkscreen-bold", "FFVI-inspired (Silkscreen Bold)", "Silkscreen-Bold.ttf"),
        new("bundled:jersey15", "FFVIII-inspired (Jersey 15)", "Jersey15-Regular.ttf"),
        new("bundled:jersey20", "FFIX-inspired (Jersey 20)", "Jersey20-Regular.ttf"),
        new("bundled:barlow-regular", "FFXV-inspired (Barlow Regular)", "Barlow-Regular.ttf"),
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
