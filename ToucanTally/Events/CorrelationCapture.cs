using System;
using System.Text.Json;

namespace ToucanTally.Events;

internal enum CorrelationOperation
{
    Start, End, CastRemember, CastTake, CastRecover, TickRemember, TickHasMatch, TickTake,
    HealRemember, HealHasMatch, HealTake,
}

internal readonly record struct CorrelationShare(int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)
{
    public static CorrelationShare? From((int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses)? share)
        => share is { } value ? new(value.Own, value.Total, value.Status, value.Fraction, value.OwnedStatuses) : null;

    public (int Own, int Total, uint Status, double Fraction, uint[]? OwnedStatuses) ToTuple()
        => (Own, Total, Status, Fraction, OwnedStatuses);
}

internal readonly record struct CorrelationResult
{
    public bool Found { get; init; }
    public long Id { get; init; }
    public int Count { get; init; }
    public int CombinedHealHits { get; init; }
    public uint Source { get; init; }
    public uint Action { get; init; }
    public uint Status { get; init; }
    public uint Overheal { get; init; }
    public bool FromPlayer { get; init; }
    public CorrelationShare? Share { get; init; }
    public uint? MissingHp { get; init; }
    public PeriodicOwner? NamedOwner { get; init; }
    public PeriodicOwner? SourceOwner { get; init; }
}

internal readonly record struct CorrelationStep
{
    public CorrelationOperation Operation { get; init; }
    public long AtMs { get; init; }
    public long Id { get; init; }
    public uint Source { get; init; }
    public uint Target { get; init; }
    public uint Action { get; init; }
    public uint Amount { get; init; }
    public bool Heal { get; init; }
    public int Count { get; init; }
    public int CombinedHealHits { get; init; }
    public bool FromPlayer { get; init; }
    public TickKind Kind { get; init; }
    public uint Status { get; init; }
    public CorrelationShare? Share { get; init; }
    public uint? MissingHp { get; init; }
    public PeriodicOwner? NamedOwner { get; init; }
    public PeriodicOwner? SourceOwner { get; init; }
    public uint Overheal { get; init; }
    public bool ExactSource { get; init; }
    public CorrelationResult Result { get; init; }
}

internal sealed record CorrelationRecord(int Version, Guid Session, long Sequence, CorrelationStep Step);

internal static class CorrelationCapture
{
    public const int Version = 1;
    public const string LogCategory = "CorrelationCapture";
    public static string Encode(CorrelationRecord record) => JsonSerializer.Serialize(record);

    public static CorrelationRecord? DecodeLine(string line)
    {
        const string marker = "[CorrelationCapture] ";
        if (line == StructuredCaptureBuffer.IncompleteMarker)
            throw new FormatException("Incomplete structured recording; repeat the encounter before comparing totals.");
        var index = line.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0) return null;
        var record = JsonSerializer.Deserialize<CorrelationRecord>(line.AsSpan(index + marker.Length))
            ?? throw new FormatException("Null correlation capture record");
        if (record.Version != Version || record.Session == Guid.Empty || record.Sequence <= 0
            || !Enum.IsDefined(record.Step.Operation))
            throw new FormatException("Unsupported or invalid correlation capture record");
        return record;
    }
}
