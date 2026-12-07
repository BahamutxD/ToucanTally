using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

internal enum TickKind
{
    Dot,
    Hot,
}

/// <summary>
/// The flying text of a damage or heal over time tick only says how big it was. The server's own tick message,
/// which arrives a moment before it, also says who caused it. Those messages are remembered here (target, amount,
/// source) so that when the flying text comes in, the source can be looked up and ticks of other players are not
/// mistaken for your own.
/// </summary>
internal sealed class TickMemory
{
    private const int MaxEntries = 128;
    private const long MaxAgeMs = 3000;

    private sealed class Entry
    {
        public TickKind Kind;
        public uint Target;
        public uint Amount;
        public uint Source;
        public uint Status;
        public long At;
        public uint? MissingHp;
        public PeriodicOwner? NamedOwner;
        public PeriodicOwner? SourceOwner;
        public (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? Share;
    }

    private readonly List<Entry> entries = new();
    private readonly Func<long> clock;
    internal Action<CorrelationStep>? Capture { get; set; }

    public TickMemory() : this(static () => Environment.TickCount64) { }

    internal TickMemory(Func<long> clock) => this.clock = clock;

    private void Expire(long now)
    {
        // Entries are appended in timestamp order; only the expired prefix needs inspection.
        var count = 0;
        while (count < entries.Count && now - entries[count].At > MaxAgeMs)
            count++;
        if (count != 0)
            entries.RemoveRange(0, count);
    }

