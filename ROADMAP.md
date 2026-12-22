# Roadmap

Goal: update Z098 INVedit from Minecraft 1.7.4 to current Minecraft Java Edition (26.4),
reading and saving every inventory format era in its own format. Full detail is in
`memory/update-plan.md`.

## Supported format eras (revised 2026-12-21 from the real fixtures)

- Era A: Minecraft 1.7 (no DataVersion; numeric Short id, `Count` byte, `Damage` short)
- Era B: 1.8 to 1.12 (String ids, still `Damage`; offhand slot -106 from 1.9)
- Era C: 1.13 to 1.20.4 (flattened ids, `tag` compound; no top-level `Damage`, but `tag.Damage`
  is an Int, present even as 0 on armor, sword and shield)
- Era D: 1.20.5 to 1.21.4 (`count` Int, item `components`)
- Era E: 1.21.5 to 26.4.1 (`equipment` compound; DataVersion 5141 has no `Data.Player`
  in `level.dat`, the player is only in `players/data/<uuid>.dat`)

Detection bands by DataVersion: 100-1343 is B, 1519-3836 is C, 3837-4324 is D, 4325-5141
is E. Below 100 and 1344-1518 (1.13 snapshots) are unknown. Files of an unknown format, from
an era the build does not edit, or newer than 26.4.1, are refused: they are never opened for
saving. Files are saved in the era they were read in; nothing is upgraded.

Verified by real files (2026-12-21):

- DataVersions 1343, 3700, 4189 and 5141. 1.7.10 and 1.8.9 both have none, so A and B are
  told apart by the item `id` tag type (Short or String). A file with no items is told by
  keys that only one era writes (player and `level.dat`), or in a `.inv` by INVedit's era
  marker; otherwise a `.dat` file is refused.
- Offhand is `Slot` -106 (a Byte; the NBT classes read it as 150) in 1.12.2, 1.20.4 and
  1.21.4. 26.4.1 uses `equipment.offhand`, with armor in `equipment.head`, `chest`, `legs`
  and `feet`, and its player is only in `players/data`.
- The ender chest is `EnderItems` in all versions.
- 1.21.4 and 26.4.1 also differ in item data: enchantments have a `levels` wrapper only in
  1.21.4; `custom_name` and book pages are quoted JSON strings in 1.21.4, plain in 26.4.1.
- Limit: heads are covered only as a String `SkullOwner` before 1.20.5; a compound
  `SkullOwner` is not covered.

## Versions

The app version lives in `Properties/AssemblyInfo.cs`. A version is released only when the
user asks. Later versions are proposals the user can change.

- **v1.1.0 (released 2026-12-20; 1.7 format only):** diagnostics, UI scaling, Segoe UI Bold
  count font, keep-in-front option, worlds folder setting, separate "Save to world" with
  timestamped backups, editor fixes, release tooling.
- **v1.1.1 (folded into v1.2.0; decided 2026-12-21, no separate release):** the hotfix for
  items added from the item list being saved with text ids in 1.7 files ships as part of
  v1.2.0, on the `v1.2.0` branch.
- **v1.2.0 (built on the `v1.2.0` branch, not released; human test pending; approved
  2026-12-21):** era framework (one adapter per era, a
  version-neutral stack that keeps unknown tags), safe save (refuse unknown, newer or
  mismatched eras), eras A and B editable, offhand slot kept (fixes the dropped-slot bug),
  missing-player handling. Eras C-E are refused with a clear message. Dragging between tabs
  of different editable eras converts the item when it exists in both. A feature the target
  version lacks is refused with a message, never dropped silently (decided 2026-12-21; applies
  to every pair of editable eras). Its prerequisite, richer fixtures and a 1.8 world, is
  done. The approved plan is in `memory/v1.2.0-plan.md`.
