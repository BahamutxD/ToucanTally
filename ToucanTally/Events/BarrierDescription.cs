namespace ToucanTally.Events;

// Conservative English-description heuristic; not an authoritative status list.
internal static class BarrierDescription
{
    public static bool Matches(string description) => GameDataRules.MatchesBarrierDescription(description);
}
