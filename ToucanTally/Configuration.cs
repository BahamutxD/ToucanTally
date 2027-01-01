using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Configuration;
using Dalamud.Interface.GameFonts;
using ToucanTally.Events;
using ToucanTally.Rendering;

namespace ToucanTally;

public enum AnimationStyle
{
    Straight,
    Parabola,
    Angled,
    Sprinkler,
    Static,
}

public enum Direction
{
    Up,
    Down,
    Left,
    Right,
}

public enum Outline
{
    None,
    Thin,
    Thick,
    Shadow,
}

public enum TextAlign
{
    Left,
    Center,
    Right,
}

public enum IconSide
{
    Left,
    Right,
}

public enum AutoAttackDisplay
{
    /// <summary>Like every other hit: icon, number and name.</summary>
    Normal,

    /// <summary>Only the number. No icon and no name.</summary>
    Plain,

    /// <summary>Not shown at all.</summary>
    Hidden,
}

public enum BuffIconPreference
{
    Smart,
    GrantingAbility,
    OriginalStatus,
}



/// <summary>
/// A font choice: one of the game's own fonts, or (when CustomFont is a path to a .ttf/.otf file) that font file
/// instead.
/// </summary>
public interface IFontChoice
{
    GameFontFamily Font { get; set; }

    string CustomFont { get; set; }
}

[Serializable]
public class MasterStyle : IFontChoice
{
    public GameFontFamily Font { get; set; } = GameFontFamily.Jupiter;
    public string CustomFont { get; set; } = string.Empty;
    public int FontSize { get; set; } = 26;
    public Outline Outline { get; set; } = Outline.Thin;
}

[Serializable]
public class TextStyle : IFontChoice
{
    public bool InheritFont { get; set; } = true;
    public GameFontFamily Font { get; set; } = GameFontFamily.Jupiter;
    public string CustomFont { get; set; } = string.Empty;
    public int FontSize { get; set; } = 26;
    public Outline Outline { get; set; } = Outline.Thin;
    public AnimationStyle Animation { get; set; } = AnimationStyle.Straight;
    public Direction Direction { get; set; } = Direction.Up;
    public bool Alternate { get; set; } = true;
    public float TravelSeconds { get; set; } = 3.0f;

    // Moving text entrance; static text keeps its existing dedicated zoom controls.
    public EntranceEffect Entrance { get; set; } = EntranceEffect.None;
    public TextGlowStyle Glow { get; set; } = TextGlowStyle.None;
    public float GlowStrength { get; set; } = 1f;

    /// <summary>
    /// Only for the Static animation, which sticky text uses by default. The text starts this many times bigger and
    /// zooms down to normal size. 1 means no zoom.
    /// </summary>
    public float IntroScale { get; set; } = 1.0f;

    /// <summary>
    /// Only for the Static animation. How much bigger the text grows while it fades out (0.3 = 30%). 0 means it
    /// just fades.
    /// </summary>
    public float FadeGrow { get; set; } = 0.3f;
}

[Serializable]
public class ScrollAreaConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Area";

    /// <summary>
    /// Top-left corner of the box as a fraction of the screen, where 0.5 is the middle. Stored this way so the boxes
    /// stay in place when the screen resolution changes.
    /// </summary>
    public float X { get; set; } = 0.5f;
    public float Y { get; set; } = 0.5f;

    public float Width { get; set; } = 320;
    public float Height { get; set; } = 400;
    public TextAlign Align { get; set; } = TextAlign.Left;
    public bool ShowIcons { get; set; } = true;
    public IconSide IconSide { get; set; } = IconSide.Left;
    public float IconAlpha { get; set; } = 1.0f;

    public bool PreferFirstStaticSlot { get; set; }
    // Minimum distance from the starting edge in normal slot steps (not extra empty rows).
    public int StaticFreeSlotMargin { get; set; } = 2;

    public TextStyle Normal { get; set; } = new();
    public TextStyle Sticky { get; set; } = new() { FontSize = 40, Outline = Outline.Thick, Animation = AnimationStyle.Static, TravelSeconds = 2.5f, IntroScale = 3.0f };
}

[Serializable]
public class EventSetting
{
    public bool Enabled { get; set; } = true;
    public Guid AreaId { get; set; }
    public Vector4 Color { get; set; } = new(1, 1, 1, 1);
    public int? FontSize { get; set; }
    public bool Sticky { get; set; }
    public float ThrottleSeconds { get; set; }
    public int MinAmount { get; set; }
}

[Serializable]
public class ModifierSetting
{
    public bool Enabled { get; set; } = true;
    public string Text { get; set; } = string.Empty;
    public Vector4 Color { get; set; } = new(1, 0.85f, 0.3f, 1);
    public bool Sticky { get; set; }
}

[Serializable]
public class SpellFilter
{
    public string Name { get; set; } = string.Empty;
    public bool Hide { get; set; }
    public int MinAmount { get; set; }
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public bool UseDalamudTheme { get; set; }
    public int Version { get; set; } = 2;