- **v1.3.0 (planned):** era C editable, plus item data sourcing (hybrid: an authored
  catalog of facts in the repo; names and icons read from the user's own Minecraft jar).
  Textures and custom resource packs are part of this release: the app builds a texture
  pack per Minecraft version from the user's own game jar (see Textures below), and
  `--inspect` also prints `Data.Version.Name`.
- **v1.4.0 (planned):** era D editable.
- **v1.5.0 (planned):** era E editable (armor and offhand in `equipment`).
- **v2.0.0 (proposed):** GitHub Releases self-update, an installer for the app, and release
  pipeline hardening. The self-update must work with an installed copy.

## Textures (decided 2026-12-21, revised 2026-12-22)

- INVedit supports texture packs but bundles none. No Mojang textures are shipped. Pixel
  Perfection Legacy is used for testing only (licence unclear): it stays in a gitignored
  folder, never committed or shipped.
- v1.3.0 builds the pack itself. When a world is opened, no texture pack exists for its
  version in `%APPDATA%\INVedit\textures\<version>\` and the game is installed, INVedit
  builds one from the user's own game jar: item, block and entity textures (chests, shulker
  boxes, banners, shield, heads). It is built once per version, with progress shown. Built
  packs are never uploaded or shipped.
- With no game and no pack, the app shows simple placeholder icons. Custom texture and
  resource packs the user picks are supported too, including custom items a pack defines
  (custom model data or item model); pack files are read locally, never copied into the repo.
- Jar search order: the standard `.minecraft\versions\<ver>\<ver>.jar`; MultiMC/Prism
  `libraries\com\mojang\minecraft\<ver>\minecraft-<ver>-client.jar`; then a
  choose-the-jar fallback. The MultiMC path is not yet verified on a real install.
- Version choice: for 1.9 and later read `level.dat` `Data.Version.Name` and `Id`, with the
  DataVersion range as the fallback. 1.7 and 1.8 era files carry neither, so the newest
  installed jar of that era is used.
- Once that works, the old Mojang textures are removed from the repository and the v1.1.0
  downloads are replaced.
- Add a notice that the app is not an official Minecraft product (in the app and README).

## To do, not scheduled to a version

- **Alpha and Beta era support (not currently supported or tested):** Minecraft Alpha,
  Beta 1.x and release 1.0 to 1.6. Today a Beta-style player file with numeric ids opens as
  era A (the 1.7 format) and is labelled "Minecraft 1.7"; this is only covered by a synthetic
  test, and no real Beta world has been tested. Alpha and Indev formats are probably
  unsupported. To do: relabel era A as "Minecraft Beta 1.x to 1.7", add a real Beta world to
  the tests, build a Beta item list from game data, and mention it in the README.

## Phases

Status key: done, in progress, planned.

- Phase 0, Setup and fixtures: done. Real test worlds exist for 1.7.10, 1.8.9, 1.12.2,
  1.20.4, 1.21.4 and 26.4.1 and stay off GitHub; a gitignored private fixtures folder
  (filled by `tests/setup-fixtures.ps1`) and a no-user-data scan are in place;
  `tests/make-test-kit.ps1` and `tests/copy-host-worlds.ps1` support testing on another
  computer. Richer items (enchanted, named, book, head, damaged tool, armor, offhand from
  1.12.2, ender chest) and the 1.8.9 world were added and verified on 2026-12-21 (issue #1).
- Phase 1, Modernize build: done. SDK-style net481 project builds with 0 warnings.
- Phase 2, NBT engine: done for v1.1.0. Byte-identical round trip passes on all five v1.1.0
  worlds.
- Phase 3, Diagnostics: done (v1.1.0). Log file, `--selftest`, diagnostics report. v1.2.0
  adds `--inspect` and logs each open and save step.
- Phase 4, Save I/O and safety: done in v1.2.0 (not released). Timestamped backups,
  DataVersion policy, session.lock check, changed-file check and verify before replace.
- Phase 5, Item model: done for eras A and B (v1.2.0). Per-era adapters over one shared
  stack model; eras C-E follow with their versions.
- Phase 6, UI rewiring: done for eras A and B (v1.2.0). Offhand slot, Ender Chest tab,
  format label, refusal message; later eras may need more.
- Phase 7, Data sourcing: planned (v1.3.0). Item catalog, names and icons from the user's
  own game files; textures built from the game jar or a custom pack, with placeholder icons
  as the fallback.
- Phase 8, Editors: done for eras A and B (v1.2.0), planned for later eras. Enchantments,
  books, names, lore, player heads.
- Phase 9, Self-update: planned (v2.0.0). GitHub Releases updater with SHA-256 check. It must
  also work with an installed copy from the v2.0.0 installer.
- Phase 10, Release pipeline: ships v1.1.0; further hardening planned.

## Open decisions

- Packaging (framework-dependent or self-contained). The v2.0.0 installer's technology is
  not chosen yet; whichever is picked, self-update must work with an installed copy.
- Decided 2026-12-21: Mojang textures are no longer shipped (see Textures above). Still open:
  whether `items.txt` shipped in v1.1.0 stays (licensing question). Decided 2026-12-22: no
  texture pack is bundled.
- Decided 2026-12-20: names and icons come from the user's own Minecraft jar (hybrid); stay
  on .NET Framework 4.8.1; keep today's player-file choice when both level and player files
  hold a player; the data generator is run here by an agent.
- Decided: real test worlds stay off GitHub; committed generic fixtures contain no
  user-specific data.

## Working rules

Plan first, review before tests, tests pass before the next step, Visual Studio project kept
in sync, GitHub Actions only for releases, lines at most 100 characters, code documented. See
`CLAUDE.md` and the `*_WORKFLOW.md` files.