    private int FindMatch(TickKind kind, uint targetId, uint amount)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Kind == kind && entry.Target == targetId && entry.Amount == amount)
                return i;
        }
        return -1;
    }

    public void Remember(TickKind kind, uint targetId, uint amount, uint sourceId, uint statusId = 0, (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share = null, uint? missingHp = null, PeriodicOwner? namedOwner = null, PeriodicOwner? sourceOwner = null)
    {
        var now = clock();
        Expire(now);
        entries.Add(new Entry { Kind = kind, Target = targetId, Amount = amount, Source = sourceId, Status = statusId, At = now, Share = share, MissingHp = missingHp, NamedOwner = namedOwner, SourceOwner = sourceOwner });
        while (entries.Count > MaxEntries)
        {
            entries.RemoveAt(0);
        }
        if (Capture is { } capture)
            capture(new CorrelationStep
            {
                Operation = CorrelationOperation.TickRemember, AtMs = now, Kind = kind, Target = targetId,
                Amount = amount, Source = sourceId, Status = statusId, Share = CorrelationShare.From(share),
                MissingHp = missingHp, NamedOwner = namedOwner, SourceOwner = sourceOwner,
            });
    }

    /// <summary>
    /// Finds the source of the tick with this target and amount and removes it. Oldest first, so two ticks of the
    /// same size on one target are matched in the order they arrived. False when no tick message was seen for it.
    /// </summary>
    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId)
    {
        return TryTake(kind, targetId, amount, out sourceId, out _);
    }

    /// <summary>
    /// Same, and also the status that ticked when the message names it (0 when it does not; ground effects and some
    /// heal over time effects name it, ordinary damage over time effects do not).
    /// </summary>
    public bool HasMatch(TickKind kind, uint targetId, uint amount)
    {
        var now = clock();
        Expire(now);
        var found = FindMatch(kind, targetId, amount) >= 0;
        Capture?.Invoke(new CorrelationStep
        {
            Operation = CorrelationOperation.TickHasMatch, AtMs = now, Kind = kind, Target = targetId,
            Amount = amount, Result = new CorrelationResult { Found = found },
        });
        return found;
    }

    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId, out uint statusId)
        => TryTake(kind, targetId, amount, out sourceId, out statusId, out _);

    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId, out uint statusId, out (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share)
        => TryTake(kind, targetId, amount, out sourceId, out statusId, out share, out _);

    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId, out uint statusId, out (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share, out uint? missingHp)
        => TryTake(kind, targetId, amount, out sourceId, out statusId, out share, out missingHp, out _);

    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId, out uint statusId, out (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share, out uint? missingHp, out PeriodicOwner? namedOwner)
        => TryTake(kind, targetId, amount, out sourceId, out statusId, out share, out missingHp, out namedOwner, out _);

    public bool TryTake(TickKind kind, uint targetId, uint amount, out uint sourceId, out uint statusId, out (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share, out uint? missingHp, out PeriodicOwner? namedOwner, out PeriodicOwner? sourceOwner)
    {
        var now = clock();
        var found = TakeCore(kind, targetId, amount, now, out sourceId, out statusId, out share,
            out missingHp, out namedOwner, out sourceOwner);
        if (Capture is { } capture)
            capture(new CorrelationStep
            {
                Operation = CorrelationOperation.TickTake, AtMs = now, Kind = kind, Target = targetId, Amount = amount,
                Result = new CorrelationResult
                {
                    Found = found, Source = sourceId, Status = statusId, Share = CorrelationShare.From(share),
                    MissingHp = missingHp, NamedOwner = namedOwner, SourceOwner = sourceOwner,
                },
            });
        return found;
    }

    private bool TakeCore(TickKind kind, uint targetId, uint amount, long now, out uint sourceId, out uint statusId,
        out (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share, out uint? missingHp,
        out PeriodicOwner? namedOwner, out PeriodicOwner? sourceOwner)
    {
        sourceOwner = null;
        namedOwner = null;
        missingHp = null;
        share = null;
        Expire(now);
        var index = FindMatch(kind, targetId, amount);
        if (index < 0)
        {
            sourceId = 0;
            statusId = 0;
            return false;
        }

        sourceId = entries[index].Source;
        statusId = entries[index].Status;
        share = entries[index].Share;
        missingHp = entries[index].MissingHp;
        namedOwner = entries[index].NamedOwner;
        sourceOwner = entries[index].SourceOwner;
        entries.RemoveAt(index);
        return true;
    }

    public void Clear()
    {
        entries.Clear();
        Array.Clear(raw);
        rawNext = 0;
    }

    // ---- Diagnostics: the last network messages, so a tick whose message layout is not known yet can be found.

    private struct Raw
    {
        public long At;
        public uint Category;
        public uint Entity;
        public uint A1, A2, A3, A4, A5, A6, A7, A8;
    }

    private const int RawCapacity = 256;
    private readonly Raw[] raw = new Raw[RawCapacity];
    private int rawNext;

    /// <summary>Remembers one actor control message (any category) for a moment.</summary>
    public void RecordRaw(uint category, uint entity, uint a1, uint a2, uint a3, uint a4, uint a5, uint a6, uint a7, uint a8)
    {
        raw[rawNext] = new Raw { At = Environment.TickCount64, Category = category, Entity = entity, A1 = a1, A2 = a2, A3 = a3, A4 = a4, A5 = a5, A6 = a6, A7 = a7, A8 = a8 };
        rawNext = (rawNext + 1) % RawCapacity;
    }

    /// <summary>
    /// The recent messages (last ~1.5 s) that have this amount in one of their values, as text for the debug log.
    /// Used when a tick shows up in the flying text and no known tick message matched it.
    /// </summary>
    public string FindRaw(uint amount)
    {
        var now = Environment.TickCount64;
        var found = new List<string>();
        for (var i = 0; i < RawCapacity; i++)
        {
            var r = raw[i];
            if (r.At == 0 || now - r.At > 1500)
            {
                continue;
            }

            if (r.A1 == amount || r.A2 == amount || r.A3 == amount || r.A4 == amount || r.A5 == amount || r.A6 == amount || r.A7 == amount || r.A8 == amount)
            {
                found.Add($"category={r.Category} (0x{r.Category:X}) entity={r.Entity:X} args=[{r.A1}, {r.A2}, {r.A3}, {r.A4}, {r.A5}, {r.A6}, {r.A7}, {r.A8}]");
            }
        }

        return found.Count == 0 ? "none" : string.Join(" | ", found);
    }
}