    public BuffIconPreference BuffIcons { get; set; } = BuffIconPreference.Smart;
    public IconBorderStyle IconBorder { get; set; } = IconBorderStyle.None;
    public Vector4 IconBorderColor { get; set; } = new(0.7f, 0.75f, 0.8f, 1f);
    public bool HideNative { get; set; } = true;
    public bool SnapAreas { get; set; } = true;
    public DamageTextPlacement DamagePlacement { get; set; } = DamageTextPlacement.ScrollAreas;
    public DamageNumberAnimation DamageAnimation { get; set; } = DamageNumberAnimation.Instant;
    public bool ApplyModesToHealing { get; set; } = true;
    public float DamageCountSeconds { get; set; } = 0.4f;
    public float FloatingDamageSeconds { get; set; } = 1.2f;
    public float FloatingDamageSpread { get; set; } = 1f;
    public bool FloatingDamageNumbersOnly { get; set; } = true;
    public bool FloatingModifierAbove { get; set; } = true;
    public MasterStyle Master { get; set; } = new();
    public NumberFormat Numbers { get; set; } = NumberFormat.Full;
    public bool ColorNamesByRole { get; set; } = true;
    public Vector4 TankColor { get; set; } = new(0.35f, 0.55f, 1, 1); 
    public Vector4 HealerColor { get; set; } = new(0.4f, 0.9f, 0.45f, 1); 
    public Vector4 DpsColor { get; set; } = new(1, 0.4f, 0.4f, 1);
    public bool ShowNamesOnHeals { get; set; }
    public bool HideHealingSymbols { get; set; }
    public bool ShowNamesOnIncomingDamage { get; set; } = true;
    public bool ShowOutgoingHots { get; set; } = true;
    // Explicit opt-in; older configurations retain the legacy engine until selected.
    public bool UseGroupedDots { get; set; }
    public bool UseGroupedHots { get; set; }
    public bool HideFullOverheals { get; set; } = true;
    public bool ShowOverhealAmount { get; set; }
    public bool ShortThrottleText { get; set; }

    /// <summary>Hides the skill or status name on lines that have an amount ("12,345" instead of "12,345 Heavy Swing").</summary>
    public bool HideSkillNames { get; set; }

    /// <summary>Hides the skill icon on every line in every box, whatever the box's own "Show icons" says.</summary>
    public bool HideIcons { get; set; }

    /// <summary>
    /// Hides the words the Modifiers page adds after the name ("Crit", "DH", "Blocked"...). The number is still
    /// coloured and the text still sticky as set there.
    /// </summary>
    public bool HideModifierText { get; set; }

    /// <summary>
    /// Shows crits, direct hits and crit direct hits the way the game does: marks straight after the number
    /// ("12,345!", "12,345!!", "12,345!!!") instead of the words "Crit", "DH" and "Crit DH".
    /// </summary>
    public bool ShowCritMarks { get; set; }

    public string CritMark { get; set; } = "!";
    public string DirectHitMark { get; set; } = "!!";
    public string CritDirectHitMark { get; set; } = "!!!";

    // Percentage of the resolved normal/sticky or event-specific font size.
    public int CritSizePercent { get; set; } = HitTextScale.DefaultCritPercent;
    public int DirectHitSizePercent { get; set; } = HitTextScale.DefaultDirectHitPercent;
    public int CritDirectHitSizePercent { get; set; } = HitTextScale.DefaultCritDirectHitPercent;

    /// <summary>How auto-attacks are shown. Normal shows generic player/pet icons; Plain shows numbers only.</summary>
    public AutoAttackDisplay AutoAttacks { get; set; } = AutoAttackDisplay.Normal;
    public bool AutomaticAoeMerging { get; set; } = true;
    public bool MergeAoe { get; set; } = true;
    public float AoeMergeSeconds { get; set; } = 0.3f;
    public bool MergeHeals { get; set; } = true;
    public bool MergeShields { get; set; } = true;
    public bool IncludeSelfInAoeHeals { get; set; }
    public bool CombineHealingAndShields { get; set; } = true;
    public float HealMergeSeconds { get; set; } = 0.6f;

    public List<ScrollAreaConfig> Areas { get; set; } = [];
    public Dictionary<EventCategory, EventSetting> Events { get; set; } = [];
    public Dictionary<Modifier, ModifierSetting> Modifiers { get; set; } = [];
    public List<SpellFilter> SpellFilters { get; set; } = [];

    public bool LogToDalamud { get; set; }
    public bool LogScreenLogKind { get; set; } = true;
    public bool LogScreenLogEntry { get; set; }
    public bool LogActionEffects { get; set; }
    public bool LogFlyTextCreated { get; set; }
    public int LogCapacity { get; set; } = 500;

