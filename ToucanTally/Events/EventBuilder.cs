using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Gui.FlyText;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using ToucanTally.Hooks;

namespace ToucanTally.Events;

/// <summary>
/// Turns one flying-text call from the game into this plugin's combat event: who, which skill, how much, crit or not.
/// Returns null for things no box shows, such as another player's damage on an enemy.
/// </summary>
internal sealed unsafe class EventBuilder
{
    private readonly Names names;
    public System.Func<BuffIconPreference> BuffIcons { get; set; } = () => BuffIconPreference.Smart;
    internal CastMemory Casts { get; } = new();
    private readonly StatusMemory statuses;
    private readonly HealMemory heals;
    private readonly HpTracker hp;
    private readonly TickMemory ticks;
    private readonly PeriodicCalibration calibration = new();
    private readonly PeriodicCalibration groupedCalibration = new();
    private readonly PeriodicCalibration groupedHotCalibration = new();
     /// <summary>Optional debug output, set by the plugin so ticks that are dropped can be explained in the log.</summary>
    public System.Action<string>? Trace { get; set; }

    /// <summary>
    /// Tells whether <see cref="Trace"/> output is wanted right now. Trace messages are built from interpolated strings
    /// that resolve names and describe memory, so they are only built when this says the log is on.
    /// </summary>
    public System.Func<bool>? TraceEnabled { get; set; }

    private bool Tracing => Trace != null && (TraceEnabled == null || TraceEnabled());

    public void ClearCorrelations()
    {
        Casts.Clear();
        calibration.Clear();
        groupedCalibration.Clear();
        groupedHotCalibration.Clear();
    }

    public EventBuilder(Names names, StatusMemory statuses, HealMemory heals, HpTracker hp, TickMemory ticks)
    {
        this.names = names;
        this.statuses = statuses;
        this.heals = heals;
        this.hp = hp;
        this.ticks = ticks;
    }

    public CombatEvent? FromScreenLog(
        FlyTextKind kind,
        byte option,
        ActionType actionKind,
        uint actionId,
        int value1,
        int value2,
        int value3,
        BattleChara* source,
        BattleChara* target,
        bool groupedDots = false, bool groupedHots = false)
    {
        var sourceRelation = Actors.RelationOf(source);
        var targetRelation = Actors.RelationOf(target);
        var fromPlayer = sourceRelation is Relation.You or Relation.YourPet;
        var onPlayer = targetRelation == Relation.You;
        var dotTick = kind is FlyTextKind.AutoAttackOrDot or FlyTextKind.AutoAttackOrDotDh or FlyTextKind.AutoAttackOrDotCrit or FlyTextKind.AutoAttackOrDotCritDh && option == 0 && actionKind == ActionType.None && source == target && target != null;

        // Damage text that names itself as the source (as ticks do) but is not recognised as a DoT tick, for example
        // because it names an action: it would be dropped without a trace, so say so in the log.
        if (!dotTick && source != null && source == target
            && kind is FlyTextKind.AutoAttackOrDot or FlyTextKind.AutoAttackOrDotDh or FlyTextKind.AutoAttackOrDotCrit or FlyTextKind.AutoAttackOrDotCritDh
                or FlyTextKind.Damage or FlyTextKind.DamageDh or FlyTextKind.DamageCrit or FlyTextKind.DamageCritDh)
        {
            if (Tracing) Trace!($"Damage text on {Name(target)} with itself as the source, not treated as a DoT tick: kind={kind} option={option} actionKind={actionKind} action={names.ActionName(actionKind, actionId)}#{actionId} amount={value1}");
        }

        switch (kind)
        {
            case FlyTextKind.AutoAttackOrDot:
            case FlyTextKind.AutoAttackOrDotDh:
            case FlyTextKind.AutoAttackOrDotCrit:
            case FlyTextKind.AutoAttackOrDotCritDh:
            case FlyTextKind.Damage:
            case FlyTextKind.DamageDh:
            case FlyTextKind.DamageCrit:
            case FlyTextKind.DamageCritDh:
                return Damage(kind, (ScreenLogOption)option, actionKind, actionId, value1, source, target, fromPlayer, onPlayer, dotTick, groupedDots);

            case FlyTextKind.Healing:
            case FlyTextKind.HealingCrit:
                return Heal(kind, actionKind, actionId, value1, source, target, fromPlayer, onPlayer, groupedHots);

            case FlyTextKind.MpRegen:
            case FlyTextKind.NamedMp3:
                return onPlayer ? Resource(EventCategory.MpGain, actionKind, actionId, value1) : null;

            case FlyTextKind.MpDrain:
                return onPlayer ? Resource(EventCategory.MpLoss, actionKind, actionId, value1) : null;

            case FlyTextKind.Miss:
            case FlyTextKind.NamedMiss:
            case FlyTextKind.Dodge:
            case FlyTextKind.NamedDodge:
            case FlyTextKind.Invulnerable:
            case FlyTextKind.Resist:
            case FlyTextKind.FullyResisted:
                return Miss(kind, actionKind, actionId, source, target, fromPlayer, onPlayer);

            case FlyTextKind.Buff:
            case FlyTextKind.BuffFading:
            case FlyTextKind.Debuff:
            case FlyTextKind.DebuffFading:
                return Status(kind, (uint)value1, onPlayer,
                    actionKind is (ActionType.Action or ActionType.PvPAction) ? actionId : 0u,
                    source == null || source == target ? 0u : source->EntityId);

            default:
                return null;
        }
    }

