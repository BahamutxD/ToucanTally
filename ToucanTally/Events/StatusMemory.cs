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
    private readonly Dictionary<uint, uint> buffActions = new();

    public void RememberBuff(uint statusId, uint actionId)
    {
        if (statusId != 0 && actionId != 0) buffActions[statusId] = actionId;
    }

    public uint BuffAction(uint statusId, bool fading)
    {
        if (!buffActions.TryGetValue(statusId, out var action)) return 0;
        if (fading) buffActions.Remove(statusId);
        return action;
    }

    private long lastCleanup;
    private void Cleanup()
    {
        var now = Environment.TickCount64;
        if (now - lastCleanup < 30000) return;
        lastCleanup = now;
        foreach (var map in new[] { dots, hots })
        {
            foreach (var key in new List<uint>(map.Keys))
            {
                map[key].RemoveAll(e => now - e.LastSeen > ForgetMs);
                if (map[key].Count == 0) map.Remove(key);
            }
        }
        onPlayer.RemoveAll(e => now - e.LastSeen > ForgetMs);
    }

    public void RememberDot(uint targetId, uint statusId, uint actionId) => Remember(ListFor(dots, targetId), statusId, actionId);

    public void RememberHot(uint targetId, uint statusId, uint actionId) => Remember(ListFor(hots, targetId), statusId, actionId);

    public void RememberOnPlayer(uint statusId, uint actionId) => Remember(onPlayer, statusId, actionId);

    /// <summary>The DoT of yours that is ticking on this enemy (status, and the action that applied it), or 0 when there is none.</summary>
    public (uint Status, uint Action) ActiveDot(uint targetId, uint localPlayerId)
    {
        return dots.TryGetValue(targetId, out var list) ? Resolve(list, targetId, localPlayerId) : default;
    }

    /// <summary>The HoT of yours that is ticking on this friendly target (status and action), or 0 when there is none.</summary>
    public (uint Status, uint Action) ActiveHot(uint targetId, uint localPlayerId)
    {
        return hots.TryGetValue(targetId, out var list) ? Resolve(list, targetId, localPlayerId) : default;
    }

    /// <summary>The heal-over-time status ticking on you, from anyone (status and action), or 0 when none is known.</summary>
    public (uint Status, uint Action) ActiveOnPlayer(uint localPlayerId, uint sourceId = 0)
    {
        return localPlayerId == 0 ? default : Resolve(onPlayer, localPlayerId, sourceId);
    }

    /// <summary>What is remembered for this target, for the debug log.</summary>
    public uint DotAction(uint targetId, uint statusId)
    {
        if (statusId == 0 || !dots.TryGetValue(targetId, out var list)) return 0;
        var entry = list.FindLast(e => e.StatusId == statusId && Environment.TickCount64 - e.LastSeen <= ForgetMs);
        return entry?.ActionId ?? 0;
    }

    public string Describe(uint targetId)
    {
        string Format(Dictionary<uint, List<Entry>> map) =>
            map.TryGetValue(targetId, out var list) ? string.Join(",", list.ConvertAll(e => e.StatusId.ToString())) : "-";
        return $"dots=[{Format(dots)}] hots=[{Format(hots)}]";
    }

    private List<Entry> ListFor(Dictionary<uint, List<Entry>> map, uint targetId)
    {
        Cleanup();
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

        var chara = Plugin.ObjectTable.SearchByEntityId(targetId) as IBattleChara;
        if (chara == null) return default;
        (uint Status, uint Action) result = default;
        foreach (var entry in list)
        {
            if (Environment.TickCount64 - entry.LastSeen > ForgetMs) continue;
            if (!IsPresent(chara, entry.StatusId, requiredSource)) continue;
            if (result.Status != 0) return default;
            result = (entry.StatusId, entry.ActionId);
        }
        return result;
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
