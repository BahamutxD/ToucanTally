using System;
using ToucanTally.Events;

namespace ToucanTally.Rendering;

/// <summary>Presentation only. Use the displayed modifier, never infer one from hit counts.</summary>
internal static class HitTextScale
{
    public const int MinPercent = 100;
    public const int MaxPercent = 200;
    public const int DefaultCritPercent = 125;
    public const int DefaultDirectHitPercent = 115;
    public const int DefaultCritDirectHitPercent = 145;

    public static int ClampPercent(int percent) => Math.Clamp(percent, MinPercent, MaxPercent);

    public static int ForModifier(Modifier? modifier, int crit, int directHit, int critDirectHit)
        => modifier switch
        {
            Modifier.Crit => ClampPercent(crit),
            Modifier.DirectHit => ClampPercent(directHit),
            Modifier.CritDirectHit => ClampPercent(critDirectHit),
            _ => MinPercent,
        };

    public static float Resolve(int? eventFontSize, float styleFontSize, int percent)
        => (eventFontSize ?? styleFontSize) * (ClampPercent(percent) / 100f);
}
