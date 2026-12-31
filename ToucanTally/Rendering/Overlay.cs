using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using ToucanTally.Events;
using ToucanTally.Formatting;

namespace ToucanTally.Rendering;

/// <summary>
/// Draws all combat text on top of the game. It is an invisible window the size of the whole screen that mouse
/// clicks pass straight through. Every frame it takes the new combat events, drops the ones the settings hide,
/// merges repeated hits, and sends each event to the box it belongs to (Outgoing, Incoming, Notifications, or a
/// custuom box the player added). In move mode it also shows a window for every box that you can drag and resize.
/// </summary>
internal sealed class Overlay : IDisposable
{
    private const ImGuiWindowFlags OverlayFlags =
        ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoTitleBar |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
        ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;

    private const ImGuiWindowFlags MoveBoxFlags =
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoNav;

    private readonly Plugin plugin;
    private readonly FontService fonts = new();
    private readonly ConcurrentQueue<CombatEvent> queue = new();
    private readonly Dictionary<Guid, ScrollAreaRuntime> runtimes = new();
    private readonly List<Guid> removedAreas = new();
    private readonly Aggregator aggregator = new();
    private readonly SupportAoeBatcher supportAoe = new();
    private readonly List<(CombatEvent Event, long At)> shieldPairs = new();
    private readonly List<CombatEvent> routed = new();
    private readonly List<CombatEvent> ready = new();
    private readonly Preview preview = new();
    private readonly FloatingDamageRuntime floatingDamage = new();
    private int invalidateWorldTargets;

    private const float SnapReachPixels = 8f;
    // Shield gauge observations can precede staggered screen-log heals by over two seconds.
    // Pair only identical executions and recipients, even within this longer window.
    private const long ShieldPairWindowMs = 3500;

    private enum GrabState
    {
        None,
        Pending,
        Moving,
        Resizing,
    }

    private readonly List<float> snapEdgesX = new();
    private readonly List<float> snapEdgesY = new();
    private readonly List<float> snapCentresX = new();
    private readonly List<float> snapCentresY = new();
    private GrabState grab;
    private Guid grabbedArea;
    private Vector2 grabOffset;
    private Vector2 grabPos;
    private Vector2 grabSize;

    public bool MoveMode;
    public bool PreviewMode;
    internal OverlayProfile Profile { get; } = new();

    public Overlay(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.PluginInterface.UiBuilder.Draw += Draw;
    }

    /// <summary>
    /// Called by the game hooks, on the game's own thread. The event waits in a queue and is picked up the next
    /// time a frame is drawn.
    /// </summary>
    public void Enqueue(CombatEvent combatEvent)
    {
        // Record before making the event visible to the UI thread, which can attach a shield amount.
        plugin.EventLog.RecordCombat(combatEvent, displayed: false);
        queue.Enqueue(combatEvent);
    }

    /// <summary>Removes all text on screen and everything still waiting. Used by the factory reset.</summary>
    public void Clear()
    {
        runtimes.Clear();
        floatingDamage.Clear();
        queue.Clear();
        shieldPairs.Clear();
        aggregator.Clear();
        supportAoe.Clear();
        routed.Clear();
        ready.Clear();
        grab = GrabState.None;
    }

    // Zone/login callbacks may arrive outside the draw loop.
    public void InvalidateWorldTargets() => Interlocked.Exchange(ref invalidateWorldTargets, 1);

    public void Dispose()
    {
        Plugin.PluginInterface.UiBuilder.Draw -= Draw;
        fonts.Dispose();
    }

