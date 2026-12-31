namespace ToucanTally.Rendering;

/// <summary>Independent visual approximations, not original game assets. Enum values and font IDs stay stable.</summary>
internal readonly record struct CombatStylePreset(string Label, string FontId, DamageTextPlacement Placement,
    DamageNumberAnimation Animation, float Duration, float Spread, float CountSeconds, bool ModifierAbove, bool ThickOutline);

internal static class CombatStylePresets
{
    internal static readonly CombatStylePreset[] Choices =
    [
        new("Final Fantasy Pixel Remaster-inspired", "bundled:silver-latin", DamageTextPlacement.FollowEnemy, DamageNumberAnimation.SingleBounce, 1.0f, 1f, 0.4f, false, true),
        new("Final Fantasy VI-inspired", "bundled:silkscreen-bold", DamageTextPlacement.FollowEnemy, DamageNumberAnimation.SingleBounce, 1.0f, 1f, 0.4f, false, true),
        new("Final Fantasy VIII-inspired", "bundled:jersey15", DamageTextPlacement.FollowEnemy, DamageNumberAnimation.SingleBounce, 1.0f, 1f, 0.4f, false, true),
        new("Final Fantasy IX-inspired", "bundled:jersey20", DamageTextPlacement.FollowEnemy, DamageNumberAnimation.SingleBounce, 1.1f, 1f, 0.4f, false, true),
        new("Final Fantasy XIII-inspired", "bundled:chakra-petch-bold-italic", DamageTextPlacement.FollowEnemy, DamageNumberAnimation.CountUp, 1.2f, 1f, 0.4f, true, false),
        new("Final Fantasy VII Remake / Rebirth-inspired", "bundled:barlow-medium", DamageTextPlacement.ImpactPosition, DamageNumberAnimation.ImpactPop, 1.2f, 1f, 0.4f, true, false),
        new("Final Fantasy XV-inspired", "bundled:barlow-regular", DamageTextPlacement.ImpactPosition, DamageNumberAnimation.ImpactPop, 1.0f, 1f, 0.4f, true, false),
    ];
}
