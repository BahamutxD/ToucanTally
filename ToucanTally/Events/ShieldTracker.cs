using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace ToucanTally.Events;

/// <summary>Estimates net barrier gains from the character shield gauge, never individual barrier strength.</summary>
internal sealed class ShieldTracker : IDisposable
{
    private sealed class Pending
    {
        public ShieldAttribution Attribution;
        public uint MaxHp;
        public int Percent;
        public int LastLoggedPercent;
        public long At;
    }
    private readonly Plugin plugin;
    private readonly Dictionary<uint, Pending> pending = new();
    private readonly List<uint> scratch = new();
    internal ShieldPairingExpectations PairingExpectations { get; } = new();
    public ShieldTracker(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.Framework.Update += Update;
    }
    public void Dispose() => Plugin.Framework.Update -= Update;
    public void Clear()
    {
        pending.Clear();
        scratch.Clear();
        PairingExpectations.Clear();
    }

    public void Observe(IBattleChara target, uint source, uint action, long executionId, bool own, bool hasHeal)
    {
        var now = Environment.TickCount64;
        var targetId = target.EntityId;
        var maxHp = target.MaxHp;
        // Observe barrier evidence before the native action handler emits its heal text.
        if (hasHeal) PairingExpectations.Observe(executionId, source, targetId, action, now);
        if (pending.TryGetValue(targetId, out var previous) && ShieldAttribution.IsCurrent(previous.At, now)
            && previous.MaxHp == maxHp)
        {
            previous.Attribution.Merge(source, action, executionId, own, hasHeal);
            return;
        }
        var percent = target.ShieldPercentage;
        pending[targetId] = new Pending { Attribution = new ShieldAttribution(source, action, executionId, own, hasHeal),
            MaxHp = maxHp, Percent = percent, LastLoggedPercent = percent, At = now };
        if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Observe action={action} target={targetId:X} gauge={percent}% maxHP={maxHp}");
    }

    private void Update(IFramework framework)
    {
        try
        {
            if (pending.Count == 0) return;
            var now = Environment.TickCount64;
            var local = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
            scratch.Clear();
            foreach (var (id, p) in pending)
            {
                if (!ShieldAttribution.IsCurrent(p.At, now) || Plugin.ObjectTable.SearchByEntityId(id) is not IBattleChara target || target.MaxHp != p.MaxHp)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Expired action={p.Attribution.Action} target={id:X} baseline={p.Percent}% last={p.LastLoggedPercent}% ambiguous={p.Attribution.Ambiguous}");
                    scratch.Add(id);
                    continue;
                }
                var percent = (int)target.ShieldPercentage;
                if (percent != p.LastLoggedPercent)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Gauge action={p.Attribution.Action} target={id:X} {p.LastLoggedPercent}% -> {percent}% after {now - p.At}ms ambiguous={p.Attribution.Ambiguous}");
                    p.LastLoggedPercent = percent;
                }
                // A loss of barrier invalidates the original baseline. A later
                // increase cannot safely be assigned to this pending action.
                if (percent < p.Percent)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Discarded action={p.Attribution.Action} target={id:X}: gauge fell before confirmation");
                    scratch.Add(id);
                    continue;
                }
                if (percent == p.Percent) continue;
                scratch.Add(id);
                if (!p.Attribution.CanDisplay(local, id)) continue;
                var amount = ShieldAttribution.EstimateGain(p.MaxHp, p.Percent, percent);
                if (amount == 0) continue;
                plugin.Overlay.Enqueue(new CombatEvent
                {
                    Category = id == local ? EventCategory.IncomingShield : EventCategory.OutgoingShield,
                    Label = "~" + plugin.Names.ActionName(ActionType.Action, p.Attribution.Action),
                    IconId = plugin.Names.ActionIcon(ActionType.Action, p.Attribution.Action),
                    Amount = amount,
                    SourceId = p.Attribution.Source,
                    TargetId = id,
                    ActionId = p.Attribution.Action,
                    ExecutionId = p.Attribution.ExecutionId,
                    PureShield = !p.Attribution.HasHeal,
                    SupportMergeSource = p.Attribution.Owned ? p.Attribution.Source : 0u,
                    SupportObservedAt = now,
                    Actor = id == local ? string.Empty : target.Name.TextValue,
                });
            }
            foreach (var id in scratch) pending.Remove(id);
        }
        catch (Exception ex)
        {
            pending.Clear();
            Plugin.Log.Error(ex, "Shield tracker update failed.");
        }
    }
}
