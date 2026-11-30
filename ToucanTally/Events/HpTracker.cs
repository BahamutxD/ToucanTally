using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace ToucanTally.Events;

/// <summary>
/// Remembers whether a character was at full HP a moment ago. A heal-over-time tick has no server action result to
/// calculate overheal from, but a tick that lands on someone who was already at full HP healed nothing, so it can
/// be treated as a full overheal and hidden like any other.
/// Only characters that were asked about (and you) are followed, and they are dropped again when not asked about.
/// </summary>
internal sealed class HpTracker : IDisposable
{
    private const long ForgetMs = 30_000;

    private struct Sample
    {
        public bool FullNow;
        public bool FullBefore;
        public long Asked;
    }

    private readonly Dictionary<uint, Sample> samples = new();
    private readonly List<uint> scratch = new();

    public HpTracker()
    {
        Plugin.Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
    }

    /// <summary>
    /// True when the character was at full HP one frame before the latest one. That value is from before the heal
    /// that is being shown, whichever order the game handles the HP change and the flying text in.
    /// </summary>
    public bool WasFull(uint entityId)
    {
        if (entityId == 0)
        {
            return false;
        }

        if (!samples.TryGetValue(entityId, out var sample))
        {
            sample = default;
        }

        sample.Asked = Environment.TickCount64;
        samples[entityId] = sample;
        return sample.FullBefore;
    }

    private void OnUpdate(IFramework framework)
    {
        try
        {
            var now = Environment.TickCount64;
            var localId = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
            if (localId != 0 && !samples.ContainsKey(localId))
            {
                samples[localId] = new Sample { Asked = now };
            }

            scratch.Clear();
            scratch.AddRange(samples.Keys);
            foreach (var id in scratch)
            {
                var sample = samples[id];
                if (id != localId && now - sample.Asked > ForgetMs)
                {
                    samples.Remove(id);
                    continue;
                }

                if (id == localId)
                {
                    sample.Asked = now;
                }

                var chara = Plugin.ObjectTable.SearchByEntityId(id) as IBattleChara;
                sample.FullBefore = sample.FullNow;
                sample.FullNow = chara != null && chara.MaxHp > 0 && chara.CurrentHp >= chara.MaxHp;
                samples[id] = sample;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "HpTracker update failed.");
        }
    }
}
