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
        public uint Source, Action, MaxHp;
        public int Percent;
        public int LastLoggedPercent;
        public bool Own, Ambiguous, HasHeal;
        public long At;
    }
    private readonly Plugin plugin;
    private readonly Dictionary<uint, Pending> pending = new();
    private readonly List<uint> scratch = new();
    public ShieldTracker(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.Framework.Update += Update;
    }
    public void Dispose() => Plugin.Framework.Update -= Update;

    public void Observe(IBattleChara target, uint source, uint action, bool own, bool hasHeal)
    {
        var now = Environment.TickCount64;
        var targetId = target.EntityId;
        if (pending.TryGetValue(targetId, out var previous) && now - previous.At <= 3000)
        {
            if (previous.Source != source || previous.Action != action) previous.Ambiguous = true;
            previous.HasHeal |= hasHeal;
            return;
        }
        var maxHp = target.MaxHp;
        var percent = target.ShieldPercentage;
        pending[targetId] = new Pending { Source = source, Action = action, Own = own, HasHeal = hasHeal,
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
                if (now - p.At > 3000 || Plugin.ObjectTable.SearchByEntityId(id) is not IBattleChara target || target.MaxHp != p.MaxHp)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Expired action={p.Action} target={id:X} baseline={p.Percent}% last={p.LastLoggedPercent}% ambiguous={p.Ambiguous}");
                    scratch.Add(id);
                    continue;
                }
                var percent = (int)target.ShieldPercentage;
                if (percent != p.LastLoggedPercent)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Gauge action={p.Action} target={id:X} {p.LastLoggedPercent}% -> {percent}% after {now - p.At}ms ambiguous={p.Ambiguous}");
                    p.LastLoggedPercent = percent;
                }
                // A loss of barrier invalidates the original baseline. A later
                // increase cannot safely be assigned to this pending action.
                if (percent < p.Percent)
                {
                    if (plugin.EventLog.Enabled) plugin.EventLog.Add("Shield", $"Discarded action={p.Action} target={id:X}: gauge fell before confirmation");
                    scratch.Add(id);
                    continue;
                }
                if (percent == p.Percent) continue;
                scratch.Add(id);
                if (local == 0 || p.Ambiguous || (!p.Own && id != local)) continue;
                var amount = (uint)((ulong)p.MaxHp * (uint)(percent - p.Percent) / 100);
                if (amount == 0) continue;
                plugin.Overlay.Enqueue(new CombatEvent
                {
                    Category = id == local ? EventCategory.IncomingShield : EventCategory.OutgoingShield,
                    Label = "~" + plugin.Names.ActionName(ActionType.Action, p.Action),
                    IconId = plugin.Names.ActionIcon(ActionType.Action, p.Action),
                    Amount = amount,
                    SourceId = p.Source,
                    TargetId = id,
                    ActionId = p.Action,
                    PureShield = !p.HasHeal,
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
