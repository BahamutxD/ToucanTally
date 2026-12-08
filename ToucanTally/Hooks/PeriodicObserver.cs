using System;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using ToucanTally.Events;

namespace ToucanTally.Hooks;

/// <summary>Optional shadow hook. Never modifies arguments, builds events, or consumes correlation entries.</summary>
internal sealed unsafe class PeriodicObserver : IDisposable
{
    private Hook<StatusManager.Delegates.ProcessHotDot>? hook;
    internal StructuredCaptureBuffer Buffer { get; } = new();
    internal bool Enabled => hook?.IsEnabled == true;
    internal string State { get; private set; } = "Off (not installed)";

    internal void Start()
    {
        if (Enabled) return;
        try
        {
            var address = StatusManager.Addresses.ProcessHotDot.Value;
            if (address == 0) { State = "ProcessHotDot address unavailable"; return; }
            hook ??= Plugin.GameInteropProvider.HookFromAddress<StatusManager.Delegates.ProcessHotDot>(address, Observe);
            hook.Enable();
            Buffer.Start();
            Record(new PeriodicObservation { Stage = ObservationStage.Start, AtMs = Environment.TickCount64,
                Source = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0 });
            State = "Observing ProcessHotDot";
        }
        catch (Exception ex)
        {
            Buffer.MarkIncomplete();
            State = "Observer start failed";
            Plugin.Log.Error(ex, "Periodic observation setup failed.");
            Stop();
        }
    }

    internal void Record(PeriodicObservation observation)
    {
        if (!Buffer.Active) return;
        try { Buffer.Append(PeriodicObservation.LogCategory, observation.Encode()); }
        catch (Exception ex)
        {
            Buffer.MarkIncomplete();
            Plugin.Log.Error(ex, "Periodic observation recording failed.");
        }
    }

    private void Observe(StatusManager* manager, BattleChara* target, uint statusId, int tickMode,
        uint value, uint sourceEntityId, int damageType)
    {
        try
        {
            if (Buffer.Active && target != null && value > 0)
                Record(new PeriodicObservation { Stage = ObservationStage.Native, AtMs = Environment.TickCount64,
                    Target = target->EntityId, Status = statusId, Mode = tickMode, Amount = value,
                    Source = sourceEntityId, DamageType = damageType });
        }
        catch (Exception ex)
        {
            Buffer.MarkIncomplete();
            Plugin.Log.Error(ex, "Periodic observer failed.");
        }
        finally
        {
            hook!.Original(manager, target, statusId, tickMode, value, sourceEntityId, damageType);
        }
    }

    internal void Stop()
    {
        Record(new PeriodicObservation { Stage = ObservationStage.End, AtMs = Environment.TickCount64 });
        Buffer.Stop();
        try { if (Enabled) hook!.Disable(); }
        catch (Exception ex) { Plugin.Log.Error(ex, "Periodic observer disable failed."); State = "Observer disable failed"; return; }
        if (State == "Observing ProcessHotDot") State = "Stopped";
    }

    internal void Invalidate()
    {
        if (Buffer.Active) Buffer.MarkIncomplete();
        Stop();
    }

    public void Dispose()
    {
        Invalidate();
        hook?.Dispose();
        hook = null;
    }
}
