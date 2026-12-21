using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace System.Runtime.CompilerServices
{
	/// <summary>
	/// Lets a module initializer be declared when targeting .NET Framework (the compiler
	/// matches this attribute by name, so defining it here is enough).
	/// </summary>
	[AttributeUsage(AttributeTargets.Method, Inherited = false)]
	internal sealed class ModuleInitializerAttribute : Attribute { }
}

namespace INVedit.Tests
{
	/// <summary>
	/// Runs once when the test assembly loads, before any test: points Settings.FilePath and
	/// Logger.LogDirectory at a private temp folder so no test (form construction,
	/// Settings.Current, Logger) ever reads or writes the real %APPDATA%\INVedit or
	/// %LOCALAPPDATA%\INVedit folders. Tests that need their own folder still override and
	/// restore the values.
	/// </summary>
	internal static class TestEnvironment
	{
		/// <summary>The temp folder holding the redirected settings file and logs.</summary>
		public static string Root { get; private set; }

		/// <summary>Creates the temp folder, redirects Settings and Logger, cleans up on exit.</summary>
		[ModuleInitializer]
		internal static void Init()
		{
			Root = Path.Combine(Path.GetTempPath(), "invedit-testenv-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Root);
			// An exception in a window procedure must fail its test: the default is a modal
			// dialog, which hangs the run. The false makes it apply to every thread.
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, false);
			Settings.FilePath = Path.Combine(Root, "appdata", "settings.ini");
			Settings.Current = new Settings();
			Logger.LogDirectory = Path.Combine(Root, "logs");
			AppDomain.CurrentDomain.ProcessExit += delegate
			{
				try { Directory.Delete(Root, true); } catch { }
			};
		}
	}
}
