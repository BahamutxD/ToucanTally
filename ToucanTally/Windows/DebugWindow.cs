using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace ToucanTally.Windows;

internal sealed class DebugWindow : Window
{
    private readonly Plugin plugin;
    private string filter = string.Empty;
    private bool autoScroll = true;
    private int testValue = 1234;

    public DebugWindow(Plugin plugin)
        : base("ToucanTally Extended debug")
    {
        this.plugin = plugin;
        Size = new Vector2(900, 700);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        DrawHooks();
        DrawPerformance();
        DrawValidationCapture();
        DrawPeriodicObserver();
        DrawLogging();
        DrawSettings();
        DrawTests();
        DrawLog();
    }

    private void DrawHooks()
    {
        if (!ImGui.CollapsingHeader("Hooks", ImGuiTreeNodeFlags.DefaultOpen))
        {
            return;
        }

        var screenLog = plugin.ScreenLogHook;
        var effects = plugin.ActionEffectHook;

        var kindEnabled = screenLog.KindEnabled;
        if (ImGui.Checkbox($"AddToScreenLogWithScreenLogKind ({screenLog.KindHookState})", ref kindEnabled))
        {
            screenLog.SetKindEnabled(kindEnabled);
        }

        ImGui.TextUnformatted($"    calls={screenLog.KindCalls} swallowed={screenLog.KindSwallowed} events={screenLog.EventsBuilt}");

        var messageEnabled = screenLog.MessageEnabled;
        if (ImGui.Checkbox($"AddToScreenLogWithLogMessageId ({screenLog.MessageHookState})", ref messageEnabled))
        {
            screenLog.SetMessageEnabled(messageEnabled);
        }

        ImGui.TextUnformatted($"    calls={screenLog.MessageCalls}");

        var entryEnabled = screenLog.EntryEnabled;
        if (ImGui.Checkbox($"AddScreenLogEntry ({screenLog.EntryHookState})", ref entryEnabled))
        {
            screenLog.SetEntryEnabled(entryEnabled);
        }

        ImGui.TextUnformatted($"    calls={screenLog.EntryCalls} orphans={screenLog.EntryOrphans}");

        var effectsEnabled = effects.Enabled;
        if (ImGui.Checkbox($"ActionEffectHandler.Receive ({effects.HookState})", ref effectsEnabled))
        {
            effects.SetEnabled(effectsEnabled);
        }

        ImGui.TextUnformatted($"    calls={effects.Calls}");
        ImGui.TextUnformatted($"FlyTextCreated: calls={plugin.FlyTextHook.Calls}");

        // Experimental and listen-only: records the server's tick messages so who caused a damage / heal over time
        // tick can be read from the log. Nothing is hooked while this is Off.
        var net = plugin.ActorControlHook;
        var modeNames = new[] { "Off", "Ticks only", "Everything (very many lines)" };
        ImGui.SetNextItemWidth(260);
        using (var modeCombo = ImRaii.Combo($"Capture network tick messages ({net.HookState})", modeNames[(int)net.Mode]))
        {
            if (modeCombo)
            {
                for (var i = 0; i < modeNames.Length; i++)
                {
                    if (ImGui.Selectable(modeNames[i], i == (int)net.Mode))
                    {
                        net.SetMode((Hooks.NetCaptureMode)i);
                    }
                }
            }
        }

        ImGui.TextUnformatted($"    calls={net.Calls} captured={net.Captured} (lines appear in the log below as [Net]; turn logging on)");
    }

    private void DrawPerformance()
    {
        if (!ImGui.CollapsingHeader("Overlay performance")) return;
        var profile = plugin.Overlay.Profile;
        if (profile.Active)
        {
            if (ImGui.Button("Stop measurement")) profile.Stop();
        }
        else
        {
            if (ImGui.Button("Start fresh measurement")) profile.Start();
        }
        ImGui.SameLine();
        if (ImGui.Button("Copy performance summary"))
            ImGui.SetClipboardText(profile.Describe());

        ImGui.TextDisabled("Off by default. Close this window while measuring; disable preview and event logging.");
        ImGui.TextUnformatted(profile.Describe());
        ImGui.TextDisabled("Routed lines are not necessarily drawn. Capacity drops count waiting lines evicted by the existing per-stream limit.");
    }

