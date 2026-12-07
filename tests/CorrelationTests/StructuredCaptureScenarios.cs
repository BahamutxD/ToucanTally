using System;
using ToucanTally.Events;

internal static class StructuredCaptureScenarios
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Structured capture: " + message);
    }

    public static void Test()
    {
        var buffer = new StructuredCaptureBuffer(maxRecords: 2, maxCharacters: 100);
        buffer.Append(CombatCapture.LogCategory, "{}");
        Check(!buffer.Active && buffer.Dump() == "", "disabled capture ignores records");
        buffer.Start();
        buffer.Append("Other", "not a structured record");
        buffer.Append(CombatCapture.LogCategory, "{}");
        buffer.Append(CorrelationCapture.LogCategory, "{\"sequence\":1}");
        var saved = buffer.Dump();
        Check(saved == "[CombatCapture] {}\n[CorrelationCapture] {\"sequence\":1}\n", "preserve both structured streams, exclude unrelated lines");
        buffer.Append(CombatCapture.LogCategory, "{\"extra\":1}");
        Check(!buffer.Active && buffer.Dump() == StructuredCaptureBuffer.IncompleteMarker + "\n" + saved
            && buffer.Describe().Contains("INCOMPLETE", StringComparison.Ordinal), "record limit preserves prefix and reports incomplete");
        buffer.Stop();
        Check(buffer.Describe().Contains("INCOMPLETE", StringComparison.Ordinal), "stop preserves capacity warning");
        buffer.Start();
        Check(buffer.Active && buffer.Dump() == "" && !buffer.Describe().Contains("INCOMPLETE", StringComparison.Ordinal), "start resets state");
        buffer.Append(CombatCapture.LogCategory, "{}");
        buffer.Stop();
        buffer.Append(CombatCapture.LogCategory, "{\"extra\":2}");
        Check(buffer.Dump() == "[CombatCapture] {}\n" && !buffer.Active, "stopped recording is stable");

        var exact = new StructuredCaptureBuffer(maxRecords: 10, maxCharacters: "[CombatCapture] {}\n".Length);
        exact.Start();
        exact.Append(CombatCapture.LogCategory, "{}");
        Check(exact.Active && exact.Dump() == "[CombatCapture] {}\n", "exact character limit accepted");
        exact.Append(CombatCapture.LogCategory, "{}");
        Check(!exact.Active && exact.Dump() == StructuredCaptureBuffer.IncompleteMarker + "\n[CombatCapture] {}\n"
            && exact.Describe().Contains("INCOMPLETE", StringComparison.Ordinal), "character overflow stops without rolling");
        exact.Start();
        exact.MarkIncomplete();
        Check(!exact.Active && exact.Dump() == StructuredCaptureBuffer.IncompleteMarker + "\n", "capture failure marks recording incomplete");
        void Reject(Action decode)
        {
            try { decode(); }
            catch (FormatException) { return; }
            throw new InvalidOperationException("Incomplete recording was accepted");
        }
        Reject(() => CombatCapture.DecodeLine(StructuredCaptureBuffer.IncompleteMarker));
        Reject(() => CorrelationCapture.DecodeLine(StructuredCaptureBuffer.IncompleteMarker));
        Console.WriteLine("Bounded structured recording regression tests passed.");
    }
}
