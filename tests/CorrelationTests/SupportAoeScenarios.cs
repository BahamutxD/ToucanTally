using System;
using System.Collections.Generic;
using System.Linq;
using ToucanTally.Events;

internal static class SupportAoeScenarios
{
    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    private static CombatEvent Shield(uint target, uint amount, long execution = 44, uint source = 1, long at = 100)
        => new()
        {
            Category = target == 1 ? EventCategory.IncomingShield : EventCategory.OutgoingShield,
            Label = "~Barrier", SourceId = source, TargetId = target, ActionId = 10,
            ExecutionId = execution, PureShield = true, Amount = amount,
            SupportMergeSource = source, SupportObservedAt = at,
        };

    private static CombatEvent Hot(uint target, uint amount, uint over = 0, uint source = 2,
        uint status = 315, long at = 100, bool estimated = true)
        => new()
        {
            Category = target == 1 ? EventCategory.IncomingHeal : EventCategory.OutgoingHeal,
            Label = estimated ? "~ Whispering Dawn" : "Whispering Dawn", Name = "Whispering Dawn",
            SourceId = estimated ? 0u : source, TargetId = target, Amount = amount, Overheal = over,
            SupportMergeSource = source, SupportMergeStatus = status, SupportObservedAt = at, IsTick = true,
        };

    internal static void Test()
    {
        var batcher = new SupportAoeBatcher();
        var output = new List<CombatEvent>();
        var shieldAmounts = new uint[] { 764, 1232, 767, 750, 820, 782, 811 };
        for (var i = 0; i < shieldAmounts.Length; i++)
            Check(batcher.Add(Shield((uint)i + 1, shieldAmounts[i]), 100 + 100 * i, true, output), "Owned shield eligible");
        batcher.Tick(1899, output);
        Check(output.Count == 0, "Fixed shield window");
        batcher.Tick(1900, output);
        Check(output.Count == 1 && output[0].Amount == 5926 && output[0].Hits == 7
            && output[0].Category == EventCategory.OutgoingShield && output[0].ExecutionId == 44
            && output[0].PureShield && output[0].TargetId == 0 && output[0].Label == "~Barrier",
            "Seven shield impacts merge with preserved estimate and execution");
        output.Clear();
        batcher.Add(Shield(1, 100), 2000, false, output);
        batcher.Add(Shield(2, 200), 2000, false, output);
        batcher.Add(Shield(3, 300, execution: 45), 2000, false, output);
        batcher.Tick(3800, output);
        Check(output.Count == 3 && output.Sum(x => (long)x.Amount) == 600, "Opt-out preserves directions and distinct executions");
        output.Clear();
        Check(!batcher.Add(Shield(1, 100, source: 0), 4000, true, output), "Unknown ownership cannot merge");
        Check(!batcher.Add(Shield(2, 100, execution: 0), 4000, true, output), "Uncorrelated shield cannot merge");
        Check(!batcher.Add(Hot(1, 100, source: 0), 4000, true, output), "Unknown HoT owner cannot merge");
        Check(!batcher.Add(Hot(1, 100, status: 0), 4000, true, output), "Generic HoT cannot merge");
        batcher.Add(Hot(2, 100, 10, at: 4000, estimated: false), 4000, true, output);
        batcher.Add(Hot(1, 200, 30, at: 4300), 4300, true, output);
        batcher.Add(Hot(3, 300, 100, at: 4700), 4700, true, output);
        batcher.Add(Hot(4, 400, source: 3, at: 4700), 4700, true, output);
        batcher.Add(Hot(5, 500, status: 99, at: 4700), 4700, true, output);
        batcher.Tick(5000, output);
        Check(output.Count == 1 && output[0].Amount == 600 && output[0].Overheal == 140
            && output[0].Hits == 3 && output[0].Category == EventCategory.OutgoingHeal
            && output[0].SourceId == 0 && output[0].Label.StartsWith("~") && output[0].ExecutionId == 0,
            "HoT wave preserves totals and estimate despite mixed exact/inferred source");
        batcher.Tick(5700, output);
        Check(output.Count == 3 && output.Sum(x => (long)x.Amount) == 1500, "Distinct sources and statuses stay separate");
        output.Clear();
        batcher.Add(Hot(1, 10, at: 6000), 6000, true, output);
        batcher.Add(Hot(2, 20, at: 6200), 6200, true, output);
        batcher.Add(Hot(1, 30, at: 6500), 6500, true, output);
        Check(output.Count == 1 && output[0].Amount == 30 && output[0].Hits == 2, "Repeated recipient closes prior wave");
        batcher.Tick(7500, output);
        Check(output.Count == 2 && output[1].Amount == 30 && output[1].Category == EventCategory.IncomingHeal,
            "Self-only visible remainder stays incoming");
        output.Clear();
        batcher.Add(Hot(2, uint.MaxValue, at: 8000), 8000, true, output);
        batcher.Add(Hot(3, 1, at: 8100), 8100, true, output);
        batcher.Tick(9100, output);
        Check(output.Count == 2 && output.Sum(x => (long)x.Amount) == (long)uint.MaxValue + 1,
            "Overflow guard conserves amounts");
        output.Clear();
        for (var i = 1; i <= 257; i++)
            batcher.Add(Shield(2, 1, execution: i, at: 10000), 10000, true, output);
        Check(batcher.PendingCount == 256 && output.Count == 1, "Bounded capacity flushes without loss");
        batcher.Tick(11800, output);
        Check(output.Count == 257 && batcher.PendingCount == 0, "Capacity conservation");
        Console.WriteLine("Standalone shield and grouped HoT display merge scenarios passed.");
    }
}
