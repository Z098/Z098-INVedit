using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace INVedit
{
    /// <summary>Rolling daily file logger. Thread-safe and never throws.</summary>
    public static class Logger
    {
        const int KeepDays = 7;
        static readonly object sync = new object();
        static string directory;
        static string fileOverride;
        static bool pruned;

        /// <summary>Directory holding the daily log files. Defaults to %LOCALAPPDATA%\INVedit\logs. Overridable for tests.</summary>
        public static string LogDirectory
        {
            get
            {
                lock (sync)
                {
                    if (directory != null) return directory;
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
                    return Path.Combine(Path.Combine(root, "INVedit"), "logs");
                }
            }
            set { lock (sync) { directory = value; pruned = false; } }
        }

        /// <summary>When set, all logging goes to this single file instead of the daily files.</summary>
        public static string FileOverride
        {
            get { lock (sync) { return fileOverride; } }
            set { lock (sync) { fileOverride = value; } }
        }

        /// <summary>Path of the log file currently written to.</summary>
        public static string CurrentLogPath
        {
            get
            {
                try
                {
                    string o = FileOverride;
                    if (!string.IsNullOrEmpty(o)) return o;
                    return Path.Combine(LogDirectory, "invedit-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                }
                catch { return ""; }
            }
        }

        public static void Info(string message) { Write("INFO", message, null); }
        public static void Warn(string message) { Write("WARN", message, null); }
        public static void Error(string message, Exception ex = null) { Write("ERROR", message, ex); }

        /// <summary>Writes one entry. Returns true when it was written.</summary>
        public static bool Write(string level, string message, Exception ex)
        {
            try
            {
                lock (sync)
                {
                    string path = CurrentLogPath;
                    if (path == "") return false;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    if (!pruned && fileOverride == null) { pruned = true; Prune(); }
                    StringBuilder sb = new StringBuilder();
                    sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(' ')
                      .Append(level).Append(' ').Append(message);
                    if (ex != null) sb.AppendLine().Append(ex.ToString());
                    sb.AppendLine();
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                    return true;
                }
            }
            catch { return false; }
        }

        static void Prune()
        {
            try
            {
                DateTime cutoff = DateTime.Now.AddDays(-KeepDays);
                foreach (string f in Directory.GetFiles(directory ?? LogDirectory, "invedit-*.log"))
                {
                    try { if (File.GetLastWriteTime(f) < cutoff) File.Delete(f); }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>Returns the last <paramref name="count"/> lines of the current log, with UUIDs masked.</summary>
        public static string[] ReadLastLines(int count)
        {
            try
            {
                lock (sync)
                {
                    string path = CurrentLogPath;
                    if (path == "" || !File.Exists(path)) return new string[0];
                    string[] all;
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (StreamReader r = new StreamReader(fs, Encoding.UTF8))
                    {
                        List<string> lines = new List<string>();
                        string line;
                        while ((line = r.ReadLine()) != null) lines.Add(line);
                        all = lines.ToArray();
                    }
                    int start = Math.Max(0, all.Length - count);
                    string[] result = new string[all.Length - start];
                    for (int i = 0; i < result.Length; i++)
                        result[i] = Scrub(all[start + i]);
                    return result;
                }
            }
            catch { return new string[0]; }
        }

        static readonly Regex uuid = new Regex(
            @"[0-9a-fA-F]{8}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{12}", RegexOptions.Compiled);
        static readonly Regex playerFile = new Regex(
            @"[^\\/:*?""<>|\r\n]+\.(dat|inv|dat_old)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex saveWorld = new Regex(
            @"(saves[\\/])[^\\/]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        internal static string Scrub(string line)
        {
            line = uuid.Replace(line, "<uuid>");
            try
            {
                string profile = Environment.GetEnvironmentVariable("USERPROFILE");
                if (!string.IsNullOrEmpty(profile))
                    line = Regex.Replace(line, Regex.Escape(profile), "%USERPROFILE%", RegexOptions.IgnoreCase);
            }
            catch { }
            line = saveWorld.Replace(line, "$1<world>");
            line = playerFile.Replace(line, "<file>.$1");
            return line;
        }
    }
}
