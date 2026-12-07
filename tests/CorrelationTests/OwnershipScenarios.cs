using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ToucanTally.Events;

internal static class OwnershipScenarios
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Ownership: " + message);
    }

    public static void Test()
    {
        var ordered = new OwnershipMemory();
        var reference = new ScanOwnership();
        var random = new Random(3817);
        long now = 10000;
        // Observation times are unique, so both versions have an unambiguous oldest entry.
        // Querying an expired or future entry removes it in both versions.
        var observedTimes = new HashSet<long>();
        for (var i = 0; i < 30000; i++)
        {
            now += random.Next(1, 4);
            var entity = (uint)random.Next(1, 600);
            var owner = (uint)random.Next(1, 4);
            switch (random.Next(100))
            {
                case 0:
                    ordered.Clear(); reference.Clear(); break;
                case < 8:
                    ordered.Forget(entity); reference.Forget(entity); break;
                case < 90:
                    var observation = i % 97 == 0 ? now - 300 : now;
                    while (!observedTimes.Add(observation)) observation--;
                    ordered.Remember(entity, owner, observation);
                    reference.Remember(entity, owner, observation);
                    break;
                default:
                    var query = i % 101 == 0 ? now - 600 : now;
                    Check(ordered.WasOwned(entity, owner, query) == reference.WasOwned(entity, owner, query),
                        "mixed-operation parity");
                    break;
            }
            if (i % 503 == 0)
                for (uint e = 1; e < 600; e++)
                    for (uint o = 1; o <= 3; o++)
                        Check(ordered.WasOwned(e, o, now) == reference.WasOwned(e, o, now),
                            "whole-cache parity");
        }

        ordered.Clear();
        for (uint e = 1; e <= 256; e++) ordered.Remember(e, 1, 1000);
        ordered.Remember(1, 2, 1001);
        ordered.Remember(257, 1, 1002);
        Check(ordered.WasOwned(1, 2, 1002) && !ordered.WasOwned(2, 1, 1002), "refresh moves oldest entry");
        ordered.Forget(1);
        ordered.Remember(258, 3, 1003);
        Check(!ordered.WasOwned(1, 2, 1003) && ordered.WasOwned(258, 3, 1003), "pooled node cannot retain old identity");
        ordered.Clear();
        ordered.Remember(259, 1, 5000);
        Check(!ordered.WasOwned(258, 3, 5000) && ordered.WasOwned(259, 1, 10000)
            && !ordered.WasOwned(259, 1, 10001), "clear, reuse and non-renewing lookup");
        ordered.Clear();
        for (uint e = 1; e <= 256; e++) ordered.Remember(e, 1, 10000 + e);
        ordered.Remember(500, 1, 10100);
        Check(ordered.WasOwned(100, 1, 10100) && !ordered.WasOwned(101, 1, 10100)
            && ordered.WasOwned(500, 1, 10100), "out-of-order insertion removes future observations");
        ordered.Remember(501, 1, 9900);
        Check(ordered.WasOwned(501, 1, 9900) && ordered.WasOwned(100, 1, 10100),
            "backward observation below capacity preserves other entries");
        Console.WriteLine("Ordered ownership cache regression tests passed (30,000 mixed operations).");
    }
}

// Exact 1.4.1.27 scan-based cache, retained only for regression and benchmarks.
internal sealed class ScanOwnership
{
    private const long Lifetime = 5000;
    private const int Capacity = 256;
    private readonly Dictionary<uint, (uint Owner, long At)> entries = new();
    public void Remember(uint entity, uint owner, long now)
    {
        if (entity == 0 || owner == 0) return;
        if (entries.Count >= Capacity)
        {
            ref var existing = ref CollectionsMarshal.GetValueRefOrNullRef(entries, entity);
            if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref existing))
            {
                existing = (owner, now);
                return;
            }
            Evict(now);
        }
        entries[entity] = (owner, now);
    }
    // Make room for one new entry: drop everything WasOwned would already reject (expired or from a later clock),
    // and if the cache is still full drop only the entry that was observed longest ago.
    private void Evict(long now)
    {
        var oldest = 0u;
        var oldestAt = long.MaxValue;
        foreach (var (entity, entry) in entries)
        {
            if (now < entry.At || now - entry.At > Lifetime) entries.Remove(entity);
            else if (entry.At < oldestAt) { oldest = entity; oldestAt = entry.At; }
        }
        if (entries.Count >= Capacity) entries.Remove(oldest);
    }
    public void Clear() => entries.Clear();
    public void Forget(uint entity) => entries.Remove(entity);
    public bool WasOwned(uint entity, uint owner, long now)
    {
        if (!entries.TryGetValue(entity, out var entry)) return false;
        if (now < entry.At || now - entry.At > Lifetime) { entries.Remove(entity); return false; }
        return owner != 0 && entry.Owner == owner;
    }
}
