using System.Collections.Generic;

namespace ToucanTally.Events;

internal sealed class OwnershipMemory
{
    private const long Lifetime = 5000;
    private const int Capacity = 256;
    private readonly record struct Entry(uint Entity, uint Owner, long At);
    private readonly Dictionary<uint, LinkedListNode<Entry>> entries = new(Capacity);
    // Sorted by observation time. For the usual monotonic clock, refresh and eviction are O(1).
    private readonly LinkedList<Entry> ordered = new();
    private readonly Stack<LinkedListNode<Entry>> spare = new(Capacity);

    public void Remember(uint entity, uint owner, long now)
    {
        if (entity == 0 || owner == 0) return;
        var value = new Entry(entity, owner, now);
        if (entries.TryGetValue(entity, out var existing))
        {
            if (existing.Value.At == now)
            {
                existing.Value = value;
                return;
            }
            ordered.Remove(existing);
            existing.Value = value;
            InsertByTime(existing);
            return;
        }

        if (entries.Count >= Capacity)
        {
            // Invalid future timestamps, then expired timestamps, then only the oldest valid entry.
            while (ordered.Last is { } future && future.Value.At > now) Remove(future);
            while (ordered.First is { } expired && now - expired.Value.At > Lifetime) Remove(expired);
            if (entries.Count >= Capacity && ordered.First is { } oldest) Remove(oldest);
        }

        // Reuse removed nodes: no per-insert node allocation after reaching capacity.
        var node = spare.Count != 0 ? spare.Pop() : new LinkedListNode<Entry>(value);
        node.Value = value;
        entries.Add(entity, node);
        InsertByTime(node);
    }

    private void InsertByTime(LinkedListNode<Entry> node)
    {
        var previous = ordered.Last;
        // Only a backward observation requires scanning. Equal timestamps keep their arrival order.
        while (previous != null && previous.Value.At > node.Value.At)
            previous = previous.Previous;
        if (previous == null) ordered.AddFirst(node);
        else ordered.AddAfter(previous, node);
    }

    private void Remove(LinkedListNode<Entry> node)
    {
        entries.Remove(node.Value.Entity);
        ordered.Remove(node);
        spare.Push(node);
    }

    public void Clear()
    {
        while (ordered.First is { } node) Remove(node);
    }

    public void Forget(uint entity)
    {
        if (entries.TryGetValue(entity, out var node)) Remove(node);
    }

    public bool WasOwned(uint entity, uint owner, long now)
    {
        if (!entries.TryGetValue(entity, out var node)) return false;
        var entry = node.Value;
        if (now < entry.At || now - entry.At > Lifetime)
        {
            Remove(node);
            return false;
        }
        return owner != 0 && entry.Owner == owner;
    }
}
