using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Conservative, experimental evidence of a single crowded mixed DoT stream.
/// This is a cadence heuristic, not a server tick identifier or proof of ownership.</summary>
internal sealed class MixedDotEvidence
{
    private const int Capacity = 64;
    // Experimental density guard, not a protocol-defined aggregate indicator.
    private const int DenseStatusCount = 8;
    private const long MinGapMs = 2000;
    private const long MaxGapMs = 4000;
    private readonly Dictionary<uint, Entry> history = new(Capacity);
    private readonly record struct Entry(long At, int Count, uint FirstSource, bool Rotated, int DenseCount);

    internal void Clear() => history.Clear();

    internal bool Observe(uint target, long at, bool eligible, PeriodicOwner? owner, int own, int total, uint source)
    {
        if (target == 0 || !eligible || own <= 0 || total <= own || PeriodicOwnership.NormalizeSource(source) == 0
            || owner is not (PeriodicOwner.Yours or PeriodicOwner.NotYours))
        {
            history.Remove(target);
            return false;
        }

        // Rotation can occur entirely among foreign casters; the local player
        // need not appear in the apparent source field of a combined stream.
        var dense = total >= DenseStatusCount;
        var next = new Entry(at, 1, source, false, dense ? 1 : 0);
        if (history.TryGetValue(target, out var previous))
        {
            var gap = at - previous.At;
            if (gap >= MinGapMs && gap <= MaxGapMs)
                next = new Entry(at, previous.Count < 3 ? previous.Count + 1 : 3,
                    previous.FirstSource, previous.Rotated || source != previous.FirstSource,
                    dense ? (previous.DenseCount < 3 ? previous.DenseCount + 1 : 3) : 0);
        }
        else if (history.Count >= Capacity)
        {
            // Bounded and conservative: losing confidence is preferable to keeping stale actor IDs.
            history.Clear();
        }
        history[target] = next;
        return next.Count >= 3 && (next.Rotated || next.DenseCount >= 3);
    }
}
