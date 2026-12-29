using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Short-lived applying-action evidence, consumed by a local status gain. Keep the
/// selected action until the corresponding fade; never recycle it for a later unrelated gain.
/// This memory affects notification icons only, not combat attribution.</summary>
internal sealed class StatusNotificationMemory
{
    private const long PendingMs = 10_000;
    private const int Capacity = 4096;
    private readonly Dictionary<uint, (uint Action, uint Source, long At)> pending = new();
    private readonly Dictionary<uint, (uint Action, uint Source)> active = new();

    public void Remember(uint status, uint action, uint source, long now)
    {
        if (status == 0 || action == 0) return;
        if (pending.Count >= Capacity && !pending.ContainsKey(status)) pending.Clear();
        pending[status] = (action, source, now);
    }

    public uint Gain(uint status, uint directAction, uint source, long now)
    {
        if (pending.Remove(status, out var entry) &&
            now >= entry.At && now - entry.At <= PendingMs &&
            (source == 0 || entry.Source == 0 || source == entry.Source))
        {
            if (directAction == 0) directAction = entry.Action;
            if (directAction == entry.Action && source == 0) source = entry.Source;
        }

        // A refresh without new evidence should not erase a known applying action.
        if (active.Remove(status, out var previous) && directAction == 0 &&
            (source == 0 || previous.Source == 0 || source == previous.Source))
        {
            directAction = previous.Action;
            if (source == 0) source = previous.Source;
        }
        if (directAction != 0)
        {
            if (active.Count >= Capacity) active.Clear();
            active[status] = (directAction, source);
        }
        return directAction;
    }

    public uint Fade(uint status) => active.Remove(status, out var action) ? action.Action : 0u;

    public void Clear()
    {
        pending.Clear();
        active.Clear();
    }
}
