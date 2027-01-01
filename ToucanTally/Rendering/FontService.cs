using System;
using System.Collections.Generic;
using System.IO;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;

namespace ToucanTally.Rendering;

/// <summary>
/// Loads fonts at the sizes the boxes ask for: the game's own fonts (Jupiter, Axis and the others), or a font file
/// from the PC (.ttf / .otf) when one is chosen. Each font and size is loaded once, the first time it is needed, and
/// kept until the plugin unloads.
/// </summary>
internal sealed class FontService : IDisposable
{
    private const int MinSize = 10;
    private const int MaxSize = 160;

    private readonly Dictionary<(GameFontFamily Family, string File, int Size), IFontHandle> handles = new();

    // Local preset fonts can be dropped into the folder while the plugin is active.
    // Avoid filesystem probing during every combat text draw; retry at most every two seconds.
    private readonly Dictionary<string, (long CheckedAt, string Path)> localPaths = new();

    private string ResolveLocal(string id)
    {
        var now = Environment.TickCount64;
        if (localPaths.TryGetValue(id, out var cached) && now - cached.CheckedAt < 2000)
            return cached.Path;
        var path = BundledFonts.Resolve(id, null, Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "Fonts"));
        localPaths[id] = (now, path);
        return path;
    }

    /// <summary>
    /// Returns the font at that size. customFile is a path to a font file, or empty to use the game font. A file that
    /// does not exist falls back to the game font. Returns null for the first frame or two while Dalamud is still
    /// loading it; the text is then drawn in the default font.
    /// </summary>
    public IFontHandle? Get(GameFontFamily family, string? customFile, float sizePx)
    {
        var size = Math.Clamp((int)MathF.Round(sizePx), MinSize, MaxSize);
        var file = customFile ?? string.Empty;
        if (BundledFonts.IsLocal(file)) file = ResolveLocal(file);
        if (!handles.TryGetValue((family, file, size), out var handle))
        {
            var path = BundledFonts.Resolve(file, Plugin.PluginInterface.AssemblyLocation.DirectoryName);
            if (path.Length > 0 && File.Exists(path))
            {
                var pixels = (float)size;
                handle = Plugin.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(
                    e => e.OnPreBuild(tk => tk.AddFontFromFile(path, new SafeFontConfig { SizePx = pixels })));
            }
            else
            {
                handle = Plugin.PluginInterface.UiBuilder.FontAtlas.NewGameFontHandle(new GameFontStyle(family, size));
            }

            handles[(family, file, size)] = handle;
        }

        return handle.Available ? handle : null;
    }

    public void Dispose()
    {
        foreach (var handle in handles.Values)
        {
            handle.Dispose();
        }

        handles.Clear();
        localPaths.Clear();
    }
}
