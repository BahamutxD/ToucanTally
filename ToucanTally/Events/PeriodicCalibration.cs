using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

// Empirical weights, not potency definitions. Only named, sourced ordinary ticks are samples.
internal sealed class PeriodicCalibration
{
    private const int Capacity = 1024;
    private const long Lifetime = 60000;
    private readonly Dictionary<(bool Healing, uint Source, uint Target, uint Status), (double Mean, int Count, long At)> samples = new();

    private readonly Func<long> clock;

    public PeriodicCalibration() : this(static () => Environment.TickCount64) { }

    internal PeriodicCalibration(Func<long> clock) => this.clock = clock;

    public void Clear() => samples.Clear();

    public void Observe(bool healing, uint source, uint target, uint status, uint amount)
    {
        if (source == 0 || target == 0 || status == 0 || amount == 0) return;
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
    {
        var now = clock();
        return samples.TryGetValue((healing, source, target, status), out var sample)
            && sample.Count >= 3 && now >= sample.At && now - sample.At <= Lifetime ? sample.Mean : 0;
    }
}
