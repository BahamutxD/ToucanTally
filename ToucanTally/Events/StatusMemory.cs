using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Types;

namespace ToucanTally.Events;

/// <summary>
/// Damage-over-time and heal-over-time ticks arrive without a skill name, so this remembers which statuses could be
/// behind them, to show a tick as "1,571 Caustic Bite" instead of a bare number.
///
/// Three separate lists are kept, so a tick is only ever matched against a status that can actually tick:
/// - damage over time: statuses you put on an enemy with an action that also did damage (so a pure debuff such as
///   Reprisal is never taken for a DoT);
/// - heal over time on others: beneficial statuses you put on a friendly target;
/// - heal over time on you: beneficial statuses that landed on you (from anyone).
///
/// A remembered status is used while the target still has it (checked against the target's real status list), and
/// otherwise for as long as an effect of that kind can last after it was last seen (a little over a minute), so a
/// ticking effect is never lost just because the status list could not be read, and the very last tick, which lands
/// as the status expires, still gets its name.
/// </summary>
internal sealed class StatusMemory
{
    private const int MaxPerList = 8;
    private const long GraceMs = 65_000;
    private const long ForgetMs = 120_000;

    private sealed class Entry
    {
        public uint StatusId;
        public uint ActionId;
        public long LastSeen;
    }

    private readonly Dictionary<uint, List<Entry>> dots = new();
    private readonly Dictionary<uint, List<Entry>> hots = new();
    private readonly List<Entry> onPlayer = new();

    public void RememberDot(uint targetId, uint statusId, uint actionId) => Remember(ListFor(dots, targetId), statusId, actionId);

    public void RememberHot(uint targetId, uint statusId, uint actionId) => Remember(ListFor(hots, targetId), statusId, actionId);

    public void RememberOnPlayer(uint statusId, uint actionId) => Remember(onPlayer, statusId, actionId);

    /// <summary>
    /// Only resolve a known periodic status for this action/status pair when possible.
    /// This avoids treating a simultaneously applied healing-bonus buff as the HoT.
    /// </summary>
    public (uint Status, uint Action) ActiveOnPlayerHot(uint localPlayerId, uint sourceId)
    {
        if (localPlayerId == 0)
        {
            return default;
        }

        // Physis II applies Physis II (2620, periodic healing) and Autophysis
        // (2621, increased healing received). The newest-beneficial-status heuristic
        // previously picked Autophysis instead of the actual HoT.
        var character = Plugin.ObjectTable.SearchByEntityId(localPlayerId) as IBattleChara;
        if (character != null)
        {
            for (var i = onPlayer.Count - 1; i >= 0; i--)
            {
                var entry = onPlayer[i];
                if (entry.StatusId == 2620 && IsPresent(character, entry.StatusId, sourceId))
                {
                    entry.LastSeen = Environment.TickCount64;
                    return (entry.StatusId, entry.ActionId);
                }
            }
        }

        return ActiveOnPlayer(localPlayerId, sourceId);
    }

    /// <summary>The DoT of yours that is ticking on this enemy (status, and the action that applied it), or 0 when there is none.</summary>
    public (uint Status, uint Action) ActiveDot(uint targetId, uint localPlayerId)
    {
        return dots.TryGetValue(targetId, out var list) ? Resolve(list, targetId, 0) : default;
    }

    /// <summary>The HoT of yours that is ticking on this friendly target (status and action), or 0 when there is none.</summary>
    public (uint Status, uint Action) ActiveHot(uint targetId, uint localPlayerId)
    {
        return hots.TryGetValue(targetId, out var list) ? Resolve(list, targetId, 0) : default;
    }

    /// <summary>The heal-over-time status ticking on you, from anyone (status and action), or 0 when none is known.</summary>
    public (uint Status, uint Action) ActiveOnPlayer(uint localPlayerId, uint sourceId = 0)
    {
        return localPlayerId == 0 ? default : Resolve(onPlayer, localPlayerId, sourceId);
    }

    /// <summary>What is remembered for this target, for the debug log.</summary>
    public string Describe(uint targetId)
    {
        string Format(Dictionary<uint, List<Entry>> map) =>
            map.TryGetValue(targetId, out var list) ? string.Join(",", list.ConvertAll(e => e.StatusId.ToString())) : "-";
        return $"dots=[{Format(dots)}] hots=[{Format(hots)}]";
    }

    private static List<Entry> ListFor(Dictionary<uint, List<Entry>> map, uint targetId)
    {
        if (!map.TryGetValue(targetId, out var list))
        {
            list = new List<Entry>();
            map[targetId] = list;
        }

        return list;
    }

    private static void Remember(List<Entry> list, uint statusId, uint actionId)
    {
        var now = Environment.TickCount64;
        list.RemoveAll(e => e.StatusId == statusId || now - e.LastSeen > ForgetMs);
        list.Add(new Entry { StatusId = statusId, ActionId = actionId, LastSeen = now });
        while (list.Count > MaxPerList)
        {
            list.RemoveAt(0);
        }
    }

    /// <summary>
    /// Newest first: the first remembered status the target really has. When none is on the target any more, a status
    /// seen a moment ago is still accepted, because the last tick of an effect lands as it expires.
    /// requiredSource is the entity that must have applied it, or 0 for anyone.
    /// </summary>
    private static (uint Status, uint Action) Resolve(List<Entry> list, uint targetId, uint requiredSource)
    {
        if (list.Count == 0)
        {
            return default;
        }

        var now = Environment.TickCount64;
        var chara = Plugin.ObjectTable.SearchByEntityId(targetId) as IBattleChara;
        if (chara != null)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (IsPresent(chara, list[i].StatusId, requiredSource))
                {
                    list[i].LastSeen = now;
                    return (list[i].StatusId, list[i].ActionId);
                }
            }
        }

        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (now - list[i].LastSeen <= GraceMs)
            {
                return (list[i].StatusId, list[i].ActionId);
            }
        }

        return default;
    }

    private static bool IsPresent(IBattleChara chara, uint statusId, uint requiredSource)
    {
        foreach (var status in chara.StatusList)
        {
            if (status.StatusId == statusId && (requiredSource == 0 || status.SourceId == requiredSource))
            {
                return true;
            }
        }

        return false;
    }
}
