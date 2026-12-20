using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using Xunit;

namespace INVedit.Tests
{
	[Collection("GlobalState")]
	public class BackupLogicTests : LoggerFixtureBase
	{
		static readonly DateTime T0 = new DateTime(2026, 12, 20, 10, 30, 5);

		string MakeWorld(string content = "original")
		{
			string dir = Path.Combine(TempDir(), "World");
			Directory.CreateDirectory(dir);
			string file = Path.Combine(dir, "level.dat");
			File.WriteAllText(file, content);
			return file;
		}

		static string[] Backups(string file)
		{
			return Directory.GetFiles(Path.GetDirectoryName(file), Path.GetFileName(file) + ".*.backup")
				.Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
		}

		[Fact]
		public void Create_MakesTimestampedCopy_SourceUntouched()
		{
			string file = MakeWorld("abc");
			string b = BackupLogic.Create(file, T0);
			Assert.Equal("level.dat.20261220-103005.backup", Path.GetFileName(b));
			Assert.Equal("abc", File.ReadAllText(b));
			Assert.Equal("abc", File.ReadAllText(file));
		}

		[Fact]
		public void Create_KeepsOlderBackups_EvenWithDifferentContent()
		{
			string file = MakeWorld("v1");
			string b1 = BackupLogic.Create(file, T0);
			File.WriteAllText(file, "v2");
			string b2 = BackupLogic.Create(file, T0.AddMinutes(1));
			Assert.NotEqual(b1, b2);
			Assert.Equal("v1", File.ReadAllText(b1));
			Assert.Equal("v2", File.ReadAllText(b2));
		}

		[Fact]
		public void Create_ReadOnlyOldBackup_IsKeptAndNewOneIsMade()
		{
			string file = MakeWorld("v1");
			string old = BackupLogic.Create(file, T0);
			File.SetAttributes(old, FileAttributes.ReadOnly);
			try
			{
				File.WriteAllText(file, "v2");
				string b2 = BackupLogic.Create(file, T0.AddSeconds(10));
				Assert.Equal("v1", File.ReadAllText(old));
				Assert.Equal("v2", File.ReadAllText(b2));
			}
			finally { File.SetAttributes(old, FileAttributes.Normal); }
		}

		[Fact]
		public void Create_TwoSavesInTheSameSecond_GetDistinctNames()
		{
			string file = MakeWorld("v1");
			string b1 = BackupLogic.Create(file, T0);
			File.WriteAllText(file, "v2");
			string b2 = BackupLogic.Create(file, T0);
			File.WriteAllText(file, "v3");
			string b3 = BackupLogic.Create(file, T0);
			Assert.Equal(3, new[] { b1, b2, b3 }.Distinct().Count());
			Assert.EndsWith("-2.backup", b2);
			Assert.EndsWith("-3.backup", b3);
			Assert.Equal("v1", File.ReadAllText(b1));
			Assert.Equal("v2", File.ReadAllText(b2));
			Assert.Equal("v3", File.ReadAllText(b3));
		}

		[Fact]
		public void Prune_KeepsOnlyNewestTen()
		{
			string file = MakeWorld("x");
			for (int i = 0; i < 13; i++) BackupLogic.Create(file, T0.AddSeconds(i));
			string[] left = Backups(file);
			Assert.Equal(10, left.Length);
			Assert.DoesNotContain("level.dat.20261220-103005.backup", left);   // the 3 oldest are gone
			Assert.DoesNotContain("level.dat.20261220-103007.backup", left);
			Assert.Contains("level.dat.20261220-103008.backup", left);
			Assert.Contains("level.dat.20261220-103017.backup", left);
		}

		[Fact]
		public void Prune_SortsCounterSuffixNumerically_AndNeverTouchesOtherFiles()
		{
			string file = MakeWorld("x");
			string dir = Path.GetDirectoryName(file);
			string other = Path.Combine(dir, "other.dat.20200101-000000.backup");
			string legacy = Path.Combine(dir, "level.dat.backup");
			string note = Path.Combine(dir, "level.dat.20200101-000000.backup.txt");
			File.WriteAllText(other, "o"); File.WriteAllText(legacy, "l"); File.WriteAllText(note, "n");
			// 12 saves in one second: the plain name and -2 to -12
			for (int i = 0; i < 12; i++) BackupLogic.Create(file, T0);
			string[] left = Backups(file).Where(n => n != "level.dat.backup").ToArray();
			Assert.Equal(10, left.Length);
			Assert.Contains("level.dat.20261220-103005-12.backup", left);
			Assert.Contains("level.dat.20261220-103005-3.backup", left);
			Assert.DoesNotContain("level.dat.20261220-103005.backup", left);
			Assert.DoesNotContain("level.dat.20261220-103005-2.backup", left);
			Assert.True(File.Exists(other));
			Assert.True(File.Exists(legacy));
			Assert.True(File.Exists(note));
		}

