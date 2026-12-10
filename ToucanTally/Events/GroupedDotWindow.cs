using System;
using System.Collections.Generic;
using System.Linq;

namespace ToucanTally.Events;

/// <summary>Bounded collection windows; a Framework.Update boundary is not a server tick ID.
/// All messages are preserved, including equal-valued observations.</summary>
internal sealed class GroupedDotWindow
{
    internal const int MaxTicks = 2048;
    internal const int MaxTargets = 128;
    internal const int MaxEffects = 128;
    private const long RecentMs = 4500;
    private sealed record Pending(long At, PeriodicEffectSnapshot[]? Effects, List<GroupedPeriodicTick> Ticks, uint? MissingHp);
    private sealed record Recent(long At, PeriodicEffectSnapshot[] Effects);
    internal sealed record Settled(long WindowId, uint Target, GroupedPeriodicTick[] Ticks,
        PeriodicEffectSnapshot[]? Effects, PeriodicAllocation[] Allocations, bool Recovered, uint? MissingHp);
    private readonly Dictionary<uint, Pending> pending = new();
    private readonly Dictionary<uint, Recent> recent = new();
    private int count;
    private bool invalid;
    internal long Id { get; private set; } = 1;
    internal long Dropped { get; private set; }

    internal static bool SuppressLegacy(bool enabled, bool isDot, bool onLocalPlayer)
        => enabled && isDot && !onLocalPlayer;

    internal void Clear()
    {
        pending.Clear();
        recent.Clear();
        count = 0;
        invalid = false;
        Id++;
        Dropped = 0;
    }

    internal void Invalidate()
    {
        if (!invalid) Dropped += count;
        invalid = true;
        pending.Clear();
        recent.Clear();
        count = 0;
    }

    internal bool Add(uint target, long at, GroupedPeriodicTick tick, Func<PeriodicEffectSnapshot[]?> snapshot, uint? missingHp = null)
    {
        if (invalid || target == 0 || tick.Amount == 0 || count >= MaxTicks
            || (!pending.ContainsKey(target) && pending.Count >= MaxTargets))
        {
            Invalidate();
            Dropped++;
            return false;
        }
        if (!pending.TryGetValue(target, out var group))
        {
            var effects = snapshot();
            if (effects is { Length: > MaxEffects })
            {
                Invalidate();
                Dropped++;
                return false;
            }
            group = new Pending(at, effects, new List<GroupedPeriodicTick>(), missingHp);
            pending.Add(target, group);
        }
        group.Ticks.Add(tick);
        count++;
        return true;
    }

    // Return fully resolved groups, then reset the current frame. No game object
    // pointers or mutable game status lists survive collection.
    internal List<Settled> Drain(bool healing = false)
    {
        var result = new List<Settled>(pending.Count);
        try
        {
            if (invalid) return result;
            foreach (var (target, group) in pending)
            {
                var effects = group.Effects;
                var recovered = false;
                if (effects != null && recent.TryGetValue(target, out var previous)
                    && group.At >= previous.At && group.At - previous.At <= RecentMs)
                    effects = Recover(group, effects, previous.Effects, out recovered);

                // Do not refresh recovered data: only directly observed active effects
                // enter history, and only the most recent nonempty real snapshot.
                if (group.Effects is { Length: > 0 } observed)
                {
                    if (!recent.ContainsKey(target) && recent.Count >= MaxTargets) recent.Clear();
                    recent[target] = new Recent(group.At, observed);
                }
                var ticks = group.Ticks.ToArray();
                var allocations = (healing ? GroupedHotAttribution.Resolve(ticks, effects)
                    : GroupedPeriodicAttribution.Resolve(ticks, effects)).ToArray();
                result.Add(new Settled(Id, target, ticks, effects, allocations, recovered, group.MissingHp));
            }
            return result;
        }
        catch
        {
            Invalidate();
            throw;
        }
        finally
        {
            pending.Clear();
            count = 0;
            invalid = false;
            Id++;
        }
    }

    private static PeriodicEffectSnapshot[] Recover(Pending group, PeriodicEffectSnapshot[] current,
        PeriodicEffectSnapshot[] old, out bool recovered)
    {
        recovered = false;
        // Never introduce an expired effect into an aggregate with absent or
        // incomplete source coverage. Only explicitly sourced unnamed messages
        // are candidates; named events already identify their own effect.
        if (group.Ticks.Any(x => x.Status != 0 || PeriodicOwnership.NormalizeSource(x.Source) == 0
            || x.Owner is not (PeriodicOwner.Yours or PeriodicOwner.NotYours))) return current;
        var reported = group.Ticks.Select(x => x.Source).ToHashSet();
        if (current.Any(x => x.Source == 0 || !reported.Contains(x.Source))) return current;
        var missing = reported.Where(s => !current.Any(x => x.Source == s)).ToArray();
        if (missing.Length == 0) return current;
        var additions = new List<PeriodicEffectSnapshot>();
        foreach (var source in missing)
        {
            var matches = old.Where(x => x.Source == source).ToArray();
            if (matches.Length != 1 || matches[0].Owner == null
                || group.Ticks.Any(x => x.Source == source && x.Owner != matches[0].Owner)) return current;
            additions.Add(matches[0]);
        }
        if (current.Length + additions.Count > MaxEffects) return current;
        recovered = true;
        return current.Concat(additions).ToArray();
    }
}
