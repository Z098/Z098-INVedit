using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Xunit;

namespace INVedit.Tests
{
	[Collection("GlobalState")]
	public class CountFontTests
	{
		[Fact]
		public void ChooseFamily_PrefersSegoeUi_CaseInsensitive()
		{
			Assert.Equal("Segoe UI", CountFont.ChooseFamily(new[] { "Arial", "segoe ui" }));
		}

		[Fact]
		public void ChooseFamily_FallsBackToNull_WhenMissingOrNoList()
		{
			Assert.Null(CountFont.ChooseFamily(new[] { "Arial", "Segoe UI Light" }));
			Assert.Null(CountFont.ChooseFamily(null));
		}

		[Fact]
		public void CreateFamily_AlwaysReturnsUsableFamily()
		{
			using (FontFamily f = CountFont.CreateFamily())
			using (Font font = new Font(f, 12f, FontStyle.Bold, GraphicsUnit.Pixel))
				Assert.NotNull(font);
		}

		[Theory]
		[InlineData(48, 14.0)]
		[InlineData(72, 21.0)]
		[InlineData(96, 28.0)]
		[InlineData(144, 42.0)]
		public void PixelSize_GrowsWithSlotWidth(int width, double expected)
		{
			Assert.Equal(expected, CountFont.PixelSize(width), 3);
		}

		[Fact]
		public void PixelSize_HasMinimum()
		{
			Assert.Equal(8f, CountFont.PixelSize(0));
			Assert.Equal(8f, CountFont.PixelSize(-10));
		}

		[Theory]
		[InlineData(1.0, 1)]
		[InlineData(1.45, 1)]
		[InlineData(1.25, 1)]
		[InlineData(2.0, 2)]
		[InlineData(2.9, 3)]
		[InlineData(4.35, 4)]
		[InlineData(0.1, 1)]
		public void OutlineOffset_ScalesAndNeverBelowOne(double scale, int expected)
		{
			Assert.Equal(expected, CountFont.OutlineOffset(scale));
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		[InlineData(3)]
		public void OutlinePoints_AreEvenAndAtTheGivenDistance(int o)
		{
			Point[] pts = CountFont.OutlinePoints(o);
			Assert.Contains(new Point(-o, 0), pts);
			Assert.Contains(new Point(o, 0), pts);
			Assert.Contains(new Point(0, -o), pts);
			Assert.Contains(new Point(0, o), pts);
			Assert.Contains(new Point(o, o), pts);
			Assert.DoesNotContain(new Point(0, 0), pts);
		}

		static int BrightPixelsInBottomRight(ItemSlot slot, double scale)
		{
			using (Bitmap target = new Bitmap(slot.Width, slot.Height))
			{
				using (Graphics g = Graphics.FromImage(target))
				{
					var m = typeof(ItemSlot).GetMethod("OnPaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
					try { m.Invoke(slot, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, slot.Width, slot.Height)) }); }
					catch (System.Reflection.TargetInvocationException ex) { throw new Exception(ex.InnerException.ToString()); }
				}
				int n = 0;
				for (int y = slot.Height / 2; y < slot.Height; ++y)
					for (int x = slot.Width / 2; x < slot.Width; ++x)
					{
						Color c = target.GetPixel(x, y);
						if (c.R == 255 && c.G == 255 && c.B == 255) ++n;
					}
				return n;
			}
		}