    public CombatEvent OwnCast(uint actionId, EventCategory category)
    {
        return new CombatEvent
        {
            Category = category,
            Label = names.ActionName(ActionType.Action, actionId),
            ActionId = actionId,
            IconId = names.ActionIcon(ActionType.Action, actionId),
        };
    }

    public CombatEvent KillingBlow(string targetName, uint actionId)
    {
        return new CombatEvent
        {
            Category = EventCategory.KillingBlow,
            Label = names.KillingBlow,
            Actor = targetName,
            IconId = names.ActionIcon(ActionType.Action, actionId),
        };
    }

    private CombatEvent? Damage(FlyTextKind kind, ScreenLogOption option, ActionType actionKind, uint actionId, int amount, BattleChara* source, BattleChara* target, bool fromPlayer, bool onPlayer, bool dotTick, bool groupedDots)
    {
        // Nothing was dealt, so there is nothing to show. (It used to leave only the enemy's name on screen.)
        if (amount <= 0)
        {
            return null;
        }

        var modifier = DamageModifier(kind, option);
        var autoAttack = kind is FlyTextKind.AutoAttackOrDot or FlyTextKind.AutoAttackOrDotDh or FlyTextKind.AutoAttackOrDotCrit or FlyTextKind.AutoAttackOrDotCritDh
            && actionKind != ActionType.None && source != target;

        if (dotTick)
        {
            // The flying text of a tick has no source, but the server's tick message, which arrived just before, does.
            // A tick caused by someone else (another player's DoT on the same enemy) is not shown. When no message
            // was seen, it falls back to checking that one of your own DoTs is really on that enemy.
            var enemyId = EntityId(target);
            var foundSource = ticks.TryTake(TickKind.Dot, enemyId, (uint)amount, out var tickSource, out var namedStatus, out var tickShare, out _, out var namedOwner, out var sourceOwner);
            // The grouped native path owns outgoing periodic output. Consume the old
            // correlation, but never emit a second event or train the same sample twice.
            if (GroupedDotWindow.SuppressLegacy(groupedDots, dotTick, onPlayer)) return null;
            // Consume matched delayed damage evidence without emitting a duplicate.
            // Unnamed shares also exclude these statuses via Names.IsPeriodic.
            if (foundSource && PeriodicEvidence.IsDelayedDamage(namedStatus)) return null;
            if (foundSource && namedStatus != 0 && tickSource != 0 && modifier == null)
                calibration.Observe(false, tickSource, enemyId, namedStatus, (uint)amount);
            var estimated = false;
            uint statusId = 0, appliedBy = 0;
            uint[]? combined = null;
            var owner = sourceOwner ?? PeriodicOwnership.ClassifySource(foundSource, tickSource,
                foundSource && tickSource != 0 && IsYours(tickSource));
            // Legacy fallback retains the strict foreign veto.
            if (owner == PeriodicOwner.NotYours)
            {
                if (Tracing) Trace!($"DoT tick {amount} on {Name(target)} ignored: source {tickSource:X} is not yours");
                return null;
            }
            if (foundSource && namedStatus != 0)
            {
                // A named but source-less tick can belong to us only when the status is exclusively ours,
                // using the same conservative rule as named HoTs.
                if (owner == null)
                {
                    var statusOwner = namedOwner ?? NamedStatusOwner(enemyId, namedStatus);
                    if (statusOwner != PeriodicOwner.Yours)
                    {
                        if (Tracing) Trace!($"DoT tick {amount} target={enemyId:X} ignored: named {names.StatusName(namedStatus)}#{namedStatus} without a unique owner (owner={statusOwner}, packetSnapshot={namedOwner.HasValue})");
                        return null;
                    }
                }
                statusId = namedStatus;
            }
            else
            {
                var snapshot = tickShare ?? PeriodicShare(enemyId, false);
                var share = snapshot ?? default;
                if (share.Own == 0)
                {
                    if (Tracing) Trace!($"DoT tick {amount} target={enemyId:X} ignored: no owned periodic status (matched={foundSource}, source={tickSource:X}, owner={owner}, packetSnapshot={tickShare.HasValue}, snapshotAvailable={snapshot.HasValue}, total={share.Total}, remembered={statuses.Describe(enemyId)})");
                    return null;
                }
                // Multiple owned statuses make the skill ambiguous, not the total damage.
                // Keep the full amount when every classified periodic status is ours and
                // the server message confirms an owned source.
                if (share.Own < share.Total || owner != PeriodicOwner.Yours)
                {
                    estimated = true;
                    var rawAmount = amount;
                    amount = (int)(amount * share.Fraction);
                    if (amount <= 0)
                    {
                        if (Tracing) Trace!($"DoT tick {rawAmount} target={enemyId:X} ignored: estimated share rounded to zero (own={share.Own}, total={share.Total}, fraction={share.Fraction:F4})");
                        return null;
                    }
                    modifier = null;
                }
                statusId = share.Status;
                if (statusId == 0 && share.OwnedStatuses is { Length: > 1 })
                    combined = share.OwnedStatuses;
            }

            appliedBy = statuses.DotAction(enemyId, statusId);
            var label = statusId == 0 ? "DoT" : names.StatusName(statusId);
            uint[]? icons = null;
            if (combined != null)
            {
                var labels = new System.Collections.Generic.List<string>();
                var resolved = new System.Collections.Generic.List<uint>();
                foreach (var id in combined)
                {
                    var action = statuses.DotAction(enemyId, id);
                    var name = action != 0 ? names.ActionName(ActionType.Action, action) : names.StatusName(id);
                    if (!string.IsNullOrWhiteSpace(name)) labels.Add(name);
                    var icon = TickIcon(action, id);
                    if (icon != 0 && !resolved.Contains(icon)) resolved.Add(icon);
                }
                if (labels.Count > 0) label = string.Join(" + ", labels);
                icons = resolved.ToArray();
            }
            if (Tracing) Trace!($"DoT tick {amount} target={enemyId:X} shown as {label} estimated={estimated} matched={foundSource} source={tickSource:X} owner={owner} namedStatus={namedStatus}");
            return new CombatEvent
            {
                Category = EventCategory.OutgoingDamage,
                Label = (estimated ? "~ " : "") + label,
                LabelIsSkill = statusId != 0 || combined != null,
                Amount = (uint)amount,
                SourceId = estimated ? 0u : tickSource,
                TargetId = enemyId,
                ActionId = appliedBy,
                IconId = TickIcon(appliedBy, statusId),
                PeriodicIcons = icons,
                Modifier = modifier,
                IsTick = true,
            };
        }

        var sourceId = EntityId(source);
        var targetId = EntityId(target);
        var missingNamedSource = source == null && actionKind == ActionType.Action && actionId != 0;
        // Self-sourced named damage on someone else can be indirect damage, but only a unique packet
        // candidate justifies recovering its caster. A real self-damage packet takes precedence.
        var indirectNamedSource = source != null && source == target && !fromPlayer && !onPlayer
            && actionKind == ActionType.Action && actionId != 0;
        var recovery = (missingNamedSource || indirectNamedSource) && LocalPlayerId() != 0;
        var recovered = recovery
            ? indirectNamedSource
                ? Casts.TakeIndirectDamage(targetId, actionId, (uint)amount)
                : Casts.TakeMissingSource(targetId, actionId, (uint)amount, false)
            : default;
        if (recovery)
        {
            fromPlayer = recovered.FromPlayer;
            if (recovered.Id != 0 && recovered.Source != sourceId)
            {
                if (Tracing) Trace!($"Recovered named damage {amount} on {Name(target)}: packet source {recovered.Source:X}, yours={fromPlayer}");
                sourceId = recovered.Source;
            }
        }
        // Exact foreign matches also consume their candidate, so they cannot pollute later inference.
        var matchedCast = recovery ? (Id: recovered.Id, Count: recovered.Count)
            : Casts.Take(sourceId, targetId, actionId, (uint)amount, false);

        if (fromPlayer && !onPlayer)
        {
            var cast = autoAttack ? default : matchedCast;
            return new CombatEvent
            {
                Category = EventCategory.OutgoingDamage,
                Label = names.ActionName(actionKind, actionId),
                Amount = (uint)amount,
                IconId = AutoAttackIcons.Resolve(autoAttack, sourceId, autoAttack ? LocalPlayerId() : 0u, names.ActionIcon(actionKind, actionId)),
                Modifier = modifier,
                IsAutoAttack = autoAttack,
                SourceId = sourceId,
                TargetId = targetId,
                ActionId = actionId,
                ExecutionId = cast.Id,
                ExpectedHits = cast.Count,
            };
        }

        if (onPlayer)
        {
            return new CombatEvent
            {
                Category = EventCategory.IncomingDamage,
                Label = names.ActionName(actionKind, actionId),
                SourceId = sourceId,
                TargetId = targetId,
                ActionId = actionId,
                Actor = Name(source),
                ActorRole = Actors.RoleOf(source),
                Amount = (uint)amount,
                IconId = names.ActionIcon(actionKind, actionId),
                Modifier = modifier,
                IsAutoAttack = autoAttack,
            };
        }

        return null;
    }

