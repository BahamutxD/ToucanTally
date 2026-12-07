using System;

namespace ToucanTally.Rendering;

/// <summary>One UI-frame observation; counts refer to presentation, not packet attribution.</summary>
internal readonly record struct OverlayFrameSample(
    double FrameMs, double RouteMs, double OverlayMs,
    int QueueBefore, int QueueAfter, int Drained, int Routed, int CapacityDrops,
    int PendingLines, int ActiveLines, int PendingBatches, int PendingShieldPairs);

/// <summary>UI-thread-only, opt-in measurement with bounded storage and no per-frame allocations.</summary>
internal sealed class OverlayProfile
{
    internal bool Active { get; private set; }
    internal long Frames { get; private set; }
    internal long Drained { get; private set; }
    internal long Routed { get; private set; }
    internal long CapacityDrops { get; private set; }
    internal long OverlayOver1Ms { get; private set; }
    internal long OverlayOver5Ms { get; private set; }
    internal int PeakQueue { get; private set; }
    internal int PeakPendingLines { get; private set; }
    internal int PeakActiveLines { get; private set; }
    internal int PeakPendingBatches { get; private set; }
    internal int PeakPendingShieldPairs { get; private set; }
    internal double TotalFrameMs { get; private set; }
    internal double TotalRouteMs { get; private set; }
    internal double TotalOverlayMs { get; private set; }
    internal double PeakFrameMs { get; private set; }
    internal double PeakRouteMs { get; private set; }
    internal double PeakOverlayMs { get; private set; }

    internal void Start()
    {
        Frames = Drained = Routed = CapacityDrops = OverlayOver1Ms = OverlayOver5Ms = 0;
        PeakQueue = PeakPendingLines = PeakActiveLines = PeakPendingBatches = PeakPendingShieldPairs = 0;
        TotalFrameMs = TotalRouteMs = TotalOverlayMs = PeakFrameMs = PeakRouteMs = PeakOverlayMs = 0;
        Active = true;
    }

    internal void Stop() => Active = false;

    internal void Record(OverlayFrameSample sample)
    {
        if (!Active) return;
        // Ignore invalid timing values rather than corrupting the whole summary.
        if (!double.IsFinite(sample.FrameMs) || !double.IsFinite(sample.RouteMs) || !double.IsFinite(sample.OverlayMs)
            || sample.FrameMs < 0 || sample.RouteMs < 0 || sample.OverlayMs < sample.RouteMs) return;

        Frames++;
        Drained += sample.Drained;
        Routed += sample.Routed;
        CapacityDrops += sample.CapacityDrops;
        TotalFrameMs += sample.FrameMs;
        TotalRouteMs += sample.RouteMs;
        TotalOverlayMs += sample.OverlayMs;
        PeakFrameMs = Math.Max(PeakFrameMs, sample.FrameMs);
        PeakRouteMs = Math.Max(PeakRouteMs, sample.RouteMs);
        PeakOverlayMs = Math.Max(PeakOverlayMs, sample.OverlayMs);
        if (sample.OverlayMs > 1) OverlayOver1Ms++;
        if (sample.OverlayMs > 5) OverlayOver5Ms++;
        PeakQueue = Math.Max(PeakQueue, Math.Max(sample.QueueBefore, sample.QueueAfter));
        PeakPendingLines = Math.Max(PeakPendingLines, sample.PendingLines);
        PeakActiveLines = Math.Max(PeakActiveLines, sample.ActiveLines);
        PeakPendingBatches = Math.Max(PeakPendingBatches, sample.PendingBatches);
        PeakPendingShieldPairs = Math.Max(PeakPendingShieldPairs, sample.PendingShieldPairs);
    }

    internal string Describe()
    {
        if (Frames == 0) return Active ? "Measurement active; no frames sampled yet." : "No measurement recorded.";
        var state = Active ? "active" : "stopped";
        return string.Join("\n",
            FormattableString.Invariant($"ToucanTally overlay performance ({state})"),
            FormattableString.Invariant($"Frames: {Frames}; sampled interval: {TotalFrameMs / 1000:F2} s"),
            FormattableString.Invariant($"Game/UI frame interval mean / max: {TotalFrameMs / Frames:F3} / {PeakFrameMs:F3} ms"),
            FormattableString.Invariant($"Routing CPU mean / max: {TotalRouteMs / Frames:F3} / {PeakRouteMs:F3} ms"),
            FormattableString.Invariant($"Overlay CPU mean / max: {TotalOverlayMs / Frames:F3} / {PeakOverlayMs:F3} ms"),
            FormattableString.Invariant($"Overlay frames above 1 / 5 ms: {OverlayOver1Ms} / {OverlayOver5Ms}"),
            FormattableString.Invariant($"Dequeued events: {Drained}; routed lines: {Routed}; capacity-evicted waiting lines: {CapacityDrops}"),
            FormattableString.Invariant($"Sampled peak event queue: {PeakQueue}; pending batches: {PeakPendingBatches}; shield pairs: {PeakPendingShieldPairs}"),
            FormattableString.Invariant($"Sampled peak waiting / active lines: {PeakPendingLines} / {PeakActiveLines}"),
            "Excludes native hook and GPU timing; frame interval is not plugin time.");
    }
}