    private void DrawValidationCapture()
    {
        if (!ImGui.CollapsingHeader("Validation recording")) return;
        var capture = plugin.EventLog.ValidationCapture;
        if (capture.Active)
        {
            if (ImGui.Button("Stop recording")) capture.Stop();
        }
        else
        {
            if (ImGui.Button("Start fresh recording")) capture.Start();
        }
        ImGui.SameLine();
        using (ImRaii.Disabled(capture.Active))
        {
            if (ImGui.Button("Copy recording")) ImGui.SetClipboardText(capture.Dump());
        }

        ImGui.TextUnformatted(capture.Describe());
        ImGui.TextDisabled("Records structured combat output without enabling general logging. Stop after pending text finishes.");
        ImGui.TextDisabled("For correlation operations, also arm the correlation capture under Logging before the recording begins.");
        ImGui.TextDisabled("No files are written; a fresh recording replaces the previous one.");
    }

    private void DrawPeriodicObserver()
    {
        if (!ImGui.CollapsingHeader("Alliance periodic diagnostics")) return;
        var observer = plugin.PeriodicObserver;
        if (observer.Enabled)
        {
            if (ImGui.Button("Stop periodic observation")) observer.Stop();
        }
        else if (ImGui.Button("Start periodic observation")) observer.Start();
        ImGui.SameLine();
        using (ImRaii.Disabled(observer.Enabled))
        {
            if (ImGui.Button("Copy periodic observation")) ImGui.SetClipboardText(observer.Buffer.Dump());
        }
        ImGui.TextUnformatted(observer.State);
        ImGui.TextUnformatted(observer.Buffer.Describe());
        ImGui.TextDisabled("Observation itself is read-only. Start in the encounter zone; stop after a short fight.");
        var grouped = plugin.Configuration.UseGroupedDots;
        using (ImRaii.Disabled(observer.Enabled))
        {
            if (ImGui.Checkbox("Use grouped DoT engine (experimental)", ref grouped))
            {
                plugin.Configuration.UseGroupedDots = grouped;
                observer.SetGrouped(grouped);
                plugin.SaveConfiguration();
            }
            if (grouped && !observer.GroupedEnabled)
            {
                ImGui.TextUnformatted("Grouped hook unavailable; legacy fallback active.");
                if (ImGui.Button("Retry grouped DoT hook")) observer.SetGrouped(true);
            }
        }
        ImGui.TextUnformatted(observer.GroupedState);
        var groupedHot = plugin.Configuration.UseGroupedHots;
        using (ImRaii.Disabled(observer.Enabled))
        {
            if (ImGui.Checkbox("Use grouped HoT engine (experimental)", ref groupedHot))
            {
                plugin.Configuration.UseGroupedHots = groupedHot;
                observer.SetGroupedHot(groupedHot);
                plugin.SaveConfiguration();
            }
            if (groupedHot && !observer.GroupedHotEnabled)
            {
                ImGui.TextUnformatted("Grouped HoT hook unavailable; legacy fallback active.");
                if (ImGui.Button("Retry grouped HoT hook")) observer.SetGroupedHot(true);
            }
        }
        ImGui.TextUnformatted(observer.GroupedHotState);
        ImGui.TextDisabled("Grouped HoTs use estimated overheal from pre-tick HP. Named direct heals retain their existing path.");
        ImGui.TextDisabled("Saved across reloads and zones. Switch only outside combat. Combined amounts remain estimates.");
    }

