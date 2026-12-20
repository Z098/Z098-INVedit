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
			Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
			
			CommandLineArgs cmd = CommandLine.Parse(args);
			if (cmd.LogPath != null) Logger.FileOverride = cmd.LogPath;
			Logger.Info("INVedit starting, version " + Assembly.GetExecutingAssembly().GetName().Version);
			
			// Headless modes run before any window opens.
			if (cmd.SelfTest) { Environment.Exit(Diagnostics.RunSelfTest() ? 0 : 1); return; }
			if (cmd.DiagnosticsPath != null) {
				try { File.WriteAllText(cmd.DiagnosticsPath, Diagnostics.BuildReport()); }
				catch (Exception ex) { Logger.Error("Failed to write diagnostics report", ex); Environment.Exit(1); }
				return;
			}
			if (cmd.Error != null) Logger.Warn("Command line: " + cmd.Error);
			
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			Application.ThreadException += (s, e) => Diagnostics.ShowError("An unexpected error occurred.", e.Exception);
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
