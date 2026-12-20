using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace INVedit
{
    /// <summary>
    /// User settings stored as simple key=value lines in %APPDATA%\INVedit\settings.ini.
    /// Loading never throws and saving never crashes the app; problems go to the log.
    /// </summary>
    public sealed class Settings
    {
        static readonly object sync = new object();
        static string filePath;
        static Settings current;

        int fontSize = ScaleCalculator.DefaultFontSize;
        int uiScalePercent = ScaleCalculator.DefaultScalePercent;
        string worldsFolder = "";

        /// <summary>Location of the settings file. Overridable for tests; null restores the default.</summary>
        public static string FilePath
        {
            get
            {
                lock (sync)
                {
                    if (filePath != null) return filePath;
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
                    return Path.Combine(Path.Combine(root, "INVedit"), "settings.ini");
                }
            }
            set { lock (sync) { filePath = value; } }
        }

        /// <summary>The settings in use by the running app. Loaded from disk on first access.</summary>
        public static Settings Current
        {
            get
            {
                lock (sync) { if (current == null) current = Load(); return current; }
            }
            set { lock (sync) { current = value; } }
        }

        /// <summary>The exception of the last failed <see cref="Save"/>, or null.</summary>
        public Exception LastSaveError { get; private set; }

        /// <summary>Font size in points, 8 to 32 (default 12). Out of range values are clamped.</summary>
        public int FontSize
        {
            get { return fontSize; }
            set { fontSize = ScaleCalculator.ClampFontSize(value); }
        }

        /// <summary>UI scale preset in percent (default 100). Other values snap to the nearest preset.</summary>
        public int UiScalePercent
        {
            get { return uiScalePercent; }
            set { uiScalePercent = ScaleCalculator.SnapPreset(value); }
        }

        /// <summary>Keep INVedit (and its editor windows) in front of other programs. Default off.</summary>
        public bool KeepInFront { get; set; }

        /// <summary>
        /// Worlds folder for the Open/Save drop-downs. Empty means the default Minecraft saves folder,
        /// resolved at run time (see <see cref="WorldsLogic.Resolve"/>), so no user name is ever stored.
        /// </summary>
        public string WorldsFolder
        {
            get { return worldsFolder; }
            set { worldsFolder = WorldsLogic.IsValidPathText(value) ? (value ?? "").Trim() : ""; }
        }

        public bool HasWindow { get; private set; }
        public int WindowX { get; private set; }
        public int WindowY { get; private set; }
        public int WindowWidth { get; private set; }
        public int WindowHeight { get; private set; }

        public void SetWindow(int x, int y, int width, int height)
        {
            HasWindow = width > 0 && height > 0;
            WindowX = x; WindowY = y; WindowWidth = width; WindowHeight = height;
        }

        public void ResetToDefaults()
        {
            FontSize = ScaleCalculator.DefaultFontSize;
            UiScalePercent = ScaleCalculator.DefaultScalePercent;
            KeepInFront = false;
            WorldsFolder = "";
        }

        public Settings Clone()
        {
            Settings copy = new Settings { FontSize = FontSize, UiScalePercent = UiScalePercent, KeepInFront = KeepInFront, WorldsFolder = WorldsFolder };
            if (HasWindow) copy.SetWindow(WindowX, WindowY, WindowWidth, WindowHeight);
            return copy;
        }

        /// <summary>Loads from <see cref="FilePath"/> (or the given path). Never throws.</summary>
        public static Settings Load(string path = null)
        {
            try
            {
                if (path == null) path = FilePath;
                if (!File.Exists(path))
                {
                    Logger.Warn("Settings file not found, using defaults: " + path);
                    return new Settings();
                }
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                Logger.Error("Could not read the settings file, using defaults", ex);
                return new Settings();
            }
        }

        /// <summary>Parses key=value text. Unknown or invalid lines are skipped and logged. Never throws.</summary>
        public static Settings Parse(string text)
        {
            Settings s = new Settings();
            try
            {
                int bad = 0;
                int wx = 0, wy = 0, ww = 0, wh = 0;
                bool hasX = false, hasY = false, hasW = false, hasH = false;
                foreach (string raw in (text ?? "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) { ++bad; continue; }
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    int n;
                    bool ok = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                    switch (key.ToLowerInvariant())
                    {
                        case "fontsize": if (ok) s.FontSize = n; else ++bad; break;
                        case "uiscalepercent": if (ok) s.UiScalePercent = n; else ++bad; break;
                        case "keepinfront":
                            if (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "1") s.KeepInFront = true;
                            else if (value.Equals("false", StringComparison.OrdinalIgnoreCase) || value == "0") s.KeepInFront = false;
                            else ++bad;
                            break;
                        case "worldsfolder":
                            if (WorldsLogic.IsValidPathText(value)) s.WorldsFolder = value; else ++bad;
                            break;
                        case "windowx": if (ok) { wx = n; hasX = true; } else ++bad; break;
                        case "windowy": if (ok) { wy = n; hasY = true; } else ++bad; break;
                        case "windowwidth": if (ok) { ww = n; hasW = true; } else ++bad; break;
                        case "windowheight": if (ok) { wh = n; hasH = true; } else ++bad; break;
                        default: ++bad; break;
                    }
                }
                if (hasX && hasY && hasW && hasH) s.SetWindow(wx, wy, ww, wh);
                if (bad > 0) Logger.Warn("Settings file had " + bad + " invalid line(s); defaults used for those");
            }
            catch (Exception ex)
            {
                Logger.Error("Could not parse settings, using defaults", ex);
                return new Settings();
            }
            return s;
        }

        public string Serialize()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("FontSize=" + FontSize.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("UiScalePercent=" + UiScalePercent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("KeepInFront=" + (KeepInFront ? "true" : "false"));
            if (WorldsFolder.Length > 0) sb.AppendLine("WorldsFolder=" + WorldsFolder);
            if (HasWindow)
            {
                sb.AppendLine("WindowX=" + WindowX.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowY=" + WindowY.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowWidth=" + WindowWidth.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowHeight=" + WindowHeight.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>Saves to <see cref="FilePath"/> (or the given path). Returns false on failure; never throws.</summary>
        public bool Save(string path = null)
        {
            try
            {
                if (path == null) path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, Serialize(), new UTF8Encoding(false));
                LastSaveError = null;
                return true;
            }
            catch (Exception ex)
            {
                LastSaveError = ex;
                Logger.Error("Could not save the settings file", ex);
                return false;
            }
        }
    }
}
