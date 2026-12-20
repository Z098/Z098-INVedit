using Xunit;

namespace INVedit.Tests
{
	public class VersionInfoTests
	{
		[Fact]
		public void Format_Release_HasNoSuffix()
		{
			Assert.Equal("1.1.0", VersionInfo.Format("1.1.0", false, 7));
		}

		[Fact]
		public void Format_Dev_AddsCounter()
		{
			Assert.Equal("1.1.0-dev7", VersionInfo.Format("1.1.0", true, 7));
		}

		[Theory]
		[InlineData(0)]
		[InlineData(-3)]
		public void Format_Dev_ClampsCounterToOne(int n)
		{
			Assert.Equal("1.1.0-dev1", VersionInfo.Format("1.1.0", true, n));
		}

		[Theory]
		[InlineData("1.1.0-dev7", true)]
		[InlineData("1.1.0-DEV12", true)]
		[InlineData("1.1.0", false)]
		[InlineData("", false)]
		[InlineData(null, false)]
		public void IsDev_DetectsSuffix(string text, bool expected)
		{
			Assert.Equal(expected, VersionInfo.IsDev(text));
		}

		[Theory]
		[InlineData("1.1.0", null, "1.1.0")]
		[InlineData("1.1.0", "  ", "1.1.0")]
		[InlineData("1.1.0", "1.1.0-dev3", "1.1.0-dev3")]
		public void Pick_FallsBackToPlainVersion(string version, string informational, string expected)
		{
			Assert.Equal(expected, VersionInfo.Pick(version, informational));
		}

		[Fact]
		public void Version_IsThreePart()
		{
			Assert.Matches(@"^\d+\.\d+\.\d+$", VersionInfo.Version);
		}

		[Fact]
		public void BuiltAssembly_MatchesConfiguration()
		{
			Assert.StartsWith(VersionInfo.Version, VersionInfo.InformationalVersion);
#if DEBUG
			Assert.True(VersionInfo.IsDevBuild);
			Assert.Matches(@"-dev[1-9]\d*$", VersionInfo.InformationalVersion);
#else
			Assert.False(VersionInfo.IsDevBuild);
			Assert.Equal(VersionInfo.Version, VersionInfo.InformationalVersion);
#endif
		}

		[Fact]
		public void DiagnosticsReport_ShowsInformationalVersion()
		{
			Assert.Contains("App version: " + VersionInfo.InformationalVersion, Diagnostics.BuildReport());
		}
	}
}
