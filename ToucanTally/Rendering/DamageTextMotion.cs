using System;
using System.Numerics;
using ToucanTally.Events;
using ToucanTally.Formatting;

namespace ToucanTally.Rendering;

public enum DamageTextPlacement
{
    ScrollAreas,
    FollowEnemy,
    ImpactPosition,
}

public enum DamageNumberAnimation
{
    Instant,
    CountUp,
    ImpactPop,
    SingleBounce,
}

/// <summary>Presentation only. The original amount and modifier are never changed.</summary>
internal readonly record struct DamageNumber(uint Amount, NumberFormat Format,
    DamageNumberAnimation Animation, float CountSeconds, string Prefix = "", uint OverhealAmount = 0)
{
    public (string? Text, float Scale, float AtlasScale, string? OverhealText) Frame(float elapsed, float lifetime)
    {
        if (Animation == DamageNumberAnimation.CountUp)
        {
            var duration = DamageTextMotion.CountDuration(CountSeconds, lifetime);
            if (elapsed < duration)
            {
                var text = NumberFormatter.Format(DamageTextMotion.CountAt(Amount, elapsed, duration), Format, Prefix);
                // The visible overheal suffix settles with the main number, never revealing its final amount early.
                var overheal = OverhealAmount > 0
                    ? NumberFormatter.Format(DamageTextMotion.CountAt(OverhealAmount, elapsed, duration), Format, " (", " over)")
                    : null;
                return (text, 1f, 1.15f, overheal);
            }
            var settle = Math.Clamp((elapsed - duration) / 0.14f, 0f, 1f);
            return (null, 1f + 0.15f * MathF.Sin(MathF.PI * settle), 1.15f, null);
        }

        if (Animation == DamageNumberAnimation.ImpactPop)
        {
            // A modest expansion at a fixed world anchor, followed by the normal fade.
            var u = Math.Clamp(elapsed / 0.18f, 0f, 1f);
            return (null, 1f + 0.12f * u * u * (3f - 2f * u), 1.12f, null);
        }

        return (null, 1f, 1f, null);
    }

    /// <summary>One upward hop and return, expressed in font-height units. No repeated or per-digit motion.</summary>
    public float VerticalOffset(float elapsed, float lifetime)
    {
        if (Animation != DamageNumberAnimation.SingleBounce) return 0f;
        var duration = MathF.Min(0.30f, MathF.Max(0.01f, lifetime * 0.65f));
        if (elapsed <= 0f || elapsed >= duration) return 0f;
        return -0.85f * MathF.Sin(MathF.PI * elapsed / duration);
    }
}

internal static class DamageTextMotion
{
    internal const int MaxActive = 96;
    internal const int SlotsPerTarget = 8;
    public static bool IsFloating(DamageTextPlacement placement) =>
        placement is DamageTextPlacement.FollowEnemy or DamageTextPlacement.ImpactPosition;
    public static bool IsDamage(CombatEvent e) => e.Category == EventCategory.OutgoingDamage && e.Amount > 0;
    public static bool IsHeal(CombatEvent e) =>
        e.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal) && e.Amount > 0;
    public static bool IsAnimatedNumber(CombatEvent e, bool includeHealing) =>
        IsDamage(e) || (includeHealing && IsHeal(e));
    public static bool Separate(CombatEvent e, DamageTextPlacement placement, bool includeHealing) =>
        IsFloating(placement) && IsAnimatedNumber(e, includeHealing);

    public static float CountDuration(float seconds, float lifetime) =>
        MathF.Min(Math.Clamp(float.IsFinite(seconds) ? seconds : 0.4f, 0.1f, 0.8f),
            MathF.Max(0.01f, lifetime * 0.65f));

    public static uint CountAt(uint amount, float elapsed, float duration)
    {
        if (elapsed >= duration || duration <= 0f) return amount;
        if (elapsed <= 0f) return 0;
        // Accelerate through the lower place values before revealing the highest digits.
        var t = (double)elapsed / duration;
        return (uint)Math.Floor(amount * t * t * t);
    }

    public static float Lifetime(float seconds) => Math.Clamp(float.IsFinite(seconds) ? seconds : 1.2f, 0.5f, 3f);
    public static float Spread(float value) => Math.Clamp(float.IsFinite(value) ? value : 1f, 0.5f, 2f);
    public static float DriftProgress(DamageNumberAnimation animation, float progress) =>
        animation is DamageNumberAnimation.ImpactPop or DamageNumberAnimation.SingleBounce ? 0f : progress;
    public static float Alpha(float progress) => 1f - Math.Clamp((progress - 0.65f) / 0.35f, 0f, 1f);

    public static int FreeSlot(int occupied)
    {
        for (var slot = 0; slot < SlotsPerTarget; slot++)
            if ((occupied & (1 << slot)) == 0) return slot;
        return -1;
    }

    public static Vector2 Offset(int slot, float fontSize, float spread, float progress)
    {
        // Three columns and multiple rows; the first hit is centred, later hits fan outward.
        var column = slot % 3 == 0 ? 0 : slot % 3 == 1 ? -1 : 1;
        var row = slot / 3;
        var scale = fontSize * Spread(spread);
        return new Vector2(column * scale * 3.2f, -(row * scale * 1.8f + progress * scale * 1.6f));
    }
}
