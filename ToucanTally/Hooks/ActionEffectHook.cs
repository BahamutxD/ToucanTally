using System;
using System.Numerics;
using System.Text;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using static FFXIVClientStructs.FFXIV.Client.Game.Character.ActionEffectHandler;

namespace ToucanTally.Hooks;

/// <summary>
/// Listens to the server's action results: the message that says what a skill did to each target. From it the plugin
/// learns which damage-over-time and heal-over-time effects you put on whom, how much of a heal was overheal, when you
/// use an ability, and when your hit kills something.
/// 
/// Some extra explanation in the code blocks for you to learn how it works under the hood!
/// </summary>
internal sealed unsafe class ActionEffectHook : IDisposable
{
    private delegate void ReceiveDelegate(
        uint casterEntityId,
        Character* caster,
        Vector3* targetPosition,
        Header* header,
        TargetEffects* effects,
        GameObjectId* targetEntityIds);

    private const int MaxTargets = 32;

    private readonly Plugin plugin;
    private readonly Hook<ReceiveDelegate>? hook;

    public string HookState { get; private set; } = "not created";
    public long Calls;

    public ActionEffectHook(Plugin plugin)
    {
        this.plugin = plugin;

        var address = Addresses.Receive.Value;
        if (address == 0)
        {
            HookState = "address unresolved";
            Plugin.Log.Error("ActionEffectHandler.Receive address is zero.");
            return;
        }

        hook = Plugin.GameInteropProvider.HookFromAddress<ReceiveDelegate>(address, ReceiveDetour);
        hook.Enable();
        HookState = $"created at {address:X}";
    }

    public bool Enabled => hook?.IsEnabled ?? false;

    public void SetEnabled(bool enabled)
    {
        if (hook == null)
        {
            return;
        }

        if (enabled)
        {
            hook.Enable();
        }
        else
        {
            hook.Disable();
        }
    }

    public void Dispose()
    {
        hook?.Dispose();
    }

    /// <summary>
    /// This is where the magic starts happening, where we receive the actioneffect from the framework.
    /// Note: we always call the original Hook!.Original(...) to make sure that we are just sitting inbetween.
    /// </summary>
    /// <param name="casterEntityId"></param>
    /// <param name="caster"></param>
    /// <param name="targetPosition"></param>
    /// <param name="header"></param>
    /// <param name="effects"></param>
    /// <param name="targetEntityIds"></param>
    private void ReceiveDetour(
        uint casterEntityId,
        Character* caster,
        Vector3* targetPosition,
        Header* header,
        TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        Calls++;
        try
        {
            Inspect(casterEntityId, caster, header, effects, targetEntityIds);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "ActionEffectHandler.Receive detour failed.");
        }

