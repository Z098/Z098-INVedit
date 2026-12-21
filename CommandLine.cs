using System;
using System.Collections.Generic;
using System.IO;

namespace INVedit
{
    /// <summary>Result of parsing the command line. Parsing has no side effects.</summary>
    public sealed class CommandLineArgs
    {
        /// <summary>Arguments that are not options: files to open.</summary>
        public readonly List<string> Files = new List<string>();
        /// <summary>The old self-update's -update.</summary>
        public bool Update;
        /// <summary>The old self-update's -finish.</summary>
        public bool Finish;
        /// <summary>--selftest was given.</summary>
        public bool SelfTest;
        /// <summary>The file named by --diagnostics, or null.</summary>
        public string DiagnosticsPath;
        /// <summary>The file named by --log, or null.</summary>
        public string LogPath;
        /// <summary>What is wrong with the command line, or null.</summary>
        public string Error;
        /// <summary>The file named by --inspect, or null.</summary>
        public string InspectPath;

        /// <summary>True when a headless mode was requested (no window opens).</summary>
        public bool Headless
        {
            get { return SelfTest || DiagnosticsPath != null || InspectPath != null; }
        }
    }

    /// <summary>Reads the command line.</summary>
    public static class CommandLine
    {
        /// <summary>
        /// Whether --log names the file that --inspect reads. Logging there would append to
        /// that file, so such a command line is refused. A relative log path is checked both
        /// from the caller's folder, as the user means it, and from the app's folder, where the
        /// logger would write it.
        /// </summary>
        /// <param name="inspectFullPath">The inspected file's full path, or null.</param>
        /// <param name="logPath">The --log argument, or null.</param>
        /// <param name="callerFolder">The folder the program was started from.</param>
        /// <param name="appFolder">The folder of the program.</param>
        /// <returns>True when both name the same file; false also for an unusable path.
        /// </returns>
        public static bool LogIsInspected(string inspectFullPath, string logPath,
            string callerFolder, string appFolder)
        {
            if (inspectFullPath == null || string.IsNullOrEmpty(logPath)) return false;
            try
            {
                foreach (string folder in new[] { callerFolder, appFolder })
                    if (string.Equals(Path.GetFullPath(Path.Combine(folder, logPath)),
                            inspectFullPath, StringComparison.OrdinalIgnoreCase))
                        return true;
            }
            // No such path can be the inspected file.
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (PathTooLongException) { }
            return false;
        }

        /// <summary>Parses the arguments; null counts as none.</summary>
        public static CommandLineArgs Parse(string[] args)
        {
            CommandLineArgs r = new CommandLineArgs();
            if (args == null) return r;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.IsNullOrEmpty(a) || a[0] != '-')
                {
                    if (!string.IsNullOrEmpty(a)) r.Files.Add(a);
                    continue;
                }
                switch (a.ToLowerInvariant())
                {
                    case "-update": r.Update = true; break;
                    case "-finish": r.Finish = true; break;
                    case "--selftest": r.SelfTest = true; break;
                    case "--log":
                        if (i + 1 < args.Length) r.LogPath = args[++i];
                        else r.Error = "--log requires a path.";
                        break;
                    case "--inspect":
                        if (i + 1 < args.Length) r.InspectPath = args[++i];
                        else r.Error = "--inspect requires a file path.";
                        break;
                    case "--diagnostics":
                        if (i + 1 < args.Length) r.DiagnosticsPath = args[++i];
                        else r.Error = "--diagnostics requires a file path.";
                        break;
                    default:
                        r.Error = "Unknown option '" + a + "'.";
                        break;
                }
            }
            return r;
        }
    }
}
