# Z098 INVedit 1.1.0

First release of Z098 INVedit from this repository: an inventory editor for Minecraft
(Java Edition) with a Settings window, safer saving and a built-in diagnostics mode.

## What is new

- **Settings window**: choose the font size, a UI scale preset (100 to 300 percent), whether
  INVedit stays in front of other programs (off by default) and your worlds folder.
- **Save to world**: a separate Save menu item writes the inventory into a world file.
- **Automatic backups**: before every save to a world or player file, INVedit copies the
  file to a timestamped backup next to it. The newest 10 backups are kept. If the backup
  cannot be made, nothing is written.
- **Clearer item counts**: the count uses a Segoe UI Bold font that stays readable at every
  scale.
- **Diagnostics**: errors go to a log file, `INVedit.exe --selftest` checks the install and
  `INVedit.exe --diagnostics <file>` writes a report you can attach to a bug report.
- **Version display**: release builds show a plain version (1.1.0); development builds show
  a `-dev` suffix.

## Fixes

- The Enchantment Editor now uses the correct enchantment ids.
- Written books can be signed correctly in the Book Editor.
- The Save drop-down menu no longer stays on top of the file dialog.
- Saving no longer leaves stale bytes at the end of a smaller file, and it keeps NBT data
  in its original order.
- NBT files with long-array tags no longer make the reader fail.

## Known limitations

- Only the Minecraft 1.7 inventory format can be edited correctly. Newer Minecraft
  versions are not supported yet; do not save their worlds with this version.
- Offhand and equipment slots are not supported; items in them are dropped on save.
- The old built-in updater is still in the app. It uses plain HTTP and is not secure; it
  will be replaced by a GitHub Releases updater in a later version. Download new versions
  from the Releases page instead.
- Windows only.

## Install

1. Download `INVedit-v1.1.0.zip` from the assets below.
2. Unzip it to a folder of your choice.
3. Run `INVedit.exe`. It needs Windows with .NET Framework 4.8.1 or newer.
   Windows 11 includes it; on Windows 10 install it from Microsoft.

## Verify the download (optional)

Download `INVedit-v1.1.0.zip.sha256` too, then in PowerShell run:

    Get-FileHash INVedit-v1.1.0.zip -Algorithm SHA256

The hash must match the one in the `.sha256` file (upper/lower case is ignored).

## Safety note

Files are always backed up before saving to a world. Even so, work on a copy of important
worlds, and close Minecraft before editing a world.

The asset `INVedit-v1.1.0-tests.zip` is the test bundle used by the final release check;
you do not need it.
