using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using ToucanTally.Events;
using ToucanTally.Formatting;

namespace ToucanTally.Rendering;

/// <summary>Optional presentation stream; no native hooks or new combat attribution.</summary>
internal sealed class FloatingDamageRuntime
{
    private sealed class Line
    {
        public required ComposedLine Content { get; init; }
        public required Guid AreaId { get; init; }
        public required ulong ObjectId { get; init; }
        public required uint EntityId { get; init; }
        public required bool Preview { get; init; }
        public required bool Follow { get; init; }
        public required int Slot { get; init; }
        public required float Lifetime { get; init; }
        public Vector3 Anchor;
        public float Elapsed;
    }

    private readonly List<Line> lines = new(DamageTextMotion.MaxActive);
    // One object lookup per followed actor per frame. Never retain object wrappers across frames.
    private readonly Dictionary<ulong, Vector3?> frameAnchors = new();
    public int ActiveCount => lines.Count;

    public void Clear()
    {
        lines.Clear();
        frameAnchors.Clear();
    }

    private static Vector3 Anchor(IGameObject actor)
        => actor.Position + Vector3.UnitY * Math.Clamp(0.8f + actor.HitboxRadius * 0.4f, 0.8f, 3f);

    private static bool Project(Vector3 world, out Vector2 screen)
        => Plugin.GameGui.WorldToScreen(world, out screen) && float.IsFinite(screen.X) && float.IsFinite(screen.Y);

    /// <summary>False means fall back to the assigned scroll area, with no duplicate floating line.</summary>
    public bool TryAdd(CombatEvent e, EventSetting setting, Configuration configuration, bool previewMode, out bool dropped)
    {
        dropped = false;
        if (!DamageTextMotion.Separate(e, configuration.DamagePlacement, configuration.ApplyModesToHealing)) return false;

        var preview = previewMode && e.TargetId == 0;
        ulong objectId = 0;
        var anchor = Vector3.Zero;
        if (!preview)
        {
            if (e.TargetId == 0 || Plugin.ObjectTable.SearchByEntityId(e.TargetId) is not { } target || !target.IsValid())
                return false;
            anchor = Anchor(target);
            if (!Project(anchor, out _)) return false;
            objectId = target.GameObjectId;
            if (objectId == 0) return false;
        }

        // Expire the oldest line only when capacity is exhausted. Keep at most eight
        // live slots per object so a fast burst cannot pile unbounded text on one recipient.
        var occupied = 0;
        var oldestForTarget = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            var existing = lines[i];
            if (existing.ObjectId != objectId || existing.Preview != preview) continue;
            occupied |= 1 << existing.Slot;
            if (oldestForTarget < 0) oldestForTarget = i;
        }
        var slot = DamageTextMotion.FreeSlot(occupied);
        if (slot < 0 && oldestForTarget >= 0)
        {
            slot = lines[oldestForTarget].Slot;
            lines.RemoveAt(oldestForTarget);
            dropped = true;
        }
        if (lines.Count >= DamageTextMotion.MaxActive)
        {
            lines.RemoveAt(0);
            dropped = true;
        }
        if (slot < 0) slot = 0;

        lines.Add(new Line
        {
            Content = LineComposer.Compose(e, setting, configuration, floating: true),
            AreaId = setting.AreaId,
            ObjectId = objectId,
            EntityId = e.TargetId,
            Preview = preview,
            Follow = configuration.DamagePlacement == DamageTextPlacement.FollowEnemy,
            Slot = slot,
            Anchor = anchor,
            Lifetime = DamageTextMotion.Lifetime(configuration.FloatingDamageSeconds),
        });
        return true;
    }

    public void Draw(Configuration configuration, FontService fonts, ImDrawListPtr drawList,
        Vector2 viewportPos, Vector2 viewportSize, float deltaSeconds, bool previewMode)
    {
        if (lines.Count == 0) return;
        frameAnchors.Clear();
        var kept = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            line.Elapsed += MathF.Max(0f, deltaSeconds);
            if (line.Elapsed >= line.Lifetime || (line.Preview && !previewMode)) continue;
            var area = FindArea(configuration, line.AreaId);
            if (area == null) continue;
            if (kept != i) lines[kept] = line;
            kept++;

            Vector2 screen;
            if (line.Preview)
            {
                screen = viewportPos + viewportSize * new Vector2(0.5f, 0.48f);
            }
            else
            {
                if (line.Follow)
                {
                    if (!frameAnchors.TryGetValue(line.ObjectId, out var updated))
                    {
                        var actor = Plugin.ObjectTable.SearchById(line.ObjectId);
                        updated = actor != null && actor.IsValid() && actor.EntityId == line.EntityId ? Anchor(actor) : null;
                        frameAnchors[line.ObjectId] = updated;
                    }
                    // If the actor disappears, finish at the last known world position;
                    // never attach to the current target or another object sharing an entity ID.
                    if (updated is { } known) line.Anchor = known;
                }
                if (!Project(line.Anchor, out screen)) continue;
            }

            var style = line.Content.Sticky ? area.Sticky : area.Normal;
            var family = style.InheritFont ? configuration.Master.Font : style.Font;
            var file = style.InheritFont ? configuration.Master.CustomFont : style.CustomFont;
            var baseSize = style.InheritFont ? configuration.Master.FontSize : style.FontSize;
            var outline = style.InheritFont ? configuration.Master.Outline : style.Outline;
            var restSize = line.Content.RestSize(baseSize);
            var (number, scale, atlasScale, overhealText) = line.Content.AnimatedDamage?.Frame(line.Elapsed, line.Lifetime)
                ?? ((string?)null, 1f, 1f, (string?)null);
            var progress = line.Elapsed / line.Lifetime;
            var motion = line.Content.AnimatedDamage;
            var drift = DamageTextMotion.DriftProgress(motion?.Animation ?? DamageNumberAnimation.Instant, progress);
            var offset = DamageTextMotion.Offset(line.Slot, restSize, configuration.FloatingDamageSpread, drift);
            offset.Y += restSize * (motion?.VerticalOffset(line.Elapsed, line.Lifetime) ?? 0f);
            var alpha = DamageTextMotion.Alpha(progress);
            var glow = CosmeticEffects.Glow(style.Glow, line.Elapsed, style.GlowStrength);
            var drawSize = restSize * scale;
            ScrollAreaRuntime.DrawLine(line.Content, area, configuration, family, file, restSize * atlasScale, drawSize,
                outline, fonts, drawList, screen, offset.X, 0f, offset.Y - drawSize / 2f, alpha, glow, number, overhealText);
        }
        if (kept < lines.Count) lines.RemoveRange(kept, lines.Count - kept);
    }

    private static ScrollAreaConfig? FindArea(Configuration configuration, Guid id)
    {
        foreach (var area in configuration.Areas)
            if (area.Id == id) return area;
        return null;
    }
}