    /// <summary>
    /// Icon for a damage or heal over time tick: the icon of the skill that applied it. Status icons are tall and
    /// narrow, so they look squashed in the square icon slot. Falls back to the status icon when the skill is unknown.
    /// </summary>
    private uint TickIcon(uint actionId, uint statusId)
    {
        var icon = names.PeriodicActionIcon(statusId);
        if (icon == 0 && actionId != 0) icon = names.ActionIcon(ActionType.Action, actionId);
        if (Tracing) Trace!($"Periodic icon: status={names.Status(statusId)} action={actionId} resolvedIcon={icon} fallback={icon == 0}");
        return icon != 0 ? icon : names.StatusIcon(statusId);
    }

    private CombatEvent? Heal(FlyTextKind kind, ActionType actionKind, uint actionId, int amount, BattleChara* source, BattleChara* target, bool fromPlayer, bool onPlayer, bool groupedHots)
    {
        if (amount <= 0)
        {
            return null;
        }

        var crit = kind == FlyTextKind.HealingCrit;
        var targetId = EntityId(target);
        var healed = (uint)amount;

        // The server's action result for this heal, if there was one: it knows the overheal, and it knows which action
        // it was for heals where the flying text does not say (delayed heals, such as ground effects).
        var hasAction = actionKind != ActionType.None || actionId != 0;
        var missingNamedSource = source == null && actionKind == ActionType.Action && actionId != 0;
        var combinedHealHits = 0;
        var recovered = missingNamedSource && LocalPlayerId() != 0
            ? Casts.TakeMissingSource(targetId, actionId, healed, true, out combinedHealHits) : default;
        var sourceId = recovered.Id != 0 ? recovered.Source : EntityId(source);
        if (missingNamedSource) fromPlayer = recovered.FromPlayer;
        var overheal = 0u;
        if (!hasAction && ticks.HasMatch(TickKind.Hot, targetId, healed) && heals.HasMatch(EntityId(source), targetId, healed))
        {
            if (Tracing) Trace!($"Ambiguous unnamed heal {healed} on {Name(target)}: both direct and periodic candidates; attribution withheld");
            // The native HoT path accounts for the periodic candidate. Do not
            // also emit the legacy ambiguous generic incoming line.
            if (groupedHots && LocalPlayerId() != 0)
            {
                ticks.TryTake(TickKind.Hot, targetId, healed, out _);
                return null;
            }
            return onPlayer ? new CombatEvent
            {
                Category = EventCategory.IncomingHeal,
                Label = names.Regen,
                LabelIsSkill = false,
                Amount = healed,
            } : null;
        }
        if ((!missingNamedSource || recovered.Id != 0) &&
            heals.TryTake(sourceId, targetId, hasAction ? actionId : 0, healed, out var recall, exactSource: missingNamedSource))
        {
            overheal = recall.Overheal;
            if (!hasAction || names.ActionName(actionKind, actionId).Length == 0)
            {
                actionKind = ActionType.Action;
                actionId = recall.Action;
                hasAction = true;
                fromPlayer |= recall.FromPlayer;
            }
        }

        if (!hasAction)
        {
            return HealTick(crit, healed, target, onPlayer, groupedHots);
        }

        var modifier = overheal > 0 ? Modifier.Overheal : crit ? Modifier.Crit : (Modifier?)null;
        var cast = missingNamedSource ? (Id: recovered.Id, Count: recovered.Count)
            : Casts.Take(sourceId, targetId, actionId, healed, true, out combinedHealHits);

        if (onPlayer)
        {
            return new CombatEvent
            {
                Category = EventCategory.IncomingHeal,
                Label = names.ActionName(actionKind, actionId),
                Actor = fromPlayer ? string.Empty : Name(source),
                ActorRole = fromPlayer ? Role.None : Actors.RoleOf(source),
                SourceId = sourceId,
                TargetId = targetId,
                ActionId = actionId,
                ExecutionId = cast.Id,
                ExpectedHits = cast.Count,
                CombinedHealHits = fromPlayer ? combinedHealHits : 0,
                Amount = healed,
                Overheal = overheal,
                IconId = names.ActionIcon(actionKind, actionId),
                Modifier = modifier,
            };
        }

        if (fromPlayer)
        {
            return new CombatEvent
            {
                Category = EventCategory.OutgoingHeal,
                Label = names.ActionName(actionKind, actionId),
                Actor = Name(target),
                ActorRole = Actors.RoleOf(target),
                SourceId = sourceId,
                TargetId = targetId,
                ActionId = actionId,
                ExecutionId = cast.Id,
                ExpectedHits = cast.Count,
                CombinedHealHits = fromPlayer ? combinedHealHits : 0,
                Amount = healed,
                Overheal = overheal,
                IconId = names.ActionIcon(actionKind, actionId),
                Modifier = modifier,
            };
        }

        return null;
    }

