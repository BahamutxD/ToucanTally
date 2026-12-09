using System;
using ToucanTally.Events;

internal static class MixedDotScenarios
{
    internal static void Test()
    {
        var policy = new MixedDotEvidence();
        bool Observe(long at, PeriodicOwner owner, int own = 1, int total = 5, bool eligible = true, uint target = 2, uint? source = null)
            => policy.Observe(target, at, eligible, owner, own, total, source ?? (owner == PeriodicOwner.Yours ? 1u : 3u));
        if (Observe(1000, PeriodicOwner.Yours) || Observe(4000, PeriodicOwner.NotYours)
            || !Observe(7000, PeriodicOwner.NotYours) || !Observe(10000, PeriodicOwner.NotYours))
            throw new Exception("Rotating-source mixed stream must warm up before estimated foreign share.");
        if (Observe(10100, PeriodicOwner.NotYours) || Observe(13000, PeriodicOwner.NotYours)
            || Observe(16000, PeriodicOwner.NotYours))
            throw new Exception("Multiple close ticks reset mixed evidence; foreign-only history cannot establish confidence.");
        if (!Observe(19000, PeriodicOwner.Yours) || Observe(24000, PeriodicOwner.NotYours))
            throw new Exception("Known mixed cadence must reset after a gap.");
        policy.Clear();
        if (Observe(1000, PeriodicOwner.Yours) || Observe(4000, PeriodicOwner.NotYours)
            || Observe(7000, PeriodicOwner.NotYours, eligible: false)
            || Observe(10000, PeriodicOwner.NotYours))
            throw new Exception("Missing source/status evidence invalidates stream.");
        policy.Clear();
        Observe(1000, PeriodicOwner.Yours);
        Observe(4000, PeriodicOwner.NotYours);
        if (Observe(7000, PeriodicOwner.NotYours, own: 0) || Observe(10000, PeriodicOwner.NotYours)
            || Observe(13000, PeriodicOwner.Yours, total: 1))
            throw new Exception("No owned share or own-only status list must not authorize foreign inference.");
        policy.Clear();
        Observe(1000, PeriodicOwner.Yours);
        Observe(4000, PeriodicOwner.NotYours, target: 3);
        if (Observe(7000, PeriodicOwner.NotYours) || Observe(10000, PeriodicOwner.NotYours, target: 3))
            throw new Exception("Targets must not share inference history.");
        policy.Clear();
        Observe(1000, PeriodicOwner.Yours);
        Observe(4000, PeriodicOwner.NotYours);
        if (!Observe(7000, PeriodicOwner.NotYours) || Observe(6000, PeriodicOwner.NotYours))
            throw new Exception("Backwards clock invalidates confidence.");
        policy.Clear();
        Observe(1000, PeriodicOwner.Yours);
        Observe(4000, PeriodicOwner.NotYours);
        for (uint id = 10; id < 75; id++) Observe(5000, PeriodicOwner.Yours, target: id);
        if (Observe(7000, PeriodicOwner.NotYours))
            throw new Exception("Capacity must forget old confidence conservatively.");
        // A live crowded encounter showed one local DoT among many foreign
        // effects while the apparent source rotated only among other players.
        policy.Clear();
        if (Observe(1000, PeriodicOwner.NotYours, total: 11, source: 3)
            || Observe(4000, PeriodicOwner.NotYours, total: 11, source: 4)
            || !Observe(7000, PeriodicOwner.NotYours, total: 12, source: 4)
            || !Observe(10000, PeriodicOwner.NotYours, total: 10, source: 4))
            throw new Exception("Distinct foreign-source rotation may support a mixed estimate without local-source observations.");
        if (Observe(13000, PeriodicOwner.NotYours, source: 0xE0000000u)
            || Observe(16000, PeriodicOwner.NotYours, source: 4)
            || Observe(19000, PeriodicOwner.NotYours, source: 4)
            || Observe(22000, PeriodicOwner.NotYours, source: 4))
            throw new Exception("Invalid source resets confidence; a single repeated foreign source cannot establish it.");
        policy.Clear();
        Observe(1000, PeriodicOwner.NotYours, source: 3);
        Observe(4000, PeriodicOwner.NotYours, source: 4);
        if (Observe(4100, PeriodicOwner.NotYours, source: 5)
            || Observe(7100, PeriodicOwner.NotYours, source: 5)
            || Observe(10100, PeriodicOwner.NotYours, source: 5))
            throw new Exception("Closely spaced distinct foreign ticks cannot establish a single rotating stream.");
        Console.WriteLine("Experimental mixed DoT cadence regression tests passed.");
    }
}