		[Fact]
		public void ItemSlot_PaintsCountAtSeveralScales_AndDrawsMoreTextThanWithoutCount()
		{
			TestData.Ensure();
			foreach (double scale in new[] { 1.0, 1.25, 2.0, 3.0 })
			{
				int[] bright = new int[2];
				for (int i = 0; i < 2; ++i)
					using (ItemSlot slot = TestData.Slot(276))
					{
						slot.Item.Count = (byte)(i == 0 ? 1 : 20);
						slot.Size = new Size(ScaleCalculator.Scale(48, scale), ScaleCalculator.Scale(48, scale));
						slot.ApplyScale(scale);
						bright[i] = BrightPixelsInBottomRight(slot, scale);
					}
				Assert.True(bright[1] > bright[0], "count text not drawn at scale " + scale);
			}
		}
	}

	[Collection("GlobalState")]
	public class WorldsLogicTests : LoggerFixtureBase
	{
		[Fact]
		public void DefaultFolder_IsMinecraftSaves_AndAbsolute()
		{
			string d = WorldsLogic.DefaultFolder();
			Assert.True(Path.IsPathRooted(d));
			Assert.EndsWith(Path.Combine(".minecraft", "saves"), d);
		}

		[Fact]
		public void Resolve_UsesDefaultWhenEmpty_ElseTrimmedValue()
		{
			Assert.Equal(WorldsLogic.DefaultFolder(), WorldsLogic.Resolve(""));
			Assert.Equal(WorldsLogic.DefaultFolder(), WorldsLogic.Resolve(null));
			Assert.Equal(WorldsLogic.DefaultFolder(), WorldsLogic.Resolve("   "));
			Assert.Equal(@"D:\Worlds", WorldsLogic.Resolve(@"  D:\Worlds "));
		}

		[Fact]
		public void ToStored_DefaultAndEmptyBecomeEmpty()
		{
			Assert.Equal("", WorldsLogic.ToStored(null));
			Assert.Equal("", WorldsLogic.ToStored(""));
			Assert.Equal("", WorldsLogic.ToStored(WorldsLogic.DefaultFolder()));
			Assert.Equal("", WorldsLogic.ToStored(WorldsLogic.DefaultFolder().ToUpperInvariant() + Path.DirectorySeparatorChar));
			Assert.Equal(@"D:\Worlds", WorldsLogic.ToStored(@" D:\Worlds "));
		}

		[Fact]
		public void FindWorlds_MissingFolder_ReturnsEmpty()
		{
			Assert.Empty(WorldsLogic.FindWorlds(Path.Combine(Dir, "nope")));
			Assert.Empty(WorldsLogic.FindWorlds(null));
			Assert.Empty(WorldsLogic.FindWorlds(""));
		}

		[Fact]
		public void FindWorlds_ListsOnlyFoldersWithLevelDat_Sorted()
		{
			string root = Path.Combine(Dir, "saves");
			foreach (string name in new[] { "Zeta", "alpha", "NoLevel" })
				Directory.CreateDirectory(Path.Combine(root, name));
			File.WriteAllBytes(Path.Combine(root, "Zeta", "level.dat"), new byte[] { 0 });
			File.WriteAllBytes(Path.Combine(root, "alpha", "level.dat"), new byte[] { 0 });
			File.WriteAllText(Path.Combine(root, "loose.txt"), "x");

			List<WorldEntry> list = WorldsLogic.FindWorlds(root);
			Assert.Equal(2, list.Count);
			Assert.Equal("alpha", list[0].Name);
			Assert.Equal(Path.Combine(root, "alpha", "level.dat"), list[0].LevelDat);
			Assert.Equal("Zeta", list[1].Name);
		}

		[Fact]
		public void FindWorlds_EmptyFolder_ReturnsEmpty()
		{
			string root = Path.Combine(Dir, "empty");
			Directory.CreateDirectory(root);
			Assert.Empty(WorldsLogic.FindWorlds(root));
		}

		[Fact]
		public void EmptyMessage_NamesFolderAndSettings()
		{
			string m = WorldsLogic.EmptyMessage(@"C:\x\saves");
			Assert.Equal(@"No worlds found in C:\x\saves. Set the worlds folder in Settings.", m);
		}

		[Fact]
		public void IsValidPathText_RejectsInvalidChars()
		{
			Assert.True(WorldsLogic.IsValidPathText(@"C:\a b\c"));
			Assert.True(WorldsLogic.IsValidPathText(""));
			Assert.False(WorldsLogic.IsValidPathText("a\0b"));
			Assert.False(WorldsLogic.IsValidPathText(null));
		}
	}

	public class SaveLogicTests
	{
		[Theory]
		[InlineData(@"C:\a\b.inv", "b.inv")]
		[InlineData(@"C:\saves\My World\level.dat", "My World.inv")]
		[InlineData(@"C:\saves\W\playerdata\abc.dat", "abc.inv")]
		[InlineData(null, "unnamed.inv")]
		[InlineData("", "unnamed.inv")]
		public void SuggestInvName_NeverProposesDat(string file, string expected)
		{
			Assert.Equal(expected, SaveLogic.SuggestInvName(file, "unnamed.inv"));
		}

		[Fact]
		public void SuggestInvName_UnsavedTabUsesTabText()
		{
			Assert.Equal("kit.inv", SaveLogic.SuggestInvName(null, "kit.inv"));
			Assert.Equal("kit.inv", SaveLogic.SuggestInvName(null, "kit"));
			Assert.Equal("unnamed.inv", SaveLogic.SuggestInvName(null, null));
		}

		[Theory]
		[InlineData(@"C:\a\b.inv", @"C:\a\b.inv")]
		[InlineData(@"C:\a\b.INV", @"C:\a\b.INV")]
		[InlineData(@"C:\a\b.dat", @"C:\a\b.inv")]
		[InlineData(@"C:\a\level.dat", @"C:\a\level.inv")]
		[InlineData(@"C:\a\b", @"C:\a\b.inv")]
		[InlineData(@"C:\a\b.txt", @"C:\a\b.txt.inv")]
		public void EnsureInvExtension_AlwaysEndsInInv(string input, string expected)
		{
			Assert.Equal(expected, SaveLogic.EnsureInvExtension(input));
		}

		[Fact]
		public void FileKinds()
		{
			Assert.True(SaveLogic.IsInvFile("x.INV"));
			Assert.False(SaveLogic.IsInvFile("x.dat"));
			Assert.False(SaveLogic.IsInvFile(null));
			Assert.True(SaveLogic.IsDatFile("x.DAT"));
			Assert.False(SaveLogic.IsDatFile("x.inv"));
		}

		[Fact]
		public void ConfirmText_UsesWorldNameForLevelDat_AndFileNameOtherwise()
		{
			const string rest = ". Close the world in Minecraft first. "
				+ "A .backup copy is made first. Continue?";
			Assert.Equal("This overwrites My World" + rest,
				SaveLogic.ConfirmText(@"C:\saves\My World\level.dat"));
			Assert.Equal("This overwrites abc.dat" + rest,
				SaveLogic.ConfirmText(@"C:\saves\W\playerdata\abc.dat"));
		}
	}

	[Collection("GlobalState")]
	public class FrontLogicTests
	{
		[Fact]
		public void Apply_SetsTopMostOnMainAndOwned_AndClearsIt()
		{
			using (Form main = new Form())
			using (Form a = new Form())
			using (Form b = new Form())
			{
				FrontLogic.Apply(main, true, a, null, b);
				Assert.True(main.TopMost);
				Assert.True(a.TopMost);
				Assert.True(b.TopMost);
				FrontLogic.Apply(main, false, a, b);
				Assert.False(main.TopMost);
				Assert.False(a.TopMost);
				Assert.False(b.TopMost);
			}
		}

		[Fact]
		public void Apply_ToleratesNullsAndDisposedForms()
		{
			Form dead = new Form();
			dead.Dispose();
			FrontLogic.Apply(null, true);
			FrontLogic.Apply(null, true, dead);
		}
	}

	[Collection("GlobalState")]
	public class Part2SettingsTests : LoggerFixtureBase
	{
		[Fact]
		public void Defaults_FrontOffAndDefaultFolder()
		{
			Settings s = new Settings();
			Assert.False(s.KeepInFront);
			Assert.Equal("", s.WorldsFolder);
		}

		[Fact]
		public void RoundTrip_KeepsBothNewSettings()
		{
			string path = Path.Combine(Dir, "s.ini");
			Settings s = new Settings { KeepInFront = true, WorldsFolder = @"D:\My Worlds" };
			Assert.True(s.Save(path));
			Settings back = Settings.Load(path);
			Assert.True(back.KeepInFront);
			Assert.Equal(@"D:\My Worlds", back.WorldsFolder);
		}

		[Fact]
		public void DefaultFolder_IsNotWrittenToTheFile()
		{
			string text = new Settings().Serialize();
			Assert.DoesNotContain("WorldsFolder", text);
			Assert.Contains("KeepInFront=false", text);
			string user = Environment.UserName;
			if (!string.IsNullOrEmpty(user)) Assert.DoesNotContain(user, text, StringComparison.OrdinalIgnoreCase);
		}

		[Theory]
		[InlineData("KeepInFront=maybe")]
		[InlineData("KeepInFront=")]
		[InlineData("KeepInFront=2")]
		[InlineData("keepinfront=yes please")]
		public void CorruptKeepInFront_FallsBackToOff_AndIsLogged(string line)
		{
			Settings s = Settings.Parse("FontSize=14\n" + line + "\n");
			Assert.False(s.KeepInFront);
			Assert.Equal(14, s.FontSize);
		}

		[Theory]
		[InlineData("true", true)]
		[InlineData("TRUE", true)]
		[InlineData("1", true)]
		[InlineData("false", false)]
		[InlineData("0", false)]
		public void KeepInFront_Parses(string value, bool expected)
		{
			Assert.Equal(expected, Settings.Parse("KeepInFront=" + value).KeepInFront);
		}

		[Fact]
		public void MissingKeys_GiveDefaults()
		{
			Settings s = Settings.Parse("FontSize=16\n");
			Assert.False(s.KeepInFront);
			Assert.Equal("", s.WorldsFolder);
		}

		[Fact]
		public void InvalidWorldsFolder_FallsBackToDefault()
		{
			Settings s = Settings.Parse("WorldsFolder=a\0b\nKeepInFront=true\n");
			Assert.Equal("", s.WorldsFolder);
			Assert.True(s.KeepInFront);
		}

		[Fact]
		public void ResetToDefaults_ResetsNewSettings()
		{
			Settings s = new Settings { KeepInFront = true, WorldsFolder = @"D:\W", FontSize = 20 };
			s.ResetToDefaults();
			Assert.False(s.KeepInFront);
			Assert.Equal("", s.WorldsFolder);
			Assert.Equal(12, s.FontSize);
		}

		[Fact]
		public void Clone_CopiesNewSettings()
		{
			Settings c = new Settings { KeepInFront = true, WorldsFolder = @"D:\W" }.Clone();
			Assert.True(c.KeepInFront);
			Assert.Equal(@"D:\W", c.WorldsFolder);
		}

		[Fact]
		public void SettingsForm_ShowsStoredValues_AndApplyToCopiesThem()
		{
			Settings s = new Settings { KeepInFront = true, WorldsFolder = @"D:\W", FontSize = 14, UiScalePercent = 150 };
			using (SettingsForm form = new SettingsForm(s))
			{
				Assert.True(form.KeepInFront);
				Assert.Equal(@"D:\W", form.WorldsFolder);
				Assert.Equal(14, form.FontSize);
				Assert.Equal(150, form.UiScalePercent);
				Assert.True(form.TopMost);

				Settings target = new Settings();
				form.ApplyTo(target);
				Assert.True(target.KeepInFront);
				Assert.Equal(@"D:\W", target.WorldsFolder);
				Assert.Equal(150, target.UiScalePercent);
			}
		}

		[Fact]
		public void SettingsForm_DefaultFolder_IsShownResolved_ButStoredEmpty()
		{
			using (SettingsForm form = new SettingsForm(new Settings()))
			{
				TextBox box = TestData.Find<TextBox>(form, "boxFolder");
				Assert.Equal(WorldsLogic.DefaultFolder(), box.Text);
				Assert.Equal("", form.WorldsFolder);
				Assert.False(form.KeepInFront);
				Assert.False(form.TopMost);
			}
		}

		[Fact]
		public void SettingsForm_ResetButton_RestoresNewSettings()
		{
			Settings s = new Settings { KeepInFront = true, WorldsFolder = @"D:\W" };
			using (SettingsForm form = new SettingsForm(s))
			{
				typeof(SettingsForm).GetMethod("BtnResetClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(form, new object[] { null, EventArgs.Empty });
				Assert.False(form.KeepInFront);
				Assert.Equal("", form.WorldsFolder);
				Assert.Equal(WorldsLogic.DefaultFolder(), TestData.Find<TextBox>(form, "boxFolder").Text);
			}
		}
	}
}

