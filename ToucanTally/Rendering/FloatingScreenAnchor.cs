using System;
using System.Numerics;

namespace ToucanTally.Rendering;

/// <summary>Presentation-only screen-space stabilizer. Filter the projected world anchor,
/// never the number's intentional bounce, upward travel or scale.</summary>
internal struct FloatingScreenAnchor
{
    private const float DeadZonePixels = 1.25f;
    private const float SnapDistancePixels = 64f;
    private bool initialized;
    private Vector2 position;

    public void Reset() => initialized = false;

    public Vector2 Update(Vector2 projected, float deltaSeconds)
    {
        if (!initialized || !float.IsFinite(deltaSeconds) || deltaSeconds > 0.15f)
        {
            initialized = true;
            return position = projected;
        }

        var delta = projected - position;
        var distance = delta.Length();
        // Camera cuts, teleports and re-entry must not trail across the screen.
        if (distance >= SnapDistancePixels)
            return position = projected;
        // Hold tiny projection noise; ImGui ultimately snaps text to whole pixels.
        if (distance <= DeadZonePixels || deltaSeconds <= 0f)
            return position;

        // Adapt the time constant to motion: calm tiny projection changes, but
        // catch up rapidly to a moving actor or panning camera. Frame-rate independent.
        var motion = Math.Clamp((distance - DeadZonePixels) / 12f, 0f, 1f);
        var halfLife = 0.045f + (0.008f - 0.045f) * motion;
        var blend = 1f - MathF.Pow(0.5f, deltaSeconds / halfLife);
        return position += delta * blend;
    }
}
