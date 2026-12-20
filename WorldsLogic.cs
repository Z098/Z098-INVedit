using System;
using System.Collections.Generic;
using System.IO;

namespace INVedit
{
    /// <summary>One world found in the worlds folder.</summary>
    public sealed class WorldEntry
    {
        public string Name { get; set; }
        /// <summary>Full path of the world's level.dat.</summary>
        public string LevelDat { get; set; }
    }

    /// <summary>Pure logic for the worlds folder setting and the Open/Save drop-down lists. Never throws.</summary>
    public static class WorldsLogic
    {
        /// <summary>The default Minecraft saves folder, resolved at runtime (never stored in the settings file).</summary>
        public static string DefaultFolder()
        {
            try
            {
                if (Platform.Current == Platform.Windows)
                    return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft"), "saves");
                string home = Environment.GetEnvironmentVariable("HOME") ?? "";
                if (Platform.Current == Platform.Mac)
                    return Path.Combine(Path.Combine(Path.Combine(home, "Library"), "Application Support"), Path.Combine("minecraft", "saves"));
                return Path.Combine(Path.Combine(home, ".minecraft"), "saves");
            }
            catch (Exception) { return "saves"; }
        }

        /// <summary>The folder to use: the configured one, or the default when it is empty.</summary>
        public static string Resolve(string configured)
        {
            return string.IsNullOrWhiteSpace(configured) ? DefaultFolder() : configured.Trim();
        }

        /// <summary>The value to store in the settings file: empty when the text is empty or equals the default.</summary>
        public static string ToStored(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text.Trim();
            string def = DefaultFolder();
            if (string.Equals(t.TrimEnd('\\', '/'), def.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return "";
            return t;
        }

        /// <summary>True when the text can be a folder path (no invalid characters).</summary>
        public static bool IsValidPathText(string text)
        {
            if (text == null) return false;
            return text.IndexOfAny(Path.GetInvalidPathChars()) < 0;
        }

        /// <summary>Worlds (sub folders containing a level.dat) of the folder, sorted by name. Empty when missing.</summary>
        public static List<WorldEntry> FindWorlds(string folder)
        {
            List<WorldEntry> list = new List<WorldEntry>();
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
                foreach (string dir in Directory.GetDirectories(folder))
                {
                    string level = Path.Combine(dir, "level.dat");
                    if (File.Exists(level))
                        list.Add(new WorldEntry { Name = Path.GetFileName(dir), LevelDat = level });
                }
                list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex) { Logger.Error("Could not list the worlds folder " + folder, ex); }
            return list;
        }

        /// <summary>The text of the disabled drop-down item shown when there are no worlds.</summary>
        public static string EmptyMessage(string folder)
        {
            return "No worlds found in " + folder + ". Set the worlds folder in Settings.";
        }
    }
}