    /// <summary>
    /// A heal-over-time tick: the flying text has no action, only a number. It is named after a status that really
    /// is on the target. A tick that lands on someone already at full HP healed nothing, so it counts as full overheal.
    /// </summary>
    private CombatEvent? HealTick(bool crit, uint amount, BattleChara* target, bool onPlayer, bool groupedHots)
    {
        var targetId = EntityId(target);
        var wasFull = hp.WasFull(targetId);

        // Who caused this tick, from the server's tick message, when one was seen (0 when not).
        var known = ticks.TryTake(TickKind.Hot, targetId, amount, out var tickSource, out var namedStatus, out var tickShare, out var missingHp, out var namedOwner, out var sourceOwner);
        // Consume legacy correlations, but never emit a second periodic heal.
        if (groupedHots && LocalPlayerId() != 0) return null;
        var overheal = missingHp.HasValue ? (amount > missingHp.Value ? amount - missingHp.Value : 0u) : wasFull ? amount : 0u;
        var modifier = overheal == amount ? Modifier.Overheal : crit ? Modifier.Crit : (Modifier?)null;
        if (known && namedStatus != 0 && !PeriodicEvidence.IsTriggeredHeal(namedStatus)
            && tickSource != 0 && !crit && overheal == 0)
            calibration.Observe(true, tickSource, targetId, namedStatus, amount);
        if (!known)
        {
            // No known tick message matched: list the recent network messages that contain this amount, so the real
            // heal over time message can be found in the log.
            if (Tracing) Trace!($"HoT tick {amount} on {Name(target)}: no tick message matched. Network messages with that amount: {ticks.FindRaw(amount)}");
        }

        if (onPlayer)
        {
            var (statusId, appliedBy) = namedStatus != 0 ? (namedStatus, 0u) : statuses.ActiveOnPlayer(LocalPlayerId(), known ? tickSource : 0);
            if (Tracing) Trace!($"HoT tick {amount} on you: source {(known ? (tickSource == 0 ? "unknown source" : tickSource.ToString("X")) : "no match")}, status {(statusId == 0 ? "none found" : names.StatusName(statusId))}{(overheal > 0 ? $", overheal {overheal}" : string.Empty)}");
            return new CombatEvent
            {
                Category = EventCategory.IncomingHeal,
                Label = statusId == 0 ? names.Regen : names.StatusName(statusId),
                LabelIsSkill = statusId != 0,
                Amount = amount,
                Overheal = overheal,
                SourceId = tickSource,
                TargetId = targetId,
                ActionId = appliedBy,
                IconId = statusId == 0 ? 0 : TickIcon(appliedBy, statusId),
                Modifier = modifier,
                IsTick = true,
            };
        }

        // A matched combined tick with no source can only be estimated from active HoTs.
        // Do not infer ownership for unmatched messages or named foreign ticks.
        if (known && tickSource == 0 && namedStatus == 0)
        {
            var share = tickShare ?? PeriodicShare(targetId, true) ?? default;
            if (share.Own == 0) return null;
            var estimatedAmount = (uint)(amount * share.Fraction);
            if (estimatedAmount == 0) return null;
            var estimatedOverheal = (uint)(overheal * share.Fraction);
            if (Tracing) Trace!($"HoT tick {amount} on {Name(target)} estimated as {estimatedAmount} ({share.Own}/{share.Total} active HoTs)");
            return new CombatEvent
            {
                Category = EventCategory.OutgoingHeal,
                Label = "~ " + (share.Status == 0 ? names.Regen : names.StatusName(share.Status)),
                LabelIsSkill = share.Status != 0,
                Actor = Name(target),
                ActorRole = Actors.RoleOf(target),
                Amount = estimatedAmount,
                Overheal = estimatedOverheal,
                TargetId = targetId,
                IconId = TickIcon(0, share.Status),
                Modifier = estimatedOverheal == estimatedAmount ? Modifier.Overheal : (Modifier?)null,
                IsTick = true,
            };
        }

        // The tick message named the status but not who applied it. It is yours only when every instance of that
        // status on the target is yours. Shared statuses cannot be told apart, so they stay hidden.
        if (known && tickSource == 0 && namedStatus != 0)
        {
            var owner = namedOwner ?? NamedStatusOwner(targetId, namedStatus);
            if (owner != PeriodicOwner.Yours)
            {
                if (Tracing) Trace!($"HoT tick {amount} on {Name(target)} ignored: named {names.StatusName(namedStatus)} without a source, {owner}");
                return null;
            }
        }
        // On someone else: only when it is one of your own heal-over-time effects.
        else if (!known || (sourceOwner ?? SourceOwner(tickSource)) != PeriodicOwner.Yours)
        {
            if (Tracing) Trace!($"HoT tick {amount} on {Name(target)} ignored: {(known ? (tickSource == 0 ? "unknown source" : $"source {tickSource:X} is not yours") : "no matching network event")}");
            return null;
        }

        var (hotId, hotAppliedBy) = namedStatus != 0 ? (namedStatus, 0u) : statuses.ActiveHot(targetId, tickSource);
        if (hotId == 0)
        {
            if (Tracing) Trace!($"HoT tick {amount} on {Name(target)} unnamed, no unique HoT remembered ({statuses.Describe(targetId)}), message source {(known ? (tickSource == 0 ? "unknown source" : tickSource.ToString("X")) : "no match")}");
        }

        if (Tracing) Trace!($"HoT tick {amount} on {Name(target)} shown as {names.StatusName(hotId)}{(overheal > 0 ? $" (overheal {overheal})" : string.Empty)}");

        return new CombatEvent
        {
            Category = EventCategory.OutgoingHeal,
            Label = hotId == 0 ? names.Regen : names.StatusName(hotId),
            LabelIsSkill = hotId != 0,
            Actor = Name(target),
            ActorRole = Actors.RoleOf(target),
            Amount = amount,
            Overheal = overheal,
            SourceId = tickSource,
            TargetId = targetId,
            ActionId = hotAppliedBy,
            IconId = TickIcon(hotAppliedBy, hotId),
            Modifier = modifier,
            IsTick = true,
        };
    }

