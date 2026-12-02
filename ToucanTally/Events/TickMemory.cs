using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

internal enum TickKind
{
    Dot,
    Hot,
}

/// <summary>
/// The flying text of a damage or heal over time tick only says how big it was. The server's own tick message,
/// which arrives a moment before it, also says who caused it. Those messages are remembered here (target, amount,
/// source) so that when the flying text comes in, the source can be looked up and ticks of other players are not
/// mistaken for your own.
/// </summary>
internal sealed class TickMemory
{
    private const int MaxEntries = 128;
    private const long MaxAgeMs = 3000;

    private sealed class Entry
    {
        public TickKind Kind;
        public uint Target;
        public uint Amount;
        public uint Source;
        public long At;
    }

    private readonly List<Entry> entries = new();

    public void Remember(TickKind kind, uint targetId, uint amount, uint sourceId)
    {
        var now = Environment.TickCount64;
        entries.RemoveAll(e => now - e.At > MaxAgeMs);
        entries.Add(new Entry { Kind = kind, Target = targetId, Amount = amount, Source = sourceId, At = now });
        while (entries.Count > MaxEntries)
        {
            entries.RemoveAt(0);
        }
    }

    /// <summary>
    /// Finds the source of the tick with this target and amount and removes it. Oldest first, so two ticks of the
    /// same size on one target are matched in the order they arrived. False when no tick message was seen for it.
    /// </summary>
    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId)
    {
        var now = Environment.TickCount64;
        entries.RemoveAll(e => now - e.At > MaxAgeMs);
        var index = entries.FindIndex(e => e.Kind == kind && e.Target == targetId && e.Amount == amount);
        if (index < 0)
        {
            sourceId = 0;
            return false;
        }

        sourceId = entries[index].Source;
        entries.RemoveAt(index);
        return true;
    }
}
