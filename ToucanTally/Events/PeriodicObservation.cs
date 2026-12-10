using System;
using System.Text.Json;

namespace ToucanTally.Events;

internal enum ObservationStage { Start, Network, Native, Screen, End, Group }

/// <summary>Numeric diagnostic evidence, not an attributed combat event.</summary>
internal readonly record struct PeriodicObservation
{
    internal const string LogCategory = "PeriodicObservation";
    public int Version { get; init; }
    public ObservationStage Stage { get; init; }
    public long AtMs { get; init; }
    public uint Target { get; init; }
    public uint Source { get; init; }
    public uint Status { get; init; }
    public uint Amount { get; init; }
    public int Mode { get; init; }
    public int DamageType { get; init; }
    public PeriodicOwner? SourceOwner { get; init; }
    public PeriodicOwner? NamedOwner { get; init; }
    public int? Own { get; init; }
    public int? Total { get; init; }
    public double? Fraction { get; init; }
    public uint? OwnedStatus { get; init; }
    public bool? SourceHasStatus { get; init; }
    public bool? CrowdedEstimateEnabled { get; init; } // Legacy capture compatibility.
    public bool? GroupedEnabled { get; init; }
    public bool? GroupedHotEnabled { get; init; }
    public uint? MissingHp { get; init; }
    public long? GroupedOverhealOutput { get; init; }
    public long? WindowId { get; init; }
    public GroupedPeriodicTick[]? GroupedTicks { get; init; }
    public PeriodicEffectSnapshot[]? Effects { get; init; }
    public PeriodicAllocation[]? Allocations { get; init; }
    public bool Recovered { get; init; }
    public long? GroupedOutput { get; init; }
    public int ScreenKind { get; init; }
    public int Option { get; init; }
    public int ActionKind { get; init; }
    public uint Action { get; init; }
    public bool Eligible { get; init; }
    public uint? BuiltAmount { get; init; }
    public bool? BuiltTick { get; init; }
    public EventCategory? BuiltCategory { get; init; }
    public string? BuiltLabel { get; init; }

    internal string Encode() => JsonSerializer.Serialize(this with { Version = 3 });

    internal static PeriodicObservation? Decode(string line)
    {
        if (line == StructuredCaptureBuffer.IncompleteMarker)
            throw new FormatException("Incomplete periodic observation.");
        const string prefix = "[" + LogCategory + "] ";
        if (!line.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var value = JsonSerializer.Deserialize<PeriodicObservation>(line.AsSpan(prefix.Length));
        if (value.Version is not (1 or 2 or 3) || !Enum.IsDefined(value.Stage)
            || (value.Stage is ObservationStage.Network or ObservationStage.Native or ObservationStage.Screen
                && (value.Target == 0 || value.Amount == 0)))
            throw new FormatException("Invalid periodic observation.");
        return value;
    }
}