    /// <summary>
    /// Runs once per frame - this draws the "area".
    /// </summary>
    private void Draw()
    {
        // No Stopwatch calls, queue counts or runtime scans on the disabled path.
        var measuring = Profile.Active;
        var queuedBefore = measuring ? queue.Count : 0;
        var started = measuring ? Stopwatch.GetTimestamp() : 0;
        var configuration = plugin.Configuration;
        var viewport = ImGuiHelpers.MainViewport;
        var deltaSeconds = ImGui.GetIO().DeltaTime;
        if (Interlocked.Exchange(ref invalidateWorldTargets, 0) != 0)
        {
            floatingDamage.Clear();
            if (DamageTextMotion.IsFloating(configuration.DamagePlacement))
            {
                // Pending events with old entity IDs must not attach to newly loaded objects.
                queue.Clear();
                aggregator.Clear();
            }
        }
        if (!DamageTextMotion.IsFloating(configuration.DamagePlacement) && floatingDamage.ActiveCount != 0)
            floatingDamage.Clear();

        if (PreviewMode)
        {
            preview.Tick(deltaSeconds, queue, plugin.Names, configuration.BuffIcons);
        }

        var routeStarted = measuring ? Stopwatch.GetTimestamp() : 0;
        var counts = Route(configuration, deltaSeconds, measuring);
        var routeEnded = measuring ? Stopwatch.GetTimestamp() : 0;

        ImGui.SetNextWindowPos(viewport.Pos);
        ImGui.SetNextWindowSize(viewport.Size);
        try
        {
            if (ImGui.Begin("ToucanTally##overlay", OverlayFlags))
            {
                var drawList = ImGui.GetWindowDrawList();
                foreach (var area in configuration.Areas)
                {
                    if (runtimes.TryGetValue(area.Id, out var runtime))
                    {
                        runtime.Draw(area, configuration, fonts, drawList, viewport.Pos, viewport.Size, deltaSeconds);
                    }
                }
                floatingDamage.Draw(configuration, fonts, drawList, viewport.Pos, viewport.Size, deltaSeconds, PreviewMode);
            }
        }
        finally
        {
            ImGui.End();
        }

        if (MoveMode)
        {
            DrawMoveBoxes(configuration, viewport.Pos, viewport.Size);
        }

        if (measuring)
        {
            var ended = Stopwatch.GetTimestamp();
            var pending = 0;
            var active = floatingDamage.ActiveCount;
            foreach (var runtime in runtimes.Values)
            {
                pending += runtime.PendingCount;
                active += runtime.ActiveCount;
            }
            Profile.Record(new OverlayFrameSample(
                deltaSeconds * 1000.0, Stopwatch.GetElapsedTime(routeStarted, routeEnded).TotalMilliseconds,
                Stopwatch.GetElapsedTime(started, ended).TotalMilliseconds,
                queuedBefore, queue.Count, counts.Drained, counts.Routed, counts.Dropped,
                pending, active, aggregator.PendingCount + supportAoe.PendingCount, shieldPairs.Count));
        }
    }

