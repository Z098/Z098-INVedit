# Roadmap

Goal: update Z098 INVedit from Minecraft 1.7.4 to current Minecraft Java Edition (26.4),
reading and saving every inventory format era in its own format. Full detail is in
`memory/update-plan.md`.

## Supported format eras (revised 2026-12-20 from the real fixtures)

- Era A: Minecraft 1.7 (no DataVersion; numeric short id, `Count` byte, `Damage` short)
- Era B: 1.8 to 1.12 (string ids, still `Damage`; offhand slot -106 from 1.9)
- Era C: 1.13 to 1.20.4 (flattened ids, no `Damage`, `tag` compound)
- Era D: 1.20.5 to 1.21.4 (`count` Int, item `components`)
- Era E: 1.21.5 to 26.4.1 (`equipment` compound; DataVersion 5141 has no `Data.Player`
  in `level.dat`, the player is only in `players/data/<uuid>.dat`)

Detection bands by DataVersion: below 1519 is B, 1519-3836 is C, 3837-4324 is D, 4325 and
up is E. Only 1343, 3700, 4189 and 5141 are verified by real files. Files from an era the
build does not edit, or newer than 26.4.1, are refused: they are never opened for saving.
Files are saved in the era they were read in; nothing is upgraded.

## Versions

The app version lives in `Properties/AssemblyInfo.cs`. A version is released only when the
user asks. Later versions are proposals the user can change.

- **v1.1.0 (released 2026-12-20; 1.7 format only):** diagnostics, UI scaling, Segoe UI Bold
  count font, keep-in-front option, worlds folder setting, separate "Save to world" with
  timestamped backups, editor fixes, release tooling.
- **v1.2.0 (planned, approved 2026-12-20):** era framework (one adapter per era, a
  version-neutral stack that keeps unknown tags), safe save (refuse unknown, newer or
  mismatched eras), eras A and B editable, offhand slot kept (fixes the dropped-slot bug),
  missing-player handling. Eras C-E are refused with a clear message. Needs richer fixtures
  and a 1.8 world first.
- **v1.3.0 (planned):** era C editable, plus item data sourcing (hybrid: an authored
  catalog of facts in the repo; names and icons read from the user's own Minecraft jar).
- **v1.4.0 (planned):** era D editable.
- **v1.5.0 (planned):** era E editable (armor and offhand in `equipment`).
- **v2.0.0 (proposed):** GitHub Releases self-update and release pipeline hardening.

## Phases

Status key: done, in progress, planned.

- Phase 0, Setup and fixtures: done for v1.1.0. Real test worlds exist for 1.7.10, 1.12.2,
  1.20.4, 1.21.4 and 26.4.1 and stay off GitHub; a gitignored private fixtures folder
  (filled by `tests/setup-fixtures.ps1`) and a no-user-data scan are in place;
  `tests/make-test-kit.ps1` and `tests/copy-host-worlds.ps1` support testing on another
  computer. Richer items (enchanted, named, book, skull, offhand, armor, ender chest) and a
  1.8 world are needed before v1.2.0 starts.
- Phase 1, Modernize build: done. SDK-style net481 project builds with 0 warnings.
- Phase 2, NBT engine: done for v1.1.0. Byte-identical round trip passes on all five worlds.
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
