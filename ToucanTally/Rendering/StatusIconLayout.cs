using System;
using System.Numerics;

namespace ToucanTally.Rendering;

/// <summary>Scale native status textures to the available size without modifying their aspect ratio.</summary>
internal static class StatusIconLayout
{
    public static Vector2 Size(float width, float height, float maxSize)
    {
        if (width <= 0f || height <= 0f) return new Vector2(maxSize);
        return new Vector2(width, height) * (maxSize / MathF.Max(width, height));
    }
}
