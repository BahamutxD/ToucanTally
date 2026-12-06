using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

// Per-action packet estimate. Multiple heals share the initial missing HP.
internal sealed class HealingBudget
{
    private readonly Dictionary<uint, uint> remaining = new();

    public uint Apply(uint target, uint current, uint maximum, uint amount)
    {
        ref var missing = ref CollectionsMarshal.GetValueRefOrAddDefault(remaining, target, out var exists);
        if (!exists)
            missing = maximum > current ? maximum - current : 0;
        var effective = amount < missing ? amount : missing;
        missing -= effective;
        return amount - effective;
    }
}
