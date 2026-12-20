using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Minecraft.NBT;
using Xunit;
using Xunit.Abstractions;

namespace INVedit.Tests
{
	/// <summary>Finds user-specific data (real UUIDs, the Windows account name, user profile paths) in text.</summary>
	internal static class FixtureScanner
	{
		static readonly Regex Uuid = new Regex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);
		static readonly Regex ProfilePath = new Regex(@"[A-Za-z]:[\\/]+Users[\\/]+[^\\/\s""'<>|]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		public static List<string> Scan(string text, string userName, string profileDir)
		{
			var found = new List<string>();
			foreach (Match m in Uuid.Matches(text))
				if (m.Value.Replace("-", "").Trim('0').Length != 0) found.Add("UUID " + m.Value);
			foreach (Match m in ProfilePath.Matches(text))
			{
				string name = Regex.Replace(m.Value, @"^[A-Za-z]:[\\/]+Users[\\/]+", "", RegexOptions.IgnoreCase);
				// generic placeholders are allowed
				if (!string.Equals(name, "Public", StringComparison.OrdinalIgnoreCase) &&
					!string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase) &&
					!string.Equals(name, "User", StringComparison.OrdinalIgnoreCase))
					found.Add("user profile path " + m.Value);
			}
			if (!string.IsNullOrEmpty(userName) && userName.Length >= 3 &&
				text.IndexOf(userName, StringComparison.OrdinalIgnoreCase) >= 0)
				found.Add("current Windows user name");
			if (!string.IsNullOrEmpty(profileDir) &&
				text.IndexOf(profileDir, StringComparison.OrdinalIgnoreCase) >= 0)
				found.Add("current user profile path");
			return found;
		}

		/// <summary>Raw text of a file; gzip files (.dat/.inv/.nbt) are also scanned decompressed.</summary>
		public static IEnumerable<string> Texts(string path)
		{
			byte[] bytes = File.ReadAllBytes(path);
			yield return Encoding.UTF8.GetString(bytes);
			yield return Encoding.GetEncoding(28591).GetString(bytes); // Latin-1: keeps binary NBT strings intact
			if (bytes.Length > 2 && bytes[0] == 0x1f && bytes[1] == 0x8b)
			{
				byte[] raw = null;
				try
				{
					using (var gz = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
					using (var ms = new MemoryStream())
					{
						gz.CopyTo(ms);
						raw = ms.ToArray();
					}
				}
				catch (InvalidDataException) { }
				if (raw != null) yield return Encoding.GetEncoding(28591).GetString(raw);
			}
		}

		/// <summary>INVEDIT_TEST_WORLDS, else tests/fixtures-private in the repo; null when neither exists.</summary>
		public static string PrivateWorldsDir()
		{
			string dir = Environment.GetEnvironmentVariable("INVEDIT_TEST_WORLDS");
			string repoRoot = RepoRoot();
			if (string.IsNullOrEmpty(dir) && repoRoot != null) dir = Path.Combine(repoRoot, "tests", "fixtures-private");
			return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : null;
		}

		/// <summary>Folder-name prefix of throwaway script self-test output; never a real world.</summary>
		public const string SelfTestPrefix = "_selftest-";

		/// <summary>
		/// All *.dat files under a private worlds root, skipping any folder whose name starts
		/// with <see cref="SelfTestPrefix"/> (leftovers or in-flight output of script tests).
		/// </summary>
		/// <param name="root">The private worlds root folder.</param>
		/// <returns>Full paths of the real world .dat files.</returns>
		public static List<string> WorldDatFiles(string root)
		{
			var result = new List<string>();
			foreach (string file in Directory.GetFiles(root, "*.dat", SearchOption.AllDirectories))
			{
				string rel = file.Substring(root.Length).TrimStart((char)92, (char)47);
				bool skip = false;
				foreach (string part in rel.Split((char)92, (char)47))
					if (part.StartsWith(SelfTestPrefix, StringComparison.OrdinalIgnoreCase)) skip = true;
				if (!skip) result.Add(file);
			}
			return result;
		}

		public static string RepoRoot()
		{
			string dir = AppDomain.CurrentDomain.BaseDirectory;
			while (dir != null && !File.Exists(Path.Combine(dir, "INVedit.sln")))
				dir = Path.GetDirectoryName(dir);
			return dir; // null when run from a packaged test bundle (no repository above the output folder)
		}
	}