    private void DrawLogging()
    {
        if (!ImGui.CollapsingHeader("Logging"))
        {
            return;
        }

        var configuration = plugin.Configuration;
        var changed = false;

        var enabled = plugin.EventLog.Enabled;
        if (ImGui.Checkbox("Enable event log (off at every load)", ref enabled))
        {
            if (!enabled) plugin.StopCorrelationCapture();
            plugin.EventLog.Enabled = enabled;
        }

        using var disabled = ImRaii.Disabled(!enabled);

        // Keeps a busy fight from filling the log: only lines with one of these words are recorded.
        var captureFilter = plugin.EventLog.CaptureFilter;
        ImGui.SetNextItemWidth(260);
        if (ImGui.InputText("Only record lines containing (; between words)", ref captureFilter, 128))
        {
            plugin.EventLog.CaptureFilter = captureFilter;
        }

        ImGui.TextDisabled("For the DoT/HoT test, type:  Tick;Status;Net");

        var combatCapture = plugin.EventLog.CaptureCombatEvents;
        if (ImGui.Checkbox("Capture structured combat events (built and displayed)", ref combatCapture))
            plugin.EventLog.CaptureCombatEvents = combatCapture;
        ImGui.TextDisabled("Use CombatCapture in the capture filter for comparison logs.");

        var correlationCapture = plugin.CorrelationCaptureArmed || plugin.EventLog.CorrelationActive;
        if (ImGui.Checkbox("Capture correlation operations (start at next zone/login)", ref correlationCapture))
        {
            if (correlationCapture) plugin.ArmCorrelationCapture();
            else plugin.StopCorrelationCapture();
        }
        ImGui.TextDisabled(plugin.EventLog.CorrelationActive ? "Correlation capture active; uncheck to finish."
            : plugin.CorrelationCaptureArmed ? "Armed; change zone to start with empty caches." : "Correlation capture off.");
        ImGui.TextDisabled("Use CorrelationCapture in the filter and mirror to Dalamud log.");

        var toDalamud = configuration.LogToDalamud;
        changed |= ImGui.Checkbox("Mirror to Dalamud log (/xllog)", ref toDalamud);
        configuration.LogToDalamud = toDalamud;

        var kind = configuration.LogScreenLogKind;
        changed |= ImGui.Checkbox("Screen log entry points", ref kind);
        configuration.LogScreenLogKind = kind;

        var entry = configuration.LogScreenLogEntry;
        changed |= ImGui.Checkbox("Screen log queue entries", ref entry);
        configuration.LogScreenLogEntry = entry;

        var effects = configuration.LogActionEffects;
        changed |= ImGui.Checkbox("Action effect packets", ref effects);
        configuration.LogActionEffects = effects;

        var created = configuration.LogFlyTextCreated;
        changed |= ImGui.Checkbox("FlyTextCreated events", ref created);
        configuration.LogFlyTextCreated = created;

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    private void DrawSettings()
    {
        if (!ImGui.CollapsingHeader("Game settings that touch fly text"))
        {
            return;
        }

        using var table = ImRaii.Table("settings", 2, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg);
        if (table)
        {
            foreach (var (name, value) in GameSettings.Current())
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(name);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(value);
            }
        }
    }

    private void DrawTests()
    {
        if (!ImGui.CollapsingHeader("Tests"))
        {
            return;
        }

        ImGui.SetNextItemWidth(120);
        ImGui.InputInt("Value", ref testValue);

        if (ImGui.Button("Damage on self"))
        {
            plugin.ScreenLogHook.FireTestEvent(FlyTextKind.Damage, testValue);
        }

        ImGui.SameLine();
        if (ImGui.Button("Heal on self"))
        {
            plugin.ScreenLogHook.FireTestEvent(FlyTextKind.Healing, testValue);
        }

        ImGui.SameLine();
        if (ImGui.Button("Crit on self"))
        {
            plugin.ScreenLogHook.FireTestEvent(FlyTextKind.DamageCrit, testValue);
        }
    }

    private void DrawLog()
    {
        if (!ImGui.CollapsingHeader("Event log", ImGuiTreeNodeFlags.DefaultOpen))
        {
            return;
        }

        if (ImGui.Button("Clear"))
        {
            plugin.EventLog.Clear();
        }

        ImGui.SameLine();
        if (ImGui.Button("Copy all"))
        {
            ImGui.SetClipboardText(plugin.EventLog.Dump());
        }

        ImGui.SameLine();
        ImGui.Checkbox("Auto scroll", ref autoScroll);

        ImGui.SameLine();
        ImGui.SetNextItemWidth(200);
        ImGui.InputText("Filter", ref filter, 128);

        using var child = ImRaii.Child("lines", new Vector2(0, 0), true);
        if (child)
        {
            foreach (var line in plugin.EventLog.Snapshot())
            {
                if (filter.Length > 0 && !line.Contains(filter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ImGui.TextUnformatted(line);
            }

            if (autoScroll && ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 5)
            {
                ImGui.SetScrollHereY(1.0f);
            }
        }
    }
}
