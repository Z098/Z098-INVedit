using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace INVedit.Tests
{
	/// <summary>Runs tests/copy-host-worlds.ps1 against a fake MultiMC tree in a temp folder (never real Minecraft folders).</summary>
	public class CopyHostWorldsTests : IDisposable
	{
		readonly string root = Path.Combine(Path.GetTempPath(), "copyhost " + Guid.NewGuid().ToString("N")); // space in path on purpose
		readonly string inst, dest, list, script;

		public CopyHostWorldsTests()
		{
			script = Path.Combine(FixtureScanner.RepoRoot() ?? "", "tests", "copy-host-worlds.ps1");
			inst = Path.Combine(root, "MultiMC", "instances");
			dest = Path.Combine(root, "kit folder");
			list = Path.Combine(dest, "Minecraft folder on Z098.txt");
			Directory.CreateDirectory(dest);
			W("1.7.10", ".minecraft", "World A", "level.dat", "l1"); // no metadata -> folder name; dotted saves, space in world name
			W("1.7.10", ".minecraft", "World A", "players/Steve.dat", "p1");
			W("1.7.10", ".minecraft", "World A", "region/r.0.0.mca", "region");
			W("1.7.10", ".minecraft", "World A", "session.lock", "lock");
			W("1.7.10", ".minecraft", "World A", "level.dat_old.tmp", "tmp");
			// folder named 1.12.21 is really Minecraft 1.12.2 (per mmc-pack.json); non-dotted layout, era-5 player files
			File.WriteAllText(Path.Combine(Dir("1.12.21"), "mmc-pack.json"),
				"{\"components\":[{\"uid\":\"org.lwjgl\",\"version\":\"2.9.4\"},{\"uid\":\"net.minecraft\",\"version\":\"1.12.2\",\"important\":true}],\"formatVersion\":1}");
			W("1.12.21", "minecraft", "New World", "level.dat", "l2");
			W("1.12.21", "minecraft", "New World", "players/data/u.dat", "p2");
			W("1.12.21", "minecraft", "New World", "playerdata/u2.dat", "p2b");
			W("1.12.21", "minecraft", "New World", "region/r.0.0.mca", "region2");
			W("1.12.21", "minecraft", "New World", "players/readme.txt", "no");
			// second instance that also is 1.12.2 (instance.cfg only): duplicate resolution
			File.WriteAllText(Path.Combine(Dir("Other Pack"), "instance.cfg"), "InstanceType=OneSix\nIntendedVersion=1.12.2\nname=x\n");
			W("Other Pack", ".minecraft", "Dup", "level.dat", "dup");
			W("1.20.4", ".minecraft", "One", "level.dat", "a"); // multi-world instance
			W("1.20.4", ".minecraft", "Two", "level.dat", "b");
			W("1.20.4", ".minecraft", "NotAWorld", "x.txt", "c");
			Directory.CreateDirectory(Path.Combine(inst, "1.21.4")); // no saves folder
		}

		string Dir(string instance) { string d = Path.Combine(inst, instance); Directory.CreateDirectory(d); return d; }

		void W(string instance, string mc, string world, string rel, string content)
		{
			string p = Path.Combine(inst, instance, mc, "saves", world, rel.Replace('/', '\\'));
			Directory.CreateDirectory(Path.GetDirectoryName(p));
			File.WriteAllText(p, content);
		}

		void SetList(params string[] lines)
		{
			File.WriteAllLines(list, new[] { "# comment", "" }.Concat(lines.Select((n, i) =>
			{
				string path, ov = "";
				int k = n.IndexOf(" = ");
				if (k > 0) { ov = n.Substring(k); n = n.Substring(0, k); }
				path = Path.Combine(inst, n);
				return (i == 0 ? "  \"" + path + "\"  " : path) + ov;
			})));
		}

		string RunPs(string psArgs, out int exit)
		{
			var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass " + psArgs)
			{ RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
			using (var p = System.Diagnostics.Process.Start(psi))
			{
				string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
				p.WaitForExit();
				exit = p.ExitCode;
				return o;
			}
		}

		string Run(string args, out int exit)
		{
			return RunPs("-File \"" + script + "\" -ListFile \"" + list + "\" -Destination \"" + dest + "\" " + args, out exit);
		}

		string Hash()
		{
			var sb = new StringBuilder();
			using (var sha = SHA256.Create())
				foreach (var f in Directory.GetFiles(inst, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
					sb.Append(f).Append(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(f))));
			return sb.ToString() + string.Join("|", Directory.GetDirectories(inst, "*", SearchOption.AllDirectories));
		}

		string Rel(string d) { return Path.Combine(dest, "worlds", d); }
		static bool Skip() { return FixtureScanner.RepoRoot() == null; }

		[Fact]
		public void FullCopy_LayoutNaming_ExcludesLocksAndTmp_SourceUntouched_Log()
		{
			if (Skip()) return;
			SetList("1.7.10", "1.12.21", "1.20.4");
			string before = Hash();
			int exit; string o = Run("", out exit);
			Assert.True(exit == 0, o);
			Assert.Equal("l1", File.ReadAllText(Path.Combine(Rel("1_7_10"), "level.dat")));
			Assert.True(File.Exists(Path.Combine(Rel("1_7_10"), "region", "r.0.0.mca")));
			Assert.True(File.Exists(Path.Combine(Rel("1_7_10"), "players", "Steve.dat")));
			Assert.False(File.Exists(Path.Combine(Rel("1_7_10"), "session.lock")));
			Assert.Empty(Directory.GetFiles(Rel("1_7_10"), "*.tmp", SearchOption.AllDirectories));
			Assert.True(File.Exists(Path.Combine(Rel("1_12_2"), "players", "data", "u.dat")));
			Assert.False(Directory.Exists(Rel("1_12_21")));
			Assert.True(File.Exists(Path.Combine(Rel("1_20_4_One"), "level.dat")));
			Assert.True(File.Exists(Path.Combine(Rel("1_20_4_Two"), "level.dat")));
			Assert.False(Directory.Exists(Rel("1_20_4")));
			Assert.False(Directory.Exists(Rel("1_20_4_NotAWorld")));
			Assert.Contains("2 worlds", o);
			Assert.Contains("real player name", o);
			Assert.Contains("instance 1.12.21 -> Minecraft 1.12.2 (from mmc-pack.json)", o);
			Assert.Equal(before, Hash());
			string log = File.ReadAllText(Path.Combine(dest, "copy-host-worlds.log"));
			Assert.Contains("1_7_10", log);
			Assert.DoesNotContain(root, log);
		}

		[Fact]
		public void VersionResolution_FallbackWarns_InstanceCfg_LineOverride_ParamOverride_Duplicates()
		{
			if (Skip()) return;
			SetList("1.7.10", "1.12.21", "Other Pack");
			int exit; string o = Run("-DryRun", out exit);
			Assert.True(exit == 0, o);
			Assert.Contains("instance 1.7.10 -> Minecraft 1.7.10 (from folder name)", o);
			Assert.Contains("WARNING: no mmc-pack.json/instance.cfg version or override for '1.7.10'", o);
			Assert.Contains("instance Other Pack -> Minecraft 1.12.2 (from instance.cfg)", o);
			Assert.Contains("naming this one 1_12_2_Other_Pack", o);

			// line override beats metadata
			SetList("1.7.10", "1.12.21 = 1.12.99");
			o = Run("", out exit);
			Assert.True(exit == 0, o);
			Assert.Contains("(from override)", o);
			Assert.True(File.Exists(Path.Combine(Rel("1_12_99"), "level.dat")));

			// -VersionOverride hashtable beats line override and metadata; keyed by folder name
			SetList("1.7.10", "1.12.21 = 1.12.99");
			string cmd = "-Command \"& '" + script + "' -ListFile '" + list + "' -Destination '" + dest +
				"' -VersionOverride @{'1.12.21'='7.7'; '1.7.10'='6.6'}; exit $LASTEXITCODE\"";
			o = RunPs(cmd, out exit);
			Assert.True(exit == 0, o);
			Assert.True(File.Exists(Path.Combine(Rel("7_7"), "level.dat")));
			Assert.True(File.Exists(Path.Combine(Rel("6_6"), "level.dat")));
		}

		[Fact]
		public void ListLines_ExactWorldFolder_SavesFolder_InstanceFolder_AndNameOverride()
		{
			if (Skip()) return;
			string before = Hash();
			string worldLine = Path.Combine(inst, "1.12.21", "minecraft", "saves", "New World");
			string savesLine = Path.Combine(inst, "1.20.4", ".minecraft", "saves");
			File.WriteAllLines(list, new[] {
				"# exact world folder (copied under its own folder name)", "\"" + worldLine + "\"",
				savesLine,
				Path.Combine(inst, "Other Pack"),
				Path.Combine(inst, "1.7.10", ".minecraft", "saves", "World A") + " = renamed_world" });
			int exit; string o = Run("", out exit);
			Assert.True(exit == 0, o);
			Assert.True(File.Exists(Path.Combine(Rel("New_World"), "players", "data", "u.dat")));   // world line, own name
			Assert.True(File.Exists(Path.Combine(Rel("One"), "level.dat")));                          // saves line: each world, own name
			Assert.True(File.Exists(Path.Combine(Rel("Two"), "level.dat")));
			Assert.False(Directory.Exists(Rel("NotAWorld")));
			Assert.Equal("dup", File.ReadAllText(Path.Combine(Rel("1_12_2"), "level.dat")));          // instance line fallback (instance.cfg)
			Assert.Equal("l1", File.ReadAllText(Path.Combine(Rel("renamed_world"), "level.dat")));    // ' = name' override
			Assert.Equal(before, Hash());
		}

		[Fact]
		public void SmallOnly_CopiesOnlyLevelAndPlayerFiles()
		{
			if (Skip()) return;
			SetList("1.7.10", "1.12.21");
			int exit; string o = Run("-SmallOnly", out exit);
			Assert.True(exit == 0, o);
			string wr = Path.Combine(dest, "worlds");
			var files = Directory.GetFiles(wr, "*", SearchOption.AllDirectories)
				.Select(f => f.Substring(wr.Length + 1)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
			Assert.Equal(new[] {
				@"1_12_2\level.dat", @"1_12_2\playerdata\u2.dat", @"1_12_2\players\data\u.dat",
				@"1_7_10\level.dat", @"1_7_10\players\Steve.dat" }, files);
		}

		[Fact]
		public void ExistingWorld_Skipped_UnlessRefresh_AndRefreshReplacesOnlyThatWorld()
		{
			if (Skip()) return;
			SetList("1.7.10", "1.12.21");
			int exit; string o = Run("", out exit);
			Assert.True(exit == 0, o);
			File.WriteAllText(Path.Combine(Rel("1_7_10"), "level.dat"), "edited");
			File.WriteAllText(Path.Combine(Rel("1_7_10"), "extra.txt"), "stale");
			File.WriteAllText(Path.Combine(Rel("1_12_2"), "level.dat"), "edited2");
			string before = Hash();
			o = Run("", out exit);
			Assert.True(exit == 0, o);
			Assert.Contains("world skipped (already exists): 1_7_10", o);
			Assert.Equal("edited", File.ReadAllText(Path.Combine(Rel("1_7_10"), "level.dat")));
			SetList("1.7.10");
			o = Run("-RefreshWorlds", out exit);
			Assert.True(exit == 0, o);
			Assert.Contains("world refreshed: 1_7_10", o);
			Assert.Equal("l1", File.ReadAllText(Path.Combine(Rel("1_7_10"), "level.dat")));
			Assert.False(File.Exists(Path.Combine(Rel("1_7_10"), "extra.txt")));
			Assert.Equal("edited2", File.ReadAllText(Path.Combine(Rel("1_12_2"), "level.dat")));
			Assert.Equal(before, Hash());
		}

		[Fact]
		public void DryRun_CopiesNothing_NoLog()
		{
			if (Skip()) return;
			SetList("1.7.10", "1.12.21");
			string before = Hash();
			int exit; string o = Run("-DryRun", out exit);
			Assert.True(exit == 0, o);
			Assert.Contains("DRY RUN: would copy", o);
			Assert.False(Directory.Exists(Path.Combine(dest, "worlds")));
			Assert.False(File.Exists(Path.Combine(dest, "copy-host-worlds.log")));
			Assert.Equal(before, Hash());
		}

		[Fact]
		public void MissingSavesAndMissingFolder_ReportedWithNonZeroExit_OthersStillCopied()
		{
			if (Skip()) return;
			SetList("1.21.4", "1.12.99x", "1.7.10");
			int exit; string o = Run("", out exit);
			Assert.Equal(3, exit);
			Assert.Contains("MISSING saves folder for 1.21.4", o);
			Assert.Contains("MISSING folder: 1.12.99x", o);
			Assert.True(File.Exists(Path.Combine(Rel("1_7_10"), "level.dat")));
		}

		[Fact]
		public void Refuses_DestinationInsideInstance_AndSourceOverlap_AndMissingList()
		{
			if (Skip()) return;
			SetList("1.7.10");
			string before = Hash();
			int exit;
			string o = RunPs("-File \"" + script + "\" -ListFile \"" + list + "\" -Destination \"" + Path.Combine(inst, "1.7.10", ".minecraft") + "\"", out exit);
			Assert.Equal(2, exit); Assert.Contains("REFUSED", o);
			o = RunPs("-File \"" + script + "\" -ListFile \"" + list + "\" -Destination \"" + Path.Combine(inst, "1.7.10") + "\"", out exit);
			Assert.Equal(2, exit); Assert.Contains("REFUSED", o);
			File.Delete(list);
			o = Run("", out exit);
			Assert.Equal(2, exit);
			Assert.Contains("list file not found", o);
			Assert.Equal(before, Hash());
		}

		public void Dispose()
		{
			try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
		}
	}
}
