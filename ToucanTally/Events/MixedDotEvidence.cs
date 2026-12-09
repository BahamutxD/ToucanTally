using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Conservative, experimental evidence of a single rotating-source mixed DoT stream.
/// This is a cadence heuristic, not a server tick identifier or proof of ownership.</summary>
internal sealed class MixedDotEvidence
{
    private const int Capacity = 64;
    private const long MinGapMs = 2000;
    private const long MaxGapMs = 4000;
    private readonly Dictionary<uint, Entry> history = new(Capacity);
    private readonly record struct Entry(long At, int Count, bool SeenOwn, bool SeenForeign);

    internal void Clear() => history.Clear();

    internal bool Observe(uint target, long at, bool eligible, PeriodicOwner? owner, int own, int total)
    {
        if (target == 0 || !eligible || own <= 0 || total <= own
            || owner is not (PeriodicOwner.Yours or PeriodicOwner.NotYours))
        {
            history.Remove(target);
            return false;
        }

        var seenOwn = owner == PeriodicOwner.Yours;
        var seenForeign = owner == PeriodicOwner.NotYours;
        var next = new Entry(at, 1, seenOwn, seenForeign);
        if (history.TryGetValue(target, out var previous))
        {
            var gap = at - previous.At;
            if (gap >= MinGapMs && gap <= MaxGapMs)
                next = new Entry(at, previous.Count < 3 ? previous.Count + 1 : 3,
                    previous.SeenOwn || seenOwn, previous.SeenForeign || seenForeign);
        }
        else if (history.Count >= Capacity)
        {
            // Bounded and conservative: losing confidence is preferable to keeping stale actor IDs.
            history.Clear();
        }
        history[target] = next;
        return next.Count >= 3 && next.SeenOwn && next.SeenForeign;
    }
}