	public class FixtureScannerTests
	{
		[Fact]
		public void Scan_FlagsRealUuid_ButNotAllZeroUuid()
		{
			Assert.NotEmpty(FixtureScanner.Scan("a 069a79f4-44e9-4726-a5be-fca90e38aaf5 b", null, null));
			Assert.Empty(FixtureScanner.Scan("00000000-0000-0000-0000-000000000000", null, null));
		}

		[Fact]
		public void Scan_FlagsUserNameAndProfilePaths()
		{
			Assert.NotEmpty(FixtureScanner.Scan(@"C:\Users\SomeoneReal\AppData\x", null, null));
			Assert.NotEmpty(FixtureScanner.Scan("owner SomeoneReal", "SomeoneReal", null));
			Assert.NotEmpty(FixtureScanner.Scan(@"D:\profiles\me\saves", null, @"D:\profiles\me"));
			Assert.Empty(FixtureScanner.Scan(@"C:\Users\Public\x and plain text", null, null));
		}

		/// <summary>Regression: a _selftest-* folder in the private root must not be scanned.</summary>
		[Fact]
		public void WorldDatFiles_IgnoresSelfTestFolders()
		{
			string root = Path.Combine(Path.GetTempPath(), "fxpriv-" + Guid.NewGuid().ToString("N"));
			try
			{
				string bogus = Path.Combine(root, FixtureScanner.SelfTestPrefix + "x", "9_9_9");
				Directory.CreateDirectory(bogus);
				File.WriteAllText(Path.Combine(bogus, "level.dat"), "a");
				Directory.CreateDirectory(Path.Combine(root, "1_2_3"));
				string real = Path.Combine(root, "1_2_3", "level.dat");
				File.WriteAllText(real, "b");
				var found = FixtureScanner.WorldDatFiles(root);
				Assert.Single(found);
				Assert.Equal(real, found[0]);
			}
			finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
		}

		[Fact]
		public void Texts_IncludesDecompressedGzip()
		{
			string tmp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".dat");
			try
			{
				using (var fs = File.Create(tmp))
				using (var gz = new GZipStream(fs, CompressionMode.Compress))
				{
					byte[] b = Encoding.ASCII.GetBytes("069a79f4-44e9-4726-a5be-fca90e38aaf5");
					gz.Write(b, 0, b.Length);
				}
				bool hit = false;
				foreach (string t in FixtureScanner.Texts(tmp))
					if (FixtureScanner.Scan(t, null, null).Count > 0) hit = true;
				Assert.True(hit);
			}
			finally { File.Delete(tmp); }
		}
	}

	public class FixtureDataTests
	{
		readonly ITestOutputHelper output;
		public FixtureDataTests(ITestOutputHelper output) { this.output = output; }

		[Fact]
		public void CommittedFixtures_ContainNoUserSpecificData()
		{
			string repo = FixtureScanner.RepoRoot();
			if (repo == null)
			{
				output.WriteLine("NOTICE: no repository above the test output (packaged test bundle); the committed-fixture scan ran locally before the release.");
				return;
			}
			string root = Path.Combine(repo, "tests");
			string userName = Environment.UserName;
			string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			var problems = new List<string>();
			foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
			{
				string rel = file.Substring(root.Length + 1).Replace('\\', '/');
				if (rel.StartsWith("fixtures-private/") || rel.StartsWith("logs/") ||
					rel.Contains("/bin/") || rel.Contains("/obj/")) continue;
				string ext = Path.GetExtension(file).ToLowerInvariant();
				if (ext == ".cs" || ext == ".csproj") continue; // source, not fixtures
				foreach (string text in FixtureScanner.Texts(file))
					foreach (string hit in FixtureScanner.Scan(text, userName, profile))
						problems.Add(rel + ": " + hit);
			}
			Assert.True(problems.Count == 0, "User-specific data in committed fixtures:\n" + string.Join("\n", problems));
		}

		[Fact]
		public void PrivateWorlds_LoadAsNbt_WhenPresent()
		{
			string dir = FixtureScanner.PrivateWorldsDir();
			if (dir == null)
			{
				output.WriteLine("NOTICE: private fixtures not found (tests/fixtures-private/ or INVEDIT_TEST_WORLDS); real-world tests were skipped.");
				return;
			}
			int count = 0;
			var failed = new List<string>();
			foreach (string file in FixtureScanner.WorldDatFiles(dir))
			{
				string rel = file.Substring(dir.Length).TrimStart((char)92, (char)47);
				try { Assert.NotNull(NbtTag.Load(file)); count++; }
				catch (Exception ex) { failed.Add(rel + ": " + ex.GetType().Name + " " + ex.Message); }
			}
			output.WriteLine("Loaded " + count + " private fixture file(s).");
			Assert.True(failed.Count == 0, "Real world files the NBT reader could not load:\n" + string.Join("\n", failed));
		}
	}
}