    /// <summary>
    /// Takes every event that came in since the last frame. Drops the ones that are switched off or filtered out,
    /// merges repeated hits of the same skill, and hands the rest to the box they belong to.
    /// </summary>
    private (int Drained, int Routed, int Dropped) Route(Configuration configuration, float deltaSeconds, bool measuring)
    {
        var drained = 0;
        var routedCount = 0;
        var droppedCount = 0;
        ready.Clear();
        routed.Clear();
        removedAreas.Clear();
        foreach (var id in runtimes.Keys)
            if (!HasArea(configuration, id)) removedAreas.Add(id);
        foreach (var id in removedAreas) runtimes.Remove(id);
        // Stable compaction keeps FIFO pairing order without a per-frame capturing predicate.
        var kept = 0;
        for (var i = 0; i < shieldPairs.Count; i++)
        {
            var pair = shieldPairs[i];
            if (!configuration.Events.TryGetValue(pair.Event.Category, out var setting) || !setting.Enabled) continue;
            if (Filtered(pair.Event, setting, configuration) && !KeepHiddenHealForPairing(pair.Event, setting, configuration))
            {
                CountFilteredImpact(pair.Event, configuration);
                continue;
            }
            if (kept != i) shieldPairs[kept] = pair;
            kept++;
        }
        if (kept < shieldPairs.Count) shieldPairs.RemoveRange(kept, shieldPairs.Count - kept);
        var now = Environment.TickCount64;
        while (queue.TryDequeue(out var combatEvent))
        {
            if (measuring) drained++;
            if (!configuration.Events.TryGetValue(combatEvent.Category, out var setting) || !setting.Enabled)
            {
                continue;
            }

            var canPair = CanWaitForShieldPair(combatEvent, setting, configuration, now);
            if (Filtered(combatEvent, setting, configuration) && !(canPair && KeepHiddenHealForPairing(combatEvent, setting, configuration)))
            {
                CountFilteredImpact(combatEvent, configuration);
                continue;
            }

            if (canPair) shieldPairs.Add((combatEvent, now));
            else routed.Add(combatEvent);
        }
        for (var i = 0; i < shieldPairs.Count;)
        {
            var (first, at) = shieldPairs[i];
            var firstHeal = first.Category is EventCategory.IncomingHeal or EventCategory.OutgoingHeal;
            var opposite = first.Category switch { EventCategory.IncomingHeal => EventCategory.IncomingShield, EventCategory.OutgoingHeal => EventCategory.OutgoingShield, EventCategory.IncomingShield => EventCategory.IncomingHeal, _ => EventCategory.OutgoingHeal };
            var match = -1;
            if (configuration.CombineHealingAndShields)
            for (var j = 0; j < shieldPairs.Count; j++)
            {
                if (j == i) continue;
                var (other, otherAt) = shieldPairs[j];
                if (other.Category != opposite || !ShieldPairing.SameExecution(first, other) || Math.Abs(otherAt - at) > ShieldPairWindowMs) continue;
                if (configuration.Events[first.Category].AreaId != configuration.Events[other.Category].AreaId) continue;
                if (match >= 0) { match = -1; break; }
                match = j;
            }
            if (match < 0 && configuration.CombineHealingAndShields && now - at < ShieldPairWindowMs) { i++; continue; }
            shieldPairs.RemoveAt(i);
            if (match >= 0)
            {
                if (match > i) match--;
                var other = shieldPairs[match].Event;
                shieldPairs.RemoveAt(match);
                var healing = firstHeal ? first : other;
                healing.ShieldAmount = firstHeal ? other.Amount : first.Amount;
                routed.Add(KeepHiddenHealForPairing(healing, configuration.Events[healing.Category], configuration)
                    ? ShieldPairing.ShieldOnlyContribution(healing) : healing);
                if (match < i) i--;
            }
            else routed.Add(first);
        }
        foreach (var combatEvent in routed)
        {
            if (!configuration.Events.TryGetValue(combatEvent.Category, out var setting) || !setting.Enabled) continue;
            if (Filtered(combatEvent, setting, configuration))
            {
                CountFilteredImpact(combatEvent, configuration);
                continue;
            }
            // Floating damage/heals keep their actual individual recipients and must never enter
            // the cast-wide aggregation path, even if an unavailable target later falls back.
            if (DamageTextMotion.Separate(combatEvent, configuration.DamagePlacement, configuration.ApplyModesToHealing))
            {
                ready.Add(combatEvent);
                continue;
            }
            // How long to wait for more hits of the same skill before showing them as one text, for example
            // "18,210 Overpower (5 hits)" for an AoE. Zero shows every hit on its own.
            var window = setting.ThrottleSeconds;
            if (configuration.MergeAoe && combatEvent.Category is EventCategory.OutgoingDamage)
            {
                window = MathF.Max(window, configuration.AoeMergeSeconds);
            }

            // Automatic direct-heal merging is execution-based, not a blanket delay.
            // Only a known multi-impact cast needs to enter the automatic batch.
            window = Aggregator.HealWindow(combatEvent, window, configuration.HealMergeSeconds,
                configuration.MergeHeals, configuration.AutomaticAoeMerging);

            // Pair and filter each recipient before timed support consolidation.
            var shield = combatEvent.Category is EventCategory.IncomingShield or EventCategory.OutgoingShield;
            var hot = combatEvent.IsTick && combatEvent.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal);
            if ((shield && configuration.MergeShields || hot && configuration.MergeHeals)
                && SupportAoeBatcher.Eligible(combatEvent))
            {
                var incomingCategory = shield ? EventCategory.IncomingShield : EventCategory.IncomingHeal;
                var outgoingCategory = shield ? EventCategory.OutgoingShield : EventCategory.OutgoingHeal;
                var includeSelf = configuration.IncludeSelfInAoeHeals
                    && configuration.Events.TryGetValue(incomingCategory, out var incomingSupport) && incomingSupport.Enabled
                    && configuration.Events.TryGetValue(outgoingCategory, out var outgoingSupport) && outgoingSupport.Enabled;
                if (supportAoe.Add(combatEvent, now, includeSelf, ready)) continue;
            }
            var combinedHealing = CombinedHealing(combatEvent, configuration);
            aggregator.Add(combatEvent, window, ready, AutomaticMerge(combatEvent, configuration) || combinedHealing,
                combinedHealing: combinedHealing);
        }

        aggregator.Tick(deltaSeconds, ready);
        supportAoe.Tick(now, ready);

