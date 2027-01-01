using System;
using System.Numerics;

namespace ToucanTally.Rendering;

/// <summary>ImGui truncates each AddText origin separately. Snap relative offsets before combining
/// with a shared pixel-aligned origin so moving outlined text cannot change outline thickness.</summary>
internal static class TextPixelAlignment
{
    public static Vector2 Origin(Vector2 point) =>
        new(MathF.Floor(point.X + 0.5f), MathF.Floor(point.Y + 0.5f));

    public static Vector2 Offset(Vector2 offset) =>
        new(MathF.Round(offset.X, MidpointRounding.AwayFromZero),
            MathF.Round(offset.Y, MidpointRounding.AwayFromZero));
}