        hook!.Original(casterEntityId, caster, targetPosition, header, effects, targetEntityIds);
    }

    /// <summary>
    /// Reads one action result from the server. It arrives just before the numbers (would otherwise) appear on screen, 
    /// and it carries details the later fly text call leaves out, so we collect this info here.
    /// </summary>
    private void Inspect(uint casterEntityId, Character* caster, Header* header, TargetEffects* effects, GameObjectId* targetEntityIds)
    {
        if (header == null || effects == null || targetEntityIds == null) return;

        // Who used the action: you, your pet or summon, or someone else.
        var localPlayerId = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
        var casterIsYou = localPlayerId != 0 && casterEntityId == localPlayerId;
        // The caster is looked up in the object table at most once per packet, and only if something needs it.
        var casterActor = new CasterActor(casterEntityId);
        var casterIsYours = casterIsYou || CasterIsYourPet(caster, ref casterActor, localPlayerId);

        // Your own abilities/spells are announced when the server confirms them.
        var isAction = (ActionType)header->ActionType == ActionType.Action;
        if (casterIsYou && isAction && plugin.Names.OwnCastCategory(header->ActionId) is { } castCategory)
        {
            plugin.Overlay.Enqueue(plugin.EventBuilder.OwnCast(header->ActionId, castCategory));
        }

        LogHeader(casterEntityId, caster, header);

        // One action can hit several targets, for example an AoE. Each target gets its own short list of effects:
        // damage, a heal, a status applied, and so on.
        var targetCount = Math.Min((int)header->NumTargets, MaxTargets);

        // Record each execution before the original handler emits screen-log events.
        var castId = plugin.EventBuilder.Casts.NextId();
        int damageCount = 0, healCount = 0, incomingHealCount = 0, outgoingHealCount = 0;
        for (var i = 0; i < targetCount; i++)
        {
            foreach (var effect in effects[i].Effects)
            {
                var recipient = (effect.Param4 & 0x80) != 0 ? casterEntityId : targetEntityIds[i].ObjectId;
                // Outgoing aggregation must not wait for incoming or self damage.
                if (casterIsYours && recipient != localPlayerId &&
                    (EffectType)effect.Type is (EffectType.Damage or EffectType.BlockedDamage or EffectType.ParriedDamage) &&
                    Effects.Amount(effect) > 0) damageCount++;
                if ((EffectType)effect.Type == EffectType.Heal)
                {
                    healCount++;
                    if (Effects.Amount(effect) > 0)
                    {
                        if (recipient == localPlayerId) incomingHealCount++;
                        else if (casterIsYours) outgoingHealCount++;
                    }
                }
            }
        }
        // Preserve directional counts and attach a total only for owned casts hitting self and others.
        var combinedHealHits = casterIsYours && incomingHealCount > 0 && outgoingHealCount > 0
            ? incomingHealCount + outgoingHealCount : 0;
        for (var i = 0; i < targetCount; i++)
        {
            foreach (var effect in effects[i].Effects)
            {
                var healing = (EffectType)effect.Type == EffectType.Heal;
                if (!healing && (EffectType)effect.Type is not (EffectType.Damage or EffectType.BlockedDamage or EffectType.ParriedDamage)) continue;
                var recipient = (effect.Param4 & 0x80) != 0 ? casterEntityId : targetEntityIds[i].ObjectId;
                var amount = Effects.Amount(effect);
                if (amount == 0) continue;
                // Keep foreign named action impacts as competing candidates for missing-source text.
                if (!casterIsYours && recipient != localPlayerId && (!isAction || header->ActionId == 0 || localPlayerId == 0)) continue;
                plugin.EventBuilder.Casts.Remember(castId, casterEntityId, recipient, header->ActionId, amount, healing, healing ? (recipient == localPlayerId ? incomingHealCount : outgoingHealCount) : damageCount, casterIsYours, healing ? combinedHealHits : 0);
            }
        }

        // A damage-over-time is applied by an action that also deals damage. A pure debuff such as Reprisal does not,
        // and must never be mistaken for a DoT later on, so note first whether this action did damage to anyone.
        var actionDealtDamage = false;
        for (var i = 0; i < targetCount && !actionDealtDamage; i++)
        {
            foreach (var effect in effects[i].Effects)
            {
                if ((EffectType)effect.Type is EffectType.Damage or EffectType.BlockedDamage or EffectType.ParriedDamage)
                {
                    actionDealtDamage = true;
                    break;
                }
            }
        }

        ToucanTally.Events.HealingBudget? healingBudget = null;
        // One recipient can occur in several effect slots, but can only produce one killing-blow notification per packet.
        Span<uint> notifiedTargets = stackalloc uint[MaxTargets + 1];
        var notifiedCount = 0;
        for (var i = 0; i < targetCount; i++)
        {
            var targetId = targetEntityIds[i].ObjectId;
            var target = targetId == casterEntityId ? casterActor.Battle() : Plugin.ObjectTable.SearchByEntityId(targetId) as IBattleChara;

            foreach (var effect in effects[i].Effects)
            {
                // Unused slots in the list have type 0.
                if (effect.Type == 0)
                {
                    continue;
                }

                var onCaster = (effect.Param4 & 0x80) != 0 &&
                    (EffectType)effect.Type is (EffectType.Heal or EffectType.Damage or EffectType.BlockedDamage or EffectType.ParriedDamage);
                var recipient = onCaster ? casterEntityId : targetId;
                var recipientActor = onCaster ? casterActor.Battle() : target;
                Track(effect, header->ActionId, isAction || (ActionType)header->ActionType == ActionType.PvPAction, recipient, recipientActor, casterEntityId, localPlayerId, casterIsYours, actionDealtDamage, healCount > 0, castId, ref healingBudget, ref casterActor, notifiedTargets, ref notifiedCount);
            }

            LogTarget(i, targetId, effects[i]);
        }
    }

    /// <summary>
    /// Whether the caster is your pet or summon. The native pointer wins when the game provides one. Otherwise the live
    /// object table decides, and cached ownership is only a fallback for a caster that is no longer there at all.
    /// </summary>
    private static bool CasterIsYourPet(Character* caster, ref CasterActor casterActor, uint localPlayerId)
    {
        var hasNative = caster != null;
        var nativeIsYourPet = hasNative && Actors.RelationOf((BattleChara*)caster) == Relation.YourPet;
        var live = ToucanTally.Events.CasterLookupState.Missing;
        var liveIsYourPet = false;
        if (!hasNative)
        {
            live = casterActor.State();
            if (live == ToucanTally.Events.CasterLookupState.Battle)
            {
                liveIsYourPet = Actors.RelationOf((BattleChara*)casterActor.Battle()!.Address) == Relation.YourPet;
            }
        }

        return ToucanTally.Events.CasterOwnership.IsYours(false, hasNative, nativeIsYourPet, live, liveIsYourPet, Actors.WasOwned, casterActor.Id, localPlayerId);
    }

    /// <summary>Looks the caster up in the object table the first time it is needed and reuses the answer for the packet.</summary>
    private struct CasterActor
    {
        public readonly uint Id;
        private bool resolved;
        private IGameObject? gameObject;

        public CasterActor(uint id)
        {
            Id = id;
        }

        private IGameObject? Object()
        {
            if (!resolved)
            {
                gameObject = Plugin.ObjectTable.SearchByEntityId(Id);
                resolved = true;
            }

            return gameObject;
        }

        public IBattleChara? Battle() => Object() as IBattleChara;

        public ToucanTally.Events.CasterLookupState State()
        {
            var found = Object();
            return found == null ? ToucanTally.Events.CasterLookupState.Missing : found is IBattleChara ? ToucanTally.Events.CasterLookupState.Battle : ToucanTally.Events.CasterLookupState.NonBattle;
        }
    }

    private void LogHeader(uint casterEntityId, Character* caster, Header* header)
    {
        if (!plugin.EventLog.Enabled || !plugin.Configuration.LogActionEffects)
        {
            return;
        }

        var casterName = caster == null ? "null" : Actors.Describe((BattleChara*)caster);
        var action = plugin.Names.Action((ActionType)header->ActionType, header->ActionId);
        plugin.EventLog.Add("Effect",
            $"caster={casterName}({casterEntityId:X}) action={action} targets={header->NumTargets} seq={header->GlobalSequence}");
    }

    private void LogTarget(int index, uint targetId, TargetEffects targetEffects)
    {
        if (!plugin.EventLog.Enabled || !plugin.Configuration.LogActionEffects)
        {
            return;
        }

        var builder = new StringBuilder($"  target[{index}]={targetId:X}");
        foreach (var effect in targetEffects.Effects)
        {
            if (effect.Type == 0)
            {
                continue;
            }

            builder.Append($" | type={effect.Type} p0={effect.Param0:X2} p1={effect.Param1} p2={effect.Param2} p3={effect.Param3:X2} p4={effect.Param4} value={effect.Value} => {Effects.Describe(effect)}");
        }

        plugin.EventLog.Add("Effect", builder.ToString());
    }

    /// <summary>
    /// Takes notes from one effect: which status was put on whom (to name DoT and HoT ticks later), how much of a
    /// heal was overheal (the target's HP is still pre-heal at this point), and whether a hit was a killing blow.
    /// </summary>
    private void Track(Effect effect, uint actionId, bool statusAction, uint targetId, IBattleChara? target, uint casterId, uint localPlayerId, bool fromPlayer, bool actionDealtDamage, bool hasHeal, long executionId, ref ToucanTally.Events.HealingBudget? healingBudget, ref CasterActor casterActor, Span<uint> notifiedTargets, ref int notifiedCount)
    {
        switch ((EffectType)effect.Type)
        {
            case EffectType.ApplyStatusTarget:
            {
                var statusId = effect.Value;
                var beneficial = plugin.Names.IsBeneficial(statusId);
                if (statusAction && localPlayerId != 0 && targetId == localPlayerId)
                    plugin.StatusMemory.NotificationActions.Remember(statusId, actionId, casterId, Environment.TickCount64);
                // Foreign barriers can compete with our pending shield on the same friendly target.
                // Keep their observations too, but the tracker still displays only relevant gains.
                if (localPlayerId != 0 && beneficial && plugin.Names.IsBarrier(statusId) && target != null && IsFriendly(target))
                    plugin.ShieldTracker.Observe(target, casterId, actionId, executionId, fromPlayer, hasHeal);

                // A DoT comes from an action that hits for damage, or from a spell or weaponskill (some, such as
                // Combust III, apply the DoT without an initial hit). Pure debuffs like Reprisal are abilities with no
                // damage, so they are never taken for a DoT.
                var dotLike = plugin.Names.IsPeriodic(statusId, false);
                var hotLike = plugin.Names.IsPeriodic(statusId, true);
                if (plugin.EventLog.Enabled && fromPlayer)
                {
                    var kept = targetId == localPlayerId ? "on you" : dotLike && !beneficial ? "DoT" : beneficial && hotLike && IsFriendly(target) ? "HoT" : "ignored";
                    plugin.EventLog.Add("Status", $"{plugin.Names.Status(statusId)} on {targetId:X} by action {plugin.Names.Action(ActionType.Action, actionId)}: dealtDamage={actionDealtDamage} spellOrWs={plugin.Names.IsSpellOrWeaponskill(actionId)} beneficial={beneficial} => {kept}");
                }

                if (fromPlayer && targetId != localPlayerId)
                {
                    if (dotLike && !beneficial)
                    {
                        plugin.StatusMemory.RememberDot(targetId, statusId, actionId);
                    }
                    else if (beneficial && hotLike && IsFriendly(target))
                    {
                        plugin.StatusMemory.RememberHot(targetId, statusId, actionId);
                    }
                }

                if (targetId == localPlayerId && beneficial && hotLike)
                {
                    plugin.StatusMemory.RememberOnPlayer(statusId, actionId);
                }

                break;
            }

            case EffectType.ApplyStatusSource:
                if (statusAction && localPlayerId != 0 && casterId == localPlayerId)
                    plugin.StatusMemory.NotificationActions.Remember(effect.Value, actionId, casterId, Environment.TickCount64);
                if (localPlayerId != 0 && plugin.Names.IsBeneficial(effect.Value) && plugin.Names.IsBarrier(effect.Value) && casterActor.Battle() is IBattleChara shieldTarget && IsFriendly(shieldTarget))
                    plugin.ShieldTracker.Observe(shieldTarget, casterId, actionId, executionId, fromPlayer, hasHeal);
                if (casterId == localPlayerId && plugin.Names.IsBeneficial(effect.Value) && plugin.Names.IsPeriodic(effect.Value, true))
                {
                    plugin.StatusMemory.RememberOnPlayer(effect.Value, actionId);
                }

                break;

            case EffectType.Heal:
                if (target != null && (fromPlayer || targetId == localPlayerId))
                {
                    var amount = Effects.Amount(effect);
                    var overheal = ToucanTally.Events.HealingBudget.ApplyLazy(ref healingBudget, targetId, target.CurrentHp, target.MaxHp, amount);
                    plugin.HealMemory.Remember(casterId, targetId, actionId, amount, overheal, fromPlayer);
                }

                break;

            case EffectType.Damage:
                if (fromPlayer && target != null && target.CurrentHp > 0 && Effects.Amount(effect) >= target.CurrentHp
                    && ToucanTally.Events.PacketTargets.TryRecord(notifiedTargets, ref notifiedCount, targetId))
                {
                    plugin.Overlay.Enqueue(plugin.EventBuilder.KillingBlow(target.Name.TextValue, actionId));
                }

                break;
        }
    }

    private static bool IsFriendly(IBattleChara? target)
    {
        if (target == null)
        {
            return false;
        }

        var relation = Actors.RelationOf((BattleChara*)target.Address);
        return relation is not (Relation.Enemy or Relation.None);
    }
}
