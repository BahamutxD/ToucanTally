using System;
using System.Linq;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using ToucanTally.Events;

namespace ToucanTally.Hooks;

/// <summary>One native hook shared by independent diagnostics and opt-in outgoing DoT authority.</summary>
internal sealed unsafe class PeriodicObserver : IDisposable
{
    private readonly Plugin plugin;
    private readonly object gate = new();
    private readonly GroupedDotWindow window = new();
    private readonly GroupedDotWindow hotWindow = new();
    private Hook<StatusManager.Delegates.ProcessHotDot>? hook;
    private volatile bool groupedEnabled;
    private volatile bool groupedHotEnabled;
    private bool recording;
    // Double only periodic diagnostic bounds; other capture buffers stay unchanged.
    internal StructuredCaptureBuffer Buffer { get; } = new(maxRecords: 32768, maxCharacters: 8 * 1024 * 1024);
    internal bool Enabled => recording;
    internal bool GroupedEnabled => groupedEnabled;
    internal bool GroupedHotEnabled => groupedHotEnabled;
    internal string State { get; private set; } = "Off (not installed)";
    internal string GroupedState
    {
        get
        {
            lock (gate) return $"Grouped DoT authority: {(GroupedEnabled ? "on" : "off")}; dropped observations: {window.Dropped}; groups settled: {settled}; events emitted: {emitted}";
        }
    }
    internal string GroupedHotState
    {
        get
        {
            lock (gate) return $"Grouped HoT authority: {(GroupedHotEnabled ? "on" : "off")}; dropped observations: {hotWindow.Dropped}; groups settled: {hotSettled}; events emitted: {hotEmitted}";
        }
    }
    private long settled, emitted, hotSettled, hotEmitted;

    internal PeriodicObserver(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.Framework.Update += OnUpdate;
    }

    private bool EnsureHook()
    {
        try
        {
            var address = StatusManager.Addresses.ProcessHotDot.Value;
            if (address == 0) { State = "ProcessHotDot address unavailable"; return false; }
            hook ??= Plugin.GameInteropProvider.HookFromAddress<StatusManager.Delegates.ProcessHotDot>(address, Observe);
            if (!hook.IsEnabled) hook.Enable();
            return hook.IsEnabled;
        }
        catch (Exception ex)
        {
            State = "ProcessHotDot setup failed";
            Plugin.Log.Error(ex, "Periodic hook setup failed.");
            return false;
        }
    }

    // Switch at an encounter boundary, not during combat. Disabling never emits a
    // pending group through both authorities. A boundary may discard pending ticks.
    internal void SetGrouped(bool enabled)
    {
        if (enabled == GroupedEnabled) return;
        if (enabled && !EnsureHook()) return;
        lock (gate)
        {
            if (recording) Buffer.MarkIncomplete();
            window.Clear();
            plugin.EventBuilder.ClearGroupedCalibration();
            groupedEnabled = enabled;
            settled = emitted = 0;
        }
        ReleaseIdleHook();
    }

    internal void SetGroupedHot(bool enabled)
    {
        if (enabled == GroupedHotEnabled) return;
        if (enabled && !EnsureHook()) return;
        lock (gate)
        {
            if (recording) Buffer.MarkIncomplete();
            hotWindow.Clear();
            plugin.EventBuilder.ClearGroupedHotCalibration();
            groupedHotEnabled = enabled;
            hotSettled = hotEmitted = 0;
        }
        ReleaseIdleHook();
    }