namespace INVedit.Tests
{
	/// <summary>Runs tests/setup-fixtures.ps1 against fake worlds (destination is a throwaway ignored folder).</summary>
	public class SetupFixturesScriptTests
	{
		static string Run(string script, string args, out int exit)
		{
			var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
				"-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" " + args)
			{ RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
			using (var p = System.Diagnostics.Process.Start(psi))
			{
				string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
				p.WaitForExit();
				exit = p.ExitCode;
				return o;
			}
		}

		[Fact]
		public void CopiesOnlyLevelAndPlayerFiles_IsIdempotent_AndLeavesSourceAlone()
		{
			string repo = FixtureScanner.RepoRoot();
			if (repo == null) return; // packaged bundle: no repository
			string script = Path.Combine(repo, "tests", "setup-fixtures.ps1");
			string id = Guid.NewGuid().ToString("N");
			string src = Path.Combine(Path.GetTempPath(), "fxsrc-" + id);
			// Gitignored (script requires that) but outside the private worlds root: tests/logs/.
			string dest = Path.Combine(repo, "tests", "logs", FixtureScanner.SelfTestPrefix + id);
			try
			{
				string w = Path.Combine(src, "9_9_9");
				Directory.CreateDirectory(Path.Combine(w, "playerdata"));
				Directory.CreateDirectory(Path.Combine(w, "region"));
				File.WriteAllText(Path.Combine(w, "level.dat"), "a");
				File.WriteAllText(Path.Combine(w, "level.dat_old"), "b");
				File.WriteAllText(Path.Combine(w, "playerdata", "p.dat"), "c");
				File.WriteAllText(Path.Combine(w, "playerdata", "p.dat_old"), "d");
				File.WriteAllText(Path.Combine(w, "region", "r.mca"), "e");
				int exit;
				string o = Run(script, "-Source \"" + src + "\" -Destination \"" + dest + "\"", out exit);
				Assert.True(exit == 0, o);
				Assert.Contains("copied 2, unchanged 0", o);
				Assert.True(File.Exists(Path.Combine(dest, "9_9_9", "level.dat")));
				Assert.True(File.Exists(Path.Combine(dest, "9_9_9", "playerdata", "p.dat")));
				Assert.False(File.Exists(Path.Combine(dest, "9_9_9", "level.dat_old")));
				Assert.False(File.Exists(Path.Combine(dest, "9_9_9", "region", "r.mca")));
				o = Run(script, "-Source \"" + src + "\" -Destination \"" + dest + "\"", out exit);
				Assert.Contains("copied 0, unchanged 2", o);
				Assert.Equal(5, Directory.GetFiles(src, "*", SearchOption.AllDirectories).Length);
			}
			finally
			{
				if (Directory.Exists(src)) Directory.Delete(src, true);
				if (Directory.Exists(dest)) Directory.Delete(dest, true);
			}
		}

		[Fact]
		public void RefusesDestinationThatIsNotGitIgnored()
		{
			string repo = FixtureScanner.RepoRoot();
			if (repo == null) return;
			string src = Path.Combine(Path.GetTempPath(), "fxsrc-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(src);
			string dest = Path.Combine(repo, "tests", "human", "_nope-" + Guid.NewGuid().ToString("N"));
			try
			{
				int exit;
				string o = Run(Path.Combine(repo, "tests", "setup-fixtures.ps1"), "-Source \"" + src + "\" -Destination \"" + dest + "\"", out exit);
				Assert.NotEqual(0, exit);
				Assert.Contains("REFUSED", o);
			}
			finally
			{
				Directory.Delete(src, true);
				if (Directory.Exists(dest)) Directory.Delete(dest, true);
			}
		}
	}

	/// <summary>Runs tests/make-test-kit.ps1 -Unzipped against a tiny fake worlds source and temp output.</summary>
	public class MakeTestKitUnzippedTests
	{
		static string Run(string args, out int exit)
		{
			string repo = FixtureScanner.RepoRoot();
			var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
				"-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(repo, "tests", "make-test-kit.ps1") + "\" " + args)
			{ RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
			using (var p = System.Diagnostics.Process.Start(psi))
			{
				string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
				p.WaitForExit();
				exit = p.ExitCode;
				return o;
			}
		}

		[Fact]
		public void Unzipped_WritesLayout_KeepsExistingWorlds_RefreshOverwrites_RefusesRepoOutput()
		{
			string repo = FixtureScanner.RepoRoot();
			if (repo == null) return;
			if (!File.Exists(Path.Combine(repo, "bin", "Debug", "net481", "INVedit.exe"))) return; // needs a Debug build
			string id = Guid.NewGuid().ToString("N");
			string src = Path.Combine(Path.GetTempPath(), "kitsrc-" + id);
			string outDir = Path.Combine(Path.GetTempPath(), "kitout-" + id);
			string repoOut = Path.Combine(repo, "tests", "_kitnope-" + id);
			try
			{
				Directory.CreateDirectory(Path.Combine(src, "8_8_8"));
				Directory.CreateDirectory(Path.Combine(src, "9_9_9"));
				File.WriteAllText(Path.Combine(src, "8_8_8", "level.dat"), "src8");
				File.WriteAllText(Path.Combine(src, "9_9_9", "level.dat"), "src9");
				// old flat layout from a previous run: known app files removed, unknown files kept
					Directory.CreateDirectory(outDir);
					File.WriteAllText(Path.Combine(outDir, "INVedit.exe"), "old");
					File.WriteAllText(Path.Combine(outDir, "items.txt"), "old");
					Directory.CreateDirectory(Path.Combine(outDir, "include"));
					File.WriteAllText(Path.Combine(outDir, "mine.txt"), "keep");
					string args = "-WorldsSource \"" + src + "\" -Output \"" + outDir + "\" -Unzipped -SkipBuild";
				int exit;
				string o = Run(args, out exit);
				Assert.True(exit == 0, o);
				Assert.Contains("world created: 8_8_8", o);
					Assert.Contains("removed old flat-layout", o);
					Assert.False(Directory.Exists(Path.Combine(outDir, "include")));
					Assert.Equal("keep", File.ReadAllText(Path.Combine(outDir, "mine.txt")));
					Assert.Equal(new[] { "README-TESTKIT.txt", "TEST-GUIDE.txt", "copy-host-worlds.ps1", "mine.txt" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Select(Directory.GetFiles(outDir), f => Path.GetFileName(f)), x => x, StringComparer.Ordinal)));
					Assert.True(Directory.Exists(Path.Combine(outDir, "build")) && Directory.Exists(Path.Combine(outDir, "worlds")));
				Assert.True(File.Exists(Path.Combine(outDir, "build", "INVedit.exe")));
					Assert.False(File.Exists(Path.Combine(outDir, "INVedit.exe")));
				Assert.True(File.Exists(Path.Combine(outDir, "TEST-GUIDE.txt")));
				Assert.True(File.Exists(Path.Combine(outDir, "worlds", "9_9_9", "level.dat")));
				Assert.Empty(Directory.GetFiles(outDir, "*.pdb", SearchOption.AllDirectories));
				Assert.Empty(Directory.GetFiles(outDir, "*.zip"));
				string readme = File.ReadAllText(Path.Combine(outDir, "README-TESTKIT.txt"));
				Assert.Contains("No Visual Studio or .NET SDK is needed", readme);
				Assert.Contains("COPY of a world", readme);

				// user edits a world and the guide; rerun keeps the world, refreshes the guide
				string edited = Path.Combine(outDir, "worlds", "8_8_8", "level.dat");
				File.WriteAllText(edited, "edited");
				File.WriteAllText(Path.Combine(outDir, "TEST-GUIDE.txt"), "stale");
				o = Run(args, out exit);
				Assert.True(exit == 0, o);
				Assert.Contains("world skipped (already exists): 8_8_8", o);
				Assert.Equal("edited", File.ReadAllText(edited));
				Assert.NotEqual("stale", File.ReadAllText(Path.Combine(outDir, "TEST-GUIDE.txt")));

				o = Run(args + " -RefreshWorlds", out exit);
				Assert.True(exit == 0, o);
				Assert.Contains("world refreshed: 8_8_8", o);
				Assert.Equal("src8", File.ReadAllText(edited));
				Assert.Equal("src8", File.ReadAllText(Path.Combine(src, "8_8_8", "level.dat")));

				o = Run("-WorldsSource \"" + src + "\" -Output \"" + repoOut + "\" -Unzipped -SkipBuild", out exit);
				Assert.NotEqual(0, exit);
				Assert.Contains("REFUSED", o);
			}
			finally
			{
				foreach (var d in new[] { src, outDir, repoOut }) if (Directory.Exists(d)) Directory.Delete(d, true);
			}
		}
	}
}
