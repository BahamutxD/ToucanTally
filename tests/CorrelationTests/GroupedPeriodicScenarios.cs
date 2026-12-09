using System;
using System.Collections.Generic;
using System.Linq;
using ToucanTally.Events;

internal static class GroupedPeriodicScenarios
{
    private static readonly PeriodicOwner Yours = PeriodicOwner.Yours;
    private static readonly PeriodicOwner Foreign = PeriodicOwner.NotYours;
    private static GroupedPeriodicTick Tick(uint source, uint amount, uint status = 0, PeriodicOwner? owner = null)
        => new(source, status, amount, owner);
    private static PeriodicEffectSnapshot Effect(uint source, uint status, PeriodicOwner? owner, double weight = 0)
        => new(source, status, owner, weight);

    private static List<PeriodicAllocation> Check(IReadOnlyList<GroupedPeriodicTick> ticks,
        IReadOnlyList<PeriodicEffectSnapshot>? effects, long expectedOwn, long expectedUnknown)
    {
        var result = GroupedPeriodicAttribution.Resolve(ticks, effects);
        if (result.Any(x => x.Amount <= 0) || result.Sum(x => x.Amount) != ticks.Sum(x => (long)x.Amount)
            || result.Where(x => x.Owner == Yours).Sum(x => x.Amount) != expectedOwn
            || result.Where(x => x.Owner == null).Sum(x => x.Amount) != expectedUnknown)
            throw new Exception("Grouped periodic allocation failed conservation or ownership expectation.");
        return result;
    }

    internal static void Test()
    {
        var sharedThunder = new[] { Effect(1, 3871, Yours), Effect(2, 3871, Foreign) };
        // Same status, distinct sources: separate ticks retain the reported values.
        var separate = Check(new[] { Tick(1, 70, owner: Yours), Tick(2, 50, owner: Foreign) }, sharedThunder, 70, 0);
        if (separate.Any(x => x.Evidence != PeriodicAllocationEvidence.SourceCoverage))
            throw new Exception("Complete observed source coverage must be distinguished from an aggregate.");

        // One unnamed combined-looking message from another caster; no cadence, density
        // threshold, rotating-source requirement or prior observations.
        var combined = Check(new[] { Tick(2, 120, owner: Foreign) }, sharedThunder, 60, 0);
        if (combined.Any(x => x.Evidence != PeriodicAllocationEvidence.AggregateEstimate))
            throw new Exception("Incomplete coverage must remain explicitly estimated.");
        Check(new[] { Tick(2, 120, owner: Foreign) }, sharedThunder, 60, 0);
        var crowded = Enumerable.Range(1, 11)
            .Select(i => Effect((uint)i, 3871, i == 1 ? Yours : Foreign)).ToArray();
        Check(new[] { Tick(2, 110000, owner: Foreign) }, crowded, 10000, 0);

        // Equal amounts are separate observations, not duplicates.
        Check(new[] { Tick(1, 90, owner: Yours), Tick(1, 90, owner: Yours),
            Tick(2, 90, owner: Foreign) }, sharedThunder, 180, 0);

        // Weight-based estimates preserve the total, including the unknown-weight fallback.
        Check(new[] { Tick(2, 90, owner: Foreign) },
            new[] { Effect(1, 10, Yours, 1), Effect(2, 20, Foreign, 2), Effect(3, 30, Foreign, 6) }, 10, 0);
        Check(new[] { Tick(2, 100, owner: Foreign) },
            new[] { Effect(1, 10, Yours, 2), Effect(2, 20, Foreign) }, 50, 0);

        // Explicit named foreign damage remains foreign even when our identical status is active.
        Check(new[] { Tick(2, 100, 3871, Foreign) }, sharedThunder, 0, 0);
        Check(new[] { Tick(0, 100, 3871) }, sharedThunder, 0, 100);
        Check(new[] { Tick(0, 100, 3871) }, new[] { sharedThunder[0] }, 100, 0);
        Check(new[] { Tick(2, 40, 3871, Foreign), Tick(1, 60, owner: Yours) }, sharedThunder, 60, 0);
        Check(new[] { Tick(0, 40, 3871), Tick(1, 60, owner: Yours) }, sharedThunder, 0, 100);

        // Missing or inconsistent evidence is retained as unresolved, not fabricated.
        Check(new[] { Tick(2, 100, owner: Foreign) }, null, 0, 100);
        Check(new[] { Tick(3, 100, owner: Foreign) }, sharedThunder, 0, 100);
        Check(new[] { Tick(1, 100, owner: Foreign) }, sharedThunder, 0, 100);
        Check(new[] { Tick(0xE0000000, 100) }, sharedThunder, 50, 0);
        Check(new[] { Tick(2, 100, owner: Foreign) },
            new[] { Effect(1, 10, Yours), Effect(2, 20, Foreign), Effect(0, 30, null) }, 33, 34);

        // A single caster with two statuses gets its own total, split by status.
        var multi = Check(new[] { Tick(1, 100, owner: Yours), Tick(2, 50, owner: Foreign) },
            new[] { Effect(1, 10, Yours, 1), Effect(1, 11, Yours, 3), Effect(2, 20, Foreign) }, 100, 0);
        if (multi.Count != 3 || multi.First(x => x.Status == 10).Amount != 25
            || multi.First(x => x.Status == 11).Amount != 75)
            throw new Exception("Multi-status source split failed.");

        // Random integer conservation, missing weights and extreme finite weights.
        var random = new Random(173);
        for (var i = 0; i < 2000; i++)
        {
            var effects = Enumerable.Range(1, random.Next(2, 61)).Select(n =>
                Effect((uint)n, (uint)n, n == 1 ? Yours : Foreign,
                    n % 7 == 0 ? double.MaxValue : n % 5 == 0 ? double.NaN : random.Next(0, 10000))).ToArray();
            var ticks = new[] { Tick(2, (uint)random.NextInt64(1, (long)uint.MaxValue + 1), owner: Foreign) };
            var result = GroupedPeriodicAttribution.Resolve(ticks, effects);
            if (result.Any(x => x.Amount <= 0) || result.Sum(x => x.Amount) != ticks[0].Amount)
                throw new Exception("Random grouped allocation lost or invented damage.");
        }
        Console.WriteLine("Grouped periodic attribution candidate tests passed.");
    }
}