    internal void Start()
    {
        if (recording || !EnsureHook()) return;
        lock (gate)
        {
            Buffer.Start();
            recording = true;
            Record(new PeriodicObservation { Stage = ObservationStage.Start, AtMs = Environment.TickCount64,
                Source = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0, GroupedEnabled = GroupedEnabled, GroupedHotEnabled = GroupedHotEnabled });
            State = "Observing ProcessHotDot";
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
            if ((GroupedEnabled || GroupedHotEnabled || Buffer.Active) && target != null && value > 0)
            {
                lock (gate)
                {
                    var at = Environment.TickCount64;
                    var id = target->EntityId;
                    long? groupId = null;
                    var local = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
                    // Mode 3 carries repeating and one-shot delayed damage. Keep raw
                    // observations of both, but leave confirmed delayed impacts to
                    // the named screen-damage path. HoTs use a separate opt-in window.
                    if (GroupedEnabled && tickMode == 3 && local != 0 && id != local
                        && !PeriodicEvidence.IsDelayedDamage(statusId))
                    {
                        plugin.Names.ObservePeriodic(statusId, false);
                        var source = PeriodicOwnership.NormalizeSource(sourceEntityId);
                        if (window.Add(id, at, new GroupedPeriodicTick(source, statusId, value,
                            EventBuilder.SourceOwner(source)), () => plugin.EventBuilder.SnapshotDots(id)))
                            groupId = window.Id;
                        else Buffer.MarkIncomplete();
                    }
                    uint? missingHp = null;
                    // Triggered mode-4 heals retain named screen authority. Preserve raw diagnostics.
                    if (GroupedHotEnabled && tickMode == 4 && local != 0
                        && !PeriodicEvidence.IsTriggeredHeal(statusId))
                    {
                        plugin.Names.ObservePeriodic(statusId, true);
                        var source = PeriodicOwnership.NormalizeSource(sourceEntityId);
                        if (Plugin.ObjectTable.SearchByEntityId(id) is Dalamud.Game.ClientState.Objects.Types.IBattleChara actor && actor.MaxHp > 0)
                            missingHp = actor.MaxHp > actor.CurrentHp ? actor.MaxHp - actor.CurrentHp : 0u;
                        if (hotWindow.Add(id, at, new GroupedPeriodicTick(source, statusId, value,
                            EventBuilder.SourceOwner(source)), () => plugin.EventBuilder.SnapshotHots(id), missingHp))
                            groupId = hotWindow.Id;
                        else Buffer.MarkIncomplete();
                    }
                    if (Buffer.Active)
                        Record(new PeriodicObservation { Stage = ObservationStage.Native, AtMs = at,
                            Target = id, Status = statusId, Mode = tickMode, Amount = value,
                            Source = sourceEntityId, DamageType = damageType, GroupedEnabled = GroupedEnabled,
                            WindowId = groupId, GroupedHotEnabled = GroupedHotEnabled, MissingHp = missingHp });
                }
            }
        }
        catch (Exception ex)
        {
            lock (gate) { window.Invalidate(); hotWindow.Invalidate(); }
            Buffer.MarkIncomplete();
            Plugin.Log.Error(ex, "Periodic observer failed.");
        }
        finally
        {
            hook!.Original(manager, target, statusId, tickMode, value, sourceEntityId, damageType);
        }
    }

    private void OnUpdate(IFramework framework)
    {
        if (!GroupedEnabled && !GroupedHotEnabled) return;
        lock (gate)
        {
            if (!GroupedEnabled && !GroupedHotEnabled) return;
            try
            {
                if (GroupedEnabled)
                foreach (var group in window.Drain())
                {
                    settled++;
                    plugin.EventBuilder.LearnIsolatedDot(group.Target, group.Effects, group.Ticks, group.Recovered);
                    long ownOutput = 0;
                    var combined = GroupedPeriodicAttribution.CombinedCandidates(group.Allocations);
                    if (combined.Length > 0)
                    {
                        var combat = plugin.EventBuilder.BuildCombinedGroupedDot(group.Target, combined);
                        plugin.Overlay.Enqueue(combat);
                        emitted++;
                        ownOutput += combat.Amount;
                    }
                    foreach (var allocation in group.Allocations)
                    {
                        plugin.EventBuilder.LearnGroupedDot(group.Target, allocation, group.Ticks, group.Recovered);
                        // Preserve unusually large grouped totals without overflowing CombatEvent.Amount.
                        if (allocation.Owner != PeriodicOwner.Yours || combined.Contains(allocation)) continue;
                        var remaining = allocation.Amount;
                        while (remaining > 0)
                        {
                            var part = Math.Min(remaining, (long)uint.MaxValue);
                            var combat = plugin.EventBuilder.BuildGroupedDot(group.Target, allocation with { Amount = part }, group.Recovered);
                            if (combat != null)
                            {
                                plugin.Overlay.Enqueue(combat);
                                emitted++;
                                ownOutput += combat.Amount;
                            }
                            remaining -= part;
                        }
                    }
                    if (Buffer.Active)
                        Record(new PeriodicObservation { Stage = ObservationStage.Group, AtMs = Environment.TickCount64,
                            Target = group.Target, Mode = 3, WindowId = group.WindowId, GroupedEnabled = true,
                            GroupedTicks = group.Ticks, Effects = group.Effects, Allocations = group.Allocations,
                            Recovered = group.Recovered, GroupedOutput = ownOutput });
                }
            }
            catch (Exception ex)
            {
                window.Invalidate();
                Buffer.MarkIncomplete();
                Plugin.Log.Error(ex, "Grouped DoT update failed.");
            }
            if (GroupedHotEnabled) DrainHots();
        }
    }

