using System;

namespace ToucanTally.Events;

/// <summary>What a live object-table lookup found for an entity ID.</summary>
internal enum CasterLookupState
{
    /// <summary>No object has this ID, so cached ownership may still apply.</summary>
    Missing,

    /// <summary>An object exists but is not a battle character, so cached ownership must not apply.</summary>
    NonBattle,

    /// <summary>A live battle character exists and its relation decides ownership.</summary>
    Battle,
}

/// <summary>Decides whether the caster of an action packet is the local player or one of their pets.</summary>
internal static class CasterOwnership
{
    public static bool IsOwnedCompanion(bool isBattleNpc, bool isCompanionKind, uint owner, uint localPlayer)
        => isBattleNpc && isCompanionKind && localPlayer != 0 && owner == localPlayer;

    /// <summary>
    /// Native pointer first, then the live actor, then the cached owner for actors that have already left the object
    /// table. An existing non-battle actor never falls back to the cache.
    /// </summary>
    public static bool IsYours(
        bool isLocalPlayer,
        bool hasNativeCaster,
        bool nativeIsYourPet,
        CasterLookupState live,
        bool liveIsYourPet,
        Func<uint, uint, bool> wasOwned,
        uint casterEntityId,
        uint localPlayerId)
    {
        if (isLocalPlayer) return true;
        if (hasNativeCaster) return nativeIsYourPet;
        return live switch
        {
            CasterLookupState.Battle => liveIsYourPet,
            CasterLookupState.Missing => wasOwned(casterEntityId, localPlayerId),
            _ => false,
        };
    }
}
