using System;
using System.IO;

namespace INVedit
{
    /// <summary>Pure logic for plain Save (.inv only) and Save to world (existing .dat).</summary>
    public static class SaveLogic
    {
        /// <summary>Whether the name ends in .inv.</summary>
        public static bool IsInvFile(string path)
        {
            return HasExtension(path, ".inv");
        }

        /// <summary>Whether the name ends in .dat.</summary>
        public static bool IsDatFile(string path)
        {
            return HasExtension(path, ".dat");
        }

        /// <summary>Compares the extension without regard to case.</summary>
        static bool HasExtension(string path, string extension)
        {
            return path != null && string.Equals(
                Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The file name Save As proposes: the open .inv name, or an .inv name derived from a .dat
        /// (a world's level.dat gives the world folder name), or "unnamed.inv".
        /// </summary>
        public static string SuggestInvName(string openFile, string tabText)
        {
            try
            {
                if (string.IsNullOrEmpty(openFile))
                {
                    string t = tabText;
                    if (string.IsNullOrWhiteSpace(t)
                        || t.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        return "unnamed.inv";
                    return IsInvFile(t) ? t : Path.ChangeExtension(t, ".inv");
                }
                if (IsInvFile(openFile)) return Path.GetFileName(openFile);
                string name = Path.GetFileName(openFile);
                if (string.Equals(name, "level.dat", StringComparison.OrdinalIgnoreCase))
                {
                    string world = Path.GetFileName(Path.GetDirectoryName(openFile) ?? "");
                    if (!string.IsNullOrEmpty(world)) return world + ".inv";
                    return "unnamed.inv";
                }
                return Path.GetFileNameWithoutExtension(openFile) + ".inv";
            }
            catch (Exception) { return "unnamed.inv"; }
        }

        /// <summary>Plain Save only writes .inv: a missing or .dat extension becomes .inv, so
        /// no new .dat is ever created.</summary>
        public static string EnsureInvExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (IsInvFile(path)) return path;
            if (IsDatFile(path) || string.IsNullOrEmpty(Path.GetExtension(path)))
                return Path.ChangeExtension(path, ".inv");
            return path + ".inv";
        }

        /// <summary>The name shown to the user for a world file: the world folder for
        /// level.dat, else the file name.</summary>
        public static string DisplayName(string datPath)
        {
            string name = Path.GetFileName(datPath);
            if (string.Equals(name, "level.dat", StringComparison.OrdinalIgnoreCase))
            {
                string world = Path.GetFileName(Path.GetDirectoryName(datPath) ?? "");
                if (!string.IsNullOrEmpty(world)) return world;
            }
            return name;
        }

        /// <summary>The notice shown after a save converted text item ids to numbers.</summary>
        public static string ConvertedIdsText(int count)
        {
            return count + (count == 1 ? " item id was" : " item ids were")
                + " stored as text, which Minecraft 1.7 cannot read, and "
                + (count == 1 ? "was" : "were") + " saved as numbers.";
        }

        /// <summary>The confirmation shown before a world file is overwritten.</summary>
        public static string ConfirmText(string datPath)
        {
            return "This overwrites " + DisplayName(datPath) + ". Close the world in Minecraft "
                + "first. A .backup copy is made first. Continue?";
        }
    }
}
