using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.Textures;
using ToucanTally.Formatting;

namespace ToucanTally.Rendering;

/// <summary>
/// This is where the rendering happens, and where the plugin really comes together 
/// from hooking events, to creating objects that are queued, and finally rendered.
/// 
/// Everything currently on screen in one content box, for example the Outgoing box. A box has two separate streams of
/// text. Normal text scrolls through the box. Sticky text (crits, killing blows) zooms in and stays in the middle
/// for a moment. Each stream uses its own style from the box's settings.
/// </summary>
internal sealed class ScrollAreaRuntime
{
    /// <summary>One piece of combat text on screen, for example "12,345 Heavy Swing" with its icon.</summary>
    private sealed class Line
    {
        /// <summary>The text pieces, colours and icon to draw.</summary>
        public required ComposedLine Content { get; init; }

        /// <summary>1 or -1: which way the curving animation styles bend this text.</summary>
        public required int Side { get; init; }

        /// <summary>Counts up by one for every new text in the stream. Sprinkler uses it to pick an angle.</summary>
        public required int Index { get; init; }

        /// <summary>0 when the text appears, 1 when it is removed.</summary>
        public float Progress;

        /// <summary>
        /// Static text only: which place in the box the text sits in. 0 is the middle, 1 is one step further in the
        /// box's direction, and so on. A text keeps its slot until it is gone and never moves.
        /// </summary>
        public int Slot;

        /// <summary>
        /// Static text moving up or down: where the text sits in the box (distance from the top), worked out once when
        /// it appears and never changed after that.
        /// </summary>
        public float StackY;

        /// <summary>Static text moving up or down: how much height the text takes up, so later texts can stay clear of it.</summary>
        public float Height;

        /// <summary>How wide the text was the last time it was drawn, at its normal size. Used to space texts that move sideways.</summary>
        public float Width;
    }

    private sealed class Stream
    {
        public readonly List<Line> Lines = new();
        public readonly Queue<ComposedLine> Pending = new();
        public int Counter;
    }

    /// <summary>At most this many texts wait for room. In a big burst the oldest waiting text is dropped.</summary>
    private const int MaxPending = 12;

    /// <summary>Static texts moving left or right only get this many places, as texts are wide.</summary>
    private const int MaxStaticSideways = 2;

    /// <summary>Text starts fading out after 70% of its time on screen.</summary>
    private const float FadeStart = 0.7f;

    /// <summary>The sticky zoom-in takes the first 18% of the text's time on screen.</summary>
    private const float IntroEnd = 0.18f;

    /// <summary>Standard "ease out back" constant. It makes the zoom-in overshoot slightly and settle.</summary>
    private const float BackOvershoot = 2.70158f;

    /// <summary>Extra room kept between two texts, as a fraction of the text size.</summary>
    private const float Gap = 0.2f;

    private const float IconGap = 4f;
    private const float LineSpacing = 1.2f;

    /// <summary>The name shown under the main text is 80% of the main text's size.</summary>
    private const float SubLineScale = 0.8f;

    /// <summary>
    /// Where the last static text went. Normal and sticky text share it, so every new text takes the next place in the
    /// box whichever kind it is.
    /// </summary>
    private sealed class StackState
    {
        public bool Valid;
        public float LastY;
        public float LastHeight;
    }

    private readonly Stream normal = new();
    private readonly Stream sticky = new();
    private readonly StackState stack = new();
    private bool stickyFirst;

    internal int PendingCount => normal.Pending.Count + sticky.Pending.Count;
    internal int ActiveCount => normal.Lines.Count + sticky.Lines.Count;

    /// <summary>Queues text and reports whether an older waiting line was evicted by the existing capacity limit.</summary>
    public bool Add(ComposedLine line)
    {
        var stream = line.Sticky ? sticky : normal;
        var dropped = stream.Pending.Count >= MaxPending;
        if (dropped)
        {
            stream.Pending.Dequeue();
        }

        stream.Pending.Enqueue(line);
        return dropped;
    }