        foreach (var combatEvent in ready)
        {
            if (!configuration.Events.TryGetValue(combatEvent.Category, out var setting) || !setting.Enabled || Filtered(combatEvent, setting, configuration)) continue;
            bool dropped;
            if (DamageTextMotion.Separate(combatEvent, configuration.DamagePlacement, configuration.ApplyModesToHealing)
                && HasArea(configuration, setting.AreaId)
                && floatingDamage.TryAdd(combatEvent, setting, configuration, PreviewMode, out dropped))
            {
                // Successfully routed to the world renderer; do not emit a second scroll line.
            }
            else
            {
                if (!runtimes.TryGetValue(setting.AreaId, out var runtime))
                {
                    if (!HasArea(configuration, setting.AreaId)) continue;
                    runtime = new ScrollAreaRuntime();
                    runtimes[setting.AreaId] = runtime;
                }
                dropped = runtime.Add(LineComposer.Compose(combatEvent, setting, configuration));
            }
            if (measuring)
            {
                routedCount++;
                if (dropped) droppedCount++;
            }
            // Preview events are synthetic and must not enter reference-parser comparisons.
            if (!PreviewMode) plugin.EventLog.RecordCombat(combatEvent, displayed: true);
        }
        return (drained, routedCount, droppedCount);
    }

    /// <summary>
    /// True when the settings say this event should not show: its number is below the minimum set on the Events
    /// page, it is a heal that was all overheal, or it is hidden on the Filters page.
    /// </summary>
    private static bool HasArea(Configuration configuration, Guid id)
    {
        foreach (var area in configuration.Areas)
            if (area.Id == id) return true;
        return false;
    }

    private static bool AutomaticMerge(CombatEvent combatEvent, Configuration configuration)
        => configuration.AutomaticAoeMerging &&
            ((configuration.MergeAoe && combatEvent.Category == EventCategory.OutgoingDamage &&
                !DamageTextMotion.IsFloating(configuration.DamagePlacement)) ||
             (configuration.MergeHeals && Aggregator.HasMultipleDirectHealImpacts(combatEvent)));

    // Category filters and per-recipient shield pairing run before consolidation.
    // A mixed cast routes to outgoing only if both categories are enabled; disabling
    // either or automatic cast merging preserves the original directional behavior.
    private static bool CombinedHealing(CombatEvent combatEvent, Configuration configuration)
        => configuration.MergeHeals && configuration.AutomaticAoeMerging && configuration.IncludeSelfInAoeHeals
            && combatEvent.ExecutionId != 0 && combatEvent.CombinedHealHits > 1 && !combatEvent.IsTick
            && combatEvent.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal)
            && configuration.Events.TryGetValue(EventCategory.IncomingHeal, out var incoming) && incoming.Enabled
            && configuration.Events.TryGetValue(EventCategory.OutgoingHeal, out var outgoing) && outgoing.Enabled;

    private void CountFilteredImpact(CombatEvent combatEvent, Configuration configuration)
    {
        // Individual floating events never participate in a cast completion batch.
        if (DamageTextMotion.Separate(combatEvent, configuration.DamagePlacement, configuration.ApplyModesToHealing)) return;
        var combinedHealing = CombinedHealing(combatEvent, configuration);
        if (combatEvent.ExecutionId != 0 && (AutomaticMerge(combatEvent, configuration) || combinedHealing))
            aggregator.Add(combatEvent, 0, ready, automatic: true, visible: false, combinedHealing: combinedHealing);
    }

    private bool CanWaitForShieldPair(CombatEvent e, EventSetting setting, Configuration c, long now)
    {
        if (!c.CombineHealingAndShields || e.IsTick || e.PureShield || e.ExecutionId == 0) return false;
        EventCategory? opposite = e.Category switch
        {
            EventCategory.IncomingHeal => EventCategory.IncomingShield,
            EventCategory.OutgoingHeal => EventCategory.OutgoingShield,
            EventCategory.IncomingShield => EventCategory.IncomingHeal,
            EventCategory.OutgoingShield => EventCategory.OutgoingHeal,
            _ => null,
        };
        if (opposite is not { } category || !c.Events.TryGetValue(category, out var counterpart) ||
            !counterpart.Enabled || counterpart.AreaId != setting.AreaId) return false;
        var expectsBarrier = e.Category is (EventCategory.IncomingHeal or EventCategory.OutgoingHeal)
            && plugin.ShieldTracker.PairingExpectations.Contains(e, now);
        return ShieldPairing.CanWait(e, expectsBarrier, counterpartEnabledInSameArea: true);
    }

    private static bool KeepHiddenHealForPairing(CombatEvent e, EventSetting setting, Configuration c)
        => c.CombineHealingAndShields && CombinedHealing(e, c) && !e.PureShield && e.SourceId != 0 && e.TargetId != 0 && e.ActionId != 0
            && c.HideFullOverheals && !c.ShowOverhealAmount && e.Overheal > 0 && e.Overheal >= e.Amount
            && !Filtered(e, setting, c, ignoreFullOverheal: true);

    private static bool Filtered(CombatEvent combatEvent, EventSetting setting, Configuration configuration, bool ignoreFullOverheal = false)
    {
        if (combatEvent.IsAutoAttack && configuration.AutoAttacks == AutoAttackDisplay.Hidden)
        {
            return true;
        }

        if (combatEvent.Amount > 0 && combatEvent.Amount < setting.MinAmount)
        {
            return true;
        }

        if (!configuration.ShowOutgoingHots && combatEvent.IsTick && combatEvent.Category == EventCategory.OutgoingHeal)
        {
            return true;
        }

        if (!ignoreFullOverheal && configuration.HideFullOverheals && !configuration.ShowOverhealAmount && combatEvent.Overheal > 0 && combatEvent.Overheal >= combatEvent.Amount)
        {
            return true;
        }

        var name = combatEvent.Name ?? combatEvent.Label;
        foreach (var filter in configuration.SpellFilters)
        {
            if (!string.Equals(filter.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (filter.Hide || (combatEvent.Amount > 0 && combatEvent.Amount < filter.MinAmount))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Move mode: shows one normal window per box. Dragging or resizing that window moves or resizes the box, and
    /// the new position is saved. Positions are stored as a fraction of the screen size, so the layout stays the
    /// same after a resolution change.
    /// </summary>
    private void DrawMoveBoxes(Configuration configuration, Vector2 viewportPos, Vector2 viewportSize)
    {
        var io = ImGui.GetIO();
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            grab = GrabState.None;
        }

        var changed = false;
        foreach (var area in configuration.Areas)
        {
            var titleHeight = ImGui.GetFrameHeight();
            var titleOffset = new Vector2(0, titleHeight);
            ImGui.SetNextWindowPos(viewportPos + new Vector2(area.X * viewportSize.X, area.Y * viewportSize.Y) - titleOffset, ImGuiCond.Appearing);
            ImGui.SetNextWindowSize(new Vector2(area.Width, area.Height) + titleOffset, ImGuiCond.Appearing);

            if (grab == GrabState.Moving && grabbedArea == area.Id)
            {
                var boxSize = grabSize - titleOffset;
                var boxPos = io.MousePos - grabOffset + titleOffset;
                CollectSnapTargets(configuration, area, viewportPos, viewportSize);
                if (configuration.SnapAreas && !io.KeyShift)
                {
                    var reach = SnapReachPixels * ImGuiHelpers.GlobalScale;
                    boxPos.X += SnapOffset(boxPos.X, boxSize.X, snapEdgesX, snapCentresX, reach);
                    boxPos.Y += SnapOffset(boxPos.Y, boxSize.Y, snapEdgesY, snapCentresY, reach);
                }

                // ImGui places windows on whole pixels.
                boxPos = new Vector2(MathF.Floor(boxPos.X), MathF.Floor(boxPos.Y));
                ImGui.SetNextWindowPos(boxPos - titleOffset, ImGuiCond.Always);
                DrawGuides(boxPos, boxSize, viewportPos, viewportSize);
            }

            ImGui.SetNextWindowBgAlpha(0.35f);
            try
            {
                if (ImGui.Begin($"{area.Name}##move{area.Id}", MoveBoxFlags))
                {
                    ImGui.TextDisabled("Drag to move. Drag the corner to resize.");
                    if (configuration.SnapAreas)
                    {
                        ImGui.TextDisabled("Hold Shift to move without snapping.");
                    }

                    var windowPos = ImGui.GetWindowPos();
                    var windowSize = ImGui.GetWindowSize();
                    TrackGrab(area, windowPos, windowSize, io.MousePos);

                    var pos = windowPos + titleOffset;
                    var size = windowSize - titleOffset;
                    var savedPos = viewportPos + new Vector2(area.X * viewportSize.X, area.Y * viewportSize.Y);
                    if (MathF.Abs(pos.X - savedPos.X) > 0.5f || MathF.Abs(pos.Y - savedPos.Y) > 0.5f || MathF.Abs(size.X - area.Width) > 0.5f || MathF.Abs(size.Y - area.Height) > 0.5f)
                    {
                        area.X = (pos.X - viewportPos.X) / viewportSize.X;
                        area.Y = (pos.Y - viewportPos.Y) / viewportSize.Y;
                        area.Width = size.X;
                        area.Height = size.Y;
                        changed = true;
                    }
                }
            }
            finally
            {
                ImGui.End();
            }
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    /// <summary>Tells a move from a resize, because only a moved window may be snapped.</summary>
    private void TrackGrab(ScrollAreaConfig area, Vector2 windowPos, Vector2 windowSize, Vector2 mousePos)
    {
        if (grab == GrabState.None)
        {
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left) && ImGui.IsWindowHovered())
            {
                grab = GrabState.Pending;
                grabbedArea = area.Id;
                grabOffset = mousePos - windowPos;
                grabPos = windowPos;
                grabSize = windowSize;
            }

            return;
        }

        if (grabbedArea != area.Id)
        {
            return;
        }

        if (windowSize != grabSize)
        {
            grab = GrabState.Resizing;
        }
        else if (grab == GrabState.Pending && windowPos != grabPos)
        {
            grab = GrabState.Moving;
        }
    }

    private void CollectSnapTargets(Configuration configuration, ScrollAreaConfig moving, Vector2 viewportPos, Vector2 viewportSize)
    {
        snapEdgesX.Clear();
        snapEdgesY.Clear();
        snapCentresX.Clear();
        snapCentresY.Clear();

        AddTargets(viewportPos, viewportSize);
        foreach (var other in configuration.Areas)
        {
            if (other.Id != moving.Id)
            {
                AddTargets(
                    viewportPos + new Vector2(other.X * viewportSize.X, other.Y * viewportSize.Y),
                    new Vector2(other.Width, other.Height));
            }
        }

        void AddTargets(Vector2 pos, Vector2 size)
        {
            snapEdgesX.Add(pos.X);
            snapEdgesX.Add(pos.X + size.X);
            snapCentresX.Add(pos.X + size.X / 2);
            snapEdgesY.Add(pos.Y);
            snapEdgesY.Add(pos.Y + size.Y);
            snapCentresY.Add(pos.Y + size.Y / 2);
        }
    }

    private static float SnapOffset(float start, float size, List<float> edges, List<float> centres, float reach)
    {
        var best = 0f;
        var bestDistance = reach;
        Consider(start, edges);
        Consider(start + size, edges);
        Consider(start + size / 2, centres);
        return best;

        void Consider(float value, List<float> targets)
        {
            foreach (var target in targets)
            {
                var distance = MathF.Abs(target - value);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = target - value;
                }
            }
        }
    }

    /// <summary>Faint lines out of each edge of the dragged box, bright where it lines up with a target.</summary>
    private void DrawGuides(Vector2 boxPos, Vector2 boxSize, Vector2 viewportPos, Vector2 viewportSize)
    {
        var drawList = ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport);
        var faint = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.25f));
        var bright = ImGui.GetColorU32(new Vector4(1f, 0.8f, 0.2f, 0.9f));
        var viewportEnd = viewportPos + viewportSize;

        Vertical(boxPos.X, snapEdgesX, true);
        Vertical(boxPos.X + boxSize.X, snapEdgesX, true);
        Vertical(boxPos.X + boxSize.X / 2, snapCentresX, false);
        Horizontal(boxPos.Y, snapEdgesY, true);
        Horizontal(boxPos.Y + boxSize.Y, snapEdgesY, true);
        Horizontal(boxPos.Y + boxSize.Y / 2, snapCentresY, false);

        void Vertical(float x, List<float> targets, bool always)
        {
            var aligned = Aligned(x, targets);
            if (aligned || always)
            {
                drawList.AddLine(new Vector2(x, viewportPos.Y), new Vector2(x, viewportEnd.Y), aligned ? bright : faint);
            }
        }

        void Horizontal(float y, List<float> targets, bool always)
        {
            var aligned = Aligned(y, targets);
            if (aligned || always)
            {
                drawList.AddLine(new Vector2(viewportPos.X, y), new Vector2(viewportEnd.X, y), aligned ? bright : faint);
            }
        }

        static bool Aligned(float value, List<float> targets)
        {
            foreach (var target in targets)
            {
                if (MathF.Abs(target - value) < 1f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
