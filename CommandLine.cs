using System.Collections.Generic;

namespace INVedit
{
    /// <summary>Result of parsing the command line. Parsing has no side effects.</summary>
    public sealed class CommandLineArgs
    {
        public readonly List<string> Files = new List<string>();
        public bool Update;
        public bool Finish;
        public bool SelfTest;
        public string DiagnosticsPath;
        public string LogPath;
        public string Error;
        /// <summary>True when a headless mode was requested (no window opens).</summary>
        public bool Headless { get { return SelfTest || DiagnosticsPath != null; } }
    }

    public static class CommandLine
    {
        public static CommandLineArgs Parse(string[] args)
        {
            CommandLineArgs r = new CommandLineArgs();
            if (args == null) return r;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.IsNullOrEmpty(a) || a[0] != '-') { if (!string.IsNullOrEmpty(a)) r.Files.Add(a); continue; }
                switch (a.ToLowerInvariant())
                {
                    case "-update": r.Update = true; break;
                    case "-finish": r.Finish = true; break;
                    case "--selftest": r.SelfTest = true; break;
                    case "--log":
                        if (i + 1 < args.Length) r.LogPath = args[++i];
                        else r.Error = "--log requires a path.";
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