    /// <summary>Moves and draws everything in this box for one frame.</summary>
    public void Draw(ScrollAreaConfig area, Configuration configuration, FontService fonts, ImDrawListPtr drawList, Vector2 viewportPos, Vector2 viewportSize, float deltaSeconds)
    {
        var origin = viewportPos + new Vector2(area.X * viewportSize.X, area.Y * viewportSize.Y);
        if (stickyFirst)
        {
            DrawStream(sticky, normal, stack, area, area.Sticky, configuration, fonts, drawList, origin, deltaSeconds);
            DrawStream(normal, sticky, stack, area, area.Normal, configuration, fonts, drawList, origin, deltaSeconds);
        }
        else
        {
            DrawStream(normal, sticky, stack, area, area.Normal, configuration, fonts, drawList, origin, deltaSeconds);
            DrawStream(sticky, normal, stack, area, area.Sticky, configuration, fonts, drawList, origin, deltaSeconds);
        }
        stickyFirst = !stickyFirst;

        // Once the box is empty the next text starts from the beginning of the stack again.
        if (normal.Lines.Count == 0 && sticky.Lines.Count == 0)
        {
            stack.Valid = false;
        }
    }

    private static void DrawStream(Stream stream, Stream other, StackState stack, ScrollAreaConfig area, TextStyle style, Configuration configuration, FontService fonts, ImDrawListPtr drawList, Vector2 origin, float deltaSeconds)
    {
        if (stream.Lines.Count == 0 && stream.Pending.Count == 0) return;

        // "Use master font" on: take the font from the General page instead of this box's own setting.
        var font = style.InheritFont ? configuration.Master.Font : style.Font;
        var customFont = style.InheritFont ? configuration.Master.CustomFont : style.CustomFont;
        var baseSize = style.InheritFont ? configuration.Master.FontSize : style.FontSize;
        var outline = style.InheritFont ? configuration.Master.Outline : style.Outline;
        var lineHeight = baseSize * LineSpacing;
        var isStatic = style.Animation == AnimationStyle.Static;

        Advance(stream, other, stack, area, style, baseSize, lineHeight, area.Width, area.Height, deltaSeconds);

        // Static texts moving left or right sit in a few fixed places across the box.
        var slotStep = area.Width / MaxStaticSideways;

        foreach (var line in stream.Lines)
        {
            var restSize = (float)(line.Content.FontSize ?? baseSize);
            var drawSize = restSize;
            var atlasSize = restSize;
            var alpha = line.Progress < FadeStart ? 1f : 1f - (line.Progress - FadeStart) / (1f - FadeStart);
            var placement = Animations.Position(style, line.Progress, line.Side, line.Index, area.Width, area.Height, lineHeight);
            var x = placement.X;
            var y = placement.Y;

            if (isStatic)
            {
                var (scale, introAlpha) = Impact(line.Progress, style.IntroScale, style.FadeGrow);
                drawSize = restSize * scale;

                // Load the font once at the biggest size the zoom reaches and shrink it while drawing. Asking for a
                // new font size every frame makes Dalamud rebuild its fonts, and the text flickers.
                atlasSize = restSize * MathF.Max(1f, style.IntroScale);
                alpha *= introAlpha;

                // Up and down: the text stays at the height it got when it appeared. Left and right: its fixed place.
                switch (style.Direction)
                {
                    case Direction.Left: x -= line.Slot * slotStep; break;
                    case Direction.Right: x += line.Slot * slotStep; break;
                    default: y = line.StackY; break;
                }

                y -= (drawSize - restSize) / 2f;
            }
            else if (style.Entrance != EntranceEffect.None)
            {
                var (scale, entranceAlpha) = CosmeticEffects.Entrance(style.Entrance, line.Progress * style.TravelSeconds, style.TravelSeconds);
                drawSize = restSize * scale;
                atlasSize = restSize * CosmeticEffects.AtlasScale(style.Entrance);
                alpha *= entranceAlpha;
                y -= (drawSize - restSize) / 2f;
            }

            var glow = CosmeticEffects.Glow(style.Glow, line.Progress * style.TravelSeconds, style.GlowStrength);
            var width = DrawLine(line.Content, area, configuration, font, customFont, atlasSize, drawSize, outline, fonts, drawList, origin, x, placement.Sideways, y, alpha, glow);
            line.Width = drawSize > 0 ? width * restSize / drawSize : width;
        }
    }

