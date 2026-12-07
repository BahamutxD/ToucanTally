using System;
using System.Collections.Generic;
using System.Diagnostics;
using ToucanTally.Events;

/// <summary>Deterministic component stress, not a recording of real game traffic.</summary>
internal static class StressScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Stress: " + message);
    }

    public static void Run()
    {
        const int rounds = 300;
        const int executions = 16;
        const int targets = 8;
        long now = 100;
        var casts = new CastMemory(() => now);
        var ticks = new TickMemory(() => now);
        var heals = new HealMemory(() => now);
        var aggregator = new Aggregator();
        var output = new List<CombatEvent>(executions);
        var ids = new long[executions];
        var expected = new uint[executions];
        var counts = new int[executions];
        var seen = new bool[executions];
        var watch = Stopwatch.StartNew();

        for (var round = 0; round < rounds; round++)
        {
            Array.Clear(expected);
            Array.Clear(counts);
            Array.Clear(seen);
            output.Clear();
            for (var e = 0; e < executions; e++)
            {
                ids[e] = casts.NextId();
                for (var t = 0; t < targets; t++)
                {
                    uint source = (uint)(e + 1), target = (uint)(100 + t);
                    uint amount = (uint)(100 + t % 3);
                    casts.Remember(ids[e], source, target, 42, amount, false, targets, e % 2 == 0);
                    // Equal amounts and interleaved foreign sources are intentional.
                    ticks.Remember(TickKind.Dot, target, amount, source, 50, sourceOwner:
                        e % 2 == 0 ? PeriodicOwner.Yours : PeriodicOwner.NotYours);
                    if (e < 8)
                        heals.Remember(source, target, 43, amount, (uint)t, e % 2 == 0);
                }
            }

            // Consume casts in target-major order; periodic correlation is FIFO within each target.
            for (var t = 0; t < targets; t++)
            {
                for (var e = 0; e < executions; e++)
                {
                    uint source = (uint)(e + 1), target = (uint)(100 + t);
                    uint amount = (uint)(100 + t % 3);
                    var own = e % 2 == 0;
                    var cast = casts.Take(source, target, 42, amount, false);
                    Require(cast.Id == ids[e] && cast.Count == targets, "wrong execution");
                    Require(ticks.TryTake(TickKind.Dot, target, amount, out var tickSource, out var status,
                        out _, out _, out _, out var owner)
                        && tickSource == source && status == 50
                        && owner == (own ? PeriodicOwner.Yours : PeriodicOwner.NotYours), "periodic source or FIFO mismatch");
                    if (e < 8)
                        Require(heals.TryTake(source, target, 43, amount, out var heal, exactSource: true)
                            && heal.Overheal == (uint)t && heal.FromPlayer == own, "heal correlation mismatch");

                    if (!own) continue;
                    var visible = (e + t + round) % 4 != 0;
                    if (visible) { expected[e] += amount; counts[e]++; }
                    aggregator.Add(new CombatEvent
                    {
                        Category = EventCategory.OutgoingDamage, Label = "Stress action",
                        SourceId = source, TargetId = target, ActionId = 42,
                        ExecutionId = cast.Id, ExpectedHits = cast.Count, Amount = amount,
                    }, 0, output, automatic: true, visible: visible);
                }
                aggregator.Tick(0.5f, output);
                now += 100; // Packet cache clock is separate from simulated presentation time.
            }
            Require(output.Count == executions / 2, "wrong number of visible execution batches");
            foreach (var combat in output)
            {
                var index = Array.IndexOf(ids, combat.ExecutionId);
                Require(index >= 0 && index % 2 == 0 && !seen[index], "foreign, unknown or duplicate execution");
                seen[index] = true;
                Require(combat.Amount == expected[index] && combat.Hits == counts[index], "incorrect visible sum or hit count");
            }
            aggregator.Tick(5f, output);
            Require(output.Count == executions / 2, "completed batches emitted again");
            Require(casts.Take(1, 100, 42, 100, false) == default
                && !ticks.HasMatch(TickKind.Dot, 100, 100)
                && !heals.HasMatch(1, 100, 100), "consumed candidates survived");
            now += 5001;
        }

        // Deliberate saturation: all retained exact candidates must remain available, but inference is unsafe.
        casts.Clear();
        for (var i = 1; i <= 4096; i++)
            casts.Remember(i, 1, 100, (uint)i, 100, false, 1, true);
        Require(casts.TakeMissingSource(100, 4096, 100, false) == default, "overflow must block inference");
        Require(casts.Take(1, 100, 1, 100, false) == default, "evicted candidate survived");
        for (var i = 2049; i <= 4096; i++)
            Require(casts.Take(1, 100, (uint)i, 100, false).Id == i, "retained exact candidate lost");
        now += 5001;
        casts.Remember(4097, 1, 100, 42, 100, false, 1, true);
        Require(casts.TakeMissingSource(100, 42, 100, false).Id == 4097, "inference did not resume after expiry");
        watch.Stop();
        Console.WriteLine($"Synthetic stress passed: {rounds * executions * targets:N0} cast impacts, {rounds * executions * targets:N0} periodic ticks, {rounds * 8 * targets:N0} heals; plus 4,096 overflow inserts. Elapsed {watch.Elapsed.TotalMilliseconds:F1} ms (assertions included).");
    }
}