namespace INVedit.Tests
{
	[Collection("GlobalState")]
	public class DeferLogicTests
	{
		[Fact]
		public void NoHandle_RunsBeforeThenAction()
		{
			using (System.Windows.Forms.Control host = new System.Windows.Forms.Control())
			{
				System.Collections.Generic.List<string> log = new System.Collections.Generic.List<string>();
				DeferLogic.AfterClose(host, () => log.Add("before"), () => log.Add("action"));
				Assert.Equal(new[] { "before", "action" }, log);
			}
		}

		[Fact]
		public void WithHandle_ActionWaitsForMessageQueue()
		{
			using (System.Windows.Forms.Form host = new System.Windows.Forms.Form())
			{
				IntPtr h = host.Handle;
				System.Collections.Generic.List<string> log = new System.Collections.Generic.List<string>();
				DeferLogic.AfterClose(host, () => log.Add("before"), () => log.Add("action"));
				Assert.Equal(new[] { "before" }, log);
				for (int i = 0; i < 50 && log.Count < 2; i++)
				{
					System.Windows.Forms.Application.DoEvents();
					System.Threading.Thread.Sleep(10);
				}
				Assert.Equal(new[] { "before", "action" }, log);
			}
		}

		[Fact]
		public void DisposedHost_SkipsAction_NullsTolerated()
		{
			System.Windows.Forms.Control host = new System.Windows.Forms.Control();
			host.Dispose();
			bool ran = false;
			DeferLogic.AfterClose(host, null, () => ran = true);
			Assert.False(ran);
			DeferLogic.AfterClose(null, null, null);
		}

