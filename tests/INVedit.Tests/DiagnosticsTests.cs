using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace INVedit.Tests
{
	/// <summary>Serializes tests that touch static Logger state or the working directory.</summary>
	[CollectionDefinition("GlobalState", DisableParallelization = true)]
	public class GlobalStateCollection { }

	/// <summary>Redirects the logger to a temp directory and restores everything on dispose.</summary>
	public abstract class LoggerFixtureBase : IDisposable
	{
		protected readonly string Dir;
		readonly string oldDir;
		readonly string oldOverride;
		readonly string oldCwd;

		protected LoggerFixtureBase()
		{
			oldDir = Logger.LogDirectory;
			oldOverride = Logger.FileOverride;
			oldCwd = Directory.GetCurrentDirectory();
			Dir = Path.Combine(Path.GetTempPath(), "invedit-test-" + Guid.NewGuid().ToString("N"));
			Logger.FileOverride = null;
			Logger.LogDirectory = Dir;
		}

		public void Dispose()
		{
			Directory.SetCurrentDirectory(oldCwd);
			Logger.FileOverride = oldOverride;
			Logger.LogDirectory = oldDir;
			try { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); } catch { }
		}

		protected static string TempDir()
		{
			string d = Path.Combine(Path.GetTempPath(), "invedit-test-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(d);
			return d;
		}
	}

	[Collection("GlobalState")]
	public class LoggerTests : LoggerFixtureBase
	{
		[Fact]
		public void Write_CreatesDailyNamedFileWithMessage()
		{
			Logger.Info("hello-logger");
			string expected = Path.Combine(Dir, "invedit-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
			Assert.Equal(expected, Logger.CurrentLogPath);
			Assert.True(File.Exists(expected));
			string text = File.ReadAllText(expected);
			Assert.Contains("hello-logger", text);
			Assert.Contains("INFO", text);
		}

		[Fact]
		public void Error_LogsFullException()
		{
			try { throw new InvalidOperationException("boom-sentinel"); }
			catch (Exception ex) { Logger.Error("ctx", ex); }
			string text = File.ReadAllText(Logger.CurrentLogPath);
			Assert.Contains("ERROR", text);
			Assert.Contains("InvalidOperationException", text);
			Assert.Contains("boom-sentinel", text);
			Assert.Contains("Error_LogsFullException", text); // stack trace
		}

		[Fact]
		public void Write_AppendsRatherThanOverwrites()
		{
			Logger.Info("first-line");
			Logger.Info("second-line");
			string[] lines = Logger.ReadLastLines(10);
			Assert.Contains(lines, l => l.Contains("first-line"));
			Assert.Contains(lines, l => l.Contains("second-line"));
		}

		[Fact]
		public void Write_PrunesFilesOlderThanSevenDays()
		{
			Directory.CreateDirectory(Dir);
			string old = Path.Combine(Dir, "invedit-2000-01-01.log");
			string eightDays = Path.Combine(Dir, "invedit-old8.log");
			string recent = Path.Combine(Dir, "invedit-recent.log");
			string unrelated = Path.Combine(Dir, "other.txt");
			foreach (string f in new[] { old, eightDays, recent, unrelated }) File.WriteAllText(f, "x");
			File.SetLastWriteTime(old, DateTime.Now.AddDays(-400));
			File.SetLastWriteTime(eightDays, DateTime.Now.AddDays(-8));
			File.SetLastWriteTime(recent, DateTime.Now.AddDays(-6));
			File.SetLastWriteTime(unrelated, DateTime.Now.AddDays(-400));

			Logger.Info("trigger prune");

			Assert.False(File.Exists(old));
			Assert.False(File.Exists(eightDays));
			Assert.True(File.Exists(recent));
			Assert.True(File.Exists(unrelated)); // only invedit-*.log is touched
			Assert.True(File.Exists(Logger.CurrentLogPath));
		}

		[Fact]
		public void Write_InvalidDirectory_ReturnsFalseAndDoesNotThrow()
		{
			// A directory path nested under an existing FILE can never be created.
			string blocker = Path.Combine(TempDir(), "iamafile");
			File.WriteAllText(blocker, "x");
			Logger.LogDirectory = Path.Combine(blocker, "logs");

			bool ok = true;
			Exception thrown = Record.Exception(() =>
			{
				ok = Logger.Write("INFO", "x", null);
				Logger.Info("x");
				Logger.Warn("x");
				Logger.Error("x", new Exception("e"));
				Logger.ReadLastLines(5);
			});
			Assert.Null(thrown);
			Assert.False(ok);
		}

		[Fact]
		public void Write_IllegalPathCharacters_DoesNotThrow()
		{
			Logger.LogDirectory = "<>|?*\0:::";
			bool ok = true;
			Exception thrown = Record.Exception(() => ok = Logger.Write("INFO", "x", null));
			Assert.Null(thrown);
			Assert.False(ok);
		}

		[Fact]
		public void Write_NullMessage_DoesNotThrow()
		{
			Exception thrown = Record.Exception(() => Logger.Info(null));
			Assert.Null(thrown);
		}

		[Fact]
		public void FileOverride_SendsEverythingToThatFile()
		{
			string file = Path.Combine(TempDir(), "sub", "custom.log");
			Logger.FileOverride = file;
			Logger.Info("to-override");
			Assert.Equal(file, Logger.CurrentLogPath);
			Assert.Contains("to-override", File.ReadAllText(file));
			Assert.False(Directory.Exists(Dir) && Directory.GetFiles(Dir).Any());
		}

		[Fact]
		public void Write_ConcurrentWriters_LoseNoLines()
		{
			Parallel.For(0, 200, i => Logger.Info("concurrent-" + i));
			string[] lines = File.ReadAllLines(Logger.CurrentLogPath);
			for (int i = 0; i < 200; i++)
				Assert.Contains(lines, l => l.EndsWith("concurrent-" + i));
		}

		[Fact]
		public void ReadLastLines_ReturnsOnlyRequestedTailAndMasksUuids()
		{
			for (int i = 0; i < 20; i++) Logger.Info("line-" + i);
			Logger.Info("player 123e4567-e89b-12d3-a456-426614174000 joined");
			string[] last = Logger.ReadLastLines(5);
			Assert.Equal(5, last.Length);
			Assert.Contains("line-19", last[3]);
			Assert.DoesNotContain("123e4567", string.Join("\n", last));
			Assert.Contains("<uuid>", last[4]);
		}

		[Fact]
		public void ReadLastLines_NoLogFile_ReturnsEmpty()
		{
			Assert.Empty(Logger.ReadLastLines(10));
		}
	}

	[Collection("GlobalState")]
	public class DiagnosticsReportTests : LoggerFixtureBase
	{
		const string SentinelName = "SentinelPlayerXyzzy";
		const string SentinelUuid = "deadbeef-1234-4abc-8def-0123456789ab";

		[Fact]
		public void BuildReport_ContainsExpectedFields()
		{
			string cwd = TempDir();
			Directory.SetCurrentDirectory(cwd);
			File.WriteAllText(Path.Combine(cwd, "items.txt"), "");
			Directory.CreateDirectory(Path.Combine(cwd, "include"));
			Logger.Info("a-log-line");

			string r = Diagnostics.BuildReport();

			Assert.Contains("App version:", r);
			Assert.Contains(".NET runtime: " + Environment.Version, r);
			Assert.Contains("OS: ", r);
			Assert.Contains("Working directory: " + Logger.Scrub(Directory.GetCurrentDirectory()), r);
			Assert.Contains("items.txt found: True", r);
			Assert.Contains("include/ found: True", r);
			Assert.Contains("Log file: " + Logger.Scrub(Logger.CurrentLogPath), r);
			Assert.Contains("a-log-line", r);
		}

		[Fact]
		public void BuildReport_ReportsMissingDataFiles()
		{
			Directory.SetCurrentDirectory(TempDir());
			string r = Diagnostics.BuildReport();
			Assert.Contains("items.txt found: False", r);
			Assert.Contains("include/ found: False", r);
		}

		[Fact]
		public void BuildReport_IncludesOnlyLastFiftyLogLines()
		{
			for (int i = 0; i < 80; i++) Logger.Info("entry-" + i);
			string r = Diagnostics.BuildReport();
			Assert.Contains("entry-79", r);
			Assert.Contains("entry-30", r);
			Assert.DoesNotMatch(@"entry-29\r?\n", r);
		}

		[Fact]
		public void BuildReport_ContainsNoPlayerNameOrUuid()
		{
			// A world folder with a sentinel player name and UUID beside the exe/cwd.
			string cwd = TempDir();
			Directory.SetCurrentDirectory(cwd);
			string world = Path.Combine(cwd, "saves", SentinelName);
			Directory.CreateDirectory(Path.Combine(world, "playerdata"));
			File.WriteAllText(Path.Combine(world, "playerdata", SentinelUuid + ".dat"), SentinelName);
			// An error whose log line carries a player uuid (e.g. from a playerdata file name).
			Logger.Error("Failed to load playerdata/" + SentinelUuid + ".dat", new IOException("bad " + SentinelUuid));
			string profile = Environment.GetEnvironmentVariable("USERPROFILE");
			string worldPath = Path.Combine(profile ?? "C:\\Users\\SentinelUser", "AppData", "saves", "SentinelWorld", "players", SentinelName + ".dat");
			Logger.Error("Failed to open " + worldPath, new IOException("Could not read " + worldPath));

			string r = Diagnostics.BuildReport();

			Assert.DoesNotContain("SentinelWorld", r);
			if (!string.IsNullOrEmpty(profile)) Assert.DoesNotContain(profile + "\\AppData", r);
			Assert.Contains("%USERPROFILE%", r);
			Assert.DoesNotContain(SentinelUuid, r);
			Assert.DoesNotContain(SentinelUuid.Replace("-", ""), r);
			Assert.DoesNotContain(SentinelName, r);
			Assert.Contains("<uuid>", r);
		}
	}

	[Collection("GlobalState")]
	public class SelfTestTests : LoggerFixtureBase
	{
		[Fact]
		public void RunSelfTest_MissingItemsFile_Fails()
		{
			Directory.SetCurrentDirectory(TempDir()); // no items.txt here
			string log = Path.Combine(Dir, "selftest.log");
			Logger.FileOverride = log;

			bool ok = Diagnostics.RunSelfTest();

			Assert.False(ok);
			string text = File.ReadAllText(log);
			Assert.Contains("selftest FAILED: data files load", text);
			Assert.Contains("selftest FAILED", text);
			Assert.Contains("selftest ok: logger can write", text);
			Assert.Contains("selftest ok: NBT round trip", text);
		}

		[Fact]
		public void RunSelfTest_LogDirectoryUnwritable_Fails()
		{
			string blocker = Path.Combine(TempDir(), "iamafile");
			File.WriteAllText(blocker, "x");
			Logger.LogDirectory = Path.Combine(blocker, "logs");
			Directory.SetCurrentDirectory(TempDir());
			Assert.False(Diagnostics.RunSelfTest());
		}

		[Fact]
		public void RunSelfTest_GoodSetup_Passes()
		{
			// The app project copies items.txt and include/ beside the test assembly.
			string baseDir = AppDomain.CurrentDomain.BaseDirectory;
			Assert.True(File.Exists(Path.Combine(baseDir, "items.txt")), "items.txt missing from test output");
			Directory.SetCurrentDirectory(baseDir);
			string log = Path.Combine(Dir, "selftest-good.log");
			Logger.FileOverride = log;

			bool ok = Diagnostics.RunSelfTest();

			string text = File.ReadAllText(log);
			Assert.True(ok, text);
			Assert.Contains("selftest ok: logger can write", text);
			Assert.Contains("selftest ok: data files load", text);
			Assert.Contains("selftest ok: id map loads", text);
			Assert.Contains("selftest ok: format detection", text);
			Assert.Contains("selftest ok: NBT round trip", text);
			Assert.Contains("selftest PASSED", text);
			Assert.DoesNotContain("FAILED", text);
		}
	}

	public class CommandLineTests
	{
		[Fact]
		public void NoArgs_AllDefaults()
		{
			CommandLineArgs a = CommandLine.Parse(new string[0]);
			Assert.False(a.SelfTest);
			Assert.False(a.Update);
			Assert.False(a.Finish);
			Assert.False(a.Headless);
			Assert.Null(a.DiagnosticsPath);
			Assert.Null(a.LogPath);
			Assert.Null(a.Error);
			Assert.Empty(a.Files);
		}

		[Fact]
		public void NullArgs_AreTreatedAsEmpty()
		{
			CommandLineArgs a = CommandLine.Parse(null);
			Assert.Null(a.Error);
			Assert.False(a.Headless);
		}

		[Fact]
		public void SelfTest_IsHeadless()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--selftest" });
			Assert.True(a.SelfTest);
			Assert.True(a.Headless);
			Assert.Null(a.LogPath);
			Assert.Null(a.Error);
		}

		[Fact]
		public void SelfTest_WithLogPath()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--selftest", "--log", @"C:\x y\out.log" });
			Assert.True(a.SelfTest);
			Assert.Equal(@"C:\x y\out.log", a.LogPath);
			Assert.Null(a.Error);
			Assert.Empty(a.Files);
		}

		[Fact]
		public void LogBeforeSelfTest_Works()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--log", "a.log", "--selftest" });
			Assert.True(a.SelfTest);
			Assert.Equal("a.log", a.LogPath);
		}

		[Fact]
		public void Diagnostics_WithFile()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--diagnostics", "report.txt" });
			Assert.Equal("report.txt", a.DiagnosticsPath);
			Assert.True(a.Headless);
			Assert.False(a.SelfTest);
			Assert.Null(a.Error);
			Assert.Empty(a.Files);
		}

		[Fact]
		public void Diagnostics_MissingFileOperand_IsError()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--diagnostics" });
			Assert.NotNull(a.Error);
			Assert.Contains("--diagnostics", a.Error);
			Assert.Null(a.DiagnosticsPath);
		}

		[Fact]
		public void Log_MissingOperand_IsError()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--selftest", "--log" });
			Assert.NotNull(a.Error);
			Assert.Contains("--log", a.Error);
			Assert.Null(a.LogPath);
		}

		[Fact]
		public void UnknownFlag_IsError()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--bogus" });
			Assert.NotNull(a.Error);
			Assert.Contains("--bogus", a.Error);
			Assert.False(a.Headless);
		}

		[Fact]
		public void LegacyUpdate()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "-update" });
			Assert.True(a.Update);
			Assert.False(a.Finish);
			Assert.Null(a.Error);
		}

		[Fact]
		public void LegacyFinish()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "-finish" });
			Assert.True(a.Finish);
			Assert.False(a.Update);
			Assert.Null(a.Error);
		}

		[Fact]
		public void LegacyFlagInAnyPosition_AndFilesCollected()
		{
			// The old code only looked at args[0]; flags later in the list must work too.
			CommandLineArgs a = CommandLine.Parse(new[] { @"C:\w\level.dat", "-finish", "other.inv" });
			Assert.True(a.Finish);
			Assert.Equal(new[] { @"C:\w\level.dat", "other.inv" }, a.Files.ToArray());
			Assert.Null(a.Error);
		}

		[Fact]
		public void Flags_AreCaseInsensitive()
		{
			CommandLineArgs a = CommandLine.Parse(new[] { "--SelfTest", "-UPDATE" });
			Assert.True(a.SelfTest);
			Assert.True(a.Update);
		}
	}
}