    private CombatEvent Resource(EventCategory category, ActionType actionKind, uint actionId, int amount)
    {
        return new CombatEvent
        {
            Category = category,
            Label = actionId == 0 ? names.Mp : names.ActionName(actionKind, actionId),
            LabelIsSkill = actionId != 0,
            Amount = (uint)amount,
            IconId = names.ActionIcon(actionKind, actionId),
        };
    }

    private CombatEvent? Miss(FlyTextKind kind, ActionType actionKind, uint actionId, BattleChara* source, BattleChara* target, bool fromPlayer, bool onPlayer)
    {
        var word = kind switch
        {
            FlyTextKind.Dodge or FlyTextKind.NamedDodge => names.Dodge,
            FlyTextKind.Invulnerable => names.Invulnerable,
            FlyTextKind.Resist or FlyTextKind.FullyResisted => names.Resist,
            _ => names.Miss,
        };
        var name = names.ActionName(actionKind, actionId);
        var label = $"{word} {name}".Trim();

        if (fromPlayer && !onPlayer)
        {
            return new CombatEvent
            {
                Category = EventCategory.OutgoingMiss,
                Label = label,
                Name = name,
                IconId = names.ActionIcon(actionKind, actionId),
            };
        }

        if (onPlayer)
        {
            return new CombatEvent
            {
                Category = EventCategory.IncomingMiss,
                Label = label,
                Name = name,
                Actor = Name(source),
                ActorRole = Actors.RoleOf(source),
                IconId = names.ActionIcon(actionKind, actionId),
            };
        }

        return null;
    }

