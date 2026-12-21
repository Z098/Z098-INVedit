using System;
using System.Diagnostics;
using System.IO;
using INVedit.Formats;
using INVedit.Saves;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>The --inspect report: what it shows, what it withholds and its exit codes.
    /// </summary>
    [Collection("GlobalState")]
    public class InspectorTests : LoggerFixtureBase
    {
        /// <summary>A text that must never appear in a report.</summary>
        const string Secret = "SentinelSecretXyzzy";

        /// <summary>Saves a tree and returns its path, inside a folder named by the secret.
        /// </summary>
        static string Save(string name, NbtTag root)
        {
            string folder = Path.Combine(TempDir(), Secret);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name);
            new NbtDocument(root, Secret).Save(path);
            return path;
        }

        /// <summary>A 1.8 player file with user data in every kind of place.</summary>
        static NbtTag PlayerWithSecrets()
        {
            NbtTag tag = NbtTag.CreateCompound(
                "display", NbtTag.CreateCompound("Name", Secret),
                "SkullOwner", Secret,
                Secret, 1);
            NbtTag named = NbtTag.CreateCompound("id", "minecraft:skull", "Count", (byte)3,
                "Slot", (byte)7, "Damage", (short)3, "tag", tag);
            NbtTag custom = NbtTag.CreateCompound("id", Secret + ":thing", "Count", Secret,
                "Slot", (byte)8, "Damage", (short)0, Secret + "Key", 1);
            return NbtTag.CreateCompound(
                "XpSeed", 987654321,
                "SpawnX", 13371337,
                "CustomName", Secret,
                "UUID", "deadbeef-1234-4abc-8def-0123456789ab",
                "Inventory", NbtSamples.ItemList(named, custom));
        }

        [Fact]
        public void Report_ShowsSignalsAndSlots()
        {
            string report;
            int code = Inspector.Inspect(Save("p.dat", PlayerWithSecrets()), out report);

            Assert.Equal(Inspector.Editable, code);
            Assert.Contains("File kind: PlayerDat", report);
            Assert.Contains("era B", report);
            Assert.Contains("DataVersion: none", report);
            Assert.Contains("XpSeed key: True", report);
            Assert.Contains("Inventory: 2 entries", report);
            Assert.Contains("Slot=7 id=minecraft:skull (String) Count=3 Damage=3", report);
            Assert.Contains("tag=[display,SkullOwner,<other>]", report);
            Assert.Contains("id=<custom> (String) Count=not a number", report);
        }

        [Fact]
        public void Report_HoldsNoUserData()
        {
            string report;
            Inspector.Inspect(Save(Secret + ".dat", PlayerWithSecrets()), out report);

            Assert.DoesNotContain(Secret, report);
            Assert.DoesNotContain("deadbeef", report);
            Assert.DoesNotContain("987654321", report);
            Assert.DoesNotContain("13371337", report);
            Assert.DoesNotContain(Path.GetTempPath(), report);
        }

        [Fact]
        public void RefusedFile_ExitsTwoAndStillListsItems()
        {
            NbtTag root = NbtSamples.Player(FormatEra.C);
            string report;
            int code = Inspector.Inspect(Save("p.dat", root), out report);

            Assert.Equal(Inspector.NotEditable, code);
            Assert.Contains("Open result: Refused", report);
            Assert.Contains("id=minecraft:diamond_sword", report);
        }

        [Fact]
        public void UnreadableFile_ExitsOneWithoutThePath()
        {
            string missing = Path.Combine(TempDir(), Secret + ".dat");
            string report;
            int code = Inspector.Inspect(missing, out report);

            Assert.Equal(Inspector.Unreadable, code);
            Assert.Contains("Could not read the file: ", report);
            Assert.DoesNotContain(Secret, report);
        }

        [Fact]
        public void Inspect_LeavesTheFileUnchanged()
        {
            string path = Save("p.dat", PlayerWithSecrets());
            byte[] before = File.ReadAllBytes(path);
            DateTime time = File.GetLastWriteTimeUtc(path);

            string report;
            Inspector.Inspect(path, out report);

            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Equal(time, File.GetLastWriteTimeUtc(path));
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)));
        }

        [Fact]
        public void Exe_RelativePath_WritesReportToTheLogAndSetsExitCode()
        {
            string path = Save("p.dat", PlayerWithSecrets());
            string log = Path.Combine(TempDir(), "inspect.log");
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "INVedit.exe");
            var start = new ProcessStartInfo(exe, "--inspect p.dat --log \"" + log + "\"")
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path),
                RedirectStandardOutput = true
            };

            using (Process process = Process.Start(start))
            {
                string output = process.StandardOutput.ReadToEnd();
                Assert.True(process.WaitForExit(60000));
                Assert.Equal(Inspector.Editable, process.ExitCode);
                Assert.Contains("INVedit inspect report", output);
            }
            string text = File.ReadAllText(log);
            Assert.Contains("Slot=7 id=minecraft:skull", text);
            Assert.DoesNotContain(Secret, text);
        }

        [Theory]
        [InlineData("p.dat")]
        [InlineData("P.DAT")]
        [InlineData(".\\p.dat")]
        public void Exe_LogNamingTheInspectedFile_IsRefusedAndLeavesIt(string log)
        {
            string path = Save("p.dat", PlayerWithSecrets());
            byte[] before = File.ReadAllBytes(path);
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "INVedit.exe");
            var start = new ProcessStartInfo(exe, "--inspect p.dat --log \"" + log + "\"")
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path),
                RedirectStandardError = true
            };

            using (Process process = Process.Start(start))
            {
                string error = process.StandardError.ReadToEnd();
                Assert.True(process.WaitForExit(60000));
                Assert.Equal(Inspector.Unreadable, process.ExitCode);
                Assert.Contains("--log must not name", error);
            }
            Assert.Equal(before, File.ReadAllBytes(path));
        }

        [Fact]
        public void LogIsInspected_ComparesBothFolders()
        {
            const string file = @"C:\caller\p.dat";
            Assert.True(CommandLine.LogIsInspected(file, file, @"C:\x", @"C:\app"));
            Assert.True(CommandLine.LogIsInspected(file, "p.dat", @"C:\caller", @"C:\app"));
            Assert.True(CommandLine.LogIsInspected(
                @"C:\app\p.dat", "p.dat", @"C:\caller", @"C:\app"));
            Assert.False(CommandLine.LogIsInspected(file, "q.log", @"C:\caller", @"C:\app"));
            Assert.False(CommandLine.LogIsInspected(null, "p.dat", @"C:\caller", @"C:\app"));
            Assert.False(CommandLine.LogIsInspected(file, null, @"C:\caller", @"C:\app"));
        }

        [Fact]
        public void Open_LogsTheEraAndARefusal()
        {
            WorldFile.Open(Save("p.dat", NbtSamples.Player(FormatEra.B)));
            WorldFile.Open(Save("q.dat", NbtSamples.Player(FormatEra.C)));

            string log = File.ReadAllText(Logger.CurrentLogPath);
            Assert.Contains("era B", log);
            Assert.Contains("Refused to open a file: ", log);
        }

        [Fact]
        public void BuildReport_ListsTheOpenTabs()
        {
            string report = Diagnostics.BuildReport(new[] { "era A (1.7)", "era B (1.8)" });

            Assert.Contains("Open tabs: 2", report);
            Assert.Contains("Tab 1: era A (1.7)", report);
            Assert.Contains("Tab 2: era B (1.8)", report);
        }

        [Fact]
        public void InspectArgument_IsHeadlessAndNeedsAPath()
        {
            CommandLineArgs given = CommandLine.Parse(new[] { "--inspect", "a.dat" });
            Assert.Equal("a.dat", given.InspectPath);
            Assert.True(given.Headless);
            Assert.Empty(given.Files);

            CommandLineArgs missing = CommandLine.Parse(new[] { "--inspect" });
            Assert.Contains("--inspect", missing.Error);
        }
    }
}
