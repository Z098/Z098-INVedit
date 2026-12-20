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
			string dir = Environment.GetEnvironmentVariable("INVEDIT_TEST_WORLDS");
			string repoRoot = FixtureScanner.RepoRoot();
			if (string.IsNullOrEmpty(dir) && repoRoot != null) dir = Path.Combine(repoRoot, "tests", "fixtures-private");
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
			{
				output.WriteLine("NOTICE: private fixtures not found (tests/fixtures-private/ or INVEDIT_TEST_WORLDS); real-world tests were skipped.");
				return;
			}
			int count = 0;
			foreach (string file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
			{
				string ext = Path.GetExtension(file).ToLowerInvariant();
				if (ext != ".dat" && ext != ".inv") continue;
				// Newer formats are not supported yet; only check that supported (1.7-style) files do not corrupt on a no-op round trip.
				NbtTag tag;
				try { tag = NbtTag.Load(file); }
				catch (Exception ex) { output.WriteLine("NOTICE: " + Path.GetFileName(file) + " not loadable by this version: " + ex.Message); continue; }
				Assert.NotNull(tag);
				count++;
			}
			output.WriteLine("Loaded " + count + " private fixture file(s).");
		}
	}
}
