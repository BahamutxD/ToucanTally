using System.Collections.Generic;

namespace ToucanTally.Events;

// Per-action packet estimate. Multiple heals share the initial missing HP.
internal sealed class HealingBudget
{
    private readonly Dictionary<uint, uint> remaining = new();

    public uint Apply(uint target, uint current, uint maximum, uint amount)
    {
        if (!remaining.TryGetValue(target, out var missing))
            missing = maximum > current ? maximum - current : 0;
        var effective = amount < missing ? amount : missing;
        remaining[target] = missing - effective;
        return amount - effective;
    }
}
