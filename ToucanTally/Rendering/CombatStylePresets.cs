namespace ToucanTally.Rendering;

/// <summary>Independent visual approximations, not original game assets. Enum values and font IDs stay stable.</summary>
internal readonly record struct CombatStylePreset(string Label, string FontId, DamageTextPlacement Placement,
    DamageNumberAnimation Animation, float Duration, float Spread, float CountSeconds, bool ModifierAbove, bool ThickOutline)
{
    public bool UsesGameFont => string.IsNullOrEmpty(FontId);
}

internal static class CombatStylePresets
{
    internal static readonly CombatStylePreset[] Choices =
    [
        new("Final Fantasy XIV (Classic scroll areas)", string.Empty, DamageTextPlacement.ScrollAreas, DamageNumberAnimation.Instant, 1.2f, 1f, 0.4f, true, false),
        new("Final Fantasy VI-inspired", BundledFonts.VI, DamageTextPlacement.FollowEnemy, DamageNumberAnimation.SingleBounce, 1.0f, 1f, 0.4f, false, false),
        new("Final Fantasy XIII-inspired", BundledFonts.XIII, DamageTextPlacement.FollowEnemy, DamageNumberAnimation.CountUp, 1.2f, 1f, 0.4f, true, false),
    ];
}
