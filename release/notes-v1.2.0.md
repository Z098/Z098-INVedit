# Z098 INVedit 1.2.0

INVedit now edits Minecraft 1.8 to 1.12 worlds as well as 1.7, saves more safely and refuses
the files it cannot edit correctly.

## Important fix

**Items added from the item list were lost in 1.7 worlds.** Version 1.1.0 saved the id of
such an item as text, which Minecraft 1.7 cannot read, so the item disappeared when the world
was loaded. New items now get a numeric id. A 1.7 file that still holds text ids written by
1.1.0 has them turned into numbers when you save it, and INVedit tells you how many. Items
the game has already dropped cannot be recovered this way; restore them from the backup made
by 1.1.0 if you have it.

## What is new

- **Minecraft 1.8 to 1.12**: open, edit and save `level.dat`, player and `.inv` files.
- **Offhand slot** for 1.9 and later.
- **Ender Chest** tab, next to the inventory.
- **New inventory** for 1.7 or for 1.8 to 1.12, from the New button. Each tab shows its format.
- **Drag between versions**: an item is converted when the other version has it. Otherwise
  INVedit says what is missing and moves nothing.
- **Safer saving**: the new file is written beside the old one, read back and only then put in
  its place. Nothing is saved if the file changed since it was opened.
- **Player files**: for a world whose `level.dat` holds no player, INVedit asks which player
  file to open.
- `INVedit.exe --inspect <file>` writes a report on how INVedit reads a file, without names,
  ids of players or folders. Add `--log <other file>` to keep it.

## Fixes

- Offhand and unknown slots are no longer dropped when saving.
- The Enchantment Editor no longer fails on enchantments given by commands.
- The Item Editor no longer fails on a player head with a saved skin profile.
- Selecting a book no longer changes it.

## Known limitations

- Minecraft 1.13 and later is not supported yet. Such files are refused and not changed.
- Items added in 1.8 to 1.12 have no picture; they show a short name and are kept as they are.
  Type the full name (for example `minecraft:shield`) in the search box to add one.
- Minecraft 1.7 to 1.12 does not lock its worlds. Close the world before you save to it.
- The old built-in updater is still in the app. It uses plain HTTP and is not secure; it will
  be replaced in a later version. Download new versions from the Releases page instead.
- Windows only.

## Install

1. Download `INVedit-v1.2.0.zip` from the assets below.
2. Unzip it to a folder of your choice.
3. Run `INVedit.exe`. It needs Windows with .NET Framework 4.8.1 or newer.
   Windows 11 includes it; on Windows 10 install it from Microsoft.

## Verify the download (optional)

Download `INVedit-v1.2.0.zip.sha256` too, then in PowerShell run:

    Get-FileHash INVedit-v1.2.0.zip -Algorithm SHA256

The hash must match the one in the `.sha256` file (upper/lower case is ignored).

## Safety note

Files are backed up before they are overwritten. Even so, work on a copy of important worlds.

The asset `INVedit-v1.2.0-tests.zip` is the test bundle used by the final release check;
you do not need it.
