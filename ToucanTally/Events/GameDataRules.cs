using System.Collections.Generic;

namespace ToucanTally.Events;

// Patch-sensitive presentation aliases. Keep combat ownership independent of these.
internal static class GameDataRules
{
    internal static readonly Dictionary<uint, uint> IconAliases = new()
    {
        [7440] = 7439,
        [7441] = 7439,
        [8324] = 7439,
        [44402] = 7439,
        [44403] = 7439,
        [44404] = 7439,
        [18990] = 36923,
    };

    internal static (string, string) SummonAttack(uint id) => id switch
    {
        0x64F3u => ("Glittering Ruby", "Summon Ruby"),
        0x64F4u => ("Glittering Topaz", "Summon Topaz"),
        0x64F5u => ("Glittering Emerald", "Summon Emerald"),
        0x64F6u => ("Burning Strike", "Summon Ifrit"),
        0x64F7u => ("Rock Buster", "Summon Titan"),
        0x64F8u => ("Aerial Slash", "Summon Garuda"),
        0x64F9u => ("Inferno", "Summon Ifrit"),
        0x64FAu => ("Earthen Fury", "Summon Titan"),
        0x64FBu => ("Aerial Blast", "Summon Garuda"),
        0x64FCu => ("Inferno", "Summon Ifrit II"),
        0x64FDu => ("Earthen Fury", "Summon Titan II"),
        0x64FEu => ("Aerial Blast", "Summon Garuda II"),
        _ => (string.Empty, string.Empty),
    };

    internal static string AliasDestinationName(uint id) => id switch
    {
        7439 => "Earthly Star",
        36923 => "Damnation",
        _ => string.Empty,
    };

    internal static bool MatchesAction(string? actual, string expected, bool isPvP)
        => !isPvP && !string.IsNullOrEmpty(expected)
            && string.Equals(actual, expected, System.StringComparison.OrdinalIgnoreCase);

    // Status names that differ from their player-facing granting action.
    // Resolve only against a unique learned action in the current PvE sheet.
    internal static string NotificationActionName(string name) => name switch
    {
        "Opposition" => "Celestial Opposition",
        "Wheel of Fortune" => "Collective Unconscious",
        _ => string.Empty,
    };

    internal static uint ProcAction(string name) => name switch
        {
            "Wrathful" => 36924u,
            "Primal Ruination Ready" => 36925u,
            _ => 0u,
        };

    internal static string ProcActionName(string name) => name switch
    {
        "Wrathful" => "Primal Wrath",
        "Primal Ruination Ready" => "Primal Ruination",
        _ => string.Empty,
    };

    internal static string ProcName(string name) => name switch
        {
            "Firestarter" => "Fire III",
            "Thunderhead" => "Thunder",
            "Wrathful" => "Primal Wrath",
            "Dive Ready" => "Mirage Dive",
            "Silken Symmetry" => "Reverse Cascade",
            "Silken Flow" => "Fountainfall",
            _ => name.EndsWith(" Ready", System.StringComparison.OrdinalIgnoreCase)
                ? name[..^6] : string.Empty,
        };

    // English sheet descriptions are heuristic evidence, not mechanical metadata.
    internal static bool MatchesPeriodicDescription(string description, bool healing)
    {
        var text = description.ToLowerInvariant();
        return healing
            ? text.Contains("regenerating hp") || text.Contains("restoring hp over time") || text.Contains("hp is gradually restored") || text.Contains("healing over time")
            : text.Contains("damage over time") || text.Contains("sustained damage") || (text.Contains("sustained") && text.Contains("damage"));
    }

    internal static bool MatchesBarrierDescription(string description)
    {
        var text = description.ToLowerInvariant();
        return text.Contains("absorbs damage") || text.Contains("absorbing damage")
            || text.Contains("damage absorption")
            || (text.Contains("barrier") && (text.Contains("damage") || text.Contains("absorb")))
            || text.Contains("nullifies damage up to") || text.Contains("nullifying damage up to");
    }

    // Native periodic modes also carry these confirmed non-repeating effects.
    internal static bool IsDelayedDamage(uint status) => status == 861; // Wildfire
    internal static bool IsTriggeredHeal(uint status) => status is 1219 or 1220 or 2685 or 2604; // Includes Kardia (2604).
}
