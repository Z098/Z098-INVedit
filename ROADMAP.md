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

Detection bands by DataVersion: below 1519 is B, 1519-3836 is C, 3837-4324 is D, 4325 and
up is E. Files from an era the build does not edit, or newer than 26.4.1, are refused: they
are never opened for saving. Files are saved in the era they were read in; nothing is
upgraded.

Verified by real files (2026-12-21):

- DataVersions 1343, 3700, 4189 and 5141. 1.7.10 and 1.8.9 both have none, so A and B are
  told apart by the item `id` tag type (Short or String). A file with no items needs its own
  rule (open).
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
- **v1.2.0 (planned, approved 2026-12-20):** era framework (one adapter per era, a
  version-neutral stack that keeps unknown tags), safe save (refuse unknown, newer or
  mismatched eras), eras A and B editable, offhand slot kept (fixes the dropped-slot bug),
  missing-player handling. Eras C-E are refused with a clear message. Its prerequisite, richer
  fixtures and a 1.8 world, is done.
- **v1.3.0 (planned):** era C editable, plus item data sourcing (hybrid: an authored
  catalog of facts in the repo; names and icons read from the user's own Minecraft jar).
- **v1.4.0 (planned):** era D editable.
- **v1.5.0 (planned):** era E editable (armor and offhand in `equipment`).
- **v2.0.0 (proposed):** GitHub Releases self-update and release pipeline hardening.
- **Long term (proposed, no version yet):** resource pack support: show item textures and
  names from the user's own resource packs, including custom items a pack defines (custom
  model data or item model). Builds on the v1.3.0 item data sourcing; pack files are read
  locally and never copied into the repository.

## Phases

Status key: done, in progress, planned.

- Phase 0, Setup and fixtures: done. Real test worlds exist for 1.7.10, 1.8.9, 1.12.2,
  1.20.4, 1.21.4 and 26.4.1 and stay off GitHub; a gitignored private fixtures folder
  (filled by `tests/setup-fixtures.ps1`) and a no-user-data scan are in place;
  `tests/make-test-kit.ps1` and `tests/copy-host-worlds.ps1` support testing on another
  computer. Richer items (enchanted, named, book, head, damaged tool, armor, offhand from
  1.12.2, ender chest) and the 1.8.9 world were added and verified on 2026-12-21 (issue #1).
- Phase 1, Modernize build: done. SDK-style net481 project builds with 0 warnings.
- Phase 2, NBT engine: done for v1.1.0. Byte-identical round trip passes on all five v1.1.0 worlds.
- Phase 3, Diagnostics: done (v1.1.0). Log file, `--selftest`, diagnostics report.
- Phase 4, Save I/O and safety: in progress. Timestamped backups are done; DataVersion
  policy, session.lock check and verify before replace are planned (v1.2.0).
- Phase 5, Item model: planned (v1.2.0). Per-era adapters over one shared stack model.
- Phase 6, UI rewiring: planned (v1.2.0 and later). Offhand and armor slots, Ender Chest
  tab, refusal banner.
- Phase 7, Data sourcing: planned (v1.3.0). Item catalog, names and icons from the user's
  own game files.
- Phase 8, Editors: planned (per era). Enchantments, books, names, lore, player heads.
- Phase 9, Self-update: planned (v2.0.0). GitHub Releases updater with SHA-256 check.
- Phase 10, Release pipeline: ships v1.1.0; further hardening planned.

## Open decisions

- Packaging (framework-dependent or self-contained).
- Whether the 1.7 PNGs and `items.txt` already shipped in v1.1.0 stay (licensing question).
- Decided 2026-12-20: names and icons come from the user's own Minecraft jar (hybrid); stay
  on .NET Framework 4.8.1; keep today's player-file choice when both level and player files
  hold a player; the data generator is run here by an agent.
- Decided: real test worlds stay off GitHub; committed generic fixtures contain no
  user-specific data.

## Working rules

Plan first, review before tests, tests pass before the next step, Visual Studio project kept
in sync, GitHub Actions only for releases, lines at most 100 characters, code documented. See
`CLAUDE.md` and the `*_WORKFLOW.md` files.
