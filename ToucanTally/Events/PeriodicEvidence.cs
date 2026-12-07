using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Positive evidence from named periodic tick packets, scoped to this plugin instance.</summary>
internal sealed class PeriodicEvidence
{
    private readonly HashSet<(uint Status, bool Healing)> observed = new();

    public bool IsObserved(uint status, bool healing) => status != 0 && observed.Contains((status, healing));

    public void Observe(uint status, bool healing)
    {
        if (status != 0) observed.Add((status, healing));
    }
}
