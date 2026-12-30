using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

/// <summary>
/// Merges repeated hits. Hits of the same skill that arrive within the merge time are held back and shown as one text
/// with the total, for example "18,210 Overpower (5 hits)". A merge time of zero shows every hit on its own.
/// </summary>
internal sealed class Aggregator
{
    private const float AutomaticIdleSeconds = 2f;
    private const float AutomaticMaxSeconds = 5f;

    private sealed class Batch
    {
        public CombatEvent? First;
        public int Seen;
        public required float Window { get; init; }
        public uint Amount;
        public uint Overheal;
        public uint ShieldAmount;
        public int Hits;
        public int Crits;
        public bool MixedActors;
        public bool HasOutgoingHeal;
        public bool MixedSources;
        public bool MixedTargets;
        public bool MixedActions;
        public bool MixedExecutions;
        public bool AllPureShield = true;
        public float Age;
        public float IdleAge;
    }

    private readonly record struct BatchKey(EventCategory Category, string Label, string FilterName, long Execution, bool IsTick, bool AutoAttack, bool LabelIsSkill, uint AutoAttackIcon, bool CombinedHealing);
    private readonly Dictionary<BatchKey, Batch> batches = new();
    private readonly List<(BatchKey Key, Batch Batch)> expired = new();

    internal int PendingCount => batches.Count;

    // The automatic heal path only waits for an observed multi-impact execution.
    // Directional counts keep a single self hit independent of party hits unless
    // the caller explicitly requests cross-direction CombinedHealing.
    internal static bool HasMultipleDirectHealImpacts(CombatEvent e)
        => !e.IsTick && e.ExecutionId != 0 && e.ExpectedHits > 1
            && e.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal);

    internal static float HealWindow(CombatEvent e, float throttle, float healWindow, bool mergeHeals, bool automatic)
    {
        if (!mergeHeals || e.Category is not (EventCategory.IncomingHeal or EventCategory.OutgoingHeal)) return throttle;
        // In automatic mode direct heals without a multi-impact execution do not
        // enter a speculative timed batch. An explicit event throttle still applies.
        // HoTs and manually selected time-based merging keep their configured window.
        return automatic && !e.IsTick ? throttle : MathF.Max(throttle, healWindow);
    }

    public void Clear()
    {
        batches.Clear();
        expired.Clear();
    }

    public void Add(CombatEvent combatEvent, float window, List<CombatEvent> output, bool automatic = false, bool visible = true, bool combinedHealing = false)
    {
        combinedHealing = combinedHealing && automatic && combatEvent.ExecutionId != 0
            && combatEvent.CombinedHealHits > 1 && !combatEvent.IsTick
            && combatEvent.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal);
        var execution = automatic ? combatEvent.ExecutionId : 0;
        var expected = combinedHealing ? combatEvent.CombinedHealHits : combatEvent.ExpectedHits;
        // A hidden impact contributes only to completion of a known automatic execution.
        // It must never enter a manual aggregate or contribute any visible amount or metadata.
        if (!visible && execution == 0) return;
        if (execution != 0) window = expected > 1 ? AutomaticIdleSeconds : 0f;
        if (window <= 0)
        {
            if (visible) output.Add(combatEvent);
            return;
        }

        var key = new BatchKey(combinedHealing ? EventCategory.OutgoingHeal : combatEvent.Category, combatEvent.Label, combatEvent.Name ?? combatEvent.Label,
            execution, combatEvent.IsTick, combatEvent.IsAutoAttack, combatEvent.LabelIsSkill,
            // Do not merge a player and pet auto-attack into a single misleading icon.
            combatEvent.Category == EventCategory.OutgoingDamage && combatEvent.IsAutoAttack ? combatEvent.IconId : 0u, combinedHealing);
        Batch batch;
        {
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(batches, key, out _);
            batch = slot ??= new Batch { Window = window };
        }

        batch.Seen++;
        // Staggered impacts renew the idle window, but never extend the absolute lifetime.
        if (execution != 0) batch.IdleAge = 0f;
        if (visible)
        {
            var first = batch.First ??= combatEvent;
            batch.HasOutgoingHeal |= combatEvent.Category == EventCategory.OutgoingHeal;
            if (combatEvent.Actor != first.Actor)
                batch.MixedActors = true;

            batch.MixedSources |= combatEvent.SourceId != first.SourceId;
            batch.MixedTargets |= combatEvent.TargetId != first.TargetId;
            batch.MixedActions |= combatEvent.ActionId != first.ActionId;
            batch.MixedExecutions |= combatEvent.ExecutionId != first.ExecutionId;
            batch.AllPureShield &= combatEvent.PureShield;
            batch.Amount += combatEvent.Amount;
            batch.Overheal += combatEvent.Overheal;
            batch.ShieldAmount += combatEvent.ShieldAmount;
            batch.Hits++;
            if (combatEvent.IsCrit)
                batch.Crits++;
        }

        if (execution != 0 && batch.Seen >= expected)
        {
            batches.Remove(key);
            if (batch.First != null) output.Add(Merge(batch));
        }
    }

    public void Tick(float deltaSeconds, List<CombatEvent> output)
    {
        expired.Clear();
        foreach (var (key, batch) in batches)
        {
            batch.Age += deltaSeconds;
            batch.IdleAge += deltaSeconds;
            var timedOut = key.Execution != 0
                ? batch.IdleAge >= batch.Window || batch.Age >= AutomaticMaxSeconds
                : batch.Age >= batch.Window;
            if (timedOut)
            {
                expired.Add((key, batch));
            }
        }

        foreach (var (key, batch) in expired)
        {
            batches.Remove(key);
            if (batch.First != null) output.Add(Merge(batch));
        }
        expired.Clear();
    }

    private static CombatEvent Merge(Batch batch)
    {
        var first = batch.First!;
        if (batch.Hits == 1)
        {
            return first;
        }

        var modifier = batch.Crits == batch.Hits ? first.Modifier : batch.Crits > 0 ? Modifier.Crit : null;
        return new CombatEvent
        {
            Category = batch.HasOutgoingHeal ? EventCategory.OutgoingHeal : first.Category,
            Label = first.Label,
            LabelIsSkill = first.LabelIsSkill,
            IsAutoAttack = first.IsAutoAttack,
            Name = first.Name,
            Actor = batch.MixedActors || (batch.HasOutgoingHeal && batch.MixedTargets) ? string.Empty : first.Actor,
            ActorRole = batch.MixedActors || (batch.HasOutgoingHeal && batch.MixedTargets) ? Role.None : first.ActorRole,
            Amount = batch.Amount,
            Overheal = batch.Overheal,
            ShieldAmount = batch.ShieldAmount,
            PureShield = batch.AllPureShield,
            SourceId = batch.MixedSources ? 0u : first.SourceId,
            TargetId = batch.MixedTargets ? 0u : first.TargetId,
            ActionId = batch.MixedActions ? 0u : first.ActionId,
            ExecutionId = batch.MixedExecutions ? 0 : first.ExecutionId,
            IconId = first.IconId,
            IconIsStatus = first.IconIsStatus,
            PeriodicIcons = first.PeriodicIcons,
            Modifier = modifier,
            Hits = batch.Hits,
            Crits = batch.Crits,
            IsTick = first.IsTick,
        };
    }
}
