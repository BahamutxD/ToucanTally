namespace ToucanTally.Events;

/// <summary>Presentation only: callers must already know this is outgoing owned damage.</summary>
internal static class AutoAttackIcons
{
    // OnlineStatus row 43 (In Duty) and row 16 (Using a Chocobo Porter).
    public const uint Player = 61510;
    public const uint Pet = 61534;

    public static uint Resolve(bool autoAttack, uint sourceId, uint localId, uint actionIcon)
        => !autoAttack ? actionIcon
            : localId != 0 && sourceId != 0 && sourceId != localId ? Pet : Player;
}