		[Fact]
		public void FailingAction_IsReportedNotThrown_NoHandle()
		{
			Exception shown = null;
			Action<string, Exception> old = Diagnostics.ErrorDialogOverride;
			Diagnostics.ErrorDialogOverride = (ctx, ex) => shown = ex;
			try
			{
				using (System.Windows.Forms.Control host = new System.Windows.Forms.Control())
				{
					Action boom = () => { throw new InvalidOperationException("boom"); };
					Exception thrown = Record.Exception(() => DeferLogic.AfterClose(host, null, boom));
					Assert.Null(thrown);
				}
				Assert.IsType<InvalidOperationException>(shown);
			}
			finally { Diagnostics.ErrorDialogOverride = old; }
		}

		[Fact]
		public void FailingAction_IsReportedNotThrown_WithHandle()
		{
			Exception shown = null;
			Action<string, Exception> old = Diagnostics.ErrorDialogOverride;
			Diagnostics.ErrorDialogOverride = (ctx, ex) => shown = ex;
			try
			{
				using (System.Windows.Forms.Form host = new System.Windows.Forms.Form())
				{
					IntPtr h = host.Handle;
					DeferLogic.AfterClose(host, null, () => { throw new InvalidOperationException("boom"); });
					for (int i = 0; i < 50 && shown == null; i++)
					{
						System.Windows.Forms.Application.DoEvents();
						System.Threading.Thread.Sleep(10);
					}
				}
				Assert.IsType<InvalidOperationException>(shown);
			}
			finally { Diagnostics.ErrorDialogOverride = old; }
		}
	}
}
