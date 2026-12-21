# Update plan: port Z098 INVedit to current Minecraft Java Edition

Status: user approved the plan on 2026-12-19 with decision E resolved as below; decisions A, A2, C2, F, H remain open; no implementation has started. (Originally a DRAFT by the Opus Plan agent on 2026-12-18, condensed here.) User chose to implement in Claude Code on Windows (Visual Studio). Note: the research behind the target version came from secondary sources (wiki, patch-note sites) and the code analysis from a GitHub clone; fixtures captured from the user's own client (Phase 0) and the user's local project are the source of truth wherever they disagree.

## 1. Target
- Current Java release as of 2026-12-18: Minecraft Java Edition 26.4 "Deep Freeze", released 2026-12-08, DataVersion 5136 (yearly "26.x" scheme since 26.1; the game ships unobfuscated and needs Java 25). Sources: patchbot.io 26.4 article; BisectHosting 26.4 overview; minecraft.wiki Data_version, Java_Edition_26.1-snapshot-1.
- Difficulty: moderate to high; a rewrite of the data layer, not a patch.
- Format changes to handle: (1) 1.13 flattening: namespaced string ids, no damage variants. (2) 1.20.5 (DataVersion 3837): item stacks are {id, count:int, components:{...}}. (3) enchantments: minecraft:enchantments is a direct {id:level} map. (4) 1.21.5 (DataVersion 4325): player armor and offhand move out of Inventory into an `equipment` compound (head/chest/legs/feet/offhand; -106 -> equipment.offhand, 100 -> equipment.feet). (5) text components (custom_name, lore, book pages) are NBT text components (String, List or Compound), not JSON strings (from memory, 1.21.5; confirm with fixtures).
- Component shapes: damage (Int); enchantments / stored_enchantments (map id->Int); custom_name, item_name, lore (text components); profile (String or {name,id:int[4],properties}); dyed_color; written_book_content {title:{raw,filtered?}, author, generation, pages:[{raw,filtered?}], resolved}; writable_book_content {pages:[{raw}]}.
- Singleplayer player is still embedded in level.dat under Data.Player and overrides playerdata/<uuid>.dat. EnderItems is a 27-slot list.
- 26.1 made conflicting stacks load as empty (count above max_stack_size; max_damage with stack size above 1), so the editor must validate, not just write.
- User-decided support window (2026-12-19): ALL five format eras, each read and saved in its own era's format (never upgraded), with per-era reader/writer adapters over a shared item model:
  - Era 1: Minecraft 1.7-1.8, no DataVersion field (detect by its absence + numeric ids); numeric ids, Damage, ench; slots 0-35 and 100-103.
  - Era 2: 1.9-1.12, DataVersion ~100-1343; adds offhand slot -106; numeric ids still.
  - Era 3: 1.13-1.20.4, DataVersion 1519-~3700; flattening: string ids, no damage variants, string enchant ids; name/lore are JSON strings in tag.
  - Era 4: 1.20.5-1.21.4, DataVersion 3837-~4189; {id,count,components}; armor/offhand still in Inventory.
  - Era 5: 1.21.5-26.4, DataVersion 4325-5136; equipment compound; NBT text components; 26.1 load-time stack validation.
  - Newer than 26.4: read-only until fixtures pass.
  - Boundaries are from memory and must be verified against real fixtures from each version. Each era needs its own fixtures (Phase 0), and the catalog must cover 1.7-26.4 including a numeric-id to string-id table.
  - The unfinished 2024 1.20.4 migration commit (c52fb1a) is absorbed into era 3.
  - Effort is roughly 3x the single-era window.

