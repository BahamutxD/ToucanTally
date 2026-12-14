using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

// Empirical weights, not potency definitions. Only named, sourced ordinary ticks are samples.
internal sealed class PeriodicCalibration
{
    private const int Capacity = 1024;
    // Retain measured weights across two-minute ability cooldowns.
    private const long Lifetime = 300000;
    private readonly Dictionary<(bool Healing, uint Source, uint Target, uint Status), (double Mean, int Count, long At)> samples = new();

    private readonly Func<long> clock;

    public PeriodicCalibration() : this(static () => Environment.TickCount64) { }

    internal PeriodicCalibration(Func<long> clock) => this.clock = clock;

    public void Clear() => samples.Clear();

    public void Observe(bool healing, uint source, uint target, uint status, uint amount)
    {
        if (target == 0) return;
        ObserveSample(healing, source, target, status, amount);
    }

    private void ObserveSample(bool healing, uint source, uint target, uint status, uint amount)
    {
        if (source == 0 || status == 0 || amount == 0) return;
        var now = clock();
        var key = (healing, source, target, status);
        // A ref is used only before any structural dictionary mutation.
        {
            ref var old = ref CollectionsMarshal.GetValueRefOrNullRef(samples, key);
            if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref old) && now >= old.At && now - old.At <= Lifetime)
            {
                var count = Math.Min(old.Count + 1, 8);
                old = (old.Mean + (amount - old.Mean) / count, count, now);
                return;
            }
        }
        if (samples.Count >= Capacity)
        {
            var oldest = key;
            var at = long.MaxValue;
            foreach (var pair in samples)
                if (pair.Value.At < at) { oldest = pair.Key; at = pair.Value.At; }
            samples.Remove(oldest);
        }
        samples[key] = (amount, 1, now);
    }

    public double Weight(bool healing, uint source, uint target, uint status)
        => target == 0 ? 0 : ReadWeight(healing, source, target, status, 3);

    private double ReadWeight(bool healing, uint source, uint target, uint status, int minimum)
    {
        var now = clock();
        return samples.TryGetValue((healing, source, target, status), out var sample)
            && sample.Count >= minimum && now >= sample.At && now - sample.At <= Lifetime ? sample.Mean : 0;
    }

    // Grouped engine uses its own calibration instance. Prefer three recent
    // target-specific measurements, otherwise a source/status prior across targets.
    // Target 0 is a private key scope, never a game entity.
    internal double GroupedWeight(uint source, uint target, uint status)
    {
        var specific = Weight(false, source, target, status);
        return specific > 0 ? specific : ReadWeight(false, source, 0, status, 1);
    }

    // Conditional sample: one visible own effect and one raw source-less tick.
    // Never train from a multi-effect split or recovered snapshot.
    internal void LearnIsolatedDot(uint target, PeriodicEffectSnapshot[]? effects,
        IReadOnlyList<GroupedPeriodicTick> ticks, bool recovered)
    {
        if (recovered || target == 0 || effects is not { Length: 1 } || ticks.Count != 1) return;
        var effect = effects[0];
        var tick = ticks[0];
        if (effect.Source == 0 || effect.Status == 0 || effect.Owner != PeriodicOwner.Yours
            || PeriodicOwnership.NormalizeSource(tick.Source) != 0
            || (tick.Status != 0 && tick.Status != effect.Status)
            || (tick.Owner.HasValue && tick.Owner != effect.Owner)) return;
        ObserveSample(false, effect.Source, target, effect.Status, tick.Amount);
        ObserveSample(false, effect.Source, 0, effect.Status, tick.Amount);
    }

    internal void LearnGrouped(uint target, PeriodicAllocation allocation,
        IReadOnlyList<GroupedPeriodicTick> ticks, bool recovered)
    {
        if (recovered || target == 0 || allocation.Source == 0 || allocation.Status == 0
            || allocation.Owner is not (PeriodicOwner.Yours or PeriodicOwner.NotYours)) return;
        void Learn(uint value)
        {
            ObserveSample(false, allocation.Source, target, allocation.Status, value);
            ObserveSample(false, allocation.Source, 0, allocation.Status, value);
        }

        if (allocation.Evidence == PeriodicAllocationEvidence.NamedSource)
        {
            if (allocation.Amount > 0 && allocation.Amount <= uint.MaxValue) Learn((uint)allocation.Amount);
        }
        else if (allocation.Evidence == PeriodicAllocationEvidence.SourceCoverage)
        {
            // A covered source may have multiple raw observations in one window.
            // Train each actual sample, not the summed amount as one tick.
            var matching = ticks.Where(t => t.Status == 0
                && PeriodicOwnership.NormalizeSource(t.Source) == allocation.Source).ToArray();
            if (matching.Length == 0 || matching.Sum(t => (long)t.Amount) != allocation.Amount) return;
            foreach (var tick in matching) Learn(tick.Amount);
        }
    }
}