    /// <summary>
    /// This seeds defaults to the configuration for the plogon, so that an empty launch...shows something.
    /// </summary>
    public void EnsureDefaults()
    {
        if (Areas.Count == 0)
        {
            Areas.Add(new ScrollAreaConfig { Name = "Outgoing", X = 0.60f, Y = 0.30f, Width = 360, Height = 420 });
            Areas.Add(new ScrollAreaConfig { Name = "Incoming", X = 0.20f, Y = 0.30f, Width = 360, Height = 420 });
            Areas.Add(new ScrollAreaConfig
            {
                Name = "Notifications",
                X = 0.38f,
                Y = 0.10f,
                Width = 420,
                Height = 160,
                Align = TextAlign.Center,
                Normal = new TextStyle { FontSize = 22, Direction = Direction.Down },
            });
        }

        Master.CustomFont = BundledFonts.NormalizeSelection(Master.CustomFont);
        foreach (var area in Areas)
        {
            area.Normal.CustomFont = BundledFonts.NormalizeSelection(area.Normal.CustomFont);
            area.Sticky.CustomFont = BundledFonts.NormalizeSelection(area.Sticky.CustomFont);
        }

        var outgoing = Areas[0].Id;
        var incoming = Areas.Count > 1 ? Areas[1].Id : outgoing;
        var notifications = Areas.Count > 2 ? Areas[2].Id : outgoing;

        Ensure(EventCategory.OutgoingShield, outgoing, new Vector4(0.38f, 0.72f, 1, 1));
        Ensure(EventCategory.IncomingShield, incoming, new Vector4(0.38f, 0.72f, 1, 1));
        Ensure(EventCategory.OutgoingDamage, outgoing, new Vector4(1, 1, 1, 1));
        Ensure(EventCategory.OutgoingHeal, outgoing, new Vector4(0.45f, 1, 0.55f, 1));
        Ensure(EventCategory.OutgoingMiss, outgoing, new Vector4(0.7f, 0.7f, 0.7f, 1));
        Ensure(EventCategory.IncomingDamage, incoming, new Vector4(1, 0.35f, 0.35f, 1));
        Ensure(EventCategory.IncomingHeal, incoming, new Vector4(0.45f, 1, 0.55f, 1));
        Ensure(EventCategory.IncomingMiss, incoming, new Vector4(0.7f, 0.7f, 0.7f, 1));
        Ensure(EventCategory.MpGain, incoming, new Vector4(0.6f, 0.6f, 1, 1));
        Ensure(EventCategory.MpLoss, incoming, new Vector4(0.6f, 0.6f, 1, 1));
        Ensure(EventCategory.BuffGain, notifications, new Vector4(0.5f, 0.85f, 1, 1));
        Ensure(EventCategory.BuffFade, notifications, new Vector4(0.6f, 0.6f, 0.6f, 1));
        Ensure(EventCategory.DebuffGain, notifications, new Vector4(1, 0.5f, 0.9f, 1));
        Ensure(EventCategory.DebuffFade, notifications, new Vector4(0.6f, 0.6f, 0.6f, 1));
        Ensure(EventCategory.OwnCast, notifications, new Vector4(1, 0.95f, 0.7f, 1));
        Ensure(EventCategory.OwnSpellCast, notifications, new Vector4(1, 0.95f, 0.7f, 1), enabled: false);
        Ensure(EventCategory.KillingBlow, notifications, new Vector4(1, 0.3f, 0.3f, 1), sticky: true);

        EnsureModifier(Modifier.Crit, "Crit", new Vector4(1, 0.85f, 0.3f, 1), sticky: true);
        EnsureModifier(Modifier.DirectHit, "DH", new Vector4(1, 1, 1, 1));
        EnsureModifier(Modifier.CritDirectHit, "Crit DH", new Vector4(1, 0.6f, 0.2f, 1), sticky: true);
        EnsureModifier(Modifier.Blocked, "Blocked", new Vector4(0.7f, 0.8f, 1, 1));
        EnsureModifier(Modifier.Parried, "Parried", new Vector4(0.7f, 0.8f, 1, 1));
        EnsureModifier(Modifier.Resisted, "Resisted", new Vector4(0.7f, 0.7f, 0.7f, 1));
        EnsureModifier(Modifier.Overheal, "Overheal", new Vector4(0.6f, 0.75f, 0.6f, 1));
    }

    private void Ensure(EventCategory category, Guid areaId, Vector4 color, bool sticky = false, bool enabled = true)
    {
        if (!Events.ContainsKey(category))
        {
            Events[category] = new EventSetting { AreaId = areaId, Color = color, Sticky = sticky, Enabled = enabled };
        }
    }

    private void EnsureModifier(Modifier modifier, string text, Vector4 color, bool sticky = false)
    {
        if (!Modifiers.ContainsKey(modifier))
        {
            Modifiers[modifier] = new ModifierSetting { Text = text, Color = color, Sticky = sticky };
        }
    }
}
