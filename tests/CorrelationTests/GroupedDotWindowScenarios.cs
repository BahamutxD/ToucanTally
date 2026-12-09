using System;
using System.Linq;
using ToucanTally.Events;

internal static class GroupedDotWindowScenarios
{
    internal static void Test()
    {
        var window = new GroupedDotWindow();
        var own = new GroupedPeriodicTick(1, 0, 100, PeriodicOwner.Yours);
        var foreign = new GroupedPeriodicTick(2, 0, 300, PeriodicOwner.NotYours);
        var effects = new[] { new PeriodicEffectSnapshot(1, 10, PeriodicOwner.Yours, 1),
            new PeriodicEffectSnapshot(2, 11, PeriodicOwner.NotYours, 3) };
        int reads = 0;
        PeriodicEffectSnapshot[] Snapshot() { reads++; return effects; }
        window.Add(5, 1000, own, Snapshot);
        window.Add(5, 1001, foreign, Snapshot);
        window.Add(5, 1001, foreign, Snapshot);
        window.Add(6, 1002, foreign, Snapshot);
        var groups = window.Drain();
        if (reads != 2 || groups.Count != 2 || groups[0].Ticks.Length != 3
            || groups[0].Allocations.Where(x => x.Owner == PeriodicOwner.Yours).Sum(x => x.Amount) != 100
            || groups[1].Allocations.Where(x => x.Owner == PeriodicOwner.Yours).Sum(x => x.Amount) != 75
            || window.Drain().Count != 0)
            throw new Exception("Collection must preserve repeats, isolate targets and drain once.");

        // Explicit last tick from a previously seen unique status, with full
        // source coverage. A gap or ambiguous aggregate cannot use stale evidence.
        window.Add(5, 4000, own, () => new[] { effects[1] });
        if (window.Drain().Single().Recovered) throw new Exception("Missing active foreign coverage cannot recover expired status.");
        window.Clear();
        window.Add(5, 1000, own, () => new[] { effects[0] });
        window.Drain();
        window.Add(5, 4000, own, () => Array.Empty<PeriodicEffectSnapshot>());
        var last = window.Drain().Single();
        if (!last.Recovered || last.Allocations.Single().Status != 10)
            throw new Exception("Recent unique explicit source recovery failed.");
        window.Add(5, 5600, own, () => Array.Empty<PeriodicEffectSnapshot>());
        if (window.Drain().Single().Recovered) throw new Exception("Recovered history must not refresh.");
        window.Clear();
        window.Add(5, 1000, own, () => new[] { effects[0] });
        window.Drain();
        window.Add(5, 4000, own with { Source = 0, Owner = null }, () => Array.Empty<PeriodicEffectSnapshot>());
        if (window.Drain().Single().Recovered) throw new Exception("Unknown source must not recover expired effect.");

        window.Clear();
        for (var i = 0; i < GroupedDotWindow.MaxTicks; i++)
            if (!window.Add(5, 1000, own, Snapshot)) throw new Exception("Unexpected collection overflow.");
        if (window.Add(5, 1000, own, Snapshot) || window.Drain().Count != 0
            || window.Dropped != GroupedDotWindow.MaxTicks + 1)
            throw new Exception("Overflow must invalidate entire group window.");
        window.Add(5, 4000, own, Snapshot);
        if (window.Drain().Count != 1) throw new Exception("Next window must recover after overflow.");
        window.Add(5, 7000, own, Snapshot);
        window.Clear();
        if (window.Drain().Count != 0) throw new Exception("Lifecycle clear must drop pending work.");
        for (var e = 0; e < 2; e++)
            for (var d = 0; d < 2; d++)
                for (var l = 0; l < 2; l++)
                    if (GroupedDotWindow.SuppressLegacy(e == 1, d == 1, l == 1) != (e == 1 && d == 1 && l == 0))
                        throw new Exception("Only grouped outgoing DoT authority suppresses legacy.");
        Console.WriteLine("Grouped DoT collection, expiry, capacity and authority tests passed.");
    }
}