    /// <summary>
    /// Size and see-through amount of a static text over its life. It starts big and zooms down to normal size with
    /// a small bounce, stays still, then grows a little while it fades out. Zoom-in size 1 turns the zoom off and
    /// grow while fading 0 turns the growing off.
    /// </summary>
    private static (float Scale, float Alpha) Impact(float progress, float introScale, float fadeGrow)
    {
        if (progress < IntroEnd)
        {
            var u = progress / IntroEnd;
            var eased = 1f + BackOvershoot * MathF.Pow(u - 1f, 3f) + (BackOvershoot - 1f) * MathF.Pow(u - 1f, 2f);
            var scale = introScale + (1f - introScale) * eased;
            return (MathF.Max(scale, 0.5f), MathF.Min(1f, u * 4f));
        }

        if (progress > FadeStart)
        {
            var u = (progress - FadeStart) / (1f - FadeStart);
            return (1f + fadeGrow * u, 1f);
        }

        return (1f, 1f);
    }

    /// <summary>
    /// Moves every text forward by the time since the last frame and removes the ones that are done. Then lets
    /// waiting texts in. Static texts come in straight away in a free place. Moving texts come in once the one
    /// before has moved far enough that they will not overlap.
    /// </summary>
    private static void Advance(Stream stream, Stream other, StackState stack, ScrollAreaConfig area, TextStyle style, float baseSize, float lineHeight, float width, float height, float deltaSeconds)
    {
        var kept = 0;
        var step = deltaSeconds / style.TravelSeconds;
        for (var i = 0; i < stream.Lines.Count; i++)
        {
            var line = stream.Lines[i];
            line.Progress += step;
            if (line.Progress >= 1f) continue;
            if (kept != i) stream.Lines[kept] = line;
            kept++;
        }
        if (kept < stream.Lines.Count) stream.Lines.RemoveRange(kept, stream.Lines.Count - kept);

        if (style.Animation == AnimationStyle.Static)
        {
            var sideways = style.Direction is Direction.Left or Direction.Right;
            while (stream.Pending.Count > 0)
            {
                var content = stream.Pending.Peek();
                if (!sideways)
                {
                    var y = PlaceStatic(stream, other, stack, area, style, content, baseSize, lineHeight, height);
                    if (float.IsNaN(y)) break;
                    stream.Pending.Dequeue();
                    stream.Lines.Add(new Line { Content = content, Side = 1, Index = stream.Counter++, StackY = y, Height = MathF.Min(height, RowsHeight(content, baseSize)) });
                    continue;
                }

                var taken = 0;
                foreach (var line in stream.Lines)
                {
                    if (line.Slot >= 0 && line.Slot < MaxStaticSideways)
                    {
                        taken |= 1 << line.Slot;
                    }
                }

                var slot = 0;
                while (slot < MaxStaticSideways && (taken & (1 << slot)) != 0) slot++;
                if (slot == MaxStaticSideways) break;

                stream.Pending.Dequeue();
                stream.Lines.Add(new Line { Content = content, Side = 1, Index = stream.Counter++, Slot = slot });
            }

            return;
        }

        while (stream.Pending.Count > 0 && HasRoom(stream, style, baseSize, stream.Pending.Peek(), width, height, lineHeight))
        {
            var index = stream.Counter++;
            var side = style.Alternate ? (index % 2 == 0 ? 1 : -1) : 1;
            stream.Lines.Add(new Line { Content = stream.Pending.Dequeue(), Side = side, Index = index });
        }
    }

