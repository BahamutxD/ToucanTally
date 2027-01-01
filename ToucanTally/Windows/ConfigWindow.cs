using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using ToucanTally.Events;
using ToucanTally.Rendering;

namespace ToucanTally.Windows;

internal sealed class ConfigWindow : Window
{
    // Numeric game fonts are selectable too; TextFonts uses Axis for missing letters and symbols.
    private static readonly GameFontFamily[] Fonts =
    [
        GameFontFamily.Axis,
        GameFontFamily.Jupiter,
        GameFontFamily.JupiterNumeric,
        GameFontFamily.Meidinger,
        GameFontFamily.MiedingerMid,
        GameFontFamily.TrumpGothic,
    ];

    private const string OriginalGitHubUrl = "https://github.com/astraeaffxiv/ToucanTally";
    private const string ExtendedGitHubUrl = "https://github.com/BahamutxD/ToucanTally";
    private const string PatreonUrl = "https://www.patreon.com/cw/FFXIV_Aether";
    private const string DeleteAreaPopup = "Delete area?";
    private const string ResetPopup = "Reset ToucanTally Extended?";

    private readonly Plugin plugin;
    private Guid selectedArea;
    private Guid? areaToDelete;
    private bool resetRequested;
    private string newFilterName = string.Empty;

    public ConfigWindow(Plugin plugin)
        : base("ToucanTally Extended")
    {
        this.plugin = plugin;
        Size = new Vector2(1040, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnClose()
    {
        plugin.Overlay.MoveMode = false;
        plugin.Overlay.PreviewMode = false;
    }

    private int page;
    private string pageSearch = string.Empty;
    private ExtendedTheme? activeTheme;
    private static readonly string[] Pages = ["Home", "General", "Scroll areas", "Events", "Modifiers", "Filters", "About"];
    private static readonly string[] Descriptions =
    [
        "Everything you need to make combat text your own.",
        "Display, text, icons, healing and merging.",
        "Position your text and choose how it animates.",
        "Decide what appears, where it appears and in which colour.",
        "Highlight critical hits, direct hits and other effects.",
        "Hide selected actions or set minimum display amounts.",
        "Credits, licensing and the original and extended projects."
    ];
    private static readonly Vector4 Accent = new(0.35f, 0.85f, 0.82f, 1f);
    private static readonly Vector4 Warning = new(1f, 0.75f, 0.36f, 1f);

    // Applying the style in PreDraw also themes the parent window's title bar.
    // Draw-only style overrides begin too late for that.
    public override void PreDraw()
    {
        activeTheme?.Dispose();
        activeTheme = new ExtendedTheme(!plugin.Configuration.UseDalamudTheme);
    }

    public override void PostDraw()
    {
        activeTheme?.Dispose();
        activeTheme = null;
    }

    public override void Draw()
    {
        DrawHeader();
        ImGui.Separator();

        var navigationWidth = Math.Clamp(ImGui.GetContentRegionAvail().X * 0.24f, 165f, 215f);
        using (var navigation = ImRaii.Child("extendedNavigation", new Vector2(navigationWidth, -36), true))
        {
            if (navigation) DrawNavigation();
        }
        ImGui.SameLine();
        using (var content = ImRaii.Child("extendedContent", new Vector2(0, -36), false))
        {
            if (content)
            {
                ImGui.Spacing();
                if (page == 0) DrawHome();
                else
                {
                    PageHeading(Pages[page], Descriptions[page]);
                    switch (page)
                    {
                        case 1: DrawGeneral(); break;
                        case 2: DrawAreas(); break;
                        case 3: DrawEvents(); break;
                        case 4: DrawModifiers(); break;
                        case 5: DrawFilters(); break;
                        case 6: DrawAbout(); break;
                    }
                }
            }
        }

        ImGui.Separator();
        if (ImGui.SmallButton("Extended GitHub")) Util.OpenLink(ExtendedGitHubUrl);
        ImGui.SameLine();
        if (ImGui.SmallButton("Original Toucan Tally")) Util.OpenLink(OriginalGitHubUrl);
        ImGui.SameLine();
        ImGui.TextDisabled("Maintained by BahamutxD  |  Original by Astraea");

        DrawDeleteAreaModal();
        DrawResetModal();
    }

    private void DrawHeader()
    {
        var native = plugin.Configuration.UseDalamudTheme;
        ImGui.TextColored(native ? new Vector4(0.8f, 0.9f, 0.95f, 1f) : Accent, "TT+   TOUCANTALLY EXTENDED");
        ImGui.SameLine();
        ImGui.TextDisabled("v" + (typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "?"));
        if (ImGui.Checkbox("Preview text##header", ref plugin.Overlay.PreviewMode)) { }
        ImGui.SameLine();
        if (ImGui.Checkbox("Move areas##header", ref plugin.Overlay.MoveMode)) { }
        ImGui.SameLine();
        if (ImGui.Checkbox("Dalamud theme##header", ref native))
        {
            plugin.Configuration.UseDalamudTheme = native;
            plugin.SaveConfiguration();
        }
    }

    private void DrawNavigation()
    {
        ImGui.TextDisabled("FIND A PAGE");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputText("##pageSearch", ref pageSearch, 48);
        ImGui.Spacing();

        ImGui.TextDisabled("START HERE");
        NavigationItem(0, "Home");
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextDisabled("CUSTOMIZATION");
        for (var i = 1; i <= 5; i++)
            NavigationItem(i, Pages[i]);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextDisabled("PROJECT");
        NavigationItem(6, "About & credits");
    }

    private void NavigationItem(int index, string title)
    {
        if (pageSearch.Length != 0 &&
            !title.Contains(pageSearch, StringComparison.OrdinalIgnoreCase) &&
            !Descriptions[index].Contains(pageSearch, StringComparison.OrdinalIgnoreCase)) return;

        if (ImGui.Selectable(title, page == index, ImGuiSelectableFlags.None, new Vector2(0, 34)))
            page = index;
    }

    private static void PageHeading(string title, string subtitle)
    {
        ImGui.TextColored(Accent, title.ToUpperInvariant());
        ImGui.TextWrapped(subtitle);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }

    private void DrawHome()
    {
        PageHeading("Welcome to ToucanTally Extended", "An expanded take on Astraea's scrolling combat text plugin.");

        using (var introduction = ImRaii.Child("homeIntroduction", new Vector2(0, 106), true, ImGuiWindowFlags.NoScrollbar))
        {
            if (introduction)
            {
                ImGui.TextColored(Accent, "YOUR COMBAT. YOUR DISPLAY.");
                ImGui.TextWrapped("Replace the game's floating combat text with customizable scroll areas for damage, healing, buffs, DoTs and shields.");
                ImGui.Spacing();
                ImGui.TextColored(Warning, "Independent fork");
                ImGui.SameLine();
                ImGui.TextWrapped("Disable the original Toucan Tally before using Extended.");
            }
        }
        ImGui.Spacing();

        var available = ImGui.GetContentRegionAvail().X;
        var columns = available >= 540f;
        var width = columns ? (available - ImGui.GetStyle().ItemSpacing.X) / 2f : available;

        HomeCard("Appearance", "Change fonts, icons, numbers, names and healing display.", "Customize display", 1, width);
        if (columns) ImGui.SameLine();
        HomeCard("Scroll areas", "Arrange screen regions, select animation styles and tune timing.", "Edit areas", 2, width);
        HomeCard("Combat events", "Choose which hits, heals, shields and notifications are shown.", "Manage events", 3, width);
        if (columns) ImGui.SameLine();
        HomeCard("Modifiers", "Control critical-hit colours, markers and sticky effects.", "Edit modifiers", 4, width);
        HomeCard("Filters", "Hide individual abilities or tiny values to reduce visual noise.", "Manage filters", 5, width);
        if (columns) ImGui.SameLine();
        HomeCard("Project & credits", "Read about the fork and visit both source repositories.", "View credits", 6, width);
    }

    private void HomeCard(string title, string description, string action, int destination, float width)
    {
        using var card = ImRaii.Child("homeCard##" + destination, new Vector2(width, 152), true, ImGuiWindowFlags.NoScrollbar);
        if (!card) return;
        ImGui.TextColored(Accent, title);
        ImGui.Spacing();
        ImGui.TextWrapped(description);
        var buttonY = 152f - 42f;
        if (ImGui.GetCursorPosY() < buttonY) ImGui.SetCursorPosY(buttonY);
        if (ImGui.Button(action + "##" + destination)) page = destination;
    }

    private void Heading(string label)
    {
        ImGui.Spacing();
        ImGui.TextColored(Accent, label.ToUpperInvariant());
        ImGui.Separator();
        ImGui.Spacing();
    }

    private void DrawDeleteAreaModal()
    {
        if (areaToDelete is { } id && !ImGui.IsPopupOpen(DeleteAreaPopup))
        {
            ImGui.OpenPopup(DeleteAreaPopup);
        }

        using var popup = ImRaii.PopupModal(DeleteAreaPopup, ImGuiWindowFlags.AlwaysAutoResize);
        if (!popup)
        {
            return;
        }

        var area = plugin.Configuration.Areas.FirstOrDefault(a => a.Id == areaToDelete);
        if (area == null)
        {
            areaToDelete = null;
            ImGui.CloseCurrentPopup();
            return;
        }

        ImGui.TextUnformatted($"Delete the area \"{area.Name}\"?");
        ImGui.TextUnformatted("Events assigned to it move to the first area.");
        ImGui.Separator();

        if (ImGui.Button("Delete", new Vector2(120, 0)))
        {
            DeleteArea(area);
            areaToDelete = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", new Vector2(120, 0)))
        {
            areaToDelete = null;
            ImGui.CloseCurrentPopup();
        }
    }

    private void DrawResetModal()
    {
        if (resetRequested && !ImGui.IsPopupOpen(ResetPopup))
        {
            ImGui.OpenPopup(ResetPopup);
        }

        using var popup = ImRaii.PopupModal(ResetPopup, ImGuiWindowFlags.AlwaysAutoResize);
        if (!popup)
        {
            return;
        }

        ImGui.TextUnformatted("Reset every ToucanTally Extended setting to the factory defaults?");
        ImGui.TextUnformatted("Areas, positions, events, modifiers and filters are all replaced.");
        ImGui.TextUnformatted("This cannot be undone.");
        ImGui.Separator();

        if (ImGui.Button("Reset everything", new Vector2(160, 0)))
        {
            plugin.ResetConfiguration();
            selectedArea = Guid.Empty;
            resetRequested = false;
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", new Vector2(120, 0)))
        {
            resetRequested = false;
            ImGui.CloseCurrentPopup();
        }
    }

    private void DeleteArea(ScrollAreaConfig area)
    {
        var configuration = plugin.Configuration;
        configuration.Areas.Remove(area);
        var fallback = configuration.Areas[0].Id;
        foreach (var setting in configuration.Events.Values.Where(s => s.AreaId == area.Id))
        {
            setting.AreaId = fallback;
        }

        selectedArea = fallback;
        plugin.SaveConfiguration();
    }

    private void DrawGeneral()
    {
        var configuration = plugin.Configuration;
        var changed = false;
        if (ImGui.BeginTabBar("generalSettings"))
        {
            if (ImGui.BeginTabItem("Display"))
            {
                ImGui.Spacing();
                changed |= DrawGeneralDisplay(configuration);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Text & names"))
            {
                ImGui.Spacing();
                changed |= DrawGeneralText(configuration);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Icons"))
            {
                ImGui.Spacing();
                changed |= DrawGeneralIcons(configuration);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Healing"))
            {
                ImGui.Spacing();
                changed |= DrawGeneralHealing(configuration);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Merging"))
            {
                ImGui.Spacing();
                changed |= DrawGeneralMerging(configuration);
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        if (changed) plugin.SaveConfiguration();
    }

    private bool DrawGeneralDisplay(Configuration configuration)
    {
        var changed = false;
        var hide = configuration.HideNative;
        if (ImGui.Checkbox("Hide native combat text", ref hide))
        {
            configuration.HideNative = hide;
            changed = true;
        }

        var snap = configuration.SnapAreas;
        if (ImGui.Checkbox("Snap areas while moving", ref snap))
        {
            configuration.SnapAreas = snap;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("A dragged area jumps onto the edges and middle of other areas and of the screen.\nHold Shift while dragging to place it freely.");
        }

        Heading("Game-inspired presets");
        foreach (var preset in CombatStylePresets.Choices)
        {
            if (ImGui.Button(preset.Label))
            {
                ApplyCombatStylePreset(configuration, preset);
                changed = true;
            }
        }
        ImGui.TextWrapped("Presets set the font, outline, placement, animation, healing and floating options. You can still customise the settings below.");
        ImGui.TextWrapped("VII and IX require your own Optima and Vivi font files. Use Open fonts folder below; the presets select them automatically when present.");

        Heading("Combat number display");
        changed |= EnumCombo("Display mode", configuration.DamagePlacement, value => configuration.DamagePlacement = value, value => value switch
        {
            DamageTextPlacement.ScrollAreas => "Scroll areas",
            DamageTextPlacement.FollowEnemy => "Follow recipient",
            DamageTextPlacement.ImpactPosition => "Impact position",
            _ => value.ToString(),
        });
        changed |= EnumCombo("Number animation", configuration.DamageAnimation, value => configuration.DamageAnimation = value, value => value switch
        {
            DamageNumberAnimation.Instant => "Instant",
            DamageNumberAnimation.CountUp => "Count-up (FFXIII-inspired)",
            DamageNumberAnimation.ImpactPop => "Stationary grow & fade (FFVII-inspired)",
            DamageNumberAnimation.SingleBounce => "Single bounce (FFVI / FFVIII / FFIX-inspired)",
            _ => value.ToString(),
        });

        var applyToHealing = configuration.ApplyModesToHealing;
        if (ImGui.Checkbox("Apply these modes to healing", ref applyToHealing))
        {
            configuration.ApplyModesToHealing = applyToHealing;
            changed = true;
        }

        if (configuration.DamageAnimation == DamageNumberAnimation.CountUp)
        {
            var countDuration = configuration.DamageCountSeconds;
            if (ImGui.SliderFloat("Count-up time (s)", ref countDuration, 0.1f, 0.8f, "%.2f"))
            {
                configuration.DamageCountSeconds = countDuration;
                changed = true;
            }
        }

        if (DamageTextMotion.IsFloating(configuration.DamagePlacement))
        {
            ImGui.TextWrapped("Individual outgoing hits and, if enabled, heals appear around their recipients. AoE merging and throttling are bypassed for these numbers; missing or off-screen targets use the assigned scroll area. Standalone shields and other categories retain their normal routing.");
            var duration = configuration.FloatingDamageSeconds;
            if (ImGui.SliderFloat("Floating duration (s)", ref duration, 0.5f, 3f, "%.1f"))
            {
                configuration.FloatingDamageSeconds = duration;
                changed = true;
            }
            var spread = configuration.FloatingDamageSpread;
            if (ImGui.SliderFloat("Hit spread", ref spread, 0.5f, 2f, "%.1fx"))
            {
                configuration.FloatingDamageSpread = spread;
                changed = true;
            }
            var numbersOnly = configuration.FloatingDamageNumbersOnly;
            if (ImGui.Checkbox("Floating numbers only", ref numbersOnly))
            {
                configuration.FloatingDamageNumbersOnly = numbersOnly;
                changed = true;
            }
            var modifierAbove = configuration.FloatingModifierAbove;
            if (ImGui.Checkbox("Place modifier label above number", ref modifierAbove))
            {
                configuration.FloatingModifierAbove = modifierAbove;
                changed = true;
            }
        }

        Heading("Master font");
        changed |= FontCombo("Font##master", configuration.Master);
        var size = configuration.Master.FontSize;
        if (ImGui.SliderInt("Font size##master", ref size, 12, 72))
        {
            configuration.Master.FontSize = size;
            changed = true;
        }

        changed |= OutlineCombo("Outline##master", configuration.Master.Outline, o => configuration.Master.Outline = o);

        Heading("Animation");
        ImGui.TextWrapped("Each scroll area has separate settings for normal and sticky text, including entrance effects and glow.");
        if (ImGui.Button("Edit animation & glow")) page = 2;

        Heading("Reset settings");
        if (ImGui.Button("Reset to factory defaults"))
        {
            resetRequested = true;
        }

        return changed;
    }

    private static void ApplyCombatStylePreset(Configuration configuration, CombatStylePreset preset)
    {
        configuration.DamagePlacement = preset.Placement;
        configuration.DamageAnimation = preset.Animation;
        configuration.ApplyModesToHealing = true;
        configuration.DamageCountSeconds = preset.CountSeconds;
        configuration.FloatingDamageSeconds = preset.Duration;
        configuration.FloatingDamageSpread = preset.Spread;
        configuration.FloatingDamageNumbersOnly = true;
        configuration.FloatingModifierAbove = preset.ModifierAbove;
        configuration.Master.CustomFont = preset.FontId;
        configuration.Master.Outline = preset.ThickOutline ? Outline.Thick : Outline.Thin;

        // Explicit per-area overrides would otherwise defeat the chosen preset. Keep
        // their sizes, inheritance, and animation/glow settings intact.
        foreach (var area in configuration.Areas)
        {
            var combatArea = false;
            foreach (var category in new[] { EventCategory.OutgoingDamage, EventCategory.OutgoingHeal, EventCategory.IncomingHeal })
                if (configuration.Events.TryGetValue(category, out var setting) && setting.AreaId == area.Id)
                    combatArea = true;
            if (!combatArea) continue;
            foreach (var style in new[] { area.Normal, area.Sticky })
            {
                if (style.InheritFont) continue;
                style.CustomFont = preset.FontId;
                style.Outline = configuration.Master.Outline;
            }
        }
    }

    private bool DrawGeneralText(Configuration configuration)
    {
        var changed = false;
        Heading("Numbers and labels");
        using (var combo = ImRaii.Combo("Number format", configuration.Numbers.ToString()))
        {
            if (combo)
            {
                foreach (var format in Enum.GetValues<NumberFormat>())
                {
                    if (ImGui.Selectable(format.ToString(), format == configuration.Numbers))
                    {
                        configuration.Numbers = format;
                        changed = true;
                    }
                }
            }
        }

        var shortThrottle = configuration.ShortThrottleText;
        if (ImGui.Checkbox("Short merged text (5++ instead of 5 hits)", ref shortThrottle))
        {
            configuration.ShortThrottleText = shortThrottle;
            changed = true;
        }

        var hideSkills = configuration.HideSkillNames;
        if (ImGui.Checkbox("Hide skill names (numbers only)", ref hideSkills))
        {
            configuration.HideSkillNames = hideSkills;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Only affects lines that have a number. Buffs, casts and misses keep their name,\notherwise there would be nothing left to show.");
        }

        Heading("Hit markers");
        var hideModifierText = configuration.HideModifierText;
        if (ImGui.Checkbox("Hide modifier labels", ref hideModifierText))
        {
            configuration.HideModifierText = hideModifierText;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Hides the word the Modifiers page adds after the name.\nNumber colour and sticky behaviour from the Modifiers page still apply.");
        }

        var critMarks = configuration.ShowCritMarks;
        if (ImGui.Checkbox("Show critical hit marks (!)", ref critMarks))
        {
            configuration.ShowCritMarks = critMarks;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Puts marks right after the number instead of the words Crit / DH / Crit DH:\n12,345!   12,345!!   12,345!!!\nNumber colour and sticky behaviour from the Modifiers page still apply.");
        }

        if (critMarks)
        {
            ImGui.Indent();
            var critMark = configuration.CritMark;
            ImGui.SetNextItemWidth(70);
            if (ImGui.InputText("Crit##mark", ref critMark, 8))
            {
                configuration.CritMark = critMark;
                changed = true;
            }

            var directMark = configuration.DirectHitMark;
            ImGui.SetNextItemWidth(70);
            if (ImGui.InputText("Direct hit##mark", ref directMark, 8))
            {
                configuration.DirectHitMark = directMark;
                changed = true;
            }

            var critDirectMark = configuration.CritDirectHitMark;
            ImGui.SetNextItemWidth(70);
            if (ImGui.InputText("Crit direct hit##mark", ref critDirectMark, 8))
            {
                configuration.CritDirectHitMark = critDirectMark;
                changed = true;
            }

            ImGui.Unindent();
        }

        Heading("Hit sizes");
        ImGui.TextWrapped("Relative to the normal/sticky font or event font override. 100% keeps the base size. Only enabled hit modifiers are scaled.");
        var critSize = HitTextScale.ClampPercent(configuration.CritSizePercent);
        if (ImGui.SliderInt("Critical hit size", ref critSize, HitTextScale.MinPercent, HitTextScale.MaxPercent, "%d%%"))
        {
            configuration.CritSizePercent = critSize;
            changed = true;
        }

        var directHitSize = HitTextScale.ClampPercent(configuration.DirectHitSizePercent);
        if (ImGui.SliderInt("Direct hit size", ref directHitSize, HitTextScale.MinPercent, HitTextScale.MaxPercent, "%d%%"))
        {
            configuration.DirectHitSizePercent = directHitSize;
            changed = true;
        }

        var critDirectHitSize = HitTextScale.ClampPercent(configuration.CritDirectHitSizePercent);
        if (ImGui.SliderInt("Critical direct hit size", ref critDirectHitSize, HitTextScale.MinPercent, HitTextScale.MaxPercent, "%d%%"))
        {
            configuration.CritDirectHitSizePercent = critDirectHitSize;
            changed = true;
        }

        changed |= EnumCombo("Auto-attacks", configuration.AutoAttacks, m => configuration.AutoAttacks = m);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Normal: icon, number and name.\nPlain: only the number, no icon and no name.\nHidden: auto-attacks are not shown.");
        }

        Heading("Actor names");
        var byRole = configuration.ColorNamesByRole;
        if (ImGui.Checkbox("Colour player names by role", ref byRole))
        {
            configuration.ColorNamesByRole = byRole;
            changed = true;
        }

        changed |= Color("Tank", configuration.TankColor, c => configuration.TankColor = c);
        ImGui.SameLine();
        changed |= Color("Healer", configuration.HealerColor, c => configuration.HealerColor = c);
        ImGui.SameLine();
        changed |= Color("DPS", configuration.DpsColor, c => configuration.DpsColor = c);

        var damageNames = configuration.ShowNamesOnIncomingDamage;
        if (ImGui.Checkbox("Show the enemy's name on damage taken", ref damageNames))
        {
            configuration.ShowNamesOnIncomingDamage = damageNames;
            changed = true;
        }

        return changed;
    }

    private bool DrawGeneralIcons(Configuration configuration)
    {
        var changed = false;
        Heading("Icon selection");
        var hideIcons = configuration.HideIcons;
        if (ImGui.Checkbox("Hide skill icons", ref hideIcons))
        {
            configuration.HideIcons = hideIcons;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Hides the icon on every line, in every box.");
        }

        changed |= EnumCombo("Buff/debuff icon preference", configuration.BuffIcons, m => configuration.BuffIcons = m);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Smart: prefer enabled abilities for recognised buff procs, otherwise the granting action.\nGrantingAbility: prefer the action that applied the buff or debuff.\nBoth use current game data when the granting action is unknown, and the original status icon when no reliable match exists.\nOriginalStatus: always use the game's status icon.");

        if (!configuration.HideIcons)
        {
            Heading("Icon appearance");
            changed |= EnumCombo("Icon border", configuration.IconBorder, value => configuration.IconBorder = value);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("None leaves ability icons unframed. Neutral uses a subtle border; EventColor follows the event's configured colour. Original status icons retain their native shape without added borders.");
            if (configuration.IconBorder == IconBorderStyle.Custom)
                changed |= Color("Border colour", configuration.IconBorderColor, c => configuration.IconBorderColor = c);

            ImGui.Spacing();
            ImGui.TextWrapped("Icon position and opacity can be set for each scroll area.");
            if (ImGui.Button("Edit scroll areas")) page = 2;
        }
        return changed;
    }

    private bool DrawGeneralHealing(Configuration configuration)
    {
        var changed = false;
        var healNames = configuration.ShowNamesOnHeals;
        if (ImGui.Checkbox("Show the party member's name on heals", ref healNames))
        {
            configuration.ShowNamesOnHeals = healNames;
            changed = true;
        }

        var hideHealingSymbols = configuration.HideHealingSymbols;
        if (ImGui.Checkbox("Hide Regen and estimate symbols (^ / ~)", ref hideHealingSymbols))
        {
            configuration.HideHealingSymbols = hideHealingSymbols;
            changed = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Hides the Regen chevrons and estimate tilde on incoming/outgoing heals only. Named heals keep their names; damage estimate markers are unchanged. Estimated heals remain estimates.");
        }

        var outgoingHots = configuration.ShowOutgoingHots;
        if (ImGui.Checkbox("Show your heal-over-time ticks on others", ref outgoingHots))
        {
            configuration.ShowOutgoingHots = outgoingHots;
            changed = true;
        }

        var hideOverheal = configuration.HideFullOverheals;
        if (ImGui.Checkbox("Hide full overheals (unless showing overheal amount)", ref hideOverheal))
        {
            configuration.HideFullOverheals = hideOverheal;
            changed = true;
        }

        var showOverheal = configuration.ShowOverhealAmount;
        if (ImGui.Checkbox("Show overheal amount", ref showOverheal))
        {
            configuration.ShowOverhealAmount = showOverheal;
            changed = true;
        }

        return changed;
    }

    private bool DrawGeneralMerging(Configuration configuration)
    {
        var changed = false;
        Heading("Damage totals");
        var automaticAoe = configuration.AutomaticAoeMerging;
        if (ImGui.Checkbox("Automatic cast-based merging", ref automaticAoe))
        {
            configuration.AutomaticAoeMerging = automaticAoe;
            changed = true;
        }
        var mergeAoe = configuration.MergeAoe;
        if (ImGui.Checkbox("Merge hits of one action that land together", ref mergeAoe))
        {
            configuration.MergeAoe = mergeAoe;
            changed = true;
        }

        var aoeWindow = configuration.AoeMergeSeconds;
        if (ImGui.SliderFloat("Merge window (s)", ref aoeWindow, 0.1f, 1.0f, "%.1f"))
        {
            configuration.AoeMergeSeconds = aoeWindow;
            changed = true;
        }

        Heading("Healing and shield totals");
        var combineShields = configuration.CombineHealingAndShields;
        if (ImGui.Checkbox("Combine healing and shields from the same action", ref combineShields))
        {
            configuration.CombineHealingAndShields = combineShields;
            changed = true;
        }
        var mergeHeals = configuration.MergeHeals;
        if (ImGui.Checkbox("Merge heals and heal-over-time ticks of one spell", ref mergeHeals))
        {
            configuration.MergeHeals = mergeHeals;
            changed = true;
        }

        var mergeShields = configuration.MergeShields;
        if (ImGui.Checkbox("Merge standalone shields from the same cast", ref mergeShields))
        {
            configuration.MergeShields = mergeShields;
            changed = true;
        }
        var includeSelf = configuration.IncludeSelfInAoeHeals;
        if (ImGui.Checkbox("Include self in AoE healing and shield totals", ref includeSelf))
        {
            configuration.IncludeSelfInAoeHeals = includeSelf;
            changed = true;
        }
        ImGui.TextWrapped("Automatic direct-heal merging waits only for confirmed multi-impact casts. Single or unconfirmed direct heals have no merge delay unless explicitly throttled. Including self requires both heal categories; mixed totals use outgoing.");

        ImGui.TextWrapped("Owned grouped HoTs use a 1s recipient window; standalone shields use a 1.8s cast window.");
        var healWindow = configuration.HealMergeSeconds;
        if (ImGui.SliderFloat("Timed heal merge window (s)", ref healWindow, 0.1f, 2.0f, "%.1f"))
        {
            configuration.HealMergeSeconds = healWindow;
            changed = true;
        }

        return changed;
    }

    private void DrawAreas()
    {
        var configuration = plugin.Configuration;

        using (ImRaii.Child("areaList", new Vector2(180, 0), true))
        {
            foreach (var area in configuration.Areas)
            {
                if (ImGui.Selectable($"{area.Name}##{area.Id}", area.Id == selectedArea))
                {
                    selectedArea = area.Id;
                }
            }

            ImGui.Separator();
            if (ImGui.Button("Add"))
            {
                var area = new ScrollAreaConfig { Name = $"Area {configuration.Areas.Count + 1}" };
                configuration.Areas.Add(area);
                selectedArea = area.Id;
                plugin.SaveConfiguration();
            }
        }

        ImGui.SameLine();

        using (ImRaii.Child("areaEdit", new Vector2(0, 0), false))
        {
            var selected = configuration.Areas.FirstOrDefault(a => a.Id == selectedArea);
            if (selected != null)
            {
                DrawArea(selected);
            }
            else
            {
                ImGui.TextDisabled("Select an area.");
            }
        }
    }

    private void DrawArea(ScrollAreaConfig area)
    {
        var changed = false;

        var name = area.Name;
        if (ImGui.InputText("Name", ref name, 32))
        {
            area.Name = name;
            changed = true;
        }

        var width = area.Width;
        if (ImGui.SliderFloat("Width", ref width, 100, 1200, "%.0f"))
        {
            area.Width = width;
            changed = true;
        }

        var height = area.Height;
        if (ImGui.SliderFloat("Height", ref height, 60, 1200, "%.0f"))
        {
            area.Height = height;
            changed = true;
        }

        changed |= EnumCombo("Text alignment", area.Align, a => area.Align = a);



        var showIcons = area.ShowIcons;
        if (ImGui.Checkbox("Show icons", ref showIcons))
        {
            area.ShowIcons = showIcons;
            changed = true;
        }

        changed |= EnumCombo("Icon side", area.IconSide, s => area.IconSide = s);

        var iconAlpha = area.IconAlpha;
        if (ImGui.SliderFloat("Icon opacity", ref iconAlpha, 0.1f, 1f, "%.1f"))
        {
            area.IconAlpha = iconAlpha;
            changed = true;
        }

        ImGui.Separator();
        if ((area.Normal.Animation == AnimationStyle.Static && area.Normal.Direction is Direction.Up or Direction.Down) ||
            (area.Sticky.Animation == AnimationStyle.Static && area.Sticky.Direction is Direction.Up or Direction.Down))
        {
            var preferFirst = area.PreferFirstStaticSlot;
            if (ImGui.Checkbox("Prefer first available slot", ref preferFirst))
            {
                area.PreferFirstStaticSlot = preferFirst;
                changed = true;
            }
            if (preferFirst)
            {
                var margin = Math.Clamp(area.StaticFreeSlotMargin, 0, 20);
                if (ImGui.SliderInt("Free slot margin", ref margin, 0, 20))
                {
                    area.StaticFreeSlotMargin = margin;
                    changed = true;
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Reuse the first slot when it fits and the nearest remaining line is at least this many normal slot steps away.\nFor 2, slot 1 can be reused while a line remains in slot 3 or later.\nThe margin uses the area's normal static text size; larger text still needs to fit. Applies to vertical static text, including preview.");
            }
        }

        Heading("Normal text");
        changed |= DrawStyle("normal", area.Normal);

        ImGui.Separator();
        Heading("Sticky text (crits and important lines)");
        changed |= DrawStyle("sticky", area.Sticky);

        ImGui.Separator();
        if (plugin.Configuration.Areas.Count > 1 && ImGui.Button("Delete area"))
        {
            areaToDelete = area.Id;
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    private bool DrawStyle(string id, TextStyle style)
    {
        var changed = false;
        using var pushedId = ImRaii.PushId(id);

        var inherit = style.InheritFont;
        if (ImGui.Checkbox("Use master font", ref inherit))
        {
            style.InheritFont = inherit;
            changed = true;
        }

        if (!inherit)
        {
            changed |= FontCombo("Font", style);
            var size = style.FontSize;
            if (ImGui.SliderInt("Font size", ref size, 12, 72))
            {
                style.FontSize = size;
                changed = true;
            }

            changed |= OutlineCombo("Outline", style.Outline, o => style.Outline = o);
        }

        changed |= EnumCombo("Animation", style.Animation, a => style.Animation = a);
        changed |= EnumCombo("Direction", style.Direction, d => style.Direction = d);

        if (style.Animation is AnimationStyle.Parabola or AnimationStyle.Angled)
        {
            var alternate = style.Alternate;
            if (ImGui.Checkbox("Alternate sides", ref alternate))
            {
                style.Alternate = alternate;
                changed = true;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Every other text curves the opposite way (left, then right, then left...).\nOff: every text curves the same way.");
            }
        }

        var travel = style.TravelSeconds;
        if (ImGui.SliderFloat("Travel time (s)", ref travel, 0.5f, 10, "%.1f"))
        {
            style.TravelSeconds = travel;
            changed = true;
        }

        if (style.Animation == AnimationStyle.Static)
        {
            var intro = style.IntroScale;
            if (ImGui.SliderFloat("Zoom-in size", ref intro, 1f, 5f, "%.1fx"))
            {
                style.IntroScale = intro;
                changed = true;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("How many times bigger the text starts before shrinking to normal size.\n1.0x = no zoom, the text just appears.");
            }

            var grow = style.FadeGrow;
            if (ImGui.SliderFloat("Grow while fading", ref grow, 0f, 1f, "%.2f"))
            {
                style.FadeGrow = grow;
                changed = true;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("How much bigger the text gets while it fades out. 0 = it only fades.");
            }
        }
        else
        {
            changed |= EnumCombo("Entrance effect", style.Entrance, value => style.Entrance = value);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("A pronounced fade, pop or bounce when moving text appears. Does not change its travel path or lifetime.");
        }

        changed |= EnumCombo("Text glow", style.Glow, value => style.Glow = value);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Soft adds a continuous coloured halo. Arrival starts brighter and fades smoothly over about one second.");

        if (style.Glow != TextGlowStyle.None)
        {
            var strength = style.GlowStrength;
            if (ImGui.SliderFloat("Glow strength", ref strength, 0.25f, 2f, "%.2fx"))
            {
                style.GlowStrength = strength;
                changed = true;
            }
        }

        return changed;
    }

    private void DrawEvents()
    {
        var configuration = plugin.Configuration;
        var changed = false;

        using var table = ImRaii.Table("events", 7, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit);
        if (!table)
        {
            return;
        }

        ImGui.TableSetupColumn("Event", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("On", ImGuiTableColumnFlags.WidthFixed, 30);
        ImGui.TableSetupColumn("Area", ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Colour", ImGuiTableColumnFlags.WidthFixed, 50);
        ImGui.TableSetupColumn("Sticky", ImGuiTableColumnFlags.WidthFixed, 45);
        ImGui.TableSetupColumn("Merge (s)", ImGuiTableColumnFlags.WidthFixed, 110);
        ImGui.TableSetupColumn("Min amount", ImGuiTableColumnFlags.WidthFixed, 90);
        ImGui.TableHeadersRow();

        foreach (var category in Enum.GetValues<EventCategory>().OrderBy(category =>
            category == EventCategory.OwnSpellCast ? (int)EventCategory.OwnCast * 2 + 1 : (int)category * 2))
        {
            if (!configuration.Events.TryGetValue(category, out var setting))
            {
                continue;
            }

            using var rowId = ImRaii.PushId(category.ToString());
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(Label(category));

            ImGui.TableNextColumn();
            var enabled = setting.Enabled;
            if (ImGui.Checkbox("##on", ref enabled))
            {
                setting.Enabled = enabled;
                changed = true;
            }

            ImGui.TableNextColumn();
            var current = configuration.Areas.FirstOrDefault(a => a.Id == setting.AreaId)?.Name ?? "?";
            ImGui.SetNextItemWidth(-1);
            using (var combo = ImRaii.Combo("##area", current))
            {
                if (combo)
                {
                    foreach (var area in configuration.Areas)
                    {
                        if (ImGui.Selectable($"{area.Name}##{area.Id}", area.Id == setting.AreaId))
                        {
                            setting.AreaId = area.Id;
                            changed = true;
                        }
                    }
                }
            }

            ImGui.TableNextColumn();
            changed |= Color("##color", setting.Color, c => setting.Color = c);

            ImGui.TableNextColumn();
            var sticky = setting.Sticky;
            if (ImGui.Checkbox("##sticky", ref sticky))
            {
                setting.Sticky = sticky;
                changed = true;
            }

            ImGui.TableNextColumn();
            var throttle = setting.ThrottleSeconds;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderFloat("##throttle", ref throttle, 0, 5, "%.1f"))
            {
                setting.ThrottleSeconds = throttle;
                changed = true;
            }

            ImGui.TableNextColumn();
            var min = setting.MinAmount;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputInt("##min", ref min, 0, 0))
            {
                setting.MinAmount = Math.Max(0, min);
                changed = true;
            }
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    private void DrawModifiers()
    {
        var configuration = plugin.Configuration;
        var changed = false;

        ImGui.TextDisabled("A modifier colours the number, adds its text after the name, and can make the line sticky.");
        using var table = ImRaii.Table("modifiers", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit);
        if (!table)
        {
            return;
        }

        ImGui.TableSetupColumn("Modifier", ImGuiTableColumnFlags.WidthFixed, 120);
        ImGui.TableSetupColumn("On", ImGuiTableColumnFlags.WidthFixed, 30);
        ImGui.TableSetupColumn("Text", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Colour and sticky", ImGuiTableColumnFlags.WidthFixed, 130);
        ImGui.TableHeadersRow();

        foreach (var modifier in Enum.GetValues<Modifier>())
        {
            if (!configuration.Modifiers.TryGetValue(modifier, out var setting))
            {
                continue;
            }

            using var rowId = ImRaii.PushId(modifier.ToString());
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(modifier.ToString());

            ImGui.TableNextColumn();
            var enabled = setting.Enabled;
            if (ImGui.Checkbox("##on", ref enabled))
            {
                setting.Enabled = enabled;
                changed = true;
            }

            ImGui.TableNextColumn();
            var text = setting.Text;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText("##text", ref text, 24))
            {
                setting.Text = text;
                changed = true;
            }

            ImGui.TableNextColumn();
            changed |= Color("##color", setting.Color, c => setting.Color = c);
            ImGui.SameLine();
            var sticky = setting.Sticky;
            if (ImGui.Checkbox("Sticky", ref sticky))
            {
                setting.Sticky = sticky;
                changed = true;
            }
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    private static void DrawAbout()
    {
        ImGui.TextColored(Accent, "AN EXTENDED FORK OF TOUCAN TALLY");
        ImGui.TextWrapped("ToucanTally Extended builds on the original project with additional combat text options, periodic effects, shield tracking and an expanded configuration interface.");
        ImGui.Spacing();

        using (var people = ImRaii.Child("aboutCredits", new Vector2(0, 178), true, ImGuiWindowFlags.NoScrollbar))
        {
            if (people)
            {
                ImGui.TextColored(Accent, "PEOPLE");
                ImGui.Separator();
                AboutRow("Original creator", "Astraea");
                AboutRow("Extended maintainer", "BahamutxD");
                AboutRow("Originally requested by", "Nihal");
                AboutRow("Inspired by", "Parrot for World of Warcraft");
            }
        }
        ImGui.Spacing();
        using (var projects = ImRaii.Child("aboutRepositories", new Vector2(0, 155), true, ImGuiWindowFlags.NoScrollbar))
        {
            if (projects)
            {
                ImGui.TextColored(Accent, "SOURCE PROJECTS");
                ImGui.TextWrapped("The original and extended projects are separate. Report issues with Extended to the fork, not the original author.");
                if (ImGui.Button("ToucanTally Extended (BahamutxD)")) Util.OpenLink(ExtendedGitHubUrl);
                if (ImGui.Button("Original Toucan Tally (Astraea)")) Util.OpenLink(OriginalGitHubUrl);
            }
        }
        ImGui.Spacing();
        ImGui.TextUnformatted("License: GNU AGPL-3.0-or-later");
        ImGui.TextWrapped("The original license and attribution are preserved. Source code is available in both repositories.");
        if (ImGui.Button("Original author's Patreon")) Util.OpenLink(PatreonUrl);
    }

    private static void AboutRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(205);
        ImGui.TextUnformatted(value);
    }

    private void DrawFilters()
    {
        var configuration = plugin.Configuration;
        var changed = false;

        ImGui.TextWrapped("Hide a skill or status you do not want to see, or hide only its small numbers.");
        ImGui.TextWrapped("Type the name the way the game writes it, for example Heavy Swing or Regen. Capital letters do not matter.");
        ImGui.Spacing();

        ImGui.SetNextItemWidth(240);
        ImGui.InputText("##newFilter", ref newFilterName, 64);
        ImGui.SameLine();
        if (ImGui.Button("Add") && newFilterName.Trim().Length > 0)
        {
            configuration.SpellFilters.Add(new SpellFilter { Name = newFilterName.Trim() });
            newFilterName = string.Empty;
            changed = true;
        }

        ImGui.Spacing();
        ImGui.TextWrapped("Hide always: this skill or status never shows.");
        ImGui.TextWrapped("Hide below: numbers smaller than this do not show. 0 shows every number.");
        ImGui.Spacing();

        using (var table = ImRaii.Table("filters", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
        {
            if (table)
            {
                ImGui.TableSetupColumn("Skill or status", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("Hide always", ImGuiTableColumnFlags.WidthFixed, 80);
                ImGui.TableSetupColumn("Hide below", ImGuiTableColumnFlags.WidthFixed, 90);
                ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, 70);
                ImGui.TableHeadersRow();

                for (var i = configuration.SpellFilters.Count - 1; i >= 0; i--)
                {
                    var filter = configuration.SpellFilters[i];
                    using var rowId = ImRaii.PushId(i);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(filter.Name);

                    ImGui.TableNextColumn();
                    var hide = filter.Hide;
                    if (ImGui.Checkbox("##hide", ref hide))
                    {
                        filter.Hide = hide;
                        changed = true;
                    }

                    ImGui.TableNextColumn();
                    var min = filter.MinAmount;
                    ImGui.SetNextItemWidth(-1);
                    if (ImGui.InputInt("##min", ref min, 0, 0))
                    {
                        filter.MinAmount = Math.Max(0, min);
                        changed = true;
                    }

                    ImGui.TableNextColumn();
                    if (ImGui.SmallButton("Remove"))
                    {
                        configuration.SpellFilters.RemoveAt(i);
                        changed = true;
                    }
                }
            }
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
    }

    /// <summary>Font files installed on this PC (.ttf and .otf), found the first time the list is opened.</summary>
    private static string[]? installedFonts;

    private static string fontFilter = string.Empty;

    /// <summary>The plugin's own fonts folder: any .ttf or .otf file dropped in here shows up in the font list.</summary>
    private static string FontsFolder()
    {
        var folder = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "Fonts");
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Could not create the fonts folder {Folder}", folder);
        }

        return folder;
    }

    private static long installedFontsAt;

    private static string[] InstalledFonts()
    {
        // The folders are read again at most every few seconds, so a font dropped into the fonts folder shows up
        // without a restart, and the list is not re-read on every frame.
        if (installedFonts != null && Environment.TickCount64 - installedFontsAt < 5000)
        {
            return installedFonts;
        }

        installedFontsAt = Environment.TickCount64;

        var found = new List<string>();
        var folders = new[]
        {
            FontsFolder(),
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
        };
        foreach (var folder in folders)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                foreach (var file in Directory.EnumerateFiles(folder))
                {
                    var extension = Path.GetExtension(file);
                    if (extension.Equals(".ttf", StringComparison.OrdinalIgnoreCase) || extension.Equals(".otf", StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, "Could not list fonts in {Folder}", folder);
            }
        }

        found.Sort((x, y) => string.Compare(Path.GetFileName(x), Path.GetFileName(y), StringComparison.OrdinalIgnoreCase));
        installedFonts = found.ToArray();
        return installedFonts;
    }

    /// <summary>
    /// Font picker: the game's own fonts first, then the fonts installed on this PC (type in the box to narrow the
    /// list), and a box for the path of any .ttf or .otf file.
    /// </summary>
    private static string GameFontLabel(GameFontFamily family) => family switch
    {
        GameFontFamily.JupiterNumeric => "Jupiter Numeric (digits + fallback)",
        GameFontFamily.Meidinger => "Meidinger (digits + fallback)",
        _ => family.ToString(),
    };

    private static bool FontCombo<T>(string label, T owner) where T : IFontChoice
    {
        var changed = false;
        var current = owner.CustomFont.Length > 0
            ? BundledFonts.DisplayName(owner.CustomFont) ?? Path.GetFileName(owner.CustomFont)
            : GameFontLabel(owner.Font);
        using (var combo = ImRaii.Combo(label, current))
        {
            if (combo)
            {
                foreach (var font in Fonts)
                {
                    if (ImGui.Selectable(GameFontLabel(font), owner.CustomFont.Length == 0 && font == owner.Font))
                    {
                        owner.Font = font;
                        owner.CustomFont = string.Empty;
                        changed = true;
                    }
                }

                ImGui.Separator();
                ImGui.TextUnformatted("Bundled open fonts");
                foreach (var font in BundledFonts.Choices)
                {
                    if (ImGui.Selectable(font.Label, string.Equals(owner.CustomFont, font.Id, StringComparison.Ordinal)))
                    {
                        owner.CustomFont = font.Id;
                        changed = true;
                    }
                }
                ImGui.Separator();
                ImGui.TextUnformatted("Local game preset fonts");
                foreach (var font in BundledFonts.LocalChoices)
                {
                    if (ImGui.Selectable(font.Label, string.Equals(owner.CustomFont, font.Id, StringComparison.Ordinal)))
                    {
                        owner.CustomFont = font.Id;
                        changed = true;
                    }
                }
                ImGui.Separator();
                ImGui.TextUnformatted("Fonts installed on this PC");
                ImGui.SetNextItemWidth(-1);
                ImGui.InputText("##fontfilter", ref fontFilter, 64);
                if (fontFilter.Length == 0)
                {
                    ImGui.TextDisabled("Type above to search the list");
                }

                foreach (var file in InstalledFonts())
                {
                    var name = Path.GetFileName(file);
                    if (fontFilter.Length > 0 && !name.Contains(fontFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (ImGui.Selectable(name, string.Equals(owner.CustomFont, file, StringComparison.OrdinalIgnoreCase)))
                    {
                        owner.CustomFont = file;
                        changed = true;
                    }
                }
            }
        }

        if (ImGui.Button("Open fonts folder##" + label))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = FontsFolder(), UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, "Could not open the fonts folder");
            }
        }

        ImGui.SameLine();
        ImGui.TextDisabled("Drop .ttf / .otf files in there; they appear in the list.");
        if (BundledFonts.IsLocal(owner.CustomFont))
            ImGui.TextWrapped(BundledFonts.LocalInstructions(owner.CustomFont) ?? string.Empty);
        else if (BundledFonts.DisplayName(owner.CustomFont) != null)
            ImGui.TextDisabled("Bundled selection is saved across plugin updates.");

        var path = owner.CustomFont;
        if (ImGui.InputText("Font file##" + label, ref path, 260))
        {
            owner.CustomFont = path.Trim().Trim('"');
            changed = true;
        }

        if (owner.CustomFont.Length == 0)
        {
            ImGui.TextDisabled("Or paste the path of any .ttf / .otf file in the box above.");
        }
        else if (!BundledFonts.Exists(owner.CustomFont, Plugin.PluginInterface.AssemblyLocation.DirectoryName,
            Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "Fonts")))
        {
            var warning = BundledFonts.IsLocal(owner.CustomFont)
                ? "Local preset font not found, using the game font until you add it."
                : BundledFonts.DisplayName(owner.CustomFont) != null
                    ? "Bundled font file missing from the installation, using the game font."
                    : "File not found, using the game font.";
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.5f, 0.4f, 1f), warning);
        }
        else if (BundledFonts.DisplayName(owner.CustomFont) != null)
        {
            ImGui.TextDisabled(BundledFonts.IsLocal(owner.CustomFont) ? "Local preset font found." : "Bundled font file found.");
        }

        return changed;
    }

    private static bool OutlineCombo(string label, Outline current, Action<Outline> set)
    {
        var changed = EnumCombo(label, current, set);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Thin and Thick surround the glyph. Shadow draws a dark copy below and to the right, with no outline on the other sides.");
        return changed;
    }

    private static bool EnumCombo<T>(string label, T current, Action<T> set, Func<T, string>? display = null)
        where T : struct, Enum
    {
        var changed = false;
        using var combo = ImRaii.Combo(label, display?.Invoke(current) ?? current.ToString());
        if (combo)
        {
            foreach (var value in Enum.GetValues<T>())
            {
                if (ImGui.Selectable(display?.Invoke(value) ?? value.ToString(), value.Equals(current)))
                {
                    set(value);
                    changed = true;
                }
            }
        }

        return changed;
    }

    private static bool Color(string label, Vector4 current, Action<Vector4> set)
    {
        var color = current;
        if (ImGui.ColorEdit4(label, ref color, ImGuiColorEditFlags.NoInputs))
        {
            set(color);
            return true;
        }

        return false;
    }

    private static string Label(EventCategory category)
    {
        return category switch
        {
            EventCategory.OutgoingShield => "Your shields on others",
            EventCategory.IncomingShield => "Shields on you",
            EventCategory.OutgoingDamage => "Your damage",
            EventCategory.OutgoingHeal => "Your healing on others",
            EventCategory.OutgoingMiss => "Your misses",
            EventCategory.IncomingDamage => "Damage on you",
            EventCategory.IncomingHeal => "Healing on you",
            EventCategory.IncomingMiss => "Attacks you avoided",
            EventCategory.MpGain => "MP gained",
            EventCategory.MpLoss => "MP lost",
            EventCategory.BuffGain => "Buff gained",
            EventCategory.BuffFade => "Buff faded",
            EventCategory.DebuffGain => "Debuff gained",
            EventCategory.DebuffFade => "Debuff faded",
            EventCategory.OwnCast => "Your ability casts",
            EventCategory.OwnSpellCast => "Your spell casts",
            EventCategory.KillingBlow => "Killing blows",
            _ => category.ToString(),
        };
    }
}
