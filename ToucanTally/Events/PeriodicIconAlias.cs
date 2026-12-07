namespace ToucanTally.Events;

/// <summary>Verified status-name to player-facing PvE action mappings for icon selection only.</summary>
internal static class PeriodicIconAlias
{
    public static (uint ActionId, string ActionName) Find(string? englishStatusName) => englishStatusName switch
    {
        "Nascent Flash" or "Nascent Glint" => (16464u, "Nascent Flash"),
        "Doton" => (2270u, "Doton"),
        _ => (0u, string.Empty),
    };
}
