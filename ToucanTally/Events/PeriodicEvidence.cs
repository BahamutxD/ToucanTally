using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Positive evidence from genuine named periodic tick packets, scoped to this plugin instance.</summary>
internal sealed class PeriodicEvidence
{
    private readonly HashSet<(uint Status, bool Healing)> observed = new();

    // Mode 3 also transports one-shot delayed damage. PvE Wildfire (861) is
    // confirmed to produce the same impact in named screen damage (action 2878).
    // Keep that established direct path authoritative; never learn this status
    // as a repeating effect or allocate unrelated unnamed ticks to it.
    internal static bool IsDelayedDamage(uint status) => status == 861;

    public bool IsObserved(uint status, bool healing) => status != 0 && observed.Contains((status, healing));

    public void Observe(uint status, bool healing)
    {
        if (status != 0 && (healing || !IsDelayedDamage(status))) observed.Add((status, healing));
    }
}
