using System;
using System.Windows.Forms;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace INVedit
{
	class Program
	{
		[STAThread]
		static void Main(string[] args)
		{
			// Resolved before the folder changes: a relative --inspect path is the caller's.
			string inspect = CommandLine.Parse(args).InspectPath;
			try { if (inspect != null) inspect = Path.GetFullPath(inspect); }
			catch (Exception) { } // the report then says that the file cannot be read
			// Checked before the first log line, which would otherwise change the file.
			if (CommandLine.LogIsInspected(inspect, CommandLine.Parse(args).LogPath,
			    Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory)) {
				Environment.Exit(RefuseLog());
				return;
			}
			Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

			CommandLineArgs cmd = CommandLine.Parse(args);
			if (cmd.LogPath != null) Logger.FileOverride = cmd.LogPath;
			Logger.Info("INVedit starting, version " + VersionInfo.InformationalVersion);
			
			// Headless modes run before any window opens.
			if (inspect != null) { Environment.Exit(RunInspect(inspect)); return; }
			if (cmd.SelfTest) { Environment.Exit(Diagnostics.RunSelfTest() ? 0 : 1); return; }
			if (cmd.DiagnosticsPath != null) {
				try { File.WriteAllText(cmd.DiagnosticsPath, Diagnostics.BuildReport()); }
				catch (Exception ex) {
					Logger.Error("Failed to write diagnostics report", ex);
					Environment.Exit(1);
				}
				return;
			}
			if (cmd.Error != null) Logger.Warn("Command line: " + cmd.Error);
			
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			Application.ThreadException += (s, e) =>
				Diagnostics.ShowError("An unexpected error occurred.", e.Exception);
			AppDomain.CurrentDomain.UnhandledException += (s, e) =>
				Diagnostics.ShowError("A fatal error occurred.", e.ExceptionObject as Exception);
			
			if (cmd.Update) {
				if (File.Exists("NBT.dll"))
					RepeatUntilSuccessful(() => File.Delete("NBT.dll"));
				if (File.Exists("_INVedit.exe")) {
					RepeatUntilSuccessful(() => File.Delete("INVedit.exe"));
					File.Copy("_INVedit.exe", "INVedit.exe");
					Process.Start("INVedit.exe", "-finish");
					return;
				}
			}
			if (cmd.Finish)
				RepeatUntilSuccessful(() => File.Delete("_INVedit.exe"));
			
			if (!File.Exists("items.txt")) {
				Logger.Error("items.txt not found in " + Directory.GetCurrentDirectory());
				MessageBox.Show("Couldn't find file 'items.txt'.\n" +
				                "Did you unpack INVedit correctly?\n\n" +
				                "Log file:\n" + Logger.CurrentLogPath, "Error",
				                MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}
			
			Application.Run(new MainForm(cmd.Files.ToArray()));
		}
		
		/// <summary>Says that --log must not name the inspected file. It goes to the default
		/// log and to standard error; the named file is not touched.</summary>
		/// <returns>The exit code of an unreadable file.</returns>
		private static int RefuseLog()
		{
			const string message = "--log must not name the file given to --inspect.";
			Logger.Warn("Command line: " + message);
			try { Console.Error.WriteLine(message); }
			catch (IOException ex) { Logger.Warn("No standard error: " + ex.GetType().Name); }
			return Inspector.Unreadable;
		}

		/// <summary>Writes the --inspect report to the log and to standard output, which is
		/// only seen when it is redirected.</summary>
		/// <param name="path">The file to describe.</param>
		/// <returns>The exit code of <see cref="Inspector.Inspect"/>.</returns>
		private static int RunInspect(string path)
		{
			string report;
			int code = Inspector.Inspect(path, out report);
			Logger.Info(report);
			try { Console.Out.Write(report); }
			catch (IOException ex) { Logger.Warn("No standard output: " + ex.GetType().Name); }
			return code;
		}

		private static void RepeatUntilSuccessful(Action action)
		{
			int times = 0;
			while (true) {
				try { action(); break; }
				catch (Exception ex) { Logger.Write("WARN", "Update step failed, retrying", ex); }
				Thread.Sleep(500);
				if (times++ > 4) {
					var result = MessageBox.Show("Couldn't update INVedit.\n" +
					                             "Is another instance of INVedit running?", "Warning",
					                             MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
					if (result == DialogResult.Cancel)
						Application.Exit();
					times = 0;
				}
			}
		}
	}
}
