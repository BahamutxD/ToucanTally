using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Pair a shield and a heal only with positive, matching packet execution evidence.</summary>
internal static class ShieldPairing
{
    public static bool SameExecution(CombatEvent first, CombatEvent second)
        => first.ExecutionId != 0 && first.ExecutionId == second.ExecutionId
            && first.SourceId != 0 && first.SourceId == second.SourceId
            && first.TargetId != 0 && first.TargetId == second.TargetId
            && first.ActionId != 0 && first.ActionId == second.ActionId;
    // Only observed heal+barrier executions enter the long pairing wait.
    // Shield events already carry positive barrier evidence and the HasHeal marker.
    public static bool CanWait(CombatEvent e, bool expectsBarrier, bool counterpartEnabledInSameArea)
        => counterpartEnabledInSameArea && !e.IsTick && !e.PureShield
            && e.ExecutionId != 0 && e.SourceId != 0 && e.TargetId != 0 && e.ActionId != 0
            && (e.Category is (EventCategory.IncomingShield or EventCategory.OutgoingShield)
                || expectsBarrier && e.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal));

    // Keep the observed shield, not the hidden healing or overheal, in the cast total.
    public static CombatEvent ShieldOnlyContribution(CombatEvent heal) => new()
    {
        Category = heal.Category, Label = heal.Label, Name = heal.Name, LabelIsSkill = heal.LabelIsSkill,
        Actor = heal.Actor, ActorRole = heal.ActorRole, SourceId = heal.SourceId, TargetId = heal.TargetId,
        ActionId = heal.ActionId, ExecutionId = heal.ExecutionId, ExpectedHits = heal.ExpectedHits,
        CombinedHealHits = heal.CombinedHealHits, IconId = heal.IconId, ShieldAmount = heal.ShieldAmount,
    };
}

/// <summary>Presentation-only evidence that a specific action execution applied a barrier to a recipient.
/// Retain after the gauge observation completes, because its heal can arrive later.
/// The game hook writes and the UI routing thread reads; never infer a combat source here.</summary>
internal sealed class ShieldPairingExpectations
{
    private const long RetentionMs = 10_000;
    private const int Capacity = 2048;
    private readonly record struct Key(long Execution, uint Source, uint Target, uint Action);
    private readonly Dictionary<Key, long> seen = new();
    private readonly Queue<Key> order = new();
    private readonly object gate = new();

    public void Observe(long execution, uint source, uint target, uint action, long now)
    {
        if (execution == 0 || source == 0 || target == 0 || action == 0) return;
        var key = new Key(execution, source, target, action);
        lock (gate)
        {
            while (order.Count > 0 && now - seen[order.Peek()] > RetentionMs)
                seen.Remove(order.Dequeue());
            if (seen.ContainsKey(key)) return;
            if (order.Count >= Capacity) seen.Remove(order.Dequeue());
            seen.Add(key, now);
            order.Enqueue(key);
        }
    }

    public bool Contains(CombatEvent e, long now)
    {
        lock (gate)
            return seen.TryGetValue(new Key(e.ExecutionId, e.SourceId, e.TargetId, e.ActionId), out var at)
                && now >= at && now - at <= RetentionMs;
    }

    public void Clear()
    {
        lock (gate)
        {
            seen.Clear();
            order.Clear();
        }
    }
}
