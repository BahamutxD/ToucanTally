using System;
using System.Text;

namespace ToucanTally.Events;

/// <summary>Separate bounded structured recording; never writes files or silently rolls off old records.</summary>
internal sealed class StructuredCaptureBuffer
{
    private readonly object gate = new();
    private readonly int maxRecords;
    private readonly int maxCharacters;
    private StringBuilder buffer = new();
    private volatile bool active;
    private bool incomplete;
    private int records;

    internal StructuredCaptureBuffer(int maxRecords = 16384, int maxCharacters = 4 * 1024 * 1024)
    {
        if (maxRecords < 1 || maxCharacters < 1) throw new ArgumentOutOfRangeException();
        this.maxRecords = maxRecords;
        this.maxCharacters = maxCharacters;
    }

    internal bool Active => active;

    internal void Start()
    {
        lock (gate)
        {
            buffer = new StringBuilder();
            records = 0;
            incomplete = false;
            active = true;
        }
    }

    internal void Stop()
    {
        lock (gate) active = false;
    }

    internal void Append(string category, string payload)
    {
        if (!active) return;
        lock (gate)
        {
            if (!active) return;
            // Accept only the two structured capture streams. No unrelated debug or character-name lines.
            if (category != CombatCapture.LogCategory && category != CorrelationCapture.LogCategory) return;
            // '[' + category + '] ' + payload + newline.
            var length = (long)category.Length + payload.Length + 4;
            if (records >= maxRecords || length > maxCharacters - buffer.Length)
            {
                incomplete = true;
                active = false;
                return;
            }

            buffer.Append('[').Append(category).Append("] ").Append(payload).Append('\n');
            records++;
        }
    }

    internal string Dump()
    {
        lock (gate) return buffer.ToString();
    }

    internal string Describe()
    {
        lock (gate)
        {
            var state = incomplete ? "INCOMPLETE: recording capacity reached; repeat with a shorter encounter."
                : active ? "Recording" : records == 0 ? "No recording" : "Recording stopped";
            return FormattableString.Invariant($"{state} {records}/{maxRecords} records, {buffer.Length}/{maxCharacters} characters.");
        }
    }
}