## 2. Decisions needed (planner's recommendation)
- A build/test location: (1) all in Visual Studio on Windows; (2) Mono on Linux logic tests; (3) retarget to modern .NET (net10.0 / net10.0-windows) with a cross-platform Core library tested with `dotnet test`. Recommended (3). In Claude Code on Windows, (1) and (3) both work.
- A2 packaging: framework-dependent zip needing the .NET 10 Desktop Runtime (recommended, plus start-up check) vs self-contained single file (~70-150 MB).
- C/C2 GitHub: confirm canonical repo; user sets GITHUB_TOKEN in Claude Code (fine-grained PAT: Contents RW, Actions RW, Issues R, this repo only).
- E (DECIDED 2026-12-19: all five eras, 1.7-26.4; see section 1 for the era list). E window text: all five eras, each read and saved in its own format; newer than 26.4 is read-only until fixtures pass. F names/textures from the user's own client jar at runtime (EULA forbids redistributing Mojang assets); remove the 1.7 include/ PNGs and Resources.resx sprites going forward. G install the .NET SDK where agents run (only relevant outside Claude Code on Windows). H scrub player UUID/name from fixtures before committing.

## 3. Target architecture
- Solution layout: INVedit.sln; Directory.Build.props (single <Version>); src/INVedit.Core (net10.0: Nbt, Model, Saves, Catalog, Diagnostics, Update); src/INVedit (net10.0-windows WinForms UI only, JarAssetSource); tests/INVedit.Tests (xUnit, fixtures/, Builders/); tests/run-tests.ps1 and .sh (write tests/logs/<timestamp>.log, non-zero exit on failure); tests/human/; tools/catalog-gen; release/release.ps1; .github/workflows/release.yml; reviews/; memory/. SDK-style projects glob source files, so fewer entries drift; every project must be in INVedit.sln (VS rule).
- Data sourcing: catalog (ids, default max_stack_size/max_damage, enchantment ids with max_level and supported items) generated by tools/catalog-gen from server.jar's data generator (java -DbundlerMainClass=net.minecraft.data.Main -jar server.jar --reports --server) and committed as catalog-<dataVersion>.json (facts only). Names (lang/en_us.json) and icons (textures/item/*.png) read at runtime from the user's own client jar (%APPDATA%\.minecraft\versions\<ver>\<ver>.jar or a chosen path), cached under %LOCALAPPDATA%\INVedit\cache\<ver>. Fallback: name from id and a generic icon.
- Item model: ItemStack wraps an owned NBT compound with typed accessors (Id, Count, Damage, Enchantments, StoredEnchantments, CustomName, Lore, Profile, DyedColor, WrittenBook, WritableBook). Unknown components pass through unchanged; setters write the correct NBT type and changing a tag's type is a hard error. ItemValidator applies the 26.1 load-time rules.
- Player model: PlayerInventory = Main[0..35] (hotbar 0-8, main 9-35) + Equipment{head,chest,legs,feet,offhand} + EnderItems[0..26]. Unedited slots and other equipment keys (body, saddle, mainhand) are kept as-is; nothing is discarded. UI adds an offhand slot and an Ender Chest tab.
- Save navigation: level.dat -> Data -> Player (offer playerdata/<uuid>.dat if missing); playerdata/*.dat root. DataVersion from Data.DataVersion / Player.DataVersion; DataVersionPolicy returns Editable, ReadOnlyTooNew or RefuseTooOld.
- Safety: refuse to save while session.lock is held; timestamped backup before every save in <world>\INVedit-backups (keep last 10); serialize to a temp file, read back and compare structurally, swap with File.Replace; open+save of an unmodified file must give a byte-identical decompressed payload (ordered compounds, exact types); detect and preserve GZip/zlib/uncompressed.
- Diagnostics: rolling log %LOCALAPPDATA%\INVedit\logs\invedit-<date>.log (7 days; every caught exception logged); Help -> Copy diagnostics report; headless `INVedit.exe --selftest [--log path]` (exit 0/1); `--diagnostics <file>`.
- Self-update: GitHub Releases latest (HTTPS, unauthenticated, User-Agent INVedit-updater); tag v<MAJOR.MINOR.PATCH>; assets INVedit-v<ver>.zip, INVedit-v<ver>.zip.sha256 (format "<hex>  INVedit-v<ver>.zip"), test bundle INVedit-v<ver>-tests.zip (ignored by the updater); verify SHA-256, stage, restart with --apply-update <staging> --wait-pid <pid>, rename running files to *.old, copy new, relaunch, roll back on failure. Old mirrors and the -update/-finish code are removed (removes the args[0] bug). A same-release checksum protects against corruption, not a compromised repo; code signing could be added later.

## 4. Phases (each: Explore -> implement -> code review written to reviews/<phase>-<shortsha>.md -> fix and re-review -> run tests -> exit criteria -> GitHub issue updated -> memory saved)
- Phase 0 Setup: memory folder, CLAUDE.md, approved doc edits, .gitignore (.vs/), fixture capture in the user's own 26.4 and 1.21.5 clients (world "INVedit-Fixture" with specific items in hotbar, armor, offhand, ender chest; a written book, a named+dyed item, a player head, an enchanted book), scrub tool for UUID/name. Human plan the Phase 0 fixture-capture guide (old tests/human/00-capture-fixtures.md, in git history; re-create when Phase 0 resumes). Issue #1.
- Phase 1 Modernize build (no behaviour change): new SDK-style projects Core/App/Tests, Directory.Build.props, move NBT/ and Utility/ to Core, drop the SharpDevelop SourceAnalysis path and x86/x64 confusion (AnyCPU), rewrite INVedit.sln, keep include/** as PreserveNewest until Phase 7. Human check: builds and runs in VS, opens an old 1.7 file. Issue #2.
- Phase 2 NBT engine: LongArray (12); lists of IntArray/LongArray/lists; empty list with End type; unknown type -> NbtFormatException with offset; modified UTF-8 (NUL as C0 80, surrogate pairs); ordered compounds; keys[i] regression; TryGet; GZip/zlib/none detection; truncation regression (smaller tree over larger file); byte-identical round trip of every fixture (DEFERRED: Fixture_RoundTripsByteIdentical is wired to tests/fixtures/**/*.dat|*.inv but is a no-op until fixtures are captured via the Phase 0 fixture-capture guide (old tests/human/00-capture-fixtures.md, in git history; re-create when Phase 0 resumes); do not mark Phase 2 complete until it runs on real fixtures). Issue #3.
- Phase 3 Diagnostics: logger, --selftest, --diagnostics; fix ItemSlot LostFocus leak and MainForm :567 rethrow. Human: copy diagnostics report, check log. Issue #4.
- Phase 4 Save I/O and safety: DataVersionPolicy boundaries (4324 refused, 4325 and 5136 editable, 5137 read-only), path resolution, session.lock refusal, backup + prune to 10, verify step catches corrupt serializer, File.Replace keeps original on failure, unknown root fields preserved. Issue #5.
- Phase 5 Item model: parse every fixture stack; Count above max stack rejected; max_damage with stack above 1 rejected; type-preserving setters; unknown components survive; text components round-trip in String/List/Compound forms; enchantment edit keeps other components. Issue #6.
- Phase 6 UI rewiring: 36 slots, equipment incl. offhand, Ender Chest tab, DataVersion banner, read-only mode, never discard; new offhand icon (own drawing). Human: edit a fixture copy, save, load in Minecraft 26.4, verify every slot. Issue #7.
- Phase 7 Data sourcing: catalog-gen, JarAssetSource, remove ~678 Content entries/include files, add catalog JSON as EmbeddedResource; tests with a synthetic jar (own PNG + lang JSON, no Mojang files); every fixture id in catalog. Human: icons/names with a real jar, fallback without. Issue #8.
- Phase 8 Editors: enchantments (Int levels, stored_enchantments on books), books (written_book_content title<=32, generation, pages {raw}; writable plain strings), name/lore/profile/dye; custom_name preserved when unedited. Human: create each item kind and load in 26.4. Issue #9.
- Phase 9 Self-update: parse canned GitHub JSON, ignore -tests.zip/prereleases/drafts, version compare, SHA mismatch aborts leaving no changes, installer swap + rollback, HttpMessageHandler stub (no network). Human: update from a real pre-release/draft. Issue #10.
- Phase 10 Release pipeline (run only when the user asks): release/release.ps1 (Validate, version from Directory.Build.props, build, local test gate, zip + sha256, push, draft release via API, upload, trigger workflow, report; dry-run mode; token from GITHUB_TOKEN env), .github/workflows/release.yml (workflow_dispatch only; windows-latest; download, checksum, extract, --selftest + prebuilt test bundle, tag, publish, verify; never builds; USER CONSTRAINT 2026-12-19: minimize Actions minutes: one job, timeout-minutes ~10, concurrency group cancelling duplicate runs, no matrix, no schedule, no push/PR triggers, no re-runs without user okay), Pester tests for Validate. Issue #11.
- Per-era note (E decided, all five eras): Phase 2 (NBT engine), Phase 5 (Item model) and Phase 6 (UI) must be per-era adapters over a shared item model, and Phase 0 fixtures cover all five eras (not only 4325-5136).
- Windows checkpoints (human steps) in phases 1, 3, 6, 7, 8, 9. Coverage goals: >=90% Nbt/Saves, >=80% Model.

