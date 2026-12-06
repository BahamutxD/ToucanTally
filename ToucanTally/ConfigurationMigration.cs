using System;
using System.IO;
using Newtonsoft.Json;

namespace ToucanTally;

internal static class ConfigurationMigration
{
    public static Configuration? TryImport()
    {
        try
        {
            var directory = Plugin.PluginInterface.GetPluginConfigDirectory();
            var parent = Directory.GetParent(directory)?.FullName;
            if (parent == null) return null;
            var oldConfig = Path.Combine(parent, "ToucanTally.json");
            if (!File.Exists(oldConfig)) return null;
            var config = JsonConvert.DeserializeObject<Configuration>(File.ReadAllText(oldConfig),
                new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None });
            if (config == null) return null;
            var oldFonts = Path.Combine(parent, "ToucanTally", "Fonts");
            var newFonts = Path.Combine(directory, "Fonts");
            try
            {
            if (Directory.Exists(oldFonts))
            {
                Directory.CreateDirectory(newFonts);
                foreach (var file in Directory.EnumerateFiles(oldFonts))
                {
                    var ext = Path.GetExtension(file);
                    if (!ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".otf", StringComparison.OrdinalIgnoreCase)) continue;
                    var dest = Path.Combine(newFonts, Path.GetFileName(file));
                    if (!File.Exists(dest)) File.Copy(file, dest);
                }
                string Remap(string path)
                {
                    if (string.IsNullOrEmpty(path)) return string.Empty;
                    if (!string.Equals(Path.GetDirectoryName(path), oldFonts, StringComparison.OrdinalIgnoreCase)) return path;
                    var dest = Path.Combine(newFonts, Path.GetFileName(path));
                    return File.Exists(dest) ? dest : path;
                }
                config.Master.CustomFont = Remap(config.Master.CustomFont);
                foreach (var area in config.Areas)
                {
                    area.Normal.CustomFont = Remap(area.Normal.CustomFont);
                    area.Sticky.CustomFont = Remap(area.Sticky.CustomFont);
                }
            }
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Could not copy original custom fonts; importing settings anyway.");
            }
            Plugin.Log.Information("Imported original ToucanTally configuration.");
            return config;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Could not import original ToucanTally configuration.");
            return null;
        }
    }
}
