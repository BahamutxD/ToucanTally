using System;
using System.Collections.Generic;
using System.Linq;

namespace ToucanTally.Events;

// Inputs must belong to one target and one collection window, and one damage/heal kind.
// Source IDs identify status appliers, not necessarily the ultimate player owner.
internal readonly record struct GroupedPeriodicTick(uint Source, uint Status, uint Amount, PeriodicOwner? Owner);
internal readonly record struct PeriodicEffectSnapshot(uint Source, uint Status, PeriodicOwner? Owner, double Weight);

internal enum PeriodicAllocationEvidence
{
    NamedSource,
    SourceCoverage,
    StatusEstimate,
    AggregateEstimate,
    Unresolved,
}

internal readonly record struct PeriodicAllocation(uint Source, uint Status, long Amount,
    PeriodicOwner? Owner, PeriodicAllocationEvidence Evidence);

/// <summary>Pure candidate attribution engine. It does not collect native events or emit overlay text.
/// Source coverage is conditional on the supplied snapshot, not proof of server-side completeness.
/// All input damage is accounted for, including foreign and unresolved portions.</summary>
internal static class GroupedPeriodicAttribution
{
    internal static List<PeriodicAllocation> Resolve(IReadOnlyList<GroupedPeriodicTick> ticks,
        IReadOnlyList<PeriodicEffectSnapshot>? snapshot, bool legacyMissingSourceVeto = false)
    {
        var result = new List<PeriodicAllocation>();
        var generic = new List<GroupedPeriodicTick>();
        var effects = snapshot?.Where(x => x.Status != 0).ToList() ?? new List<PeriodicEffectSnapshot>();
        var namedOverlapUncertain = false;

        // Separate named messages first; a uniquely identified active effect covered by a
        // named message must not also participate in the unnamed pool.
        foreach (var tick in ticks)
        {
            if (tick.Amount == 0) continue;
            if (tick.Status == 0)
            {
                generic.Add(tick);
                continue;
            }
            var source = PeriodicOwnership.NormalizeSource(tick.Source);
            var matches = effects.Where(x => x.Status == tick.Status
                && (source == 0 || PeriodicOwnership.NormalizeSource(x.Source) == source)).ToArray();
            if (source != 0)
                Add(result, source, tick.Status, tick.Amount, tick.Owner, PeriodicAllocationEvidence.NamedSource);
            else if (matches.Length == 1 && PeriodicOwnership.NormalizeSource(matches[0].Source) != 0)
                Add(result, matches[0].Source, tick.Status, tick.Amount, matches[0].Owner, PeriodicAllocationEvidence.StatusEstimate);
            else
                Add(result, 0, tick.Status, tick.Amount, null, PeriodicAllocationEvidence.Unresolved);

            if (matches.Length == 1) effects.Remove(matches[0]);
            else if (matches.Length > 1) namedOverlapUncertain = true;
        }

        if (generic.Count == 0) return result;
        var total = generic.Sum(x => (long)x.Amount);
        // No snapshot means no basis to allocate an unnamed total. A named/unnamed
        // overlap that cannot be resolved is likewise not safe to split.
        if (snapshot == null || effects.Count == 0 || namedOverlapUncertain)
        {
            Add(result, 0, 0, total, null, PeriodicAllocationEvidence.Unresolved);
            return result;
        }

        var validEffects = effects.Where(x => PeriodicOwnership.NormalizeSource(x.Source) != 0).ToArray();
        var activeSources = validEffects.Select(x => x.Source).ToHashSet();
        var reportedSources = generic.Select(x => PeriodicOwnership.NormalizeSource(x.Source)).ToHashSet();
        // Ownership conflicts are different from missing snapshot members. The
        // latter are expected with client visibility/classification limitations.
        var missingSource = reportedSources.Any(x => x != 0 && !activeSources.Contains(x));
        if ((legacyMissingSourceVeto && missingSource)
            || generic.Any(t => Known(t.Owner) && validEffects.Any(e => e.Source == t.Source
                && Known(e.Owner) && e.Owner != t.Owner)))
        {
            Add(result, 0, 0, total, null, PeriodicAllocationEvidence.Unresolved);
            return result;
        }

        var coverage = validEffects.Length == effects.Count && !reportedSources.Contains(0)
            && (legacyMissingSourceVeto ? activeSources.SetEquals(reportedSources)
                : activeSources.IsSubsetOf(reportedSources));

        if (coverage)
        {
            // Complete observed coverage: preserve each reported source's total; split only
            // when multiple statuses share that source. Never merge by amount or delete repeats.
            foreach (var sourceGroup in generic.GroupBy(x => x.Source))
            {
                var parts = validEffects.Where(x => x.Source == sourceGroup.Key).ToArray();
                var amount = sourceGroup.Sum(x => (long)x.Amount);
                if (parts.Length == 0)
                {
                    // Every visible caster was covered, but this extra source has
                    // no status evidence. Preserve it separately, never redistribute it.
                    Add(result, sourceGroup.Key, 0, amount, null, PeriodicAllocationEvidence.Unresolved);
                    continue;
                }
                Split(result, amount, parts, parts.Length == 1
                    ? PeriodicAllocationEvidence.SourceCoverage : PeriodicAllocationEvidence.StatusEstimate);
            }
        }
        else
        {
            // Incomplete source coverage is consistent with a combined total. The apparent
            // foreign source is not an exclusive owner under this interpretation.
            // When the apparent source is missing, a mixed visible pool still
            // supports a combined interpretation. It does NOT prove that the pool
            // is complete. Do not award the whole total to a lone visible owner or
            // to an own-only list if an unmatched source exists.
            if (missingSource && !(effects.Any(e => e.Owner == PeriodicOwner.Yours)
                && effects.Any(e => e.Owner == PeriodicOwner.NotYours)))
                Add(result, 0, 0, total, null, PeriodicAllocationEvidence.Unresolved);
            else
                Split(result, total, effects, PeriodicAllocationEvidence.AggregateEstimate);
        }
        return result;
    }

