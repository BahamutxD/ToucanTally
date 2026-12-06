using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

// Empirical weights, not potency definitions. Only named, sourced ordinary ticks are samples.
internal sealed class PeriodicCalibration
{
    private const int Capacity = 1024;
    private const long Lifetime = 60000;
    private readonly Dictionary<(bool Healing, uint Source, uint Target, uint Status), (double Mean, int Count, long At)> samples = new();

    public void Observe(bool healing, uint source, uint target, uint status, uint amount)
    {
        if (source == 0 || target == 0 || status == 0 || amount == 0) return;
        var now = Environment.TickCount64;
        var key = (healing, source, target, status);
        if (samples.TryGetValue(key, out var old) && now - old.At <= Lifetime)
        {
            var count = Math.Min(old.Count + 1, 8);
            samples[key] = (old.Mean + (amount - old.Mean) / count, count, now);
            return;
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
        return samples.TryGetValue((healing, source, target, status), out var sample)
            && sample.Count >= 3 && Environment.TickCount64 - sample.At <= Lifetime ? sample.Mean : 0;
    }
}
