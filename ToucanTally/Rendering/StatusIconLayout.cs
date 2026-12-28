using System;
using System.Numerics;

namespace ToucanTally.Rendering;

/// <summary>Normalized destination and source rectangle. The texture's aspect ratio is preserved.</summary>
internal readonly record struct StatusIconRegion(Vector2 Min, Vector2 Max, Vector2 UvMin, Vector2 UvMax);

internal static class StatusIconLayout
{
    public static StatusIconRegion Get(float width, float height, bool square, bool debuff)
    {
        if (width <= 0f || height <= 0f)
            return new(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.One);

        if (square && height > width)
        {
            // Buffs point upward; debuffs point downward. Remove just the excess
            // vertical dimension to sample a square from the opposite end.
            // No asset-specific IDs, fixed pixel sizes or texture distortion.
            var fraction = width / height;
            var uvMin = debuff ? Vector2.Zero : new Vector2(0f, 1f - fraction);
            var uvMax = debuff ? new Vector2(1f, fraction) : Vector2.One;
            return new(Vector2.Zero, Vector2.One, uvMin, uvMax);
        }

        // Full native texture, fitted to the same square allocation without stretching.
        // This is also the conservative fallback for unexpected landscape textures.
        var size = new Vector2(width, height) / MathF.Max(width, height);
        var min = (Vector2.One - size) / 2f;
        return new(min, min + size, Vector2.Zero, Vector2.One);
    }
}
