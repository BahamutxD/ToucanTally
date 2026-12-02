using System;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Network;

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
/// EXPERIMENTAL, off by default, and only ever listens: it passes every message on to the game unchanged.
///
/// The flying text of a damage or heal over time tick says nothing about who caused it, but the server's own tick
/// message does (the ACT log has a source id on its tick line). This hook only writes those messages to the debug
/// log, so the layout of the tick message can be checked against the real game before the addon relies on it.
/// The hook is created the first time a capture mode is chosen, so nothing at all is hooked while it stays Off.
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

    /// <summary>Categories that look like damage / heal over time ticks (23, and the 0x603 / 0x605 pair).</summary>
    private static readonly uint[] TickCategories = [23, 0x603, 0x605];

    private readonly Plugin plugin;
    private Hook<ActorControlDelegate>? hook;

    public ActorControlHook(Plugin plugin)
    {
        this.plugin = plugin;
    }

    public string HookState { get; private set; } = "not created";
    public NetCaptureMode Mode { get; private set; }
    public long Calls;
    public long Captured;

    public void SetMode(NetCaptureMode mode)
    {
        Mode = mode;
        if (mode == NetCaptureMode.Off)
        {
            hook?.Disable();
            return;
        }

        if (hook == null)
        {
            try
            {
                var address = PacketDispatcher.Addresses.HandleActorControlPacket.Value;
                if (address == 0)
                {
                    HookState = "address unresolved";
                    Mode = NetCaptureMode.Off;
                    return;
                }

                hook = Plugin.GameInteropProvider.HookFromAddress<ActorControlDelegate>(address, Detour);
                HookState = $"created at {address:X}";
            }
            catch (Exception ex)
            {
                HookState = "failed: " + ex.Message;
                Mode = NetCaptureMode.Off;
                Plugin.Log.Error(ex, "Could not hook the actor control handler.");
                return;
            }
        }

        hook.Enable();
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
            if (Mode == NetCaptureMode.All || (Mode == NetCaptureMode.Ticks && Array.IndexOf(TickCategories, category) >= 0))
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
            Plugin.Log.Error(ex, "ActorControl capture failed.");
        }

        hook!.Original(entityId, category, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, targetId, isRecorded);
    }
}
