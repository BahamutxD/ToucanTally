using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>
/// Remembers the last status you put on each enemy, and the last status put on you, together with the skill that
/// caused it. Damage-over-time and heal-over-time ticks arrive without a skill name, so this is what lets a tick show
/// as "1,571 Caustic Bite" instead of a bare number, and with the skill's icon instead of the status icon (status
/// icons are narrow and look squashed when drawn as a square).
/// </summary>
internal sealed class StatusMemory
{
    private readonly Dictionary<uint, (uint Status, uint Action)> appliedByPlayer = new();
    private (uint Status, uint Action) lastOnPlayer;

    public void RememberApplied(uint targetId, uint statusId, uint actionId)
    {
        appliedByPlayer[targetId] = (statusId, actionId);
    }

    public void RememberOnPlayer(uint statusId, uint actionId)
    {
        lastOnPlayer = (statusId, actionId);
    }

    public uint AppliedOn(uint targetId)
    {
        return appliedByPlayer.TryGetValue(targetId, out var applied) ? applied.Status : 0;
    }

    /// <summary>The skill that put the remembered status on this enemy, or 0.</summary>
    public uint ActionAppliedOn(uint targetId)
    {
        return appliedByPlayer.TryGetValue(targetId, out var applied) ? applied.Action : 0;
    }

    public uint OnPlayer()
    {
        return lastOnPlayer.Status;
    }

    /// <summary>The skill that caused the status last put on you, or 0.</summary>
    public uint ActionOnPlayer()
    {
        return lastOnPlayer.Action;
    }
}