    /// <summary>
    /// Static text moving up or down: picks the height in the box for a new text. The first text goes where the stack
    /// begins at the opposite edge. New lines seek free space in their direction of growth.
    /// When full, wait for a slot rather than removing existing text.
    /// </summary>
    private static float PlaceStatic(Stream own, Stream other, StackState stack, ScrollAreaConfig area, TextStyle style, ComposedLine content, float baseSize, float lineHeight, float height)
    {
        var up = style.Direction != Direction.Down;
        var h = MathF.Min(height, RowsHeight(content, baseSize));
        var gap = baseSize * Gap;
        var start = up ? MathF.Max(0f, height - h) : 0f;
        var preferred = stack.Valid && (HasStackedLines(own) || HasStackedLines(other))
            ? (up ? stack.LastY - h - gap : stack.LastY + stack.LastHeight + gap) : start;
        bool Free(float y) => y >= 0f && y + h <= height &&
            !Overlaps(own, y, h, gap) && !Overlaps(other, y, h, gap);
        // Slots are measured using the incoming line's resting height and normal spacing.
        // Reserve a contiguous clear run from the starting edge before restarting there.
        var margin = Math.Clamp(area.StaticFreeSlotMargin, 0, 20);
        var required = h + margin * (h + gap);
        var runStart = up ? height - required : 0f;
        var restart = area.PreferFirstStaticSlot && required <= height &&
            !Overlaps(own, runStart, required, gap) && !Overlaps(other, runStart, required, gap);
        var y = restart ? start : preferred;
        if (!Free(y))
        {
            var best = float.NaN;
            ConsiderLines(own);
            ConsiderLines(other);
            Consider(start);
            Consider(0f);
            Consider(MathF.Max(0f, height - h));
            y = best;

            void ConsiderLines(Stream stream)
            {
                foreach (var line in stream.Lines)
                    if (line.Height > 0f)
                        Consider(up ? line.StackY - h - gap : line.StackY + line.Height + gap);
            }

            void Consider(float candidate)
            {
                if (Free(candidate) && (float.IsNaN(best) || (up ? candidate > best : candidate < best)))
                    best = candidate;
            }
            if (float.IsNaN(y))
            {
                // No free position remains: leave existing text alone and wait for a slot.
                return float.NaN;
            }
        }

        stack.Valid = true;
        stack.LastY = y;
        stack.LastHeight = h;
        return y;
    }

    private static bool HasStackedLines(Stream stream)
    {
        foreach (var line in stream.Lines)
            if (line.Height > 0f) return true;
        return false;
    }

    private static bool Overlaps(Stream stream, float y, float h, float gap)
    {
        foreach (var line in stream.Lines)
            if (line.Height > 0f && Covers(line, y, h, gap)) return true;
        return false;
    }

    private static bool Covers(Line line, float y, float h, float gap)
    {
        const float epsilon = 0.01f;
        return line.Height > 0f && y < line.StackY + line.Height + gap - epsilon &&
            line.StackY < y + h + gap - epsilon;
    }

    /// <summary>
    /// True when the next text can start without touching the one before it. Texts moving up or down need the height
    /// of a text (more when a name is shown under it). Texts moving left or right need the width of a text.
    /// The distance a text has moved is its progress times the length of its path, so that is what is compared.
    /// </summary>
    private static bool HasRoom(Stream stream, TextStyle style, float baseSize, ComposedLine next, float width, float height, float lineHeight)
    {
        if (stream.Lines.Count == 0)
        {
            return true;
        }

        var last = stream.Lines[^1];
        float needed;
        float travel;

        if (style.Direction is Direction.Left or Direction.Right)
        {
            // The width is only known once the text has been drawn once.
            if (last.Width <= 0f)
            {
                return false;
            }

            needed = last.Width + baseSize * Gap;
            travel = width;
        }
        else
        {
            // Look at both texts: when moving up the older one is in the way, when moving down it is the newer one.
            needed = MathF.Max(RowsHeight(last.Content, baseSize), RowsHeight(next, baseSize)) + baseSize * Gap;
            travel = height - lineHeight;
        }

        var progressNeeded = needed * Animations.SpacingFactor(style) / MathF.Max(travel, 1f);
        return last.Progress >= progressNeeded;
    }

    /// <summary>How tall a text is: one row, plus the smaller name row when it has one.</summary>
    private static float RowsHeight(ComposedLine line, float baseSize)
    {
        var size = line.FontSize ?? baseSize;
        return size * (line.SubLine == null ? 1f : 1f + SubLineScale);
    }

