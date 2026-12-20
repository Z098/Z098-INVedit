using System;
using System.Reflection;

namespace INVedit
{
	/// <summary>
	/// Version shown to the user. Release builds report e.g. "1.1.0"; Debug/test builds report "1.1.0-dev7"
	/// (the suffix is added by the StampVersion build target in INVedit.csproj).
	/// </summary>
	public static class VersionInfo
	{
		/// <summary>Three-part version, e.g. 1.1.0.</summary>
		public static string Version
		{
			get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
		}

		/// <summary>Full version including any -dev suffix; falls back to Version when no stamp exists.</summary>
		public static string InformationalVersion
		{
			get { return Pick(Version, Raw()); }
		}

		public static bool IsDevBuild
		{
			get { return IsDev(InformationalVersion); }
		}

		static string Raw()
		{
			try
			{
				var a = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
					Assembly.GetExecutingAssembly(), typeof(AssemblyInformationalVersionAttribute));
				return a == null ? null : a.InformationalVersion;
			}
			catch (Exception) { return null; }
		}

		/// <summary>Uses the stamped text when it is non-empty, otherwise the plain version.</summary>
		internal static string Pick(string version, string informational)
		{
			return string.IsNullOrWhiteSpace(informational) ? version : informational.Trim();
		}

		/// <summary>True when the text carries a "-dev" suffix.</summary>
		internal static bool IsDev(string informational)
		{
			return informational != null && informational.IndexOf("-dev", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>Builds "base-devN" (N below 1 is clamped to 1), or just the base for a release.</summary>
		internal static string Format(string baseVersion, bool dev, int counter)
		{
			return dev ? baseVersion + "-dev" + Math.Max(1, counter) : baseVersion;
		}
	}
}
