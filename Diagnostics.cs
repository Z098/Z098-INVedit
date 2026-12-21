using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>Diagnostics report, self test and the friendly error dialog.</summary>
    public static class Diagnostics
    {
        /// <summary>Builds the report. Contains no player names, UUIDs or world contents.</summary>
        /// <param name="openTabs">The format of each open tab, without file names; null
        /// without a window.</param>
        public static string BuildReport(IEnumerable<string> openTabs = null)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("INVedit diagnostics report");
            sb.AppendLine("App version: " + VersionInfo.InformationalVersion);
            sb.AppendLine(".NET runtime: " + Environment.Version);
            sb.AppendLine("OS: " + Environment.OSVersion
                + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)"));
            sb.AppendLine("Working directory: " + Logger.Scrub(Directory.GetCurrentDirectory()));
            sb.AppendLine("items.txt found: " + File.Exists("items.txt"));
            sb.AppendLine("include/ found: " + Directory.Exists("include"));
            string[] tabs = openTabs == null ? new string[0] : openTabs.ToArray();
            sb.AppendLine("Open tabs: " + tabs.Length);
            for (int i = 0; i < tabs.Length; i++)
                sb.AppendLine("  Tab " + (i + 1) + ": " + tabs[i]);
            sb.AppendLine("Log file: " + Logger.Scrub(Logger.CurrentLogPath));
            sb.AppendLine("Last log lines:");
            foreach (string line in Logger.ReadLastLines(50)) sb.AppendLine("  " + line);
            return sb.ToString();
        }

        /// <summary>Runs headless checks. Returns true when all pass; results go to the log.
        /// </summary>
        public static bool RunSelfTest()
        {
            bool ok = true;
            Logger.Info("selftest version " + VersionInfo.InformationalVersion);
            ok &= Check("logger can write", () =>
            {
                if (!Logger.Write("INFO", "selftest start", null))
                    throw new IOException("Cannot write " + Logger.CurrentLogPath);
            });
            ok &= Check("data files load", () =>
            {
                Data.Headless = true;
                try { Data.Init("items.txt"); } finally { Data.Headless = false; }
            });
            ok &= Check("id map loads", CheckIdMap);
            ok &= Check("format detection", CheckDetector);
            ok &= Check("NBT round trip", () =>
            {
                NbtTag t = NbtTag.CreateCompound(
                    new string[] { "n", "s" }, new object[] { 42, "hello" });
                string name;
                NbtTag back = NbtTag.Deserialize(t.Serialize("root"), out name);
                if (name != "root" || (int)back["n"] != 42 || (string)back["s"] != "hello")
                    throw new InvalidDataException("Round trip mismatch.");
            });
            Logger.Info("selftest " + (ok ? "PASSED" : "FAILED"));
            return ok;
        }

        /// <summary>The map that translates 1.7 ids must hold a known entry both ways.
        /// </summary>
        static void CheckIdMap()
        {
            string name, id;
            if (!Data.legacyIds.TryGetName("276", out name) || name != "minecraft:diamond_sword"
                    || !Data.legacyIds.TryGetId(name, out id) || id != "276")
                throw new InvalidDataException("The id map is missing or wrong.");
        }

        /// <summary>Runs the format detector on built-in player samples.</summary>
        static void CheckDetector()
        {
            const string sword = "minecraft:diamond_sword";
            Expect(FormatEra.A, true, Sample("id", (short)276, "Count", (byte)1));
            Expect(FormatEra.B, true,
                Sample("id", sword, "Count", (byte)1, "Damage", (short)0));
            Expect(FormatEra.Unknown, false, Sample("id", sword, "count", 1));
            NbtTag newer = Sample("id", sword, "Count", (byte)1);
            newer["DataVersion"] = NbtTag.Create(3465);
            Expect(FormatEra.C, false, newer);
        }

        /// <summary>A player whose inventory holds one item of the given keys and values.
        /// </summary>
        static NbtTag Sample(params object[] item)
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
            list.Add(NbtTag.CreateCompound(item));
            return NbtTag.CreateCompound("Inventory", list);
        }

        /// <summary>Fails when a sample is not detected as expected.</summary>
        static void Expect(FormatEra era, bool editable, NbtTag player)
        {
            EraResult result = EraDetector.Detect(new NbtDocument(player),
                NbtFileKind.PlayerDat);
            if (result.Era != era || result.IsEditable != editable)
                throw new InvalidDataException("Expected era " + era + ", detected "
                    + result.Era + " (" + result.Status + ").");
        }

        /// <summary>Runs one self-test step and logs how it went.</summary>
        static bool Check(string name, Action action)
        {
            try { action(); Logger.Info("selftest ok: " + name); return true; }
            catch (Exception ex) { Logger.Error("selftest FAILED: " + name, ex); return false; }
        }

        /// <summary>Tests set this to capture errors instead of showing a modal dialog.
        /// It is null in the real app.</summary>
        public static Action<string, Exception> ErrorDialogOverride;

        /// <summary>Logs the exception and shows a friendly dialog that includes the log file
        /// path.</summary>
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
