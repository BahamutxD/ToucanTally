using System;
using System.Collections.Generic;
using System.Linq;

namespace ToucanTally.Events;

/// <summary>Healing-specific policy for grouped native observations. No game dependencies.</summary>
internal static class GroupedHotAttribution
{
    internal static List<PeriodicAllocation> Resolve(IReadOnlyList<GroupedPeriodicTick> ticks,
        IReadOnlyList<PeriodicEffectSnapshot>? effects, bool legacyNamedRemainder = false)
    {
        // Extend the singleton estimate only after removing one uniquely matched
        // named effect. Preserve its named amount and known ownership.
        // Historical v2 diagnostics retain the original behavior.
        if (!legacyNamedRemainder && ticks.Count == 2 && effects is { Count: 2 })
        {
            var named = ticks[0].Status != 0 ? ticks[0] : ticks[1];
            var generic = ticks[0].Status == 0 ? ticks[0] : ticks[1];
            if (named.Status != 0 && generic.Status == 0 && named.Amount > 0 && generic.Amount > 0
                && !PeriodicEvidence.IsTriggeredHeal(named.Status)
                && PeriodicOwnership.NormalizeSource(named.Source) != 0
                && named.Source == generic.Source && named.Owner == generic.Owner
                && (named.Owner is PeriodicOwner.Yours or PeriodicOwner.NotYours))
            {
                var matching = effects.Where(e => e.Status == named.Status && e.Source == named.Source).ToArray();
                if (matching.Length == 1 && matching[0].Owner == named.Owner)
                {
                    var remaining = effects.Where(e => e != matching[0]).ToArray();
                    if (remaining.Length == 1 && remaining[0].Status != 0
                        && !PeriodicEvidence.IsTriggeredHeal(remaining[0].Status)
                        && PeriodicOwnership.NormalizeSource(remaining[0].Source) != 0
                        && remaining[0].Source != named.Source
                        && (remaining[0].Owner is PeriodicOwner.Yours or PeriodicOwner.NotYours))
                    {
                        var result = GroupedPeriodicAttribution.Resolve(new[] { named }, effects);
                        result.AddRange(Resolve(new[] { generic }, remaining, legacyNamedRemainder: true));
                        return result;
                    }
                }
            }
        }

        // The paired Scholar capture repeatedly showed a single unnamed HoT total
        // with one visible effect but a different apparent source. Only an isolated,
        // known single effect is eligible for this extra interpretation. It is an
        // estimate, never named-source evidence or a calibration sample.
        if (ticks.Count == 1 && ticks[0].Status == 0 && ticks[0].Amount > 0
            && effects is { Count: 1 } && effects[0].Status != 0
            && PeriodicOwnership.NormalizeSource(effects[0].Source) != 0
            && (effects[0].Owner is PeriodicOwner.Yours or PeriodicOwner.NotYours)
            && PeriodicOwnership.NormalizeSource(ticks[0].Source) != 0
            && PeriodicOwnership.NormalizeSource(ticks[0].Source) != effects[0].Source)
        {
            var effect = effects[0];
            return new List<PeriodicAllocation> { new(effect.Source, effect.Status, ticks[0].Amount,
                effect.Owner, PeriodicAllocationEvidence.AggregateEstimate) };
        }

        // Preserve the old generic sourced-heal fallback when there is no visible
        // status evidence. Do not invent a status or infer a missing owner.
        if (ticks.Count == 1 && ticks[0].Status == 0 && ticks[0].Amount > 0
            && (effects == null || effects.Count == 0)
            && PeriodicOwnership.NormalizeSource(ticks[0].Source) != 0
            && (ticks[0].Owner is PeriodicOwner.Yours or PeriodicOwner.NotYours))
        {
            var tick = ticks[0];
            return new List<PeriodicAllocation> { new(tick.Source, 0, tick.Amount,
                tick.Owner, PeriodicAllocationEvidence.Unresolved) };
        }

        return GroupedPeriodicAttribution.Resolve(ticks, effects);
    }

    internal static bool Visible(PeriodicAllocation allocation, bool onLocalPlayer)
        => onLocalPlayer || allocation.Owner == PeriodicOwner.Yours;

    // One pre-original missing-HP budget per target/window, apportioned across
    // all allocations (including foreign/unresolved). Cumulative integer rounding
    // preserves effective + overheal == raw, and each individual bound.
    // Unknown HP cannot establish overheal; callers mark that output estimated.
    internal static long[] Overheals(IReadOnlyList<PeriodicAllocation> allocations, uint? missingHp)
    {
        var result = new long[allocations.Count];
        var total = allocations.Sum(a => a.Amount);
        if (!missingHp.HasValue || total <= 0) return result;
        var effective = Math.Min(total, (long)missingHp.Value);
        long cumulative = 0, given = 0;
        for (var i = 0; i < allocations.Count; i++)
        {
            cumulative += allocations[i].Amount;
            var through = (long)decimal.Floor((decimal)cumulative * effective / total);
            result[i] = allocations[i].Amount - (through - given);
            given = through;
        }
        return result;
    }
}