    // Presentation only: keep named and individually covered ticks separate.
    internal static PeriodicAllocation[] CombinedCandidates(IReadOnlyList<PeriodicAllocation> allocations)
    {
        var candidates = allocations.Where(a => a.Owner == PeriodicOwner.Yours && a.Status != 0
            && a.Amount > 0 && a.Evidence is (PeriodicAllocationEvidence.StatusEstimate
                or PeriodicAllocationEvidence.AggregateEstimate)).ToArray();
        return candidates.Select(a => a.Status).Distinct().Count() >= 2
            && candidates.Sum(a => a.Amount) <= uint.MaxValue ? candidates : Array.Empty<PeriodicAllocation>();
    }

    private static bool Known(PeriodicOwner? owner) => owner is PeriodicOwner.Yours or PeriodicOwner.NotYours;

    private static void Add(List<PeriodicAllocation> result, uint source, uint status, long amount,
        PeriodicOwner? owner, PeriodicAllocationEvidence evidence)
    {
        if (amount <= 0) return;
        source = PeriodicOwnership.NormalizeSource(source);
        if (!Known(owner) || source == 0)
        {
            owner = null;
            evidence = PeriodicAllocationEvidence.Unresolved;
        }
        result.Add(new PeriodicAllocation(source, status, amount, owner, evidence));
    }

    private static bool ValidWeight(double weight) => double.IsFinite(weight) && weight > 0;

    // Normalize weights before converting to decimal, so even extreme finite inputs
    // cannot overflow. Distribute integer remainder by largest fractional share.
    // Unknown weights use the mean of known normalized weights, or equal weights if
    // no measurements are available. All raw damage is conserved as integer amounts.
    private static void Split(List<PeriodicAllocation> result, long amount,
        IReadOnlyList<PeriodicEffectSnapshot> parts, PeriodicAllocationEvidence evidence)
    {
        var maxWeight = parts.Where(x => ValidWeight(x.Weight)).Select(x => x.Weight).DefaultIfEmpty(1).Max();
        var known = parts.Where(x => ValidWeight(x.Weight)).Select(x => (decimal)(x.Weight / maxWeight)).ToArray();
        var fallback = known.Length == 0 ? 1m : known.Average();
        var weights = parts.Select(x => ValidWeight(x.Weight) ? (decimal)(x.Weight / maxWeight) : fallback).ToArray();
        var totalWeight = weights.Sum();
        var shares = new long[parts.Count];
        var fractions = new decimal[parts.Count];
        var remaining = amount;
        for (var i = 0; i < parts.Count; i++)
        {
            var ideal = amount * weights[i] / totalWeight;
            shares[i] = Math.Min(remaining, (long)decimal.Floor(ideal));
            fractions[i] = ideal - shares[i];
            remaining -= shares[i];
        }
        // Ties go to the later snapshot entry for deterministic allocation.
        var order = Enumerable.Range(0, parts.Count).OrderByDescending(i => fractions[i]).ThenByDescending(i => i).ToArray();
        for (var i = 0; remaining > 0; i++, remaining--)
            shares[order[i % order.Length]]++;
        for (var i = 0; i < parts.Count; i++)
        {
            var effect = parts[i];
            Add(result, effect.Source, effect.Status, shares[i], effect.Owner, evidence);
        }
    }
}
