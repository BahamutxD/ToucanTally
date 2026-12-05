using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ToucanTally.Windows;

/// <summary>Scoped settings theme. Never modifies the saved global Dalamud style.</summary>
internal sealed class ExtendedTheme : IDisposable
{
    private int colors, vars;
    public ExtendedTheme(bool enabled)
    {
        if (!enabled) return;
        Color(ImGuiCol.WindowBg, 0.067f, 0.082f, 0.12f);
        Color(ImGuiCol.ChildBg, 0.09f, 0.11f, 0.16f);
        Color(ImGuiCol.PopupBg, 0.10f, 0.13f, 0.18f);
        Color(ImGuiCol.Text, 0.90f, 0.93f, 0.97f);
        Color(ImGuiCol.TextDisabled, 0.55f, 0.62f, 0.70f);
        Color(ImGuiCol.Border, 0.20f, 0.26f, 0.34f);
        Color(ImGuiCol.FrameBg, 0.15f, 0.19f, 0.26f);
        Color(ImGuiCol.FrameBgHovered, 0.21f, 0.30f, 0.35f);
        Color(ImGuiCol.FrameBgActive, 0.24f, 0.38f, 0.40f);
        Color(ImGuiCol.CheckMark, 0.44f, 0.85f, 0.75f);
        Color(ImGuiCol.SliderGrab, 0.44f, 0.85f, 0.75f);
        Color(ImGuiCol.SliderGrabActive, 0.62f, 0.95f, 0.85f);
        Color(ImGuiCol.Button, 0.16f, 0.30f, 0.32f);
        Color(ImGuiCol.ButtonHovered, 0.22f, 0.43f, 0.43f);
        Color(ImGuiCol.ButtonActive, 0.28f, 0.50f, 0.47f);
        Color(ImGuiCol.Header, 0.16f, 0.31f, 0.33f);
        Color(ImGuiCol.HeaderHovered, 0.20f, 0.39f, 0.40f);
        Color(ImGuiCol.HeaderActive, 0.25f, 0.46f, 0.44f);
        Color(ImGuiCol.Separator, 0.22f, 0.28f, 0.35f);
        Var(ImGuiStyleVar.FrameRounding, 5f);
        Var(ImGuiStyleVar.ChildRounding, 8f);
        Var(ImGuiStyleVar.PopupRounding, 8f);
        Var(ImGuiStyleVar.GrabRounding, 5f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(7, 5)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 7)); vars++;
    }
    private void Color(ImGuiCol slot, float r, float g, float b)
    {
        ImGui.PushStyleColor(slot, new Vector4(r, g, b, 1)); colors++;
    }
    private void Var(ImGuiStyleVar slot, float value)
    {
        ImGui.PushStyleVar(slot, value); vars++;
    }
    public void Dispose()
    {
        if (vars > 0) ImGui.PopStyleVar(vars);
        if (colors > 0) ImGui.PopStyleColor(colors);
    }
}
