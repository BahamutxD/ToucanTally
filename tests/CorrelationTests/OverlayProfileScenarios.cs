using System;
using ToucanTally.Rendering;

internal static class OverlayProfileScenarios
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Overlay profile: " + message);
    }

    public static void Test()
    {
        var profile = new OverlayProfile();
        var first = new OverlayFrameSample(16, 0.5, 1, 10, 2, 8, 6, 1, 5, 3, 4, 2);
        var second = new OverlayFrameSample(20, 2, 6, 4, 12, 4, 3, 2, 8, 7, 1, 3);
        profile.Record(first);
        Check(profile.Frames == 0 && !profile.Active, "disabled path does not record");
        profile.Start();
        profile.Record(first);
        profile.Record(second);
        Check(profile.Frames == 2 && profile.Drained == 12 && profile.Routed == 9 && profile.CapacityDrops == 3, "event and capacity totals");
        Check(profile.TotalFrameMs == 36 && profile.TotalRouteMs == 2.5 && profile.TotalOverlayMs == 7, "timing totals");
        Check(profile.PeakFrameMs == 20 && profile.PeakRouteMs == 2 && profile.PeakOverlayMs == 6, "timing peaks");
        Check(profile.OverlayOver1Ms == 1 && profile.OverlayOver5Ms == 1, "strict timing thresholds");
        Check(profile.PeakQueue == 12 && profile.PeakPendingLines == 8 && profile.PeakActiveLines == 7
            && profile.PeakPendingBatches == 4 && profile.PeakPendingShieldPairs == 3, "queue and pending peaks");
        profile.Record(second with { FrameMs = double.NaN });
        profile.Record(second with { OverlayMs = 1, RouteMs = 2 });
        Check(profile.Frames == 2, "invalid samples do not corrupt aggregates");
        profile.Stop();
        profile.Record(second);
        Check(profile.Frames == 2 && !profile.Active && profile.Describe().Contains("capacity-evicted waiting lines: 3", StringComparison.Ordinal), "stopped report remains stable");
        profile.Start();
        Check(profile.Active && profile.Frames == 0 && profile.PeakQueue == 0 && profile.TotalOverlayMs == 0
            && profile.CapacityDrops == 0 && profile.OverlayOver5Ms == 0, "fresh session resets state");
        profile.Record(first with { OverlayMs = 5 });
        Check(profile.OverlayOver1Ms == 1 && profile.OverlayOver5Ms == 0, "five millisecond boundary");
        Console.WriteLine("Overlay profiler regression tests passed.");
    }
}