    private CombatEvent? Status(FlyTextKind kind, uint statusId, bool onPlayer, uint directAction, uint sourceId)
    {
        if (!onPlayer)
        {
            return null;
        }

        var category = kind switch
        {
            FlyTextKind.Buff => EventCategory.BuffGain,
            FlyTextKind.BuffFading => EventCategory.BuffFade,
            FlyTextKind.Debuff => EventCategory.DebuffGain,
            _ => EventCategory.DebuffFade,
        };
        var sign = kind is FlyTextKind.Buff or FlyTextKind.Debuff ? "+" : "-";
        var name = names.StatusName(statusId);
        var fading = category is EventCategory.BuffFade or EventCategory.DebuffFade;
        var beneficial = category is EventCategory.BuffGain or EventCategory.BuffFade;
        var grantingAction = fading ? statuses.NotificationActions.Fade(statusId)
            : statuses.NotificationActions.Gain(statusId, directAction, sourceId, System.Environment.TickCount64);
        var preference = Plugin.ObjectTable.LocalPlayer != null ? BuffIcons() : BuffIconPreference.OriginalStatus;
        var (icon, origin, isStatusIcon) = names.NotificationIcon(statusId, grantingAction, beneficial, preference);
        if (Tracing) Trace!($"Status icon {name}#{statusId} ({category}): action={grantingAction}, icon={icon}, {origin}");
        return new CombatEvent
        {
            Category = category,
            Label = $"{sign} {name}",
            Name = name,
            IconId = icon,
            IconIsStatus = isStatusIcon,
        };
    }

    private static Modifier? DamageModifier(FlyTextKind kind, ScreenLogOption option)
    {
        var crit = kind is FlyTextKind.AutoAttackOrDotCrit or FlyTextKind.AutoAttackOrDotCritDh or FlyTextKind.DamageCrit or FlyTextKind.DamageCritDh;
        var directHit = kind is FlyTextKind.AutoAttackOrDotDh or FlyTextKind.AutoAttackOrDotCritDh or FlyTextKind.DamageDh or FlyTextKind.DamageCritDh;

        if (crit && directHit)
        {
            return Modifier.CritDirectHit;
        }

        if (crit)
        {
            return Modifier.Crit;
        }

        if (directHit)
        {
            return Modifier.DirectHit;
        }

        return option switch
        {
            ScreenLogOption.Blocked => Modifier.Blocked,
            ScreenLogOption.Parried => Modifier.Parried,
            ScreenLogOption.Resisted => Modifier.Resisted,
            _ => null,
        };
    }

