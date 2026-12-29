using System;
using System.Text.Json;

namespace ToucanTally.Events;

/// <summary>Versioned output records, not raw network packets. No character names or arbitrary actor text.</summary>
internal sealed record CapturedCombat(
    int Version, long AtMs, bool Displayed, EventCategory Category, string Skill,
    uint SourceId, uint TargetId, uint ActionId, long ExecutionId, int ExpectedHits,
    uint Amount, uint Overheal, uint ShieldAmount, int Hits, bool IsTick, bool AutoAttack,
    bool EstimatedLabel, Modifier? Modifier)
{
    public int CombinedHealHits { get; init; }
}

internal static class CombatCapture
{
    public const string LogCategory = "CombatCapture";
    public const int Version = 2;

    private static bool IsOriginalCategory(EventCategory category)
        => category is EventCategory.OutgoingDamage or EventCategory.IncomingDamage
            or EventCategory.OutgoingHeal or EventCategory.IncomingHeal
            or EventCategory.OutgoingShield or EventCategory.IncomingShield;

    public static bool IsSupported(EventCategory category)
        => IsOriginalCategory(category) || category is EventCategory.OwnCast or EventCategory.OwnSpellCast
            or EventCategory.BuffGain or EventCategory.BuffFade
            or EventCategory.DebuffGain or EventCategory.DebuffFade;

    public static string Encode(CombatEvent combat, bool displayed, long atMs)
    {
        if (!IsSupported(combat.Category)) throw new ArgumentException("Unsupported combat category");
        var record = new CapturedCombat(Version, atMs, displayed, combat.Category, combat.Name ?? combat.Label,
            combat.SourceId, combat.TargetId, combat.ActionId, combat.ExecutionId, combat.ExpectedHits,
            combat.Amount, combat.Overheal, combat.ShieldAmount, combat.Hits, combat.IsTick, combat.IsAutoAttack,
            combat.Label.StartsWith("~", StringComparison.Ordinal), combat.Modifier)
        { CombinedHealHits = combat.CombinedHealHits };
        return JsonSerializer.Serialize(record);
    }

    /// <summary>Ignore unrelated log lines, but reject malformed or unsupported capture records.</summary>
    public static CapturedCombat? DecodeLine(string line)
    {
        const string marker = "[CombatCapture] ";
        if (line == StructuredCaptureBuffer.IncompleteMarker)
            throw new FormatException("Incomplete structured recording; repeat the encounter before comparing totals.");
        var index = line.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0) return null;
        var record = JsonSerializer.Deserialize<CapturedCombat>(line.AsSpan(index + marker.Length))
            ?? throw new FormatException("Null combat capture record");
        if (record.Version is not (1 or Version) || !IsSupported(record.Category)
            || (record.Version == 1 && !IsOriginalCategory(record.Category)) || record.Skill == null
            || record.Hits < 1 || record.Overheal > record.Amount)
            throw new FormatException("Unsupported or invalid combat capture record");
        return record;
    }
}