    /// <summary>
    /// Draws one text: the icon, then each coloured piece of text, then the name underneath if there is one.
    /// The horizontal position comes from the animation, or from the box's alignment setting when the text moves
    /// straight up or down.
    /// </summary>
    private static float DrawLine(ComposedLine content, ScrollAreaConfig area, Configuration configuration, GameFontFamily family, string customFont, float atlasSize, float drawSize, Outline outline, FontService fonts, ImDrawListPtr drawList, Vector2 origin, float? centerX, float sideways, float y, float alpha, float glow)
    {
        var handle = fonts.Get(family, customFont, atlasSize);
        using var pushed = handle?.Push();

        var text = new TextFonts(ImGui.GetFont(), FallbackFont(content, family, customFont, handle != null, atlasSize, fonts));

        var segmentCount = content.Segments.Count;
        Span<float> widths = segmentCount <= 64 ? stackalloc float[segmentCount] : new float[segmentCount];
        var textWidth = 0f;
        for (var i = 0; i < segmentCount; i++)
        {
            var segment = content.Segments[i];
            widths[i] = segment.Symbol == SegmentSymbol.None
                ? text.Width(segment.Text, drawSize)
                : SymbolWidth(drawSize);
            textWidth += widths[i];
        }

        var iconCount = area.ShowIcons && !content.HideIcon ? (content.PeriodicIcons?.Length ?? (content.IconId != 0 ? 1 : 0)) : 0;
        var iconSize = iconCount > 0 ? drawSize : 0f;
        var iconSpace = iconCount * (iconSize + IconGap);
        var totalWidth = textWidth + iconSpace;

        float x;
        if (centerX is { } center)
        {
            x = origin.X + center - totalWidth / 2f;
        }
        else
        {
            // The box's alignment decides where the text sits. Curving animations push it sideways from there, but
            // only into the room that is left in the box: toward the inside when aligned left or right, both ways
            // when centred.
            var room = MathF.Max(0f, area.Width - totalWidth);
            x = area.Align switch
            {
                TextAlign.Center => origin.X + room / 2f + Math.Clamp(sideways, -room / 2f, room / 2f),
                TextAlign.Right => origin.X + room - Math.Clamp(MathF.Abs(sideways), 0f, room),
                _ => origin.X + Math.Clamp(MathF.Abs(sideways), 0f, room),
            };
        }

        var textX = area.IconSide == IconSide.Left ? x + iconSpace : x;
        var iconX = area.IconSide == IconSide.Left ? x : x + textWidth + IconGap;
        var top = origin.Y + y;

        for (var i = 0; i < iconCount; i++)
        {
            var iconId = content.PeriodicIcons != null ? content.PeriodicIcons[i] : content.IconId;
            var wrap = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrDefault();
            if (wrap != null)
            {
                var iconMin = new Vector2(iconX + i * (iconSize + IconGap), top);
                var iconMax = iconMin + new Vector2(iconSize, iconSize);
                var iconAlpha = Math.Clamp(alpha * area.IconAlpha, 0f, 1f);
                var tint = ImGui.ColorConvertFloat4ToU32(new Vector4(1, 1, 1, iconAlpha));
                // Provenance is carried from the resolver, never guessed from icon ID ranges.
                // Use the entire square for the original artwork, just like regular action icons.
                // The backplate fills only the transparent parts of the texture.
                var backplate = configuration.StatusIconBackplate && content.IconIsStatus && content.PeriodicIcons == null;
                var rounding = MathF.Min(3f, iconSize * 0.08f);
                if (backplate)
                {
                    var background = ImGui.ColorConvertFloat4ToU32(new Vector4(0.09f, 0.11f, 0.14f, iconAlpha * 0.95f));
                    drawList.AddRectFilled(iconMin, iconMax, background, rounding);
                }
                drawList.AddImage(wrap.Handle, iconMin, iconMax, Vector2.Zero, Vector2.One, tint);

                var border = configuration.IconBorder switch
                {
                    IconBorderStyle.Neutral => new Vector4(0.68f, 0.72f, 0.77f, 0.92f),
                    IconBorderStyle.EventColor => content.IconColor,
                    IconBorderStyle.Custom => configuration.IconBorderColor,
                    _ => backplate ? new Vector4(0.37f, 0.42f, 0.48f, 0.82f) : Vector4.Zero,
                };
                if (border.W > 0f)
                {
                    border.W *= iconAlpha;
                    var packedBorder = ImGui.ColorConvertFloat4ToU32(border);
                    var half = new Vector2(0.5f);
                    drawList.AddRect(iconMin + half, iconMax - half, packedBorder, backplate ? rounding : 0f);
                }
            }
        }

        var cursor = textX;
        var outlineOffset = outline switch
        {
            Outline.Thin => MathF.Max(1f, drawSize / 20f),
            Outline.Thick => MathF.Max(2f, drawSize / 10f),
            Outline.Shadow => MathF.Max(2f, drawSize / 12f),
            _ => 0f,
        };
        var outlineColor = ImGui.ColorConvertFloat4ToU32(new Vector4(0, 0, 0, alpha * (outline == Outline.Shadow ? 0.85f : 1f)));

        Span<Vector2> offsets = stackalloc Vector2[OutlineOffsets.Length];
        var count = FillOutlineOffsets(offsets, outline, outlineOffset);
        // A wider two-ring halo extends beyond thick outlines. Render all halo
        // layers before foreground text so adjacent coloured segments stay crisp.
        // Disabled effects do not issue any extra draw calls.
        if (glow > 0f)
        {
            var innerRadius = outlineOffset + MathF.Max(1.5f, drawSize * (0.065f + 0.055f * glow));
            var outerRadius = innerRadius + MathF.Max(1.5f, drawSize * 0.07f);
            Span<Vector2> innerGlow = stackalloc Vector2[8];
            Span<Vector2> outerGlow = stackalloc Vector2[8];
            for (var i = 0; i < OutlineOffsets.Length; i++)
            {
                var direction = Vector2.Normalize(OutlineOffsets[i]);
                innerGlow[i] = direction * innerRadius;
                outerGlow[i] = direction * outerRadius;
            }

            // Draw the dim outer ring first, then the brighter inner ring.
            for (var layer = 0; layer < 2; layer++)
            {
                ReadOnlySpan<Vector2> ring = layer == 0 ? outerGlow : innerGlow;
                var glowAlpha = alpha * glow * (layer == 0 ? 0.30f : 0.82f);
                var glowCursor = textX;
                for (var i = 0; i < segmentCount; i++)
                {
                    var segment = content.Segments[i];
                    if (segment.Symbol != SegmentSymbol.None || !string.IsNullOrWhiteSpace(segment.Text))
                    {
                        var glowColor = ImGui.ColorConvertFloat4ToU32(segment.Color with { W = segment.Color.W * glowAlpha });
                        DrawSegment(drawList, text, drawSize, new Vector2(glowCursor, top), segment, glowAlpha, ring, glowColor);
                    }
                    glowCursor += widths[i];
                }
            }
        }
        for (var i = 0; i < segmentCount; i++)
        {
            DrawSegment(drawList, text, drawSize, new Vector2(cursor, top), content.Segments[i], alpha, offsets[..count], outlineColor);
            cursor += widths[i];
        }

        if (content.SubLine is { } subLine)
        {
            var subSize = drawSize * SubLineScale;
            count = FillOutlineOffsets(offsets, outline, outlineOffset * SubLineScale);
            DrawSegment(drawList, text, subSize, new Vector2(textX, top + drawSize), subLine, alpha, offsets[..count], outlineColor);
        }

        return totalWidth;
    }

