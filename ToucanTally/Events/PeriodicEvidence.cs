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
    internal static bool IsDelayedDamage(uint status) => GameDataRules.IsDelayedDamage(status);

    // Confirmed .42 mode-4/screen overlaps: Plenary Indulgence, Excogitation,
    // Heart of Corundum, and Kardia (2604, action 24285; confirmed normal and critical duplicates). These triggered heals retain named screen authority.
    // Named repeating ground heals must remain eligible.
    internal static bool IsTriggeredHeal(uint status) => GameDataRules.IsTriggeredHeal(status);

    internal static bool IsNonRepeating(uint status, bool healing)
        => healing ? IsTriggeredHeal(status) : IsDelayedDamage(status);

    public bool IsObserved(uint status, bool healing) => status != 0 && observed.Contains((status, healing));

    public void Observe(uint status, bool healing)
    {
        if (status != 0 && !IsNonRepeating(status, healing)) observed.Add((status, healing));
    }
}