    private void DrainHots()
    {
        try
        {
            var local = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
            foreach (var group in hotWindow.Drain(healing: true))
            {
                hotSettled++;
                var onLocal = local != 0 && group.Target == local;
                var overheals = GroupedHotAttribution.Overheals(group.Allocations, group.MissingHp);
                long output = 0, overOutput = 0;
                for (var i = 0; i < group.Allocations.Length; i++)
                {
                    var allocation = group.Allocations[i];
                    plugin.EventBuilder.LearnGroupedHot(group.Target, allocation, group.Ticks, group.Recovered);
                    if (!GroupedHotAttribution.Visible(allocation, onLocal)) continue;
                    var remaining = allocation.Amount;
                    var remainingOver = overheals[i];
                    while (remaining > 0)
                    {
                        var part = Math.Min(remaining, (long)uint.MaxValue);
                        var over = Math.Min(part, remainingOver);
                        var combat = plugin.EventBuilder.BuildGroupedHot(group.Target, allocation with { Amount = part },
                            (uint)over, onLocal, !group.MissingHp.HasValue, group.Recovered);
                        if (combat != null)
                        {
                            plugin.Overlay.Enqueue(combat);
                            hotEmitted++;
                            output += combat.Amount;
                            overOutput += combat.Overheal;
                        }
                        remaining -= part;
                        remainingOver -= over;
                    }
                }
                if (Buffer.Active)
                    Record(new PeriodicObservation { Stage = ObservationStage.Group, AtMs = Environment.TickCount64,
                        Target = group.Target, Mode = 4, WindowId = group.WindowId, GroupedEnabled = GroupedEnabled,
                        GroupedHotEnabled = true, GroupedTicks = group.Ticks, Effects = group.Effects,
                        Allocations = group.Allocations, Recovered = group.Recovered, MissingHp = group.MissingHp,
                        GroupedOutput = output, GroupedOverhealOutput = overOutput });
            }
        }
        catch (Exception ex)
        {
            hotWindow.Invalidate();
            Buffer.MarkIncomplete();
            Plugin.Log.Error(ex, "Grouped HoT update failed.");
        }
    }

    private void ReleaseIdleHook()
    {
        if (recording || GroupedEnabled || GroupedHotEnabled) return;
        try { if (hook?.IsEnabled == true) hook.Disable(); }
        catch (Exception ex) { Plugin.Log.Error(ex, "Periodic observer disable failed."); State = "Observer disable failed"; }
    }

    internal void Stop()
    {
        lock (gate)
        {
            if (recording)
            {
                Record(new PeriodicObservation { Stage = ObservationStage.End, AtMs = Environment.TickCount64,
                    GroupedEnabled = GroupedEnabled, GroupedHotEnabled = GroupedHotEnabled });
                Buffer.Stop();
                recording = false;
                State = "Stopped";
            }
        }
        ReleaseIdleHook();
    }

    internal void Invalidate(bool keepAuthority = false)
    {
        lock (gate)
        {
            if (Buffer.Active) Buffer.MarkIncomplete();
            if (!keepAuthority) { groupedEnabled = false; groupedHotEnabled = false; }
            window.Clear();
            hotWindow.Clear();
            settled = emitted = hotSettled = hotEmitted = 0;
            plugin.EventBuilder.ClearGroupedCalibration();
            plugin.EventBuilder.ClearGroupedHotCalibration();
            // End the capture under the same lock as collection. A zone change
            // clears evidence, not the selected native output authority.
            if (recording)
            {
                Record(new PeriodicObservation { Stage = ObservationStage.End, AtMs = Environment.TickCount64,
                    GroupedEnabled = GroupedEnabled, GroupedHotEnabled = GroupedHotEnabled });
                Buffer.Stop();
                recording = false;
                State = "Stopped at lifecycle boundary";
            }
        }
        ReleaseIdleHook();
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
        Invalidate();
        hook?.Dispose();
        hook = null;
    }
}
