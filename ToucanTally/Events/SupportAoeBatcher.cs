using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Presentation only: group visible owned barriers by cast and named grouped HoTs by bounded recipient wave.</summary>
internal sealed class SupportAoeBatcher
{
    internal const long ShieldWindowMs = 1800;
    internal const long HotWindowMs = 1000;
    private const int MaxBatches = 256;
    private const int MaxRecipients = 128;

    private readonly record struct Key(EventCategory Category, uint Source, uint Skill, long Execution, bool PureShield);
    private sealed class Batch
    {
        internal readonly List<CombatEvent> Events = new();
        internal readonly HashSet<uint> Targets = new();
        internal long FirstAt;
        internal long Deadline;
        internal ulong Amount, Overheal, Shield;
    }

    private readonly Dictionary<Key, Batch> pending = new();
    private readonly List<Key> expired = new();
    internal int PendingCount => pending.Count;

    internal void Clear() { pending.Clear(); expired.Clear(); }

    // Only the explicit presentation identity is trusted; a generic label,
    // a foreign heal on self or an uncorrelated gauge gain cannot join an owned wave.
    internal static bool Eligible(CombatEvent e)
        => e.SupportMergeSource != 0 && e.TargetId != 0 && e.Amount > 0
            && ((e.Category is EventCategory.IncomingShield or EventCategory.OutgoingShield
                    && e.ExecutionId != 0 && e.ActionId != 0 && !e.IsTick)
                || (e.Category is EventCategory.IncomingHeal or EventCategory.OutgoingHeal
                    && e.IsTick && e.SupportMergeStatus != 0));

    internal bool Add(CombatEvent e, long now, bool includeSelf, List<CombatEvent> output)
    {
        if (!Eligible(e)) return false;
        var shield = e.Category is EventCategory.IncomingShield or EventCategory.OutgoingShield;
        var category = includeSelf ? (shield ? EventCategory.OutgoingShield : EventCategory.OutgoingHeal) : e.Category;
        var key = new Key(category, e.SupportMergeSource, shield ? e.ActionId : e.SupportMergeStatus,
            shield ? e.ExecutionId : 0L, shield && e.PureShield);
        var at = e.SupportObservedAt > 0 ? e.SupportObservedAt : now;
        var duration = shield ? ShieldWindowMs : HotWindowMs;
        if (pending.TryGetValue(key, out var batch))
        {
            // Fixed deadline (not renewed by later recipients). A repeated
            // recipient is a new wave, never counted twice in the same AoE line.
            // Also preserve uint bounds instead of wrapping a summed amount.
            if (now >= batch.Deadline || at < batch.FirstAt || at - batch.FirstAt >= duration
                || batch.Targets.Contains(e.TargetId) || batch.Targets.Count >= MaxRecipients
                || batch.Amount + e.Amount > uint.MaxValue || batch.Overheal + e.Overheal > uint.MaxValue
                || batch.Shield + e.ShieldAmount > uint.MaxValue)
            {
                Flush(key, batch, output);
                batch = null;
            }
        }
        if (batch == null)
        {
            if (pending.Count >= MaxBatches)
            {
                // Capacity is rare; preserve visible amounts by flushing rather than evicting.
                foreach (var item in pending) { expired.Add(item.Key); break; }
                var oldest = expired[0];
                expired.Clear();
                Flush(oldest, pending[oldest], output);
            }
            batch = new Batch { FirstAt = at, Deadline = now + duration };
            pending.Add(key, batch);
        }
        batch.Events.Add(e);
        batch.Targets.Add(e.TargetId);
        batch.Amount += e.Amount;
        batch.Overheal += e.Overheal;
        batch.Shield += e.ShieldAmount;
        return true;
    }

    internal void Tick(long now, List<CombatEvent> output)
    {
        expired.Clear();
        foreach (var item in pending)
            if (now >= item.Value.Deadline) expired.Add(item.Key);
        foreach (var key in expired) Flush(key, pending[key], output);
        expired.Clear();
    }

    private void Flush(Key key, Batch batch, List<CombatEvent> output)
    {
        pending.Remove(key);
        var first = batch.Events[0];
        if (batch.Events.Count == 1) { output.Add(first); return; }
        var shield = first.Category is EventCategory.IncomingShield or EventCategory.OutgoingShield;
        var outgoing = false;
        var estimated = false;
        var source = first.SourceId;
        var action = first.ActionId;
        var icon = first.IconId;
        var crits = 0;
        var hits = 0;
        foreach (var e in batch.Events)
        {
            outgoing |= e.Category is EventCategory.OutgoingHeal or EventCategory.OutgoingShield;
            estimated |= e.Label.StartsWith("~", StringComparison.Ordinal);
            if (e.SourceId != source) source = 0;
            if (e.ActionId != action) action = 0;
            if (icon == 0) icon = e.IconId;
            hits += e.Hits;
            crits += e.Hits == 1 ? (e.IsCrit ? 1 : 0) : e.Crits;
        }
        var name = first.Name ?? first.Label.TrimStart('~', ' ');
        // All inferred portions keep an estimate marker; don't manufacture a
        // source ID or a cast ID for periodic events.
        var modifier = !shield && batch.Overheal == batch.Amount ? Modifier.Overheal
            : crits > 0 ? Modifier.Crit : (Modifier?)null;
        output.Add(new CombatEvent
        {
            Category = shield ? (outgoing ? EventCategory.OutgoingShield : EventCategory.IncomingShield)
                : (outgoing ? EventCategory.OutgoingHeal : EventCategory.IncomingHeal),
            Label = (estimated ? (shield ? "~" : "~ ") : "") + name,
            Name = first.Name, LabelIsSkill = first.LabelIsSkill,
            Amount = (uint)batch.Amount, Overheal = (uint)batch.Overheal, ShieldAmount = (uint)batch.Shield,
            PureShield = first.PureShield, SourceId = estimated && !shield ? 0u : source,
            TargetId = 0, ActionId = action, ExecutionId = shield ? first.ExecutionId : 0,
            IconId = icon, Hits = hits, Crits = crits, Modifier = modifier, IsTick = !shield,
        });
    }
}
