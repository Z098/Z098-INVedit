Z098 INVedit
=======

Z098 INVedit is an inventory editor for the game [Minecraft][1].

Screenshot will be added with first release.

Features
--------

- Edit enchantments on items.
- Edit written books.
- Loads items from the enclosed files.
- Items are divided into groups.
- Search box to filter items.
- Displays item damage as bar if possible.
- Tabs for editing multiple inventories.
- Quick load and save.
- Automatic updating.

Requirements
------------

- .NET Framework 4.8

May work with Mono or Wine, but you'll have to test that yourself.

Test worlds (for developers)
----------------------------

Real Minecraft worlds and inventories are **not** in this repository. If you
develop or test INVedit you must bring your own: copy the worlds or `.inv`
files you want to test with into `tests/fixtures-private/`. That folder is
listed in `.gitignore`, so its contents are never committed. You can also point
the tests at another folder with the `INVEDIT_TEST_WORLDS` environment
variable. Tests that read real worlds are skipped with a notice when neither
exists.

Fixtures that you do commit (anywhere else under `tests/`) must be generic and
contain no user-specific data: no real player name, UUID, world name, seed,
coordinates or file-system paths. A test scans committed fixtures for this.

Licence
-------

It's public domain, do what you want.

### Releasing (maintainers) ###
Releases are built locally with `release\release.ps1 -Version x.y.z` (use `-DryRun` first), which refuses to continue unless the tests pass, a code review sign-off exists in `reviews/`, and the human test record is complete. It then uploads a draft release and a short GitHub workflow does a final check before publishing. It uses the GitHub CLI (`gh auth login`, no token variable). See RELEASE_WORKFLOW.md, including the one-time GitHub CLI setup. Run the tests any time with `powershell -File tests\run-tests.ps1`.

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
