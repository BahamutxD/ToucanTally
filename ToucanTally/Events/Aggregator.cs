using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ToucanTally.Events;

/// <summary>
/// Merges repeated hits. Hits of the same skill that arrive within the merge time are held back and shown as one text
/// with the total, for example "18,210 Overpower (5 hits)". A merge time of zero shows every hit on its own.
/// </summary>
internal sealed class Aggregator
{
    private sealed class Batch
    {
        public required CombatEvent First { get; init; }
        public required float Window { get; init; }
        public uint Amount;
        public uint Overheal;
        public uint ShieldAmount;
        public int Hits;
        public int Crits;
        public bool MixedActors;
        public bool MixedSources;
        public bool MixedTargets;
        public bool MixedActions;
        public bool MixedExecutions;
        public bool AllPureShield = true;
        public float Age;
    }

    private readonly Dictionary<(EventCategory, string, long), Batch> batches = new();
    private readonly List<((EventCategory, string, long) Key, Batch Batch)> expired = new();

    public void Clear()
    {
        batches.Clear();
        expired.Clear();
    }

    public void Add(CombatEvent combatEvent, float window, List<CombatEvent> output, bool automatic = false)
    {
        var execution = automatic ? combatEvent.ExecutionId : 0;
        if (execution != 0) window = combatEvent.ExpectedHits > 1 ? 2f : 0f;
        if (window <= 0)
        {
            output.Add(combatEvent);
            return;
        }

        var key = (combatEvent.Category, combatEvent.Label, execution);
        Batch batch;
        {
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(batches, key, out _);
            batch = slot ??= new Batch { First = combatEvent, Window = window };
        }

        if (batch.Hits > 0 && combatEvent.Actor != batch.First.Actor)
        {
            batch.MixedActors = true;
        }

        batch.MixedSources |= combatEvent.SourceId != batch.First.SourceId;
        batch.MixedTargets |= combatEvent.TargetId != batch.First.TargetId;
        batch.MixedActions |= combatEvent.ActionId != batch.First.ActionId;
        batch.MixedExecutions |= combatEvent.ExecutionId != batch.First.ExecutionId;
        batch.AllPureShield &= combatEvent.PureShield;
        batch.Amount += combatEvent.Amount;
        batch.Overheal += combatEvent.Overheal;
        batch.ShieldAmount += combatEvent.ShieldAmount;
        batch.Hits++;
        if (combatEvent.IsCrit)
        {
            batch.Crits++;
        }
        if (execution != 0 && batch.Hits >= combatEvent.ExpectedHits)
        {
            batches.Remove(key);
            output.Add(Merge(batch));
        }
    }

    public void Tick(float deltaSeconds, List<CombatEvent> output)
    {
        expired.Clear();
        foreach (var (key, batch) in batches)
        {
            batch.Age += deltaSeconds;
            if (batch.Age >= batch.Window)
            {
                expired.Add((key, batch));
            }
        }

        foreach (var (key, batch) in expired)
        {
            batches.Remove(key);
            output.Add(Merge(batch));
        }
        expired.Clear();
    }

    private static CombatEvent Merge(Batch batch)
    {
        var first = batch.First;
        if (batch.Hits == 1)
        {
            return first;
        }

        var modifier = batch.Crits == batch.Hits ? first.Modifier : batch.Crits > 0 ? Modifier.Crit : null;
        return new CombatEvent
        {
            Category = first.Category,
            Label = first.Label,
            LabelIsSkill = first.LabelIsSkill,
            IsAutoAttack = first.IsAutoAttack,
            Name = first.Name,
            Actor = batch.MixedActors ? string.Empty : first.Actor,
            ActorRole = batch.MixedActors ? Role.None : first.ActorRole,
            Amount = batch.Amount,
            Overheal = batch.Overheal,
            ShieldAmount = batch.ShieldAmount,
            PureShield = batch.AllPureShield,
            SourceId = batch.MixedSources ? 0u : first.SourceId,
            TargetId = batch.MixedTargets ? 0u : first.TargetId,
            ActionId = batch.MixedActions ? 0u : first.ActionId,
            ExecutionId = batch.MixedExecutions ? 0 : first.ExecutionId,
            IconId = first.IconId,
            PeriodicIcons = first.PeriodicIcons,
            Modifier = modifier,
            Hits = batch.Hits,
            Crits = batch.Crits,
            IsTick = first.IsTick,
        };
    }
}
