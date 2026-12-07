using System;

namespace ToucanTally.Events;

/// <summary>Packet-local recipient set backed by caller-provided storage. Not a general combat deduplicator.</summary>
internal static class PacketTargets
{
    public static bool TryRecord(Span<uint> targets, ref int count, uint target)
    {
        if (target == 0 || count >= targets.Length) return false;
        for (var i = 0; i < count; i++)
            if (targets[i] == target) return false;
        targets[count++] = target;
        return true;
    }
}
