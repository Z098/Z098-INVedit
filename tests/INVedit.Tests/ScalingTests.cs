using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace INVedit.Tests
{
	public class ScaleCalculatorTests
	{
		[Theory]
		[InlineData(100, 100)]
		[InlineData(125, 125)]
		[InlineData(150, 150)]
		[InlineData(200, 200)]
		[InlineData(250, 250)]
		[InlineData(300, 300)]
		[InlineData(112, 100)]
		[InlineData(113, 125)]
		[InlineData(130, 125)]
		[InlineData(140, 150)]
		[InlineData(160, 150)]
		[InlineData(176, 200)]
		[InlineData(175, 150)] // tie goes to the smaller preset
		[InlineData(225, 200)] // tie
		[InlineData(275, 250)] // tie
		[InlineData(0, 100)]
		[InlineData(-50, 100)]
		[InlineData(99999, 300)]
		[InlineData(int.MaxValue, 300)]
		[InlineData(int.MinValue, 100)]
		public void SnapPreset_SnapsToNearest(int input, int expected)
		{
			Assert.Equal(expected, ScaleCalculator.SnapPreset(input));
		}

		[Theory]
		[InlineData(-5, 8)]
		[InlineData(0, 8)]
		[InlineData(7, 8)]
		[InlineData(8, 8)]
		[InlineData(12, 12)]
		[InlineData(32, 32)]
		[InlineData(33, 32)]
		[InlineData(1000, 32)]
		public void ClampFontSize_ClampsTo8To32(int input, int expected)
		{
			Assert.Equal(expected, ScaleCalculator.ClampFontSize(input));
		}

		[Fact]
		public void Defaults_AreFont12AndScale100()
		{
			Assert.Equal(12, ScaleCalculator.DefaultFontSize);
			Assert.Equal(100, ScaleCalculator.DefaultScalePercent);
			Assert.Equal(new[] { 100, 125, 150, 200, 250, 300 }, ScaleCalculator.Presets);
		}

		[Theory]
		[InlineData(100, 1.0)]
		[InlineData(125, 1.25)]
		[InlineData(150, 1.5)]
		[InlineData(200, 2.0)]
		[InlineData(250, 2.5)]
		[InlineData(300, 3.0)]
		public void Factor_IsPresetOver100(int percent, double expected)
		{
			Assert.Equal(expected, ScaleCalculator.Factor(percent), 9);
		}

		[Fact]
		public void Factor_SnapsNonPresets()
		{
			Assert.Equal(1.5, ScaleCalculator.Factor(160), 9);
		}

		[Theory]
		[InlineData(100)]
		[InlineData(125)]
		[InlineData(150)]
		[InlineData(200)]
		[InlineData(250)]
		[InlineData(300)]
		public void LayoutFactor_IsPresetTimesFontOverDesignFont(int percent)
		{
			// Defaults (12 pt) give 12 / 8.25 on top of the preset; layout always follows the font
			Assert.Equal(percent / 100.0 * 12 / 8.25, ScaleCalculator.LayoutFactor(percent, 12), 9);
			Assert.Equal(percent / 100.0 * 8 / 8.25, ScaleCalculator.LayoutFactor(percent, 8), 9);
			Assert.Equal(percent / 100.0 * 24 / 8.25, ScaleCalculator.LayoutFactor(percent, 24), 9);
			Assert.Equal(percent / 100.0 * 32 / 8.25, ScaleCalculator.LayoutFactor(percent, 500), 9);
		}

		[Fact]
		public void FontPoints_IsFontTimesPresetTimesFitRatio()
		{
			Assert.Equal(12f, ScaleCalculator.FontPoints(12, 100));
			Assert.Equal(24f, ScaleCalculator.FontPoints(12, 200));
			Assert.Equal(15f, ScaleCalculator.FontPoints(12, 125));
			Assert.Equal(32f, ScaleCalculator.FontPoints(500, 100));
			Assert.Equal(8f, ScaleCalculator.FontPoints(1, 100));
			Assert.Equal(12f, ScaleCalculator.FontPoints(12, 200, 0.5), 3);
			// layout and text keep the same proportion at any preset, font and fit ratio
			double ratio = 0.7;
			double layout = ScaleCalculator.LayoutFactor(250, 20) * ratio;
			Assert.Equal(ScaleCalculator.DesignFontSize, ScaleCalculator.FontPoints(20, 250, ratio) / layout, 5);
		}

		[Fact]
		public void ScaleInt_RoundsHalfAwayFromZero()
		{
			Assert.Equal(15, ScaleCalculator.Scale(10, 1.5));
			Assert.Equal(3, ScaleCalculator.Scale(2, 1.25));   // 2.5 -> 3
			Assert.Equal(-3, ScaleCalculator.Scale(-2, 1.25)); // -2.5 -> -3
			Assert.Equal(0, ScaleCalculator.Scale(0, 3.0));
			Assert.Equal(1, ScaleCalculator.Scale(1, 1.25));   // 1.25 -> 1
			Assert.Equal(2, ScaleCalculator.Scale(1, 1.75));   // 1.75 -> 2
		}

		[Fact]
		public void ScaleSizePointRect_ScaleEveryComponent()
		{
			Assert.Equal(new Size(50, 75), ScaleCalculator.Scale(new Size(20, 30), 2.5));
			Assert.Equal(new Point(30, 45), ScaleCalculator.Scale(new Point(10, 15), 3.0));
			Assert.Equal(new Rectangle(13, 25, 38, 100),
				ScaleCalculator.Scale(new Rectangle(10, 20, 30, 80), 1.25));
		}

		[Theory]
		[InlineData(100)]
		[InlineData(125)]
		[InlineData(150)]
		[InlineData(200)]
		[InlineData(250)]
		[InlineData(300)]
		public void ScalingFromBaseline_DoesNotCompound(int percent)
		{
			// Applying the same setting twice from the baseline gives the same result
			Rectangle baseline = new Rectangle(7, 11, 33, 47);
			double f = ScaleCalculator.LayoutFactor(percent, 12);
			Rectangle first = ScaleCalculator.Scale(baseline, f);
			Rectangle second = ScaleCalculator.Scale(baseline, f);
			Assert.Equal(first, second);
			// switching to another setting and back, always from the baseline, restores the same layout
			ScaleCalculator.Scale(baseline, ScaleCalculator.LayoutFactor(300, 32));
			Assert.Equal(first, ScaleCalculator.Scale(baseline, f));
			// compounding (scaling the already scaled result) would give a different, larger layout
			Assert.NotEqual(first, ScaleCalculator.Scale(first, f));
		}

		[Fact]
		public void FitFactor_CapsToAvailableSizeAndNeverExceedsInput()
		{
			Size baseline = new Size(1000, 500);
			Assert.Equal(2.0, ScaleCalculator.FitFactor(4.0, baseline, new Size(2000, 5000)), 9);
			Assert.Equal(3.0, ScaleCalculator.FitFactor(4.0, baseline, new Size(5000, 1500)), 9);
			Assert.Equal(1.5, ScaleCalculator.FitFactor(1.5, baseline, new Size(5000, 5000)), 9);
			// floor at MinFactor
			Assert.Equal(0.5, ScaleCalculator.FitFactor(4.0, baseline, new Size(10, 10)), 9);
			// factor already below the floor is not raised
			Assert.Equal(0.25, ScaleCalculator.FitFactor(0.25, baseline, new Size(10, 10)), 9);
		}

		[Fact]
		public void ClampToAreas_OffScreenWindowMovedOntoScreen()
		{
			var areas = new List<Rectangle> { new Rectangle(0, 0, 1920, 1040) };
			Rectangle r = ScaleCalculator.ClampToAreas(new Rectangle(5000, -300, 800, 600), areas);
			Assert.Equal(new Rectangle(1120, 0, 800, 600), r);
			r = ScaleCalculator.ClampToAreas(new Rectangle(-900, 900, 800, 600), areas);
			Assert.Equal(new Rectangle(0, 440, 800, 600), r);
		}

		[Fact]
		public void ClampToAreas_OversizedWindowShrunkToArea()
		{
			var areas = new List<Rectangle> { new Rectangle(0, 0, 1000, 700) };
			Rectangle r = ScaleCalculator.ClampToAreas(new Rectangle(100, 100, 3000, 2000), areas);
			Assert.Equal(new Rectangle(0, 0, 1000, 700), r);
		}

		[Fact]
		public void ClampToAreas_VisibleWindowUnchanged()
		{
			var areas = new List<Rectangle> { new Rectangle(0, 0, 1920, 1040) };
			Rectangle ok = new Rectangle(100, 100, 800, 600);
			Assert.Equal(ok, ScaleCalculator.ClampToAreas(ok, areas));
		}

		[Fact]
		public void ClampToAreas_PicksAreaWithLargestOverlap()
		{
			var areas = new List<Rectangle>
			{
				new Rectangle(0, 0, 1000, 800),
				new Rectangle(1000, 0, 1000, 800)
			};
			// mostly on the second monitor, sticking out on the right
			Rectangle r = ScaleCalculator.ClampToAreas(new Rectangle(1500, 100, 700, 500), areas);
			Assert.Equal(new Rectangle(1300, 100, 700, 500), r);
		}

		[Fact]
		public void ClampToAreas_NoAreasReturnsInput()
		{
			Rectangle b = new Rectangle(1, 2, 3, 4);
			Assert.Equal(b, ScaleCalculator.ClampToAreas(b, new List<Rectangle>()));
			Assert.Equal(b, ScaleCalculator.ClampToAreas(b, null));
		}
	}

	[Collection("GlobalState")]
	public class SettingsTests : LoggerFixtureBase
	{
		string NewPath(string name = "settings.ini")
		{
			return Path.Combine(TempDir(), name);
		}

		[Fact]
		public void NewSettings_HaveDefaults()
		{
			Settings s = new Settings();
			Assert.Equal(12, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
			Assert.False(s.HasWindow);
		}

		[Fact]
		public void SaveThenLoad_RoundTrips()
		{
			string path = Path.Combine(NewPath("sub"), "settings.ini"); // directory must be created by Save
			Settings s = new Settings { FontSize = 20, UiScalePercent = 250 };
			s.SetWindow(10, 20, 1300, 900);
			Assert.True(s.Save(path));
			Assert.True(File.Exists(path));

			Settings back = Settings.Load(path);
			Assert.Equal(20, back.FontSize);
			Assert.Equal(250, back.UiScalePercent);
			Assert.True(back.HasWindow);
			Assert.Equal(10, back.WindowX);
			Assert.Equal(20, back.WindowY);
			Assert.Equal(1300, back.WindowWidth);
			Assert.Equal(900, back.WindowHeight);
		}

		[Fact]
		public void FilePathOverride_IsUsedByParameterlessSaveAndLoad()
		{
			string old = Settings.FilePath;
			string path = NewPath();
			try
			{
				Settings.FilePath = path;
				Assert.Equal(path, Settings.FilePath);
				Settings s = new Settings { FontSize = 18, UiScalePercent = 150 };
				Assert.True(s.Save());
				Assert.True(File.Exists(path));
				Settings back = Settings.Load();
				Assert.Equal(18, back.FontSize);
				Assert.Equal(150, back.UiScalePercent);
			}
			finally { Settings.FilePath = old; Assert.NotEqual(path, Settings.FilePath); }
		}

		[Fact]
		public void Load_MissingFile_ReturnsDefaults()
		{
			Settings s = Settings.Load(NewPath("does-not-exist.ini"));
			Assert.Equal(12, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
			Assert.False(s.HasWindow);
		}

		[Theory]
		[InlineData("garbage garbage\n\n=== ???")]
		[InlineData("FontSize=abc\nUiScalePercent=\nWindowX=zz")]
		[InlineData("\0\0\0\u0001\u0002")]
		[InlineData("")]
		[InlineData("FontSize")]
		[InlineData("=12")]
		public void Load_CorruptFile_ReturnsDefaultsWithoutThrowing(string content)
		{
			string path = NewPath();
			File.WriteAllText(path, content);
			Settings s = Settings.Load(path);
			Assert.Equal(12, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
			Assert.False(s.HasWindow);
		}

		[Fact]
		public void Load_BinaryFile_DoesNotThrow()
		{
			string path = NewPath();
			var bytes = new byte[2048];
			new Random(5).NextBytes(bytes);
			File.WriteAllBytes(path, bytes);
			Settings s = Settings.Load(path);
			Assert.InRange(s.FontSize, 8, 32);
			Assert.Contains(s.UiScalePercent, ScaleCalculator.Presets);
		}

		[Fact]
		public void Load_PathIsDirectory_DoesNotThrow()
		{
			Settings s = Settings.Load(TempDir());
			Assert.Equal(12, s.FontSize);
		}

		[Fact]
		public void Parse_OutOfRangeValuesAreClampedAndSnapped()
		{
			Settings s = Settings.Parse("FontSize=500\nUiScalePercent=9999");
			Assert.Equal(32, s.FontSize);
			Assert.Equal(300, s.UiScalePercent);

			s = Settings.Parse("FontSize=-4\nUiScalePercent=0");
			Assert.Equal(8, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);

			s = Settings.Parse("FontSize=14\nUiScalePercent=140");
			Assert.Equal(14, s.FontSize);
			Assert.Equal(150, s.UiScalePercent);
		}

		[Fact]
		public void Parse_ToleratesCaseWhitespaceCommentsAndCrLf()
		{
			Settings s = Settings.Parse("# comment\r\n  fontsize = 16 \r\n; other\r\nUISCALEPERCENT=200\r\n");
			Assert.Equal(16, s.FontSize);
			Assert.Equal(200, s.UiScalePercent);
		}

		[Fact]
		public void Parse_BadLineDoesNotDiscardGoodLines()
		{
			Settings s = Settings.Parse("FontSize=20\nthis is junk\nUiScalePercent=125\nUnknown=1");
			Assert.Equal(20, s.FontSize);
			Assert.Equal(125, s.UiScalePercent);
		}

		[Fact]
		public void Parse_Null_ReturnsDefaults()
		{
			Settings s = Settings.Parse(null);
			Assert.Equal(12, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
		}

		[Fact]
		public void Parse_PartialWindowIsIgnored()
		{
			Settings s = Settings.Parse("WindowX=1\nWindowY=2\nWindowWidth=300");
			Assert.False(s.HasWindow);
		}

		[Fact]
		public void Setters_ClampAndSnap()
		{
			Settings s = new Settings { FontSize = 99, UiScalePercent = 1 };
			Assert.Equal(32, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
			s.FontSize = 2;
			Assert.Equal(8, s.FontSize);
		}

		[Fact]
		public void ResetToDefaults_RestoresFontAndScale()
		{
			Settings s = new Settings { FontSize = 30, UiScalePercent = 300 };
			s.ResetToDefaults();
			Assert.Equal(12, s.FontSize);
			Assert.Equal(100, s.UiScalePercent);
		}

		[Fact]
		public void Clone_CopiesValuesIndependently()
		{
			Settings s = new Settings { FontSize = 20, UiScalePercent = 200 };
			s.SetWindow(1, 2, 3, 4);
			Settings c = s.Clone();
			Assert.Equal(20, c.FontSize);
			Assert.Equal(200, c.UiScalePercent);
			Assert.True(c.HasWindow);
			c.FontSize = 9;
			Assert.Equal(20, s.FontSize);
		}

		[Fact]
		public void Save_UnwritablePath_ReturnsFalseAndDoesNotThrow()
		{
			// A parent "directory" that is really a file makes Save fail
			string blocker = Path.Combine(TempDir(), "blocker");
			File.WriteAllText(blocker, "x");
			string path = Path.Combine(Path.Combine(blocker, "inner"), "settings.ini");
			Settings s = new Settings();
			bool ok = true;
			Exception thrown = Record.Exception(() => ok = s.Save(path));
			Assert.Null(thrown);
			Assert.False(ok);
			Assert.NotNull(s.LastSaveError);
		}

		[Fact]
		public void Save_SuccessClearsLastSaveError()
		{
			Settings s = new Settings();
			string blocker = Path.Combine(TempDir(), "blocker");
			File.WriteAllText(blocker, "x");
			Assert.False(s.Save(Path.Combine(blocker, "x", "s.ini")));
			Assert.NotNull(s.LastSaveError);
			Assert.True(s.Save(NewPath()));
			Assert.Null(s.LastSaveError);
		}

		[Fact]
		public void Save_Overwrite_ShorterContentLeavesNoStaleBytes()
		{
			string path = NewPath();
			Settings big = new Settings { FontSize = 30 };
			big.SetWindow(100000, 100000, 100000, 100000);
			Assert.True(big.Save(path));
			Settings small = new Settings { FontSize = 9 };
			Assert.True(small.Save(path));
			Assert.Equal(small.Serialize(), File.ReadAllText(path));
			Assert.False(Settings.Load(path).HasWindow);
		}

		[Fact]
		public void SavedWindowRect_ClampedToVisibleArea()
		{
			Settings s = new Settings();
			s.SetWindow(-20000, 9000, 1200, 800);
			string path = NewPath();
			Assert.True(s.Save(path));
			Settings back = Settings.Load(path);
			Rectangle saved = new Rectangle(back.WindowX, back.WindowY, back.WindowWidth, back.WindowHeight);
			Rectangle area = new Rectangle(0, 0, 1920, 1040);
			Rectangle clamped = ScaleCalculator.ClampToAreas(saved, new List<Rectangle> { area });
			Assert.True(area.Contains(clamped));
			Assert.Equal(new Rectangle(0, 240, 1200, 800), clamped);
		}
	}

	[Collection("GlobalState")]
	public class UiScalerTests : LoggerFixtureBase
	{
		static Settings Make(int fontSize, int percent)
		{
			return new Settings { FontSize = fontSize, UiScalePercent = percent };
		}

		[Fact]
		public void ScaleNearest_Checkerboard_StaysTwoColorsInBlocks()
		{
			Color a = Color.FromArgb(255, 200, 30, 40);
			Color b = Color.FromArgb(255, 10, 90, 220);
			using (Bitmap source = new Bitmap(2, 2))
			{
				source.SetPixel(0, 0, a); source.SetPixel(1, 0, b);
				source.SetPixel(0, 1, b); source.SetPixel(1, 1, a);
				using (Bitmap scaled = UiScaler.ScaleNearest(source, 8, 8))
				{
					Assert.Equal(8, scaled.Width);
					Assert.Equal(8, scaled.Height);
					for (int y = 0; y < 8; ++y)
						for (int x = 0; x < 8; ++x)
							Assert.Equal(source.GetPixel(x / 4, y / 4).ToArgb(), scaled.GetPixel(x, y).ToArgb());
				}
			}
		}

		[Fact]
		public void ApplyAll_DoesNotCompound_AndUsesChosenFontAndPreset()
		{
			Settings old = Settings.Current;
			Form form = null;
			try
			{
				Settings a = Make(12, 200);
				Settings b = Make(16, 125);
				Settings.Current = a;

				form = new Form();
				form.ClientSize = new Size(300, 200);
				Rectangle baseline = new Rectangle(10, 20, 80, 30);
				Button button = new Button { Bounds = baseline };
				form.Controls.Add(button);
				TabControl tabs = new TabControl { Bounds = new Rectangle(0, 100, 250, 90) };
				form.Controls.Add(tabs);

				UiScaler.Attach(form);
				Page page = new Page();
				tabs.TabPages.Add(page);
				UiScaler.ApplyAll();
				Assert.False(UiScaler.IsLimited, "the test screen is too small for the scale used here");

				double fa = ScaleCalculator.LayoutFactor(200, 12);
				double fb = ScaleCalculator.LayoutFactor(125, 16);
				Assert.Equal(fa, UiScaler.CurrentFactor, 9);
				Assert.Equal(ScaleCalculator.Scale(baseline, fa), button.Bounds);
				Assert.Equal(ScaleCalculator.FontPoints(12, 200), button.Font.SizeInPoints, 2);
				Assert.NotEmpty(page.slots);
				foreach (ItemSlot slot in page.slots.Values.Concat(page.enderSlots.Values))
					Assert.Equal(ScaleCalculator.Scale(new Size(48, 48), fa), slot.Size);

				// change to another setting, then back: nothing may accumulate
				Settings.Current = b;
				UiScaler.ApplyAll();
				Assert.Equal(fb, UiScaler.CurrentFactor, 9);
				Assert.Equal(ScaleCalculator.Scale(baseline, fb), button.Bounds);
				Assert.Equal(ScaleCalculator.FontPoints(16, 125), button.Font.SizeInPoints, 2);
				foreach (ItemSlot slot in page.slots.Values.Concat(page.enderSlots.Values))
					Assert.Equal(ScaleCalculator.Scale(new Size(48, 48), fb), slot.Size);

				Settings.Current = a;
				UiScaler.ApplyAll();
				UiScaler.ApplyAll(); // the same setting twice must not change anything
				Assert.Equal(ScaleCalculator.Scale(baseline, fa), button.Bounds);
				Assert.Equal(ScaleCalculator.FontPoints(12, 200), button.Font.SizeInPoints, 2);
				foreach (ItemSlot slot in page.slots.Values.Concat(page.enderSlots.Values))
					Assert.Equal(ScaleCalculator.Scale(new Size(48, 48), fa), slot.Size);
			}
			finally
			{
				Settings.Current = old;
				if (form != null) form.Dispose();
				UiScaler.ApplyAll();
			}
		}

		[Fact]
		public void EnchantForm_ColumnWidthsScaleFromBaseline()
		{
			Settings old = Settings.Current;
			EnchantForm form = null;
			try
			{
				Settings.Current = Make(12, 100);
				form = new EnchantForm();
				ListView list = (ListView)form.Controls.Find("boxEnchantments", true)[0];
				int name = list.Columns[0].Width, level = list.Columns[1].Width;
				Settings.Current = Make(12, 200);
				UiScaler.ApplyAll();
				Assert.Equal(name * 2, list.Columns[0].Width);
				Assert.Equal(level * 2, list.Columns[1].Width);
				Settings.Current = Make(12, 100);
				UiScaler.ApplyAll();
				Assert.Equal(name, list.Columns[0].Width);
				Assert.Equal(level, list.Columns[1].Width);
			}
			finally
			{
				Settings.Current = old;
				if (form != null) form.Dispose();
				UiScaler.ApplyAll();
			}
		}
	}
}
