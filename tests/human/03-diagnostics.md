# Human Test Plan 03: Diagnostics and Logging

Feature: Phase 3 of the update plan, diagnostics and logging (GitHub issue: TBD, add number when created)

## Purpose

INVedit now writes a log file, shows a friendly error dialog that names the log file, can copy a diagnostics report to the clipboard, and has two command-line modes (`--selftest` and `--diagnostics`). The automated tests cover the logger, the report contents, the argument parsing and the self-test logic. This plan covers only what needs a person: the real windows, the dialogs, the clipboard and running the real exe from a command prompt.

## Prerequisites

- A built copy of INVedit (for example `F:\Projects\vs2026\Z098-INVedit\bin\Debug\net481\INVedit.exe`) with `items.txt` and the `include` folder beside it.
- A command prompt (cmd.exe).
- Notepad or any text editor.
- Optional: a spare copy of a `level.dat` or `.inv` file. Do not use a world you care about.

## Steps

1. Delete the folder `%LOCALAPPDATA%\INVedit\logs` if it exists. Start INVedit by double-clicking the exe, wait for the window, then close it.
   Expected: The folder `%LOCALAPPDATA%\INVedit\logs` now exists and contains a file named `invedit-` followed by today's date (yyyy-MM-dd) and `.log`. Opening it shows a line saying INVedit starting with a version number.
   Pass / Fail: ____  Notes: ____

2. Force an error: make a text file, rename it to `bad.inv` (it must not be a real inventory), then open it in INVedit with File open or drag and drop.
   Expected: A dialog titled Error appears with a plain-language message and a line that shows the full log file path (the same path as in step 1). It does not show only a raw stack trace. INVedit stays open and usable after you click OK.
   Pass / Fail: ____  Notes: ____

3. Open the log file from the path shown in the dialog.
   Expected: At the end of the file there is an ERROR entry with the full exception and stack trace for the failure from step 2.
   Pass / Fail: ____  Notes: ____

4. In INVedit, click the toolbar button "Copy diagnostics report" (right side of the toolbar; this app has a toolbar rather than a Help menu). Open Notepad and paste.
   Expected: The pasted text includes the app version, the .NET and OS version, the working directory, "items.txt found: True", "include/ found: True", the log file path, and the most recent log lines (including the error from step 2). It contains no player names and no UUIDs. If the log lines mention a UUID it appears as `<uuid>`.
   Pass / Fail: ____  Notes: ____

5. Open a real (copy of a) world file or `.inv` file normally, then click "Copy diagnostics report" again and paste.
   Expected: The report still has no player name, no UUID and no item or world contents.
   Pass / Fail: ____  Notes: ____

6. Close INVedit. In a command prompt, change to the exe's folder and run `INVedit.exe --selftest --log C:\Temp\selftest.log` (create `C:\Temp` first if needed). Then run `echo %ERRORLEVEL%`. Note that no window should open.
   Expected: No window appears. `%ERRORLEVEL%` prints 0. The file `C:\Temp\selftest.log` contains "selftest ok" lines for the logger, the data files and the NBT round trip, and a final "selftest PASSED" line.
   Pass / Fail: ____  Notes: ____

7. Make the self-test fail: rename `items.txt` beside the exe to `items.txt.bak`, then run `INVedit.exe --selftest --log C:\Temp\selftest-fail.log` and `echo %ERRORLEVEL%`. Rename the file back afterwards.
   Expected: No window appears. `%ERRORLEVEL%` prints 1. The log file has a "selftest FAILED: data files load" entry and a final "selftest FAILED" line.
   Pass / Fail: ____  Notes: ____

8. Run `INVedit.exe --diagnostics C:\Temp\report.txt` and then `echo %ERRORLEVEL%`.
   Expected: No window appears. `%ERRORLEVEL%` prints 0. `C:\Temp\report.txt` exists and has the same fields as the clipboard report in step 4, with no player names or UUIDs.
   Pass / Fail: ____  Notes: ____

9. Run `INVedit.exe --diagnostics C:\NoSuchFolder\report.txt` and `echo %ERRORLEVEL%`.
   Expected: No crash dialog. `%ERRORLEVEL%` prints 1 and the log file records a "Failed to write diagnostics report" error.
   Pass / Fail: ____  Notes: ____

10. Rename `items.txt` away again and double-click INVedit.exe normally. Rename it back afterwards.
    Expected: The "Couldn't find file 'items.txt'" dialog appears and also shows the log file path.
    Pass / Fail: ____  Notes: ____

## Overall result

Pass / Fail: ____
Tester and date: ____
Notes: ____

## What scripts cover versus this plan

Scripts (tests/INVedit.Tests, DiagnosticsTests.cs) cover: logger writes, daily file name, 7-day pruning, no throw on bad directory, report fields and absence of player name/UUID, argument parsing, and self-test pass/fail logic. This plan covers the real dialogs, the toolbar button and clipboard, and running the real exe with exit codes.
