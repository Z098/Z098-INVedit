# Roadmap

Goal: update Z098 INVedit from Minecraft 1.7.4 to current Minecraft Java Edition (26.4), reading and saving every inventory format era in its own format. Full detail is in `memory/update-plan.md`.

## Supported format eras (decided 2026-12-19)

- Era 1: Minecraft 1.7 to 1.8 (numeric ids, no DataVersion)
- Era 2: 1.9 to 1.12 (adds the offhand slot)
- Era 3: 1.13 to 1.20.4 (string ids, `tag` compound, JSON text)
- Era 4: 1.20.5 to 1.21.4 (item components)
- Era 5: 1.21.5 to 26.4 (`equipment` compound, NBT text components)

Files are saved in the era they were read in; nothing is upgraded. Files newer than 26.4 open read-only.

## Phases

Status key: done, in progress, planned.

- Phase 0, Setup and fixtures: in progress. Fixture-capture plan is in git history (old `tests/human/00-capture-fixtures.md`); real fixtures still need to be captured in the game.
- Phase 1, Modernize build: mostly done. SDK-style net481 project builds clean. Test project added in Phase 2.
- Phase 2, NBT engine: in progress. LongArray, modified UTF-8, ordered compounds, truncation fix, compression detection, net481 xUnit project.
- Phase 3, Diagnostics: planned. Log file, `--selftest`, diagnostics report.
- Phase 4, Save I/O and safety: planned. DataVersion policy, session.lock check, backups, verify before replace.
- Phase 5, Item model: planned. Per-era readers and writers over one shared item model.
- Phase 6, UI rewiring: planned. Offhand and equipment slots, Ender Chest tab, read-only mode.
- Phase 7, Data sourcing: planned. Item catalog 1.7 to 26.4, names and icons from the user's own game files.
- Phase 8, Editors: planned. Enchantments, books, names, lore, player heads, dyed items.
- Phase 9, Self-update: planned. GitHub Releases updater with SHA-256 check.
- Phase 10, Release pipeline: planned, only when requested. Local build, local tests, then a single short GitHub check before publishing.

## Open decisions

- Packaging (framework-dependent or self-contained).
- Where names and textures come from (no Mojang assets are shipped).
- Whether to scrub player UUID and name from test fixtures.

## Working rules

Plan first, review before tests, tests pass before the next step, Visual Studio project kept in sync, GitHub Actions only for releases. See `CLAUDE.md` and the `*_WORKFLOW.md` files.
