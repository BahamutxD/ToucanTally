using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

internal sealed class OwnershipMemory
{
    private const long Lifetime = 5000;
    private readonly Dictionary<uint, (uint Owner, long At)> entries = new();
    public void Remember(uint entity, uint owner, long now)
    {
        if (entity == 0 || owner == 0) return;
        if (entries.Count >= 256)
        {
            // Preserve the existing clear-on-new-entity policy at capacity.
            {
                ref var existing = ref CollectionsMarshal.GetValueRefOrNullRef(entries, entity);
                if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref existing))
                {
                    existing = (owner, now);
                    return;
                }
            }
            entries.Clear();
        }
        entries[entity] = (owner, now);
    }
    public void Forget(uint entity) => entries.Remove(entity);
    public bool WasOwned(uint entity, uint owner, long now)
    {
        if (!entries.TryGetValue(entity, out var entry)) return false;
        if (now < entry.At || now - entry.At > Lifetime) { entries.Remove(entity); return false; }
        return owner != 0 && entry.Owner == owner;
    }
}
