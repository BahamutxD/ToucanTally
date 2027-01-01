using System;
using System.IO;

namespace ToucanTally.Rendering;

internal readonly record struct BundledFont(string Id, string Label, string FileName);

/// <summary>Stable saved IDs resolve against the installed plugin, not a version-specific path.</summary>
internal static class BundledFonts
{
    internal const string VI = "bundled:final-fantasy-36";
    internal const string XIII = "bundled:chakra-petch-bold-italic";
    internal const string VIII = "bundled:ff8-tristanto";
    internal const string VII = "local:ff7-optima";
    internal const string IX = "local:ff9-vivi";

    internal static readonly BundledFont[] Choices =
    [
        new(VI, "FFVI-inspired (Final Fantasy 3/6 Font)", "FinalFantasy36-Regular.ttf"),
        new(VIII, "FFVIII-inspired (FF8 by Tristanto)", "FF8.ttf"),
        new(XIII, "FFXIII-inspired (Chakra Petch Bold Italic)", "ChakraPetch-BoldItalic.ttf"),
    ];

    // These fonts must be supplied by the user; no restricted font files ship with the plugin.
    internal static readonly BundledFont[] LocalChoices =
    [
        new(VII, "FFVII Remake / Rebirth-inspired (local Optima)", "Optima Medium.ttf"),
        new(IX, "FFIX-inspired (local Vivi)", "vivi.ttf"),
    ];

    public static bool IsLocal(string value) => value is VII or IX;

    public static string? LocalInstructions(string value) => value switch
    {
        VII => "Copy Optima Medium.ttf (preferred), OPTIMA.TTF or OPTIMA_B.TTF into the plugin fonts folder.",
        IX => "Copy vivi.ttf into the plugin fonts folder.",
        _ => null,
    };

    // Keep an existing VI selection working after replacing its trial font.
    // Retired trials fall back to the configured game font, not a missing file.
    public static string NormalizeSelection(string value) => value switch
    {
        "bundled:silkscreen-bold" => VI,
        "bundled:silver-latin" or "bundled:jersey15" or "bundled:jersey20"
            or "bundled:barlow-regular" or "bundled:barlow-medium" or "bundled:orbitron-bold" => string.Empty,
        _ => value,
    };

    public static string? DisplayName(string value)
    {
        value = NormalizeSelection(value);
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal)) return font.Label;
        foreach (var font in LocalChoices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal)) return font.Label;
        return null;
    }

    public static bool Exists(string value, string? assemblyDirectory, string? localDirectory = null) => File.Exists(Resolve(value, assemblyDirectory, localDirectory));

    public static string Resolve(string value, string? assemblyDirectory, string? localDirectory = null)
    {
        value = NormalizeSelection(value);
        foreach (var font in Choices)
            if (string.Equals(value, font.Id, StringComparison.Ordinal))
                return string.IsNullOrEmpty(assemblyDirectory)
                    ? string.Empty
                    : Path.Combine(assemblyDirectory, "Fonts", "Bundled", font.FileName);
        if (IsLocal(value))
        {
            if (string.IsNullOrEmpty(localDirectory)) return string.Empty;
            var names = value == VII
                ? new[] { "Optima Medium.ttf", "OPTIMA.TTF", "OPTIMA_B.TTF" }
                : new[] { "vivi.ttf" };
            foreach (var name in names)
            {
                var candidate = Path.Combine(localDirectory, name);
                if (File.Exists(candidate)) return candidate;
            }
            return string.Empty;
        }
        return value;
    }
}
