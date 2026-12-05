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

namespace ToucanTally.Windows;

internal sealed class ConfigWindow : Window
{
    // No Meidinger: it only has digits and a few symbols, so all other text shows as "?".
    private static readonly GameFontFamily[] Fonts =
    [
        GameFontFamily.Axis,
        GameFontFamily.Jupiter,
        GameFontFamily.MiedingerMid,
        GameFontFamily.TrumpGothic,
    ];

    private const string GitHubUrl = "https://github.com/astraeaffxiv/ToucanTally";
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
        Size = new Vector2(960, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnClose()
    {
        plugin.Overlay.MoveMode = false;
        plugin.Overlay.PreviewMode = false;
    }

    private int page;
    private static readonly string[] Pages = ["General", "Scroll areas", "Events", "Modifiers", "Filters", "About"];
    private static readonly string[] Descriptions = ["Display, fonts, healing and merging", "Position, animate and style your combat text", "Choose which combat events appear", "Critical hits and other combat modifiers", "Control which abilities are displayed", "Credits and project information"];
    private static readonly Vector4 Accent = new(0.44f, 0.85f, 0.75f, 1f);

    public override void Draw()
    {
        using var theme = new ExtendedTheme(!plugin.Configuration.UseDalamudTheme);
        ImGui.TextColored(plugin.Configuration.UseDalamudTheme ? new Vector4(1f, 1f, 1f, 1f) : Accent, "TOUCANTALLY  /  EXTENDED");
        ImGui.SameLine();
        ImGui.TextDisabled(typeof(ConfigWindow).Assembly.GetName().Version?.ToString() ?? "");
        ImGui.TextDisabled("Scrolling combat text");
        var native = plugin.Configuration.UseDalamudTheme;
        if (ImGui.Checkbox("Use Dalamud theme", ref native))
        {
            plugin.Configuration.UseDalamudTheme = native;
            plugin.SaveConfiguration();
        }
        ImGui.SameLine();
        ImGui.Checkbox("Preview##quick", ref plugin.Overlay.PreviewMode);
        ImGui.SameLine();
        ImGui.Checkbox("Move areas##quick", ref plugin.Overlay.MoveMode);
        ImGui.Separator();
        var navWidth = Math.Clamp(ImGui.GetContentRegionAvail().X * 0.22f, 100f, 155f);
        using (var nav = ImRaii.Child("extendedNav", new Vector2(navWidth, 0), true))
        {
            if (nav)
            {
                ImGui.TextDisabled("SETTINGS");
                ImGui.Spacing();
                for (var i = 0; i < Pages.Length; i++)
                    if (ImGui.Selectable(Pages[i], page == i, ImGuiSelectableFlags.None, new Vector2(0, 30))) page = i;
            }
        }
        ImGui.SameLine();
        using (var panel = ImRaii.Child("extendedPanel", new Vector2(0, 0), false))
        {
            if (panel)
            {
                Heading(Pages[page]);
                ImGui.TextWrapped(Descriptions[page]);
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();
                switch (page)
                {
                    case 0: DrawGeneral(); break;
                    case 1: DrawAreas(); break;
                    case 2: DrawEvents(); break;
                    case 3: DrawModifiers(); break;
                    case 4: DrawFilters(); break;
                    case 5: DrawAbout(); break;
                }
            }
        }
        DrawDeleteAreaModal();
        DrawResetModal();
    }

    private void Heading(string label)
    {
        ImGui.Spacing();
        if (plugin.Configuration.UseDalamudTheme) ImGui.TextUnformatted(label);
        else ImGui.TextColored(Accent, label);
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

    private static void Tab(string name, Action body)
    {
        using var tabItem = ImRaii.TabItem(name);
        if (tabItem)
        {
            body();
        }
    }

    private void DrawGeneral()
    {
        var configuration = plugin.Configuration;
        var changed = false;

        var hide = configuration.HideNative;
        if (ImGui.Checkbox("Hide native combat text", ref hide))
        {
            configuration.HideNative = hide;
            changed = true;
        }

        ImGui.Checkbox("Move and resize areas", ref plugin.Overlay.MoveMode);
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

        ImGui.Checkbox("Preview sample text", ref plugin.Overlay.PreviewMode);

        ImGui.Separator();
        Heading("Master font");
        changed |= FontCombo("Font##master", configuration.Master);
        var size = configuration.Master.FontSize;
        if (ImGui.SliderInt("Font size##master", ref size, 12, 72))
        {
            configuration.Master.FontSize = size;
            changed = true;
        }

        changed |= OutlineCombo("Outline##master", configuration.Master.Outline, o => configuration.Master.Outline = o);

        ImGui.Separator();
        Heading("Numbers and names");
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

        changed |= EnumCombo("Auto-attacks", configuration.AutoAttacks, m => configuration.AutoAttacks = m);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Normal: icon, number and name.\nPlain: only the number, no icon and no name.\nHidden: auto-attacks are not shown.");
        }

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

        ImGui.Separator();
        Heading("Healing");
        var healNames = configuration.ShowNamesOnHeals;
        if (ImGui.Checkbox("Show the party member's name on heals", ref healNames))
        {
            configuration.ShowNamesOnHeals = healNames;
            changed = true;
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

        ImGui.Separator();
        Heading("Merging");
        var automaticAoe = configuration.AutomaticAoeMerging;
        if (ImGui.Checkbox("Automatic cast-based merging", ref automaticAoe))
            configuration.AutomaticAoeMerging = automaticAoe;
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

        var healWindow = configuration.HealMergeSeconds;
        if (ImGui.SliderFloat("Heal merge window (s)", ref healWindow, 0.1f, 2.0f, "%.1f"))
        {
            configuration.HealMergeSeconds = healWindow;
            changed = true;
        }

        ImGui.Separator();
        if (ImGui.Button("Reset to factory defaults"))
        {
            resetRequested = true;
        }

        if (changed)
        {
            plugin.SaveConfiguration();
        }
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

        foreach (var category in Enum.GetValues<EventCategory>())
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
        ImGui.TextUnformatted("ToucanTally Extended");
        ImGui.TextDisabled($"Version {typeof(Plugin).Assembly.GetName().Version}");
        ImGui.Separator();

        AboutRow("Created by", "Astraea");
        AboutRow("Requested by", "Nihal");
        AboutRow("Inspired by", "Parrot for World of Warcraft");
        ImGui.Separator();

        if (ImGui.Button("GitHub"))
        {
            Util.OpenLink(GitHubUrl);
        }

        ImGui.SameLine();
        if (ImGui.Button("Patreon"))
        {
            Util.OpenLink(PatreonUrl);
        }
    }

    private static void AboutRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(140);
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
    private static bool FontCombo<T>(string label, T owner) where T : IFontChoice
    {
        var changed = false;
        var current = owner.CustomFont.Length > 0 ? Path.GetFileName(owner.CustomFont) : owner.Font.ToString();
        using (var combo = ImRaii.Combo(label, current))
        {
            if (combo)
            {
                foreach (var font in Fonts)
                {
                    if (ImGui.Selectable(font.ToString(), owner.CustomFont.Length == 0 && font == owner.Font))
                    {
                        owner.Font = font;
                        owner.CustomFont = string.Empty;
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
        else if (!File.Exists(owner.CustomFont))
        {
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.5f, 0.4f, 1f), "File not found, using the game font.");
        }

        return changed;
    }

    private static bool OutlineCombo(string label, Outline current, Action<Outline> set)
    {
        return EnumCombo(label, current, set);
    }

    private static bool EnumCombo<T>(string label, T current, Action<T> set)
        where T : struct, Enum
    {
        var changed = false;
        using var combo = ImRaii.Combo(label, current.ToString());
        if (combo)
        {
            foreach (var value in Enum.GetValues<T>())
            {
                if (ImGui.Selectable(value.ToString(), value.Equals(current)))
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
            EventCategory.KillingBlow => "Killing blows",
            _ => category.ToString(),
        };
    }
}
