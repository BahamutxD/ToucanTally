namespace ToucanTally.Events;

// Conservative English-description heuristic; not an authoritative status list.
internal static class BarrierDescription
{
    public static bool Matches(string description)
    {
        var text = description.ToLowerInvariant();
        return text.Contains("absorbs damage") || text.Contains("absorbing damage")
            || text.Contains("damage absorption")
            || (text.Contains("barrier") && (text.Contains("damage") || text.Contains("absorb")))
            || text.Contains("nullifies damage up to") || text.Contains("nullifying damage up to");
    }
}