    /// <summary>
    /// Axis at the same size if the chosen font is missing a character in this text, otherwise null. This way Axis
    /// is only loaded when a text needs it.
    /// </summary>
    private static ImFontPtr? FallbackFont(ComposedLine content, GameFontFamily family, string customFont, bool primaryLoaded, float atlasSize, FontService fonts)
    {
        // Until the game font has loaded, the text is drawn in Dalamud's default font, so there is nothing to fill in.
        if (!primaryLoaded || (family == GameFontFamily.Axis && string.IsNullOrEmpty(customFont)))
        {
            return null;
        }

        var primary = ImGui.GetFont();
        var missing = content.SubLine is { } sub && TextFonts.Lacks(primary, sub.Text);
        foreach (var segment in content.Segments)
        {
            missing = missing || TextFonts.Lacks(primary, segment.Text);
        }

        // Axis takes a frame or two to load the first time. The text shows "?" until then.
        if (!missing || fonts.Get(GameFontFamily.Axis, string.Empty, atlasSize) is not { } axis)
        {
            return null;
        }

        using (axis.Push())
        {
            return ImGui.GetFont();
        }
    }

    /// <summary>
    /// Thick and thin outlines use eight surrounding copies; Shadow uses only one
    /// dark copy displaced down and right. Neither changes text measurement.
    /// </summary>
    private static int FillOutlineOffsets(Span<Vector2> offsets, Outline outline, float outlineOffset)
    {
        if (outline == Outline.Shadow && outlineOffset > 0f)
        {
            offsets[0] = new Vector2(outlineOffset, outlineOffset);
            return 1;
        }

        var count = 0;
        if (outlineOffset > 0)
        {
            foreach (var dir in OutlineOffsets)
            {
                offsets[count++] = dir * outlineOffset;
            }
        }

        return count;
    }

