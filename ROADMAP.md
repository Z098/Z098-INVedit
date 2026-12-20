# Roadmap

Goal: update Z098 INVedit from Minecraft 1.7.4 to current Minecraft Java Edition (26.4),
reading and saving every inventory format era in its own format. Full detail is in
`memory/update-plan.md`.

## Supported format eras (decided 2026-12-19)

- Era 1: Minecraft 1.7 to 1.8 (numeric ids, no DataVersion)
- Era 2: 1.9 to 1.12 (adds the offhand slot)
- Era 3: 1.13 to 1.20.4 (string ids, `tag` compound, JSON text)
- Era 4: 1.20.5 to 1.21.4 (item components)
- Era 5: 1.21.5 to 26.4 (`equipment` compound, NBT text components)

Files are saved in the era they were read in; nothing is upgraded. Files newer than 26.4 open
read-only.

## Versions

The app version lives in `Properties/AssemblyInfo.cs`. 1.0.2 was the assembly version
inherited from the upstream project; it was not released from this repository. **v1.1.0 is
the first release of this repository** (no tags or GitHub releases exist yet). Only v1.1.0 is
decided; later versions are proposals the user can change. A version is released only when
the user asks.

- **v1.1.0 (first release; release candidate: tests, human tests and independent review
  passed, 2026-12-20; 1.7 format only):** Phase 3 diagnostics, UI scaling (font size, scale
  presets, Settings window), Segoe UI Bold item count font, "keep INVedit in front of other
  programs" option (off by default; editors always stay above the main window), worlds
  folder setting and empty-list message, separate "Save to world" with timestamped backups,
  Enchantment Editor and Book Editor fixes, release tooling, README note on bringing your
  own test worlds, private fixtures folder. No new Minecraft version support in this build.
- **v1.2.0 (proposed):** Phases 4 and 5: save safety, DataVersion policy, per-era item model;
  opens all five eras.
- **v1.3.0 (proposed):** Phases 6 and 7: UI rewiring (offhand, equipment, Ender Chest), data
  sourcing; all five eras editable.
- **v1.4.0 (proposed):** Phase 8: editors for every era.
- **v2.0.0 (proposed):** Phases 9 and 10: GitHub Releases self-update and release pipeline
  hardening.

## Phases

Status key: done, in progress, planned.

- Phase 0, Setup and fixtures: done for v1.1.0. Real test worlds exist for 1.7.10, 1.12.2,
  1.20.4, 1.21.4 and 26.4.1 and stay off GitHub; a gitignored private fixtures folder
  (filled by `tests/setup-fixtures.ps1`) and a no-user-data scan are in place;
  `tests/make-test-kit.ps1` and `tests/copy-host-worlds.ps1` support testing on another
  computer. More fixtures (for example other worlds per era) can be added any time.
- Phase 1, Modernize build: done. SDK-style net481 project builds with 0 warnings; the test
  project was added in Phase 2.
- Phase 2, NBT engine: done for v1.1.0. LongArray, modified UTF-8, ordered compounds,
  truncation fix, compression detection, net481 xUnit project. The byte-identical round trip
  now runs on the real fixtures and passes on all five worlds (1.7.10, 1.12.2, 1.20.4,
  1.21.4, 26.4.1). Era detection is not written yet and belongs to Phase 5.
- Phase 3, Diagnostics: done (v1.1.0). Log file, `--selftest`, diagnostics report. UI
  scaling added in the same version.
- Phase 4, Save I/O and safety: in progress. Timestamped backups before every save and
  save-failure handling are done in v1.1.0; DataVersion policy, session.lock check and
  verify before replace are planned.
- Phase 5, Item model: planned. Per-era readers and writers over one shared item model.
- Phase 6, UI rewiring: planned. Offhand and equipment slots, Ender Chest tab, read-only
  mode.
- Phase 7, Data sourcing: planned. Item catalog 1.7 to 26.4, names and icons from the user's
  own game files.
- Phase 8, Editors: planned. Enchantments, books, names, lore, player heads, dyed items.
- Phase 9, Self-update: planned. GitHub Releases updater with SHA-256 check.
- Phase 10, Release pipeline: release script and workflow exist and ship v1.1.0; further
  hardening is planned. Local build, local tests, then a single short GitHub check before
  publishing.

## Open decisions

- Packaging (framework-dependent or self-contained).
- Where names and textures come from (no Mojang assets are shipped).
- Decided: real test worlds stay off GitHub; committed generic fixtures contain no
  user-specific data (no scrubbing step needed).

## Working rules

Plan first, review before tests, tests pass before the next step, Visual Studio project kept
in sync, GitHub Actions only for releases, lines at most 100 characters, code documented. See
`CLAUDE.md` and the `*_WORKFLOW.md` files.
