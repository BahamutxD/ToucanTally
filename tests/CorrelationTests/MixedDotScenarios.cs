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
            throw new Exception("Invalid source resets confidence; a sparse single-source stream cannot establish it.");
        policy.Clear();
        Observe(1000, PeriodicOwner.NotYours, source: 3);
        Observe(4000, PeriodicOwner.NotYours, source: 4);
        if (Observe(4100, PeriodicOwner.NotYours, source: 5)
            || Observe(7100, PeriodicOwner.NotYours, source: 5)
            || Observe(10100, PeriodicOwner.NotYours, source: 5))
            throw new Exception("Closely spaced distinct foreign ticks cannot establish a single rotating stream.");
        // Stable apparent foreign source in a heavily populated DoT stream.
        policy.Clear();
        if (Observe(1000, PeriodicOwner.NotYours, total: 11)
            || Observe(4000, PeriodicOwner.NotYours, total: 12)
            || !Observe(7000, PeriodicOwner.NotYours, total: 11)
            || !Observe(10000, PeriodicOwner.NotYours, total: 8))
            throw new Exception("Dense stable-source stream must warm up before inference.");
        if (Observe(13000, PeriodicOwner.NotYours, total: 7)
            || Observe(16000, PeriodicOwner.NotYours, total: 8)
            || Observe(19000, PeriodicOwner.NotYours, total: 9)
            || !Observe(22000, PeriodicOwner.NotYours, total: 8))
            throw new Exception("Density drop must reset stable-source evidence.");
        if (Observe(22100, PeriodicOwner.NotYours, total: 12)
            || Observe(25100, PeriodicOwner.NotYours, total: 12)
            || !Observe(28100, PeriodicOwner.NotYours, total: 12))
            throw new Exception("Dense bursts must restart cadence warm-up.");
        if (Observe(31100, PeriodicOwner.NotYours, total: 12, eligible: false)
            || Observe(34100, PeriodicOwner.NotYours, total: 12)
            || Observe(37100, PeriodicOwner.NotYours, total: 12)
            || !Observe(40100, PeriodicOwner.NotYours, total: 12))
            throw new Exception("Missing evidence must reset dense confidence.");
        if (Observe(43100, PeriodicOwner.NotYours, total: 12, own: 0)
            || Observe(46100, PeriodicOwner.NotYours, total: 12)
            || Observe(49100, PeriodicOwner.NotYours, total: 12)
            || !Observe(52100, PeriodicOwner.NotYours, total: 12)
            || Observe(58100, PeriodicOwner.NotYours, total: 12))
            throw new Exception("Loss of ownership or cadence must reset dense confidence.");
        Console.WriteLine("Experimental mixed DoT cadence regression tests passed.");
    }
}
