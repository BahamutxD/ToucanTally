using System;
using System.Collections.Generic;
using System.Text;

namespace ToucanTally.Events;

/// <summary>
/// Keeps the last few hundred debug messages for the debug window, and can also copy them to Dalamud's log (/xllog).
/// It is off after every load, and messages are thrown away until you switch it on in the debug window.
/// The game hooks and the drawing code can write to it at the same time.
/// </summary>
internal sealed class EventLog
{
    private readonly Plugin plugin;
    private readonly LinkedList<string> lines = new();
    private readonly object gate = new();

    public EventLog(Plugin plugin)
    {
        this.plugin = plugin;
    }

    public bool Enabled { get; set; }
    public bool CaptureCombatEvents { get; set; }
    internal StructuredCaptureBuffer ValidationCapture { get; } = new();
    private Guid correlationSession;
    private long correlationSequence;
    public bool CorrelationActive => correlationSession != Guid.Empty;

    public void BeginCorrelation()
    {
        if (!Enabled || CorrelationActive) return;
        correlationSession = Guid.NewGuid();
        correlationSequence = 0;
        RecordCorrelation(new CorrelationStep { Operation = CorrelationOperation.Start, AtMs = Environment.TickCount64 });
    }

    public void EndCorrelation()
    {
        if (!CorrelationActive) return;
        RecordCorrelation(new CorrelationStep { Operation = CorrelationOperation.End, AtMs = Environment.TickCount64 });
        correlationSession = Guid.Empty;
    }

    public void RecordCorrelation(CorrelationStep step)
    {
        if (!Enabled || !CorrelationActive) return;
        try
        {
            var record = new CorrelationRecord(CorrelationCapture.Version, correlationSession, ++correlationSequence, step);
            var payload = CorrelationCapture.Encode(record);
            if (ValidationCapture.Active) ValidationCapture.Append(CorrelationCapture.LogCategory, payload);
            Add(CorrelationCapture.LogCategory, payload);
        }
        catch (Exception ex)
        {
            ValidationCapture.MarkIncomplete();
            Plugin.Log.Error(ex, "Structured correlation capture failed.");
        }
    }

    /// <summary>
    /// When not empty, only lines that contain one of these words (separated by ;) are kept, so a busy fight does not
    /// push the lines you are after out of the log. For example "Tick;Status;Net".
    /// </summary>
    public string CaptureFilter { get; set; } = string.Empty;

    private Configuration configuration => plugin.Configuration;

    public void Add(string category, string message)
    {
        if (!Enabled)
        {
            return;
        }

        var line = $"{DateTime.Now:HH:mm:ss.fff} [{category}] {message}";
        if (!PassesCaptureFilter(line))
        {
            return;
        }

        lock (gate)
        {
            lines.AddLast(line);
            while (lines.Count > configuration.LogCapacity)
            {
                lines.RemoveFirst();
            }
        }

        if (configuration.LogToDalamud)
        {
            Plugin.Log.Information("[{Category}] {Message}", category, message);
        }
    }

    // Optional structured diagnostics; never serialize on the normal disabled logging path.
    public void RecordCombat(CombatEvent combatEvent, bool displayed)
    {
        var toLog = Enabled && CaptureCombatEvents;
        var toCapture = ValidationCapture.Active;
        if ((!toLog && !toCapture) || !CombatCapture.IsSupported(combatEvent.Category)) return;
        try
        {
            var payload = CombatCapture.Encode(combatEvent, displayed, Environment.TickCount64);
            if (toCapture) ValidationCapture.Append(CombatCapture.LogCategory, payload);
            if (toLog) Add(CombatCapture.LogCategory, payload);
        }
        catch (Exception ex)
        {
            if (toCapture) ValidationCapture.MarkIncomplete();
            Plugin.Log.Error(ex, "Structured combat capture failed.");
        }
    }

    private bool PassesCaptureFilter(string line)
    {
        var filter = CaptureFilter;
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        var remaining = filter.AsSpan();
        while (!remaining.IsEmpty)
        {
            var separator = remaining.IndexOf(';');
            var term = (separator < 0 ? remaining : remaining[..separator]).Trim();
            if (!term.IsEmpty && line.AsSpan().Contains(term, StringComparison.OrdinalIgnoreCase))
                return true;
            if (separator < 0) break;
            remaining = remaining[(separator + 1)..];
        }

        return false;
    }

    public string[] Snapshot()
    {
        lock (gate)
        {
            var copy = new string[lines.Count];
            lines.CopyTo(copy, 0);
            return copy;
        }
    }

    public string Dump()
    {
        var builder = new StringBuilder();
        foreach (var line in Snapshot())
        {
            builder.AppendLine(line);
        }

        return builder.ToString();
    }

    public void Clear()
    {
        lock (gate)
        {
            lines.Clear();
        }
    }
}
