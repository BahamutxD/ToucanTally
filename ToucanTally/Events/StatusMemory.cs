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

    public void Clear()
    {
        dots.Clear();
        hots.Clear();
        onPlayer.Clear();
        buffActions.Clear();
        expiredTargets.Clear();
        lastCleanup = 0;
    }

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

    private readonly List<uint> expiredTargets = new();
    private long lastCleanup;

    private void CleanupMap(Dictionary<uint, List<Entry>> map, long now)
    {
        expiredTargets.Clear();
        foreach (var pair in map)
        {
            RemoveExpired(pair.Value, now);
            if (pair.Value.Count == 0) expiredTargets.Add(pair.Key);
        }
        foreach (var key in expiredTargets) map.Remove(key);
        expiredTargets.Clear();
    }

    private static void RemoveExpired(List<Entry> list, long now, uint? replacedStatus = null)
    {
        // Compact in place, preserving the order of surviving statuses.
        var write = 0;
        for (var read = 0; read < list.Count; read++)
        {
            var entry = list[read];
            if (entry.StatusId == replacedStatus || now - entry.LastSeen > ForgetMs) continue;
            if (write != read) list[write] = entry;
            write++;
        }
        if (write < list.Count) list.RemoveRange(write, list.Count - write);
    }
    private void Cleanup()
    {
        var now = Environment.TickCount64;
        if (now - lastCleanup < 30000) return;
        lastCleanup = now;
        CleanupMap(dots, now);
        CleanupMap(hots, now);
        RemoveExpired(onPlayer, now);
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
        var now = Environment.TickCount64;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            var entry = list[i];
            if (entry.StatusId == statusId && now - entry.LastSeen <= ForgetMs) return entry.ActionId;
        }
        return 0;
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
        RemoveExpired(list, now, statusId);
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
