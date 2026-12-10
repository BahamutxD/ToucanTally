using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

internal sealed class CastMemory
{
    private readonly record struct Entry(long Id, uint Source, uint Target, uint Action, uint Amount, bool Heal, int Count, long At, bool FromPlayer, bool RecoveryBlocked, int CombinedHealHits);
    private readonly List<Entry> entries = new();
    private long next;
    private long? recoveryBlockedUntil;
    private readonly Func<long> clock;
    internal Action<CorrelationStep>? Capture { get; set; }

    public CastMemory() : this(static () => Environment.TickCount64) { }

    internal CastMemory(Func<long> clock) => this.clock = clock;
    private void Prune(long now)
    {
        // Entries are appended in timestamp order; only the expired prefix needs inspection.
        var count = 0;
        while (count < entries.Count && now - entries[count].At > 5000) count++;
        if (count != 0) entries.RemoveRange(0, count);
    }
    public long NextId() => ++next;
    public void Clear()
    {
        entries.Clear();
        recoveryBlockedUntil = null;
        // Keep execution IDs monotonic for already queued overlay events.
    }
    public void Remember(long id, uint source, uint target, uint action, uint amount, bool heal, int count, bool fromPlayer = false, int combinedHealHits = 0)
    {
        var now = clock();
        Prune(now);
        // Only a positively identified owned healing execution can carry a combined count.
        if (!heal || !fromPlayer || combinedHealHits <= count || count < 1) combinedHealHits = 0;
        entries.Add(new Entry(id, source, target, action, amount, heal, count, now, fromPlayer, false, combinedHealHits));
        if (entries.Count > 2048)
        {
            // An evicted candidate might have made a missing-source match ambiguous.
            // Disable inference until it would have expired naturally.
            recoveryBlockedUntil = entries[0].At + 5000;
            entries.RemoveAt(0);
        }
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.CastRemember, AtMs = now, Id = id, Source = source,
            Target = target, Action = action, Amount = amount, Heal = heal, Count = count, FromPlayer = fromPlayer, CombinedHealHits = combinedHealHits,
        });
    }
    /// <summary>Recover a missing source only from one unambiguous named impact.
    /// Include competing foreign impacts in the cache. Ambiguous candidates remain available for exact matches,
    /// but must never become eligible for inference just because another candidate has been consumed.</summary>
    public (long Id, int Count, uint Source, bool FromPlayer) TakeMissingSource(uint target, uint action, uint amount, bool heal)
        => TakeMissingSource(target, action, amount, heal, out _);

    public (long Id, int Count, uint Source, bool FromPlayer) TakeMissingSource(uint target, uint action, uint amount, bool heal, out int combinedHealHits)
    {
        var now = clock();
        var result = RecoverCore(target, action, amount, heal, now, out combinedHealHits);
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.CastRecover, AtMs = now, Target = target, Action = action,
            Amount = amount, Heal = heal, Result = new CorrelationResult
            { Found = result.Id != 0, Id = result.Id, Count = result.Count, Source = result.Source, FromPlayer = result.FromPlayer, CombinedHealHits = combinedHealHits },
        });
        return result;
    }

    private (long Id, int Count, uint Source, bool FromPlayer) RecoverCore(uint target, uint action, uint amount, bool heal, long now, out int combinedHealHits)
    {
        combinedHealHits = 0;
        Prune(now);
        if (target == 0 || action == 0 || amount == 0 || (recoveryBlockedUntil.HasValue && now <= recoveryBlockedUntil.Value))
            return default;
        var index = -1;
        var ambiguous = false;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Target != target || entry.Action != action || entry.Amount != amount || entry.Heal != heal) continue;
            if (index >= 0)
            {
                ambiguous = true;
                entries[i] = entry with { RecoveryBlocked = true };
            }
            else index = i;
        }
        if (index < 0) return default;
        var match = entries[index];
        if (ambiguous)
        {
            entries[index] = match with { RecoveryBlocked = true };
            return default;
        }
        if (match.RecoveryBlocked || match.Source == 0) return default;
        entries.RemoveAt(index);
        combinedHealHits = match.CombinedHealHits;
        return (match.Id, match.Count, match.Source, match.FromPlayer);
    }

    /// <summary>Some named damage text reports its recipient as the source. Never reinterpret an exact self-source
    /// packet match; otherwise require the same unique packet evidence as missing-source recovery.</summary>
    public (long Id, int Count, uint Source, bool FromPlayer) TakeIndirectDamage(uint target, uint action, uint amount)
    {
        if (target == 0 || action == 0 || amount == 0) return default;
        var direct = Take(target, target, action, amount, false);
        if (direct.Id != 0) return (direct.Id, direct.Count, target, false);
        return TakeMissingSource(target, action, amount, false);
    }

    public (long Id, int Count) Take(uint source, uint target, uint action, uint amount, bool heal)
        => Take(source, target, action, amount, heal, out _);

    public (long Id, int Count) Take(uint source, uint target, uint action, uint amount, bool heal, out int combinedHealHits)
    {
        var now = clock();
        var result = TakeCore(source, target, action, amount, heal, now, out combinedHealHits);
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.CastTake, AtMs = now, Source = source, Target = target,
            Action = action, Amount = amount, Heal = heal,
            Result = new CorrelationResult { Found = result.Id != 0, Id = result.Id, Count = result.Count, CombinedHealHits = combinedHealHits },
        });
        return result;
    }

    private (long Id, int Count) TakeCore(uint source, uint target, uint action, uint amount, bool heal, long now, out int combinedHealHits)
    {
        combinedHealHits = 0;
        Prune(now);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Source != source || entry.Target != target || entry.Action != action ||
                entry.Amount != amount || entry.Heal != heal) continue;
            entries.RemoveAt(i);
            combinedHealHits = entry.CombinedHealHits;
            return (entry.Id, entry.Count);
        }
        return default;
    }
}
