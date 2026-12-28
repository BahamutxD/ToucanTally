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
    private const float EntranceSeconds = 0.50f;
    private const float GlowHoldSeconds = 0.15f;
    private const float GlowSeconds = 1.0f;

    public static float AtlasScale(EntranceEffect effect) => effect switch
    {
        EntranceEffect.Pop => 1.45f,
        EntranceEffect.Bounce => 1.40f,
        _ => 1f,
    };

    public static (float Scale, float Alpha) Entrance(EntranceEffect effect, float elapsed, float lifetime = 3f)
    {
        // Short-lived text still reaches full opacity and size before its regular fade.
        var duration = Math.Clamp(lifetime * 0.25f, 0.10f, EntranceSeconds);
        var t = Math.Clamp(elapsed / duration, 0f, 1f);
        if (t >= 1f) return (1f, 1f);
        var remaining = 1f - t;
        return effect switch
        {
            EntranceEffect.FadeIn => (1f, t * t * (3f - 2f * t)),
            EntranceEffect.Pop => (1f + 0.45f * (1f - t * t * (3f - 2f * t)), 1f),
            EntranceEffect.Bounce => (1f - 0.40f * remaining * MathF.Cos(2f * MathF.PI * t), 1f),
            _ => (1f, 1f),
        };
    }

    public static float Glow(TextGlowStyle style, float elapsed, float strength = 1f)
    {
        if (style == TextGlowStyle.None) return 0f;
        strength = Math.Clamp(strength, 0.25f, 2f);
        if (style == TextGlowStyle.Soft) return Math.Clamp(0.42f * strength, 0f, 0.95f);
        if (style != TextGlowStyle.Arrival) return 0f;
        var t = Math.Clamp((elapsed - GlowHoldSeconds) / (GlowSeconds - GlowHoldSeconds), 0f, 1f);
        var envelope = 1f - t * t * (3f - 2f * t);
        return Math.Clamp(0.78f * strength, 0f, 0.95f) * envelope;
    }
}
