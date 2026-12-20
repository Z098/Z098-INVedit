using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

using Minecraft.NBT;

namespace INVedit
{
    /// <summary>Diagnostics report, self test and the friendly error dialog.</summary>
    public static class Diagnostics
    {
        /// <summary>Builds the report. Contains no player names, UUIDs or world contents.</summary>
        public static string BuildReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("INVedit diagnostics report");
            sb.AppendLine("App version: " + VersionInfo.InformationalVersion);
            sb.AppendLine(".NET runtime: " + Environment.Version);
            sb.AppendLine("OS: " + Environment.OSVersion + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)"));
            sb.AppendLine("Working directory: " + Logger.Scrub(Directory.GetCurrentDirectory()));
            sb.AppendLine("items.txt found: " + File.Exists("items.txt"));
            sb.AppendLine("include/ found: " + Directory.Exists("include"));
            sb.AppendLine("Log file: " + Logger.Scrub(Logger.CurrentLogPath));
            sb.AppendLine("Last log lines:");
            foreach (string line in Logger.ReadLastLines(50)) sb.AppendLine("  " + line);
            return sb.ToString();
        }

        /// <summary>Runs headless checks. Returns true when all pass; results go to the log.</summary>
        public static bool RunSelfTest()
        {
            bool ok = true;
            Logger.Info("selftest version " + VersionInfo.InformationalVersion);
            ok &= Check("logger can write", () =>
            {
                if (!Logger.Write("INFO", "selftest start", null)) throw new IOException("Cannot write " + Logger.CurrentLogPath);
            });
            ok &= Check("data files load", () =>
            {
                Data.Headless = true;
                try { Data.Init("items.txt"); } finally { Data.Headless = false; }
            });
            ok &= Check("NBT round trip", () =>
            {
                NbtTag t = NbtTag.CreateCompound(new string[] { "n", "s" }, new object[] { 42, "hello" });
                string name;
                NbtTag back = NbtTag.Deserialize(t.Serialize("root"), out name);
                if (name != "root" || (int)back["n"] != 42 || (string)back["s"] != "hello")
                    throw new InvalidDataException("Round trip mismatch.");
            });
            Logger.Info("selftest " + (ok ? "PASSED" : "FAILED"));
            return ok;
        }

        static bool Check(string name, Action action)
        {
            try { action(); Logger.Info("selftest ok: " + name); return true; }
            catch (Exception ex) { Logger.Error("selftest FAILED: " + name, ex); return false; }
        }

        /// <summary>Tests set this to capture errors instead of showing a modal dialog.
        /// It is null in the real app.</summary>
        public static Action<string, Exception> ErrorDialogOverride;

        /// <summary>Logs the exception and shows a friendly dialog that includes the log file path.</summary>
        public static void ShowError(string context, Exception ex)
        {
            Logger.Error(context, ex);
            if (ErrorDialogOverride != null) { ErrorDialogOverride(context, ex); return; }
            try
            {
                MessageBox.Show(context + "\n\n" + (ex == null ? "" : ex.Message + "\n\n") +
                                "Details were saved to the log file:\n" + Logger.CurrentLogPath,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
