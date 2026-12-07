using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>What the server's action result said about a heal.</summary>
internal readonly record struct HealRecall(uint Action, uint Overheal, bool FromPlayer);

/// <summary>
/// The game's flying text only says how big a heal was, not how much of it was wasted (overheal), and for some heals
/// (delayed heals such as ground effects) it does not even say which action it was. The server's action result
/// arrives a moment earlier, while the target's HP is still the old value. The overheal and the action are worked
/// out then, stored here, and picked up again when the flying text for the same heal comes in.
/// </summary>
internal sealed class HealMemory
{
    private const int MaxEntries = 64;
    private const long MaxAgeMs = 3000;

    private sealed class Entry
    {
        public uint Source;
        public uint Target;
        public uint Action;
        public uint Amount;
        public uint Overheal;
        public bool FromPlayer;
        public long At;
    }

    private readonly List<Entry> entries = new();
    private readonly Func<long> clock;
    internal Action<CorrelationStep>? Capture { get; set; }

    public HealMemory() : this(static () => Environment.TickCount64) { }

    internal HealMemory(Func<long> clock) => this.clock = clock;

    private void Expire(long now)
    {
        var count = 0;
        while (count < entries.Count && now - entries[count].At > MaxAgeMs)
            count++;
        if (count != 0)
            entries.RemoveRange(0, count);
    }

    public void Clear() => entries.Clear();

    private static bool Matches(Entry entry, uint sourceId, uint targetId, uint amount, bool exactSource = false)
        => entry.Target == targetId && entry.Amount == amount &&
            (entry.Source == sourceId || (!exactSource && (sourceId == 0 || sourceId == targetId)));

    public void Remember(uint sourceId, uint targetId, uint actionId, uint amount, uint overheal, bool fromPlayer)
    {
        var now = clock();
        Expire(now);
        entries.Add(new Entry { Source = sourceId, Target = targetId, Action = actionId, Amount = amount, Overheal = overheal, FromPlayer = fromPlayer, At = now });
        while (entries.Count > MaxEntries)
        {
            entries.RemoveAt(0);
        }
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.HealRemember, AtMs = now, Source = sourceId, Target = targetId,
            Action = actionId, Amount = amount, Overheal = overheal, FromPlayer = fromPlayer,
        });
    }

    /// <summary>
    /// Finds the remembered heal for this flying text and removes it. An action of 0 means the flying text did not
    /// say which action it was, so only an unambiguous candidate is accepted.
    /// </summary>
    public bool HasMatch(uint sourceId, uint targetId, uint amount)
    {
        var now = clock();
        Expire(now);
        var found = false;
        for (var i = 0; i < entries.Count; i++)
            if (Matches(entries[i], sourceId, targetId, amount))
            {
                found = true;
                break;
            }
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.HealHasMatch, AtMs = now, Source = sourceId, Target = targetId,
            Amount = amount, Result = new CorrelationResult { Found = found },
        });
        return found;
    }

    public bool TryTake(uint sourceId, uint targetId, uint actionId, uint amount, out HealRecall recall, bool exactSource = false)
    {
        var now = clock();
        var found = TakeCore(sourceId, targetId, actionId, amount, exactSource, now, out recall);
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.HealTake, AtMs = now, Source = sourceId, Target = targetId,
            Action = actionId, Amount = amount, ExactSource = exactSource,
            Result = new CorrelationResult
            { Found = found, Action = recall.Action, Overheal = recall.Overheal, FromPlayer = recall.FromPlayer },
        });
        return found;
    }

    private bool TakeCore(uint sourceId, uint targetId, uint actionId, uint amount, bool exactSource, long now, out HealRecall recall)
    {
        Expire(now);

        var index = -1;
        if (actionId != 0)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Action == actionId && Matches(entries[i], sourceId, targetId, amount, exactSource))
                {
                    index = i;
                    break;
                }
            }
        }

        if (index < 0 && actionId == 0)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var candidate = entries[i];
                if (!Matches(candidate, sourceId, targetId, amount, exactSource)) continue;
                if (index >= 0)
                {
                    recall = default;
                    return false;
                }
                index = i;
            }
        }

        if (index < 0)
        {
            recall = default;
            return false;
        }

        var entry = entries[index];
        entries.RemoveAt(index);
        recall = new HealRecall(entry.Action, entry.Overheal, entry.FromPlayer);
        return true;
    }
}
