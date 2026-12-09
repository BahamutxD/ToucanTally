using System;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Network;
using ToucanTally.Events;

namespace ToucanTally.Hooks;

/// <summary>What the capture records.</summary>
internal enum NetCaptureMode
{
    Off,

    /// <summary>Only the messages that are probably damage / heal over time ticks.</summary>
    Ticks,

    /// <summary>Every actor control message. A lot of lines: use the log filter box.</summary>
    All,
}

/// <summary>
/// Listens to the server's damage / heal over time tick messages. The flying text of a tick says nothing about who
/// caused it, but this message does, so each tick is remembered (target, amount, source) for the tick text to look up.
/// It only ever listens: every message is passed on to the game unchanged.
///
/// Message layout, read from a real log: the entity is the one hit, the first value is 0, the second is the amount,
/// the third is the entity id of whoever caused the tick. Category 0x605 is a damage over time tick and 0x604 a heal
/// over time tick (both confirmed from real logs). When a tick finds no message, the older behaviour is kept.
///
/// The capture mode in the debug window only controls what is written to the log.
/// </summary>
internal sealed class ActorControlHook : IDisposable
{
    private delegate void ActorControlDelegate(
        uint entityId,
        uint category,
        uint arg1,
        uint arg2,
        uint arg3,
        uint arg4,
        uint arg5,
        uint arg6,
        uint arg7,
        uint arg8,
        ulong targetId,
        byte isRecorded);

    private const uint DotCategory = 0x605;
    private const uint HotCategory = 0x604;

    /// <summary>Categories that look like damage / heal over time ticks, for the "Ticks only" log mode.</summary>
    private static readonly uint[] TickCategories = [23, 0x603, HotCategory, DotCategory];

    private readonly Plugin plugin;
    private readonly Hook<ActorControlDelegate>? hook;

    public ActorControlHook(Plugin plugin)
    {
        this.plugin = plugin;

        try
        {
            var address = PacketDispatcher.Addresses.HandleActorControlPacket.Value;
            if (address == 0)
            {
                HookState = "address unresolved";
                Plugin.Log.Error("PacketDispatcher.HandleActorControlPacket address is zero.");
                return;
            }

            hook = Plugin.GameInteropProvider.HookFromAddress<ActorControlDelegate>(address, Detour);
            hook.Enable();
            HookState = $"created at {address:X}";
        }
        catch (Exception ex)
        {
            HookState = "failed: " + ex.Message;
            Plugin.Log.Error(ex, "Could not hook the actor control handler.");
        }
    }

    public string HookState { get; private set; } = "not created";

    /// <summary>What is written to the debug log.</summary>
    public NetCaptureMode Mode { get; private set; }

    public long Calls;
    public long Captured;

    public void SetMode(NetCaptureMode mode)
    {
        Mode = mode;
    }

    public void Dispose()
    {
        hook?.Dispose();
    }

    private void Detour(uint entityId, uint category, uint arg1, uint arg2, uint arg3, uint arg4, uint arg5, uint arg6, uint arg7, uint arg8, ulong targetId, byte isRecorded)
    {
        try
        {
            Calls++;
            if (plugin.EventLog.Enabled) plugin.TickMemory.RecordRaw(category, entityId, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8);

            // Remember it before the game handles it, including ticks with an unknown source (0).
            // A missing source is not proof of player ownership.
            if ((category == DotCategory || category == HotCategory) && arg2 > 0)
            {
                plugin.Names.ObservePeriodic(arg1, category == HotCategory);
                uint? missingHp = null;
                if (category == HotCategory && Plugin.ObjectTable.SearchByEntityId(entityId) is Dalamud.Game.ClientState.Objects.Types.IBattleChara actor && actor.MaxHp > 0)
                    missingHp = actor.MaxHp > actor.CurrentHp ? actor.MaxHp - actor.CurrentHp : 0u;
                var source = PeriodicOwnership.NormalizeSource(arg3);
                var share = arg1 == 0 ? plugin.EventBuilder.PeriodicShare(entityId, category == HotCategory) : null;
                var namedOwner = arg1 != 0 && source == 0 ? plugin.EventBuilder.NamedStatusOwner(entityId, arg1) : null;
                var sourceOwner = EventBuilder.SourceOwner(source);
                plugin.TickMemory.Remember(category == DotCategory ? TickKind.Dot : TickKind.Hot, entityId, arg2, source, arg1,
                    share, missingHp, namedOwner, sourceOwner);

                if (plugin.PeriodicObserver.Buffer.Active)
                    plugin.PeriodicObserver.Record(new PeriodicObservation
                    {
                        Stage = ObservationStage.Network, AtMs = Environment.TickCount64,
                        Target = entityId, Amount = arg2, Source = arg3, Status = arg1,
                        Mode = category == DotCategory ? 3 : 4, SourceOwner = sourceOwner,
                        NamedOwner = namedOwner, Own = share?.Own, Total = share?.Total,
                        Fraction = share?.Fraction, OwnedStatus = share?.Status,
                        SourceHasStatus = category == DotCategory && arg1 == 0
                            ? plugin.EventBuilder.HasPeriodicSource(entityId, source) : null,
                    });

                // Raw Net logging below preserves arg3; this normalized observation explains the ownership input.
                if (category == DotCategory && plugin.EventLog.Enabled && Mode != NetCaptureMode.Off)
                    plugin.EventLog.Add("Tick", $"DoT packet at={Environment.TickCount64} target={entityId:X} status={arg1} amount={arg2} rawSource={arg3:X} source={source:X} owner={sourceOwner} namedOwner={namedOwner} snapshot={share.HasValue} own={share?.Own} total={share?.Total} fraction={share?.Fraction:F4} ownedStatus={share?.Status}");
            }

            if (plugin.EventLog.Enabled && (Mode == NetCaptureMode.All || (Mode == NetCaptureMode.Ticks && Array.IndexOf(TickCategories, category) >= 0)))
            {
                Captured++;
                var who = Plugin.ObjectTable.SearchByEntityId(entityId)?.Name.TextValue ?? "?";
                var local = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
                plugin.EventLog.Add(
                    "Net",
                    $"category={category} (0x{category:X}) entity={entityId:X} ({who}{(entityId == local ? ", you" : string.Empty)}) args=[{arg1}, {arg2}, {arg3}, {arg4}, {arg5}, {arg6}, {arg7}, {arg8}] ({arg1:X}, {arg2:X}, {arg3:X}, {arg4:X}) target={targetId:X}");
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "ActorControl handling failed.");
        }

        hook!.Original(entityId, category, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, targetId, isRecorded);
    }
}
