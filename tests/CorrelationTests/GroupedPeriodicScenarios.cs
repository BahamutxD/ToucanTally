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
        if (!GameDataRules.MatchesPeriodicDescription("Deals DAMAGE OVER TIME.", false)
            || !GameDataRules.MatchesPeriodicDescription("HP is gradually restored.", true)
            || GameDataRules.MatchesPeriodicDescription("Damage over time", true)
            || GameDataRules.MatchesPeriodicDescription("Increases attack power.", false)
            || GameDataRules.MatchesPeriodicDescription("", false)
            || !GameDataRules.MatchesBarrierDescription("Creates a barrier that absorbs damage.")
            || GameDataRules.MatchesBarrierDescription("Increases healing received."))
            throw new Exception("Status description classification regression.");
        if (!GameDataRules.MatchesAction("Primal Wrath", "Primal Wrath", false)
            || GameDataRules.MatchesAction("Unrelated action", "Primal Wrath", false)
            || GameDataRules.MatchesAction("Primal Wrath", "Primal Wrath", true)
            || GameDataRules.MatchesAction(null, "Primal Wrath", false)
            || GameDataRules.MatchesAction("", "", false))
            throw new Exception("Game data alias validation failed.");
        var kardiaEvidence = new PeriodicEvidence();
        kardiaEvidence.Observe(2604, true);
        if (!PeriodicEvidence.IsTriggeredHeal(2604) || kardiaEvidence.IsObserved(2604, true))
            throw new Exception("Kardia must retain named healing authority, not train periodic attribution.");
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
        // Missing apparent source with a mixed visible pool can be combined.
        // Old capture replay keeps the old conservative veto.
        var missing = Check(new[] { Tick(3, 100, owner: Foreign) }, sharedThunder, 50, 0);
        if (missing.Any(x => x.Evidence != PeriodicAllocationEvidence.AggregateEstimate)
            || GroupedPeriodicAttribution.Resolve(new[] { Tick(3, 100, owner: Foreign) }, sharedThunder, true)
                .Single().Evidence != PeriodicAllocationEvidence.Unresolved)
            throw new Exception("Missing-source estimates and historical replay must be distinguished.");
        Check(new[] { Tick(3, 100, owner: Foreign) }, new[] { sharedThunder[0] }, 0, 100);
        Check(new[] { Tick(1, 70, owner: Yours), Tick(2, 50, owner: Foreign), Tick(3, 20, owner: Foreign) },
            sharedThunder, 70, 20);
        Check(new[] { Tick(3, 100, 3871, Foreign) }, sharedThunder, 0, 0);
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

        var combinedCandidates = GroupedPeriodicAttribution.CombinedCandidates(
            GroupedPeriodicAttribution.Resolve(new[] { Tick(0, 180) },
                new[] { Effect(1, 10, Yours), Effect(1, 11, Yours) }));
        if (combinedCandidates.Length != 2 || combinedCandidates.Sum(a => a.Amount) != 180
            || GroupedPeriodicAttribution.CombinedCandidates(separate).Length != 0
            || GroupedPeriodicAttribution.CombinedCandidates(combined).Length != 0)
            throw new Exception("Combined DoT presentation must conserve owned damage and preserve exact ticks.");

        // Mixed ownership: only ambiguous owned amounts enter the combined line.
        var ownedParts = GroupedPeriodicAttribution.CombinedCandidates(multi);
        if (ownedParts.Length != 2 || ownedParts.Sum(a => a.Amount) != 100
            || ownedParts.Any(a => a.Owner != Yours))
            throw new Exception("Combined presentation must exclude foreign damage.");
        var namedAndEstimated = combinedCandidates.Concat(new[] {
            new PeriodicAllocation(1, 12, 50, Yours, PeriodicAllocationEvidence.NamedSource)
        }).ToArray();
        if (GroupedPeriodicAttribution.CombinedCandidates(namedAndEstimated).Sum(a => a.Amount) != 180)
            throw new Exception("Named damage must remain separate.");
        var tooLarge = combinedCandidates.Select(a => a with { Amount = uint.MaxValue }).ToArray();
        if (GroupedPeriodicAttribution.CombinedCandidates(tooLarge).Length != 0)
            throw new Exception("Combined presentation must not overflow.");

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
        long clock = 1000;
        var cal = new PeriodicCalibration(() => clock);
        var sample = new PeriodicAllocation(1, 3871, 160, Yours, PeriodicAllocationEvidence.SourceCoverage);
        cal.LearnGrouped(5, sample, new[] { Tick(1, 60, owner: Yours), Tick(1, 100, owner: Yours) }, false);
        if (cal.GroupedWeight(1, 6, 3871) != 80 || cal.GroupedWeight(2, 6, 3871) != 0
            || cal.GroupedWeight(1, 6, 3872) != 0 || cal.Weight(false, 1, 6, 3871) != 0)
            throw new Exception("Cross-target calibration must preserve individual tick means and source/status isolation.");
        cal.LearnGrouped(5, sample with { Evidence = PeriodicAllocationEvidence.AggregateEstimate },
            new[] { Tick(1, 160, owner: Yours) }, false);
        cal.LearnGrouped(5, sample, new[] { Tick(1, 160, owner: Yours) }, true);
        if (cal.GroupedWeight(1, 6, 3871) != 80)
            throw new Exception("Estimated or recovered samples must not train calibration.");
        clock = 181000;
        if (cal.GroupedWeight(1, 6, 3871) != 80)
            throw new Exception("Cross-target prior must survive a two-minute cooldown.");
        clock = 302000;
        if (cal.GroupedWeight(1, 6, 3871) != 0)
            throw new Exception("Cross-target prior must expire.");
        cal.LearnGrouped(5, sample with { Amount = 200, Evidence = PeriodicAllocationEvidence.NamedSource },
            new[] { Tick(1, 200, 3871, Yours) }, false);
        if (cal.GroupedWeight(1, 6, 3871) != 200) throw new Exception("Named sample should refresh prior.");
        cal.Clear();
        if (cal.GroupedWeight(1, 6, 3871) != 0) throw new Exception("Grouped calibration clear failed.");
        var isolated = new[] { Effect(1, 10, Yours) };
        cal.LearnIsolatedDot(5, isolated, new[] { Tick(0, 60) }, false);
        cal.LearnIsolatedDot(6, new[] { Effect(1, 11, Yours) }, new[] { Tick(0, 120) }, false);
        cal.LearnIsolatedDot(5, isolated, new[] { Tick(0, 900) }, true);
        cal.LearnIsolatedDot(5, isolated, new[] { Tick(2, 900, owner: Foreign) }, false);
        cal.LearnIsolatedDot(5, new[] { Effect(1, 10, Yours), Effect(1, 11, Yours) },
            new[] { Tick(0, 900) }, false);
        cal.LearnIsolatedDot(5, isolated, new[] { Tick(0, 900), Tick(0, 900) }, false);
        var weighted = Check(new[] { Tick(0, 180) }, new[] {
            Effect(1, 10, Yours, cal.GroupedWeight(1, 7, 10)),
            Effect(1, 11, Yours, cal.GroupedWeight(1, 7, 11)) }, 180, 0);
        if (weighted.Single(x => x.Status == 10).Amount != 60
            || weighted.Single(x => x.Status == 11).Amount != 120)
            throw new Exception("Isolated source-less calibration regression.");
        Console.WriteLine("Grouped periodic attribution candidate tests passed.");
    }
}