    private static void DrawSegment(ImDrawListPtr drawList, TextFonts text, float size, Vector2 position, Segment segment, float alpha, ReadOnlySpan<Vector2> offsets, uint outlineColor)
    {
        var color = segment.Color with { W = segment.Color.W * alpha };
        var packed = ImGui.ColorConvertFloat4ToU32(color);
        if (segment.Symbol == SegmentSymbol.None)
        {
            text.Draw(drawList, segment.Text, size, position, packed, offsets, outlineColor);
            return;
        }

        // Draw the two presentation symbols as geometry so custom fonts cannot move
        // them above the digits, substitute a missing glyph, or change their spacing.
        var (center, height) = text.DigitBounds(size);
        var width = SymbolWidth(size);
        var thickness = MathF.Max(1f, size * 0.07f);
        Span<Vector2> points = stackalloc Vector2[13];
        int pointCount;
        if (segment.Symbol == SegmentSymbol.Estimate)
        {
            pointCount = points.Length;
            for (var i = 0; i < pointCount; i++)
            {
                var t = i / (float)(pointCount - 1);
                points[i] = new Vector2(width * (0.12f + 0.76f * t),
                    center - MathF.Sin(t * 2f * MathF.PI) * height * 0.12f);
            }
        }
        else
        {
            pointCount = 6;
            // Two upward chevrons, vertically stacked and centered as one symbol.
            for (var row = 0; row < 2; row++)
            {
                var middle = center + (row == 0 ? -0.18f : 0.18f) * height;
                points[row * 3] = new Vector2(width * 0.2f, middle + height * 0.13f);
                points[row * 3 + 1] = new Vector2(width * 0.5f, middle - height * 0.13f);
                points[row * 3 + 2] = new Vector2(width * 0.8f, middle + height * 0.13f);
            }
        }

        foreach (var offset in offsets)
            DrawSymbolStroke(drawList, points[..pointCount], segment.Symbol, position + offset, outlineColor, thickness);
        DrawSymbolStroke(drawList, points[..pointCount], segment.Symbol, position, packed, thickness);
    }

    private static float SymbolWidth(float size) => size * 0.65f;

    private static void DrawSymbolStroke(ImDrawListPtr drawList, ReadOnlySpan<Vector2> points,
        SegmentSymbol symbol, Vector2 position, uint color, float thickness)
    {
        for (var i = 1; i < points.Length; i++)
        {
            if (symbol == SegmentSymbol.Regen && i == 3) continue; // Separate the two chevrons.
            drawList.AddLine(position + points[i - 1], position + points[i], color, thickness);
        }
    }

    private static readonly Vector2[] OutlineOffsets =
    [
        new(-1, -1), new(0, -1), new(1, -1),
        new(-1, 0), new(1, 0),
        new(-1, 1), new(0, 1), new(1, 1),
    ];
}
