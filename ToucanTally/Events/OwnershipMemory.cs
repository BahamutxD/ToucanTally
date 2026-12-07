using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

internal sealed class OwnershipMemory
{
    private const long Lifetime = 5000;
    private const int Capacity = 256;
    private readonly Dictionary<uint, (uint Owner, long At)> entries = new();
    public void Remember(uint entity, uint owner, long now)
    {
        if (entity == 0 || owner == 0) return;
        if (entries.Count >= Capacity)
        {
            ref var existing = ref CollectionsMarshal.GetValueRefOrNullRef(entries, entity);
            if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref existing))
            {
                existing = (owner, now);
                return;
            }
            Evict(now);
        }
        entries[entity] = (owner, now);
    }
    // Make room for one new entry: drop everything WasOwned would already reject (expired or from a later clock),
    // and if the cache is still full drop only the entry that was observed longest ago.
    private void Evict(long now)
    {
        var oldest = 0u;
        var oldestAt = long.MaxValue;
        foreach (var (entity, entry) in entries)
        {
            if (now < entry.At || now - entry.At > Lifetime) entries.Remove(entity);
            else if (entry.At < oldestAt) { oldest = entity; oldestAt = entry.At; }
        }
        if (entries.Count >= Capacity) entries.Remove(oldest);
    }
    public void Clear() => entries.Clear();
    public void Forget(uint entity) => entries.Remove(entity);
    public bool WasOwned(uint entity, uint owner, long now)
    {
        if (!entries.TryGetValue(entity, out var entry)) return false;
        if (now < entry.At || now - entry.At > Lifetime) { entries.Remove(entity); return false; }
        return owner != 0 && entry.Owner == owner;
    }
}
