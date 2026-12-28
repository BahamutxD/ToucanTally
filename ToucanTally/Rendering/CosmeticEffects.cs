using System;

namespace ToucanTally.Rendering;

public enum IconBorderStyle
{
    None,
    Neutral,
    EventColor,
    Custom,
}

public enum EntranceEffect
{
    None,
    FadeIn,
    Pop,
    Bounce,
}

public enum TextGlowStyle
{
    None,
    Soft,
    Arrival,
}

/// <summary>Pure visual envelopes, independent of movement, event delivery and combat data.
/// The single short entrance and arrival glow do not repeatedly flash.</summary>
internal static class CosmeticEffects
{
    private const float EntranceSeconds = 0.30f;
    private const float GlowSeconds = 0.45f;

    public static float AtlasScale(EntranceEffect effect) => effect switch
    {
        EntranceEffect.Pop => 1.28f,
        EntranceEffect.Bounce => 1.24f,
        _ => 1f,
    };

    public static (float Scale, float Alpha) Entrance(EntranceEffect effect, float elapsed)
    {
        var t = Math.Clamp(elapsed / EntranceSeconds, 0f, 1f);
        if (t >= 1f) return (1f, 1f);
        var remaining = 1f - t;
        return effect switch
        {
            EntranceEffect.FadeIn => (1f, t * t * (3f - 2f * t)),
            EntranceEffect.Pop => (1f + 0.28f * remaining * remaining, 1f),
            EntranceEffect.Bounce => (1f - 0.24f * remaining * MathF.Cos(2f * MathF.PI * t), 1f),
            _ => (1f, 1f),
        };
    }

    public static float Glow(TextGlowStyle style, float elapsed)
    {
        if (style == TextGlowStyle.Soft) return 0.13f;
        if (style != TextGlowStyle.Arrival) return 0f;
        var remaining = 1f - Math.Clamp(elapsed / GlowSeconds, 0f, 1f);
        return 0.28f * remaining * remaining;
    }
}