## 5. Risks and mitigations
- Corrupting worlds: version window, refusal, session.lock check, backups, verify-before-replace, byte-identical round trips, preserve unknown data, in-game verification each phase, UI warning to close the world first.
- Format churn (about 4 drops a year): DataVersionPolicy + per-version adapters; catalog regenerated by script; new versions read-only until fixtures from that version pass.
- Secondary-source research: user's own fixtures win.
- Asset licensing: no Mojang textures/names shipped.
- WinForms on .NET 10: resx entries checked (no BinaryFormatter types); High-DPI SystemAware; validate the designer in VS.
- Self-update trust: HTTPS + SHA-256; optional signing later.
- Data generator needs Java 25 + server.jar: run by the user or by an agent only with permission; output committed.

## 6. Rule-compliance notes
- All rules in CLAUDE.md/PROGRAMMING/TESTING/RELEASE are covered per phase (review before tests, tests pass before moving on, test scripts + human plans, diagnostics, self-update, VS-sync checked at every review and by the Phase 1 build, memory saved each phase, releases only on request).
- Flags: Windows-only tests that report "not run" on Linux may count as skipping (alternative: run them only in the Windows suite); "locally" must be defined (Claude Code on Windows resolves it).

## 7. Sources
patchbot.io Java Edition 26.4; bisecthosting.com 26.4 overview; minecraft.wiki: Data_version, Java_Edition_26.1/Development_versions, Java_Edition_26.1-snapshot-1, Player.dat_format, Java_Edition_25w03a, Data_component_format, Tutorial:Running_the_data_generator; github.com/MinecraftCommands/wiki pull 9; minecraft.net/en-us/eula.

## 8. Decisions of 2026-12-20 (supersede the era list above where they differ)
- Eras A (1.7), B (1.8-1.12), C (1.13-1.20.4), D (1.20.5-1.21.4), E (1.21.5-26.4.1); see
  ROADMAP.md for details. String ids start at 1.8. 26.4.1 (DataVersion 5141) has no
  Data.Player in level.dat.
- One adapter per era over a version-neutral stack that owns the original NBT compound.
- Releases: v1.2.0 eras A and B; v1.3.0 era C plus data; v1.4.0 era D; v1.5.0 era E.
- v1.2.0 refuses eras C-E and anything newer than 26.4.1 (no read-only mode).
- Data: hybrid. Authored catalog in repo; names and icons from the user's own jar.
- User adds richer fixtures and a 1.8 world before v1.2.0. Agent runs the data generator.
- Stay on .NET Framework 4.8.1. Keep today's player-file choice.
