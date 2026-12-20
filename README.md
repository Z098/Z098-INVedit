Z098 INVedit
============

Z098 INVedit is an inventory editor for the game [Minecraft][1] (Java Edition).

Features
--------

- Edit items, counts, durability, enchantments, names and lore, and written books.
- Open `level.dat`, player `.dat` files and `.inv` files; tabs for several inventories.
- Items are divided into groups; a search box filters them.
- Displays item damage as a bar if possible.
- Quick load from your worlds folder.
- Diagnostics: a log file, `--selftest` and `--diagnostics <file>` for bug reports.

### New in 1.1.0

- **Settings window**: font size, UI scale presets (100 to 300 percent), "keep INVedit in
  front of other programs" (off by default) and the worlds folder to load from.
- **Save to world**: a separate Save menu item writes into a world file. Before every save
  to a `.dat` file a timestamped backup (`<file>.<date>-<time>.backup`) is made next to it.
  The newest 10 backups are kept. If the backup fails, nothing is written.
- **Editor fixes**: the Enchantment Editor uses the correct ids and written books can be
  signed correctly. The item count uses a clearer Segoe UI Bold font at every scale.
- **Diagnostics**: errors are written to a log file; `INVedit.exe --selftest` checks the
  installation and prints the result.
- **Version**: release builds show a plain version such as 1.1.0; development builds show a
  `-dev<N>` suffix.

Requirements
------------

- Windows with .NET Framework 4.8.1 or newer.
  Windows 11 includes it; on Windows 10 install it from Microsoft.

May work with Mono or Wine, but you'll have to test that yourself.

Supported Minecraft versions
----------------------------

Version 1.1.0 edits the **Minecraft 1.7 inventory format only**. Files from newer Minecraft
versions can be opened as NBT but are not edited correctly, so do not save them. Support for
newer versions (up to the current release) is planned step by step; see [ROADMAP.md](ROADMAP.md).

Always work on a copy of a world, or let INVedit make its backup, before editing.

Running the tests (developers)
------------------------------

    dotnet build INVedit.sln
    powershell -ExecutionPolicy Bypass -File tests/run-tests.ps1

`tests/run-tests.ps1` builds, runs the xUnit tests and the release script self-tests.
To run one test: `dotnet test tests/INVedit.Tests --filter "FullyQualifiedName~Name"`.

Test worlds (for developers)
----------------------------

Real Minecraft worlds and inventories are **not** in this repository. If you develop or test
INVedit you must bring your own: copy the worlds or `.inv` files you want to test with into
`tests/fixtures-private/` (`tests/setup-fixtures.ps1 -Source <worlds folder>` does this).
That folder is listed in `.gitignore`, so its contents are never committed. You can also point
the tests at another folder with the `INVEDIT_TEST_WORLDS` environment variable. Tests that
read real worlds are skipped with a notice when neither exists.

Fixtures that you do commit (anywhere else under `tests/`) must be generic and contain no
user-specific data: no real player name, UUID, world name, seed, coordinates or file-system
paths. A test scans committed fixtures for this.

Roadmap
-------

See [ROADMAP.md](ROADMAP.md) for the planned versions and phases.

Licence
-------

It's public domain, do what you want.

### Releasing (maintainers) ###

Releases are built locally with `release\release.ps1 -Version x.y.z` (use `-DryRun` first).
The script refuses to continue unless the tests pass, a code review sign-off exists in
`reviews/`, and the human test record is complete. It then uploads a draft release and a
short GitHub workflow does a final check before publishing. It uses the GitHub CLI
(`gh auth login`, no token variable). See RELEASE_WORKFLOW.md, including the one-time GitHub
CLI setup. Run the tests any time with `powershell -File tests\run-tests.ps1`.

### Exceptions ###

- Silk Icons, by Mark James. (Don't have a link)
- [Minecraft][1] sprites, Mojang.

Other / Credits
---------------

- Thanks to Jorch72 for the CS-INVedit this was forked from
- Thanks to epaGamer for the program icon.
- Thanks to [PhonicUK][2] for the download / update mirror.

[1]: http://minecraft.net
[2]: http://phonicuk.com/
