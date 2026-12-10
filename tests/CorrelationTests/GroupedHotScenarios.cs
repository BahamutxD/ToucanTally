using System;
using System.Linq;
using ToucanTally.Events;

internal static class GroupedHotScenarios
{
    internal static void Test()
    {
        var own = PeriodicOwner.Yours;
        var foreign = PeriodicOwner.NotYours;
        var fairy = new PeriodicEffectSnapshot(2, 315, own, 0);
        var reported = new GroupedPeriodicTick(3, 0, 530, foreign);
        var estimate = GroupedHotAttribution.Resolve(new[] { reported }, new[] { fairy }).Single();
        if (estimate.Source != 2 || estimate.Status != 315 || estimate.Owner != own || estimate.Amount != 530
            || estimate.Evidence != PeriodicAllocationEvidence.AggregateEstimate)
            throw new Exception("Single visible fairy effect with conflicting apparent source should be estimated.");
        var player = GroupedHotAttribution.Resolve(new[] { reported with { Source = 1, Owner = own } }, new[] { fairy }).Single();
        if (player != estimate) throw new Exception("Local player apparent source must not lose fairy status.");
        var covered = GroupedHotAttribution.Resolve(new[] { reported with { Source = 2, Owner = own } }, new[] { fairy }).Single();
        if (covered.Evidence != PeriodicAllocationEvidence.SourceCoverage)
            throw new Exception("Actual fairy source should retain covered evidence.");
        var explicitForeign = GroupedHotAttribution.Resolve(new[] { reported with { Status = 315 } }, new[] { fairy }).Single();
        if (explicitForeign.Owner != foreign || GroupedHotAttribution.Visible(explicitForeign, false)
            || !GroupedHotAttribution.Visible(explicitForeign, true))
            throw new Exception("Named foreign healing must stay foreign; incoming healing remains visible.");
        if (GroupedHotAttribution.Resolve(new[] { reported }, new[] { fairy with { Owner = null } }).Single().Owner != null
            || GroupedHotAttribution.Resolve(new[] { reported, reported }, new[] { fairy }).Single().Owner != null
            || GroupedHotAttribution.Resolve(new[] { reported with { Source = 2 } }, new[] { fairy }).Single().Owner != null)
            throw new Exception("Unknown owner, repeated conflicting sources or ownership conflict must remain unresolved.");
        if (GroupedPeriodicAttribution.Resolve(new[] { reported }, new[] { fairy }).Single().Owner != null)
            throw new Exception("Healing-only policy must not change existing DoT behavior.");
        var generic = GroupedHotAttribution.Resolve(new[] { reported with { Source = 1, Owner = own } }, null).Single();
        if (generic.Owner != own || generic.Status != 0 || generic.Evidence != PeriodicAllocationEvidence.Unresolved)
            throw new Exception("Missing snapshot must not invent a status.");
        var mixed = GroupedHotAttribution.Resolve(new[] { reported }, new[] { fairy with { Weight = 1 },
            new PeriodicEffectSnapshot(3, 100, foreign, 2) });
        if (mixed.Sum(x => x.Amount) != 530 || mixed.Where(x => x.Owner == own).Sum(x => x.Amount) != 177)
            throw new Exception("Mixed healing uses shared weighted allocation.");
        foreach (uint? hp in new uint?[] { null, 0, 1, 100, 529, 530, 531 })
        {
            var over = GroupedHotAttribution.Overheals(mixed, hp);
            if (over.Sum() != (hp.HasValue ? Math.Max(0, 530L - hp.Value) : 0)
                || over.Where((x, i) => x < 0 || x > mixed[i].Amount).Any())
                throw new Exception("Grouped overheal must conserve and respect each allocation.");
        }
        var window = new GroupedDotWindow();
        window.Add(5, 100, reported, () => new[] { fairy }, 100);
        window.Add(6, 100, reported, () => new[] { fairy }, 0);
        var groups = window.Drain(healing: true);
        if (groups.Count != 2 || groups[0].MissingHp != 100 || groups[1].MissingHp != 0
            || groups.Any(g => g.Allocations.Single().Owner != own) || window.Drain(healing: true).Count != 0)
            throw new Exception("Independent HoT windows preserve pre-tick HP and drain once.");
        window.Add(5, 200, reported with { Source = 2, Owner = own }, () => new[] { fairy }, 400);
        window.Add(5, 201, reported with { Source = 2, Owner = own }, () => throw new Exception("Unexpected second snapshot"), 0);
        var repeat = window.Drain(healing: true).Single();
        if (repeat.MissingHp != 400 || repeat.Ticks.Length != 2
            || repeat.Allocations.Sum(a => a.Amount) != 1060
            || GroupedHotAttribution.Overheals(repeat.Allocations, repeat.MissingHp).Sum() != 660)
            throw new Exception("Repeated observations use a single initial HP budget.");
        Console.WriteLine("Grouped HoT ownership, allocation and overheal regression tests passed.");
    }
}