		[Fact]
		public void Prune_FailureIsOnlyLogged_AndCreateStillSucceeds()
		{
			string file = MakeWorld("x");
			string dir = Path.GetDirectoryName(file);
			string oldest = Path.Combine(dir, "level.dat.20200101-000000.backup");
			File.WriteAllText(oldest, "old");
			File.SetAttributes(oldest, FileAttributes.ReadOnly);   // cannot be deleted
			try
			{
				string b = null;
				Exception ex = Record.Exception(() => b = BackupLogic.Create(file, T0, 1));
				Assert.Null(ex);
				Assert.True(File.Exists(b));
				Assert.True(File.Exists(oldest));   // survived because deleting it failed
				Assert.Contains("Could not delete old backup", File.ReadAllText(Logger.CurrentLogPath));
			}
			finally { File.SetAttributes(oldest, FileAttributes.Normal); }
		}

		[Fact]
		public void Create_LockedSource_Throws_NoBackupLeft_SourceUntouched()
		{
			string file = MakeWorld("locked");
			using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			{
				Assert.ThrowsAny<IOException>(() => BackupLogic.Create(file, T0));
			}
			Assert.Empty(Backups(file));
			Assert.Equal("locked", File.ReadAllText(file));
		}

		[Fact]
		public void Create_MissingSource_Throws()
		{
			string file = Path.Combine(TempDir(), "nope", "level.dat");
			Assert.Throws<FileNotFoundException>(() => BackupLogic.Create(file, T0));
		}

		[Fact]
		public void Create_UnwritableDestinationFolder_Throws_SourceUntouched_NoPartialBackup()
		{
			string file = MakeWorld("keep me");
			string dir = Path.GetDirectoryName(file);
			SecurityIdentifier me = WindowsIdentity.GetCurrent().User;
			FileSystemAccessRule deny = new FileSystemAccessRule(me,
				FileSystemRights.CreateFiles | FileSystemRights.AppendData, AccessControlType.Deny);
			DirectorySecurity sec = Directory.GetAccessControl(dir);
			sec.AddAccessRule(deny);
			Directory.SetAccessControl(dir, sec);
			try
			{
				Assert.ThrowsAny<Exception>(() => BackupLogic.Create(file, T0));
			}
			finally
			{
				DirectorySecurity back = Directory.GetAccessControl(dir);
				back.RemoveAccessRule(deny);
				Directory.SetAccessControl(dir, back);
			}
			Assert.Empty(Backups(file));
			Assert.Equal("keep me", File.ReadAllText(file));
		}

		/// <summary>
		/// Deterministic failure on every machine: backup counter 999 is already taken, so no
		/// free name is left (counters stop below 1000) and Create must throw without touching
		/// the source or leaving a partial backup. Independent of OS path-length limits.
		/// </summary>
		[Fact]
		public void Create_NoFreeBackupName_Throws_SourceUntouched_NoPartialBackup()
		{
			string file = MakeWorld("keep me");
			string taken = file + ".20261220-103005-999.backup";
			File.WriteAllText(taken, "old");
			Assert.Throws<IOException>(() => BackupLogic.Create(file, T0));
			Assert.Equal("keep me", File.ReadAllText(file));
			Assert.Equal("old", File.ReadAllText(taken));
			Assert.Single(Backups(file));
		}

		/// <summary>
		/// A backup name past the classic path limit: depending on the OS (long path support)
		/// Create either throws, or succeeds with a correct copy. In both cases the source is
		/// unchanged and no partial backup remains.
		/// </summary>
		[Fact]
		public void Create_BackupNameTooLong_ThrowsOrCopiesCorrectly_SourceUntouched()
		{
			string dir = TempDir();
			int room = 245 - dir.Length - 1;
			string file = Path.Combine(dir, new string('a', room - 4) + ".dat");
			File.WriteAllText(file, "data");
			string backup = null;
			try { backup = BackupLogic.Create(file, T0); }
			catch (Exception) { }
			Assert.Equal("data", File.ReadAllText(file));
			if (backup == null)
				Assert.Single(Directory.GetFiles(dir));
			else
			{
				Assert.Equal("data", File.ReadAllText(backup));
				Assert.Equal(2, Directory.GetFiles(dir).Length);
			}
		}
	}
}