    /// <summary>True when this entity is you or your pet or companion.</summary>
    internal (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? PeriodicShare(uint targetId, bool healing)
    {
        var target = Plugin.ObjectTable.SearchByEntityId(targetId) as IBattleChara;
        if (target == null) return null;
        int own = 0, total = 0;
        uint id = 0;
        double ownWeight = 0, totalWeight = 0;
        bool complete = true;
        uint firstOwnedStatus = 0;
        System.Collections.Generic.SortedSet<uint>? ownedStatuses = null;
        foreach (var status in target.StatusList)
        {
            if (status.StatusId == 0 || !names.IsPeriodic(status.StatusId, healing)) continue;
            total++;
            var weight = calibration.Weight(healing, status.SourceId, targetId, status.StatusId);
            if (weight <= 0) complete = false;
            totalWeight += weight;
            if (!IsYours(status.SourceId)) continue;
            ownWeight += weight;
            own++;
            id = status.StatusId;
            if (firstOwnedStatus == 0) firstOwnedStatus = id;
            else if (id != firstOwnedStatus)
            {
                ownedStatuses ??= new System.Collections.Generic.SortedSet<uint> { firstOwnedStatus };
                ownedStatuses.Add(id);
            }
        }
        uint[]? ids = null;
        if (ownedStatuses is { Count: > 1 })
        {
            ids = new uint[ownedStatuses.Count];
            ownedStatuses.CopyTo(ids);
        }
        return (own, total, own > 0 && ownedStatuses == null ? firstOwnedStatus : 0u, total == 0 ? 0 : complete && totalWeight > 0 ? ownWeight / totalWeight : (double)own / total, ids);
    }

    // Snapshot once before the first native damage observation in a collection window.
    internal PeriodicEffectSnapshot[]? SnapshotDots(uint targetId)
    {
        if (Plugin.ObjectTable.SearchByEntityId(targetId) is not IBattleChara target) return null;
        var effects = new System.Collections.Generic.List<PeriodicEffectSnapshot>();
        foreach (var status in target.StatusList)
        {
            if (status.StatusId == 0 || !names.IsPeriodic(status.StatusId, false)) continue;
            var source = PeriodicOwnership.NormalizeSource(status.SourceId);
            effects.Add(new PeriodicEffectSnapshot(source, status.StatusId, SourceOwner(source),
                groupedCalibration.GroupedWeight(source, targetId, status.StatusId)));
        }
        return effects.ToArray();
    }

    internal PeriodicEffectSnapshot[]? SnapshotHots(uint targetId)
    {
        if (Plugin.ObjectTable.SearchByEntityId(targetId) is not IBattleChara target) return null;
        var effects = new System.Collections.Generic.List<PeriodicEffectSnapshot>();
        foreach (var status in target.StatusList)
        {
            if (status.StatusId == 0 || !names.IsPeriodic(status.StatusId, true)) continue;
            var source = PeriodicOwnership.NormalizeSource(status.SourceId);
            effects.Add(new PeriodicEffectSnapshot(source, status.StatusId, SourceOwner(source),
                groupedHotCalibration.GroupedWeight(source, targetId, status.StatusId)));
        }
        return effects.ToArray();
    }

    internal void ClearGroupedCalibration() => groupedCalibration.Clear();
    internal void ClearGroupedHotCalibration() => groupedHotCalibration.Clear();

    internal void LearnGroupedHot(uint targetId, PeriodicAllocation allocation,
        System.Collections.Generic.IReadOnlyList<GroupedPeriodicTick> ticks, bool recovered)
        => groupedHotCalibration.LearnGrouped(targetId, allocation, ticks, recovered);

    internal CombatEvent? BuildGroupedHot(uint targetId, PeriodicAllocation allocation, uint overheal,
        bool onLocalPlayer, bool estimatedHp, bool recovered)
    {
        if (!GroupedHotAttribution.Visible(allocation, onLocalPlayer)
            || allocation.Amount <= 0 || allocation.Amount > uint.MaxValue || overheal > allocation.Amount)
            return null;
        var status = allocation.Status;
        var estimated = recovered || estimatedHp || allocation.Evidence is (PeriodicAllocationEvidence.StatusEstimate
            or PeriodicAllocationEvidence.AggregateEstimate or PeriodicAllocationEvidence.Unresolved);
        var remembered = onLocalPlayer ? statuses.ActiveOnPlayer(targetId, allocation.Source)
            : statuses.ActiveHot(targetId, allocation.Source);
        var action = status != 0 && remembered.Status == status && allocation.Source != 0 ? remembered.Action : 0u;
        var name = status == 0 ? names.Regen : names.StatusName(status);
        var target = Plugin.ObjectTable.SearchByEntityId(targetId) as IBattleChara;
        return new CombatEvent
        {
            Category = onLocalPlayer ? EventCategory.IncomingHeal : EventCategory.OutgoingHeal,
            Label = (estimated ? "~ " : "") + name, Name = name, LabelIsSkill = status != 0,
            Amount = (uint)allocation.Amount, Overheal = overheal,
            SourceId = estimated ? 0u : allocation.Source, TargetId = targetId,
            ActionId = action, IconId = TickIcon(action, status), IsTick = true,
            SupportMergeSource = allocation.Owner == PeriodicOwner.Yours && status != 0 ? allocation.Source : 0u,
            SupportMergeStatus = status,
            SupportObservedAt = System.Environment.TickCount64,
            Actor = onLocalPlayer ? string.Empty : target?.Name.TextValue ?? string.Empty,
            ActorRole = !onLocalPlayer && target != null ? Actors.RoleOf((BattleChara*)target.Address) : Role.None,
            Modifier = overheal == allocation.Amount ? Modifier.Overheal : null,
        };
    }

    internal void LearnIsolatedDot(uint targetId, PeriodicEffectSnapshot[]? effects,
        System.Collections.Generic.IReadOnlyList<GroupedPeriodicTick> ticks, bool recovered)
        => groupedCalibration.LearnIsolatedDot(targetId, effects, ticks, recovered);

    internal void LearnGroupedDot(uint targetId, PeriodicAllocation allocation,
        System.Collections.Generic.IReadOnlyList<GroupedPeriodicTick> groupTicks, bool recovered)
        => groupedCalibration.LearnGrouped(targetId, allocation, groupTicks, recovered);

    internal CombatEvent BuildCombinedGroupedDot(uint targetId, PeriodicAllocation[] parts)
    {
        var labels = new System.Collections.Generic.List<string>();
        var icons = new System.Collections.Generic.List<uint>();
        var seen = new System.Collections.Generic.HashSet<uint>();
        long total = 0;
        foreach (var part in parts)
        {
            total += part.Amount;
            if (!seen.Add(part.Status)) continue;
            var action = statuses.DotAction(targetId, part.Status);
            labels.Add(names.StatusName(part.Status));
            var icon = TickIcon(action, part.Status);
            if (icon != 0 && !icons.Contains(icon)) icons.Add(icon);
        }
        var label = string.Join(" + ", labels);
        return new CombatEvent
        {
            Category = EventCategory.OutgoingDamage, IsTick = true,
            Label = "~ " + label, Name = label, LabelIsSkill = true,
            Amount = (uint)total, TargetId = targetId,
            IconId = icons.Count > 0 ? icons[0] : 0, PeriodicIcons = icons.ToArray(),
        };
    }

    internal CombatEvent? BuildGroupedDot(uint targetId, PeriodicAllocation allocation, bool recovered)
    {
        if (allocation.Owner != PeriodicOwner.Yours || allocation.Amount <= 0 || allocation.Amount > uint.MaxValue)
            return null;
        var estimated = recovered || allocation.Evidence is (PeriodicAllocationEvidence.StatusEstimate
            or PeriodicAllocationEvidence.AggregateEstimate or PeriodicAllocationEvidence.Unresolved);
        var status = allocation.Status;
        var action = statuses.DotAction(targetId, status);
        var name = status == 0 ? "DoT" : names.StatusName(status);
        return new CombatEvent
        {
            Category = EventCategory.OutgoingDamage, IsTick = true,
            Label = (estimated ? "~ " : "") + name, Name = name, LabelIsSkill = status != 0,
            Amount = (uint)allocation.Amount, SourceId = estimated ? 0u : allocation.Source,
            TargetId = targetId, ActionId = action, IconId = TickIcon(action, status),
        };
    }

    // Diagnostic only: require the apparent source to actually have
    // a classified DoT on this target, not merely be a nearby foreign player.
    internal bool HasPeriodicSource(uint targetId, uint sourceId)
    {
        if (PeriodicOwnership.NormalizeSource(sourceId) == 0
            || Plugin.ObjectTable.SearchByEntityId(targetId) is not IBattleChara target) return false;
        foreach (var status in target.StatusList)
            if (status.SourceId == sourceId && status.StatusId != 0 && names.IsPeriodic(status.StatusId, false))
                return true;
        return false;
    }

    /// <summary>Named status ownership at observation time; null means the actor could not be inspected.</summary>
    internal PeriodicOwner? NamedStatusOwner(uint targetId, uint statusId)
    {
        if (Plugin.ObjectTable.SearchByEntityId(targetId) is not IBattleChara target) return null;
        int own = 0, foreign = 0;
        foreach (var status in target.StatusList)
        {
            if (status.StatusId != statusId) continue;
            if (IsYours(status.SourceId)) own++;
            else foreign++;
        }
        return PeriodicOwnership.Classify(own, foreign);
    }

    private static bool IsYours(uint entityId) => SourceOwner(entityId) == PeriodicOwner.Yours;

    /// <summary>Ownership when the source is observed. A missing actor without cached ownership is unknown,
    /// not proof of foreign ownership. A live foreign actor is explicit negative evidence.</summary>
    internal static PeriodicOwner? SourceOwner(uint entityId)
    {
        var local = LocalPlayerId();
        if (entityId == 0 || local == 0) return null;
        if (entityId == local) return PeriodicOwner.Yours;

        var actor = Plugin.ObjectTable.SearchByEntityId(entityId);
        if (actor is IBattleChara character)
            return Actors.RelationOf((BattleChara*)character.Address) is Relation.You or Relation.YourPet
                ? PeriodicOwner.Yours : PeriodicOwner.NotYours;
        if (actor != null) { Actors.ForgetOwnership(entityId); return PeriodicOwner.NotYours; }
        return Actors.WasOwned(entityId, local) ? PeriodicOwner.Yours : null;
    }

    private static uint LocalPlayerId()
    {
        return Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
    }

    private static uint EntityId(BattleChara* character)
    {
        return character == null ? 0 : ((GameObject*)character)->EntityId;
    }

    private static string Name(BattleChara* character)
    {
        return character == null ? "?" : ((GameObject*)character)->NameString;
    }
}
