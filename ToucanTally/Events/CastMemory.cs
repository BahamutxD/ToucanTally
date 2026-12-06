using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

internal sealed class CastMemory
{
    private readonly record struct Entry(long Id, uint Source, uint Target, uint Action, uint Amount, bool Heal, int Count, long At);
    private readonly List<Entry> entries = new();
    private long next;
    private void Prune(long now)
    {
        // Entries are appended in timestamp order; only the expired prefix needs inspection.
        var count = 0;
        while (count < entries.Count && now - entries[count].At > 5000) count++;
        if (count != 0) entries.RemoveRange(0, count);
    }
    public long NextId() => ++next;
    public void Remember(long id, uint source, uint target, uint action, uint amount, bool heal, int count)
    {
        var now = Environment.TickCount64;
        Prune(now);
        entries.Add(new Entry(id, source, target, action, amount, heal, count, now));
        if (entries.Count > 2048) entries.RemoveAt(0);
    }
    public (long Id, int Count) Take(uint source, uint target, uint action, uint amount, bool heal)
    {
        var now = Environment.TickCount64;
        Prune(now);
        var index = entries.FindIndex(e => e.Source == source && e.Target == target && e.Action == action && e.Amount == amount && e.Heal == heal);
        if (index < 0) return default;
        var entry = entries[index];
        entries.RemoveAt(index);
        return (entry.Id, entry.Count);
    }
}
