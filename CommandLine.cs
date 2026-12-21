using System.Collections.Generic;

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
