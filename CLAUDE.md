# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this
repository.

## Project Overview

Z098 INVedit is a Windows desktop inventory editor for Minecraft: Java Edition, written in C#
with WinForms on .NET Framework 4.8.1. It is a fork of CS-INVedit by Jorch72. Users are
Minecraft players who edit player inventories in `level.dat` / playerdata `.dat` files or
standalone `.inv` files: items, counts, durability, enchantments, written books, and
names/lore.

Version 1.1.0 (first release of this repository) edits the Minecraft 1.7 inventory format
only. Version 1.2.0 (on the `v1.2.0` branch, not yet released) edits 1.7 and 1.8 to 1.12 and
refuses newer formats. The project is being updated step by step to the current Minecraft
Java Edition; the plan is in `memory/update-plan.md` (v1.2.0: `memory/v1.2.0-plan.md`) and
the phases are in `ROADMAP.md`.
Source: github.com/Z098/Z098-INVedit. Public domain (see README).

## Common Commands

- **Build**: `dotnet build INVedit.sln` (or build in Visual Studio). SDK-style net481
  projects; the build must stay at 0 warnings. Debug builds get a `-dev<N>` version suffix.
- **Run**: `bin\Debug\net481\INVedit.exe` after a build (or F5 in Visual Studio). The exe
  runs with no arguments; `--selftest` and `--diagnostics <file>` write diagnostic data.
- **Tests**: `powershell -ExecutionPolicy Bypass -File tests/run-tests.ps1` (builds, runs the
  xUnit suite, writes logs under `tests/logs/`).
- **Single test**: `dotnet test tests/INVedit.Tests --filter "FullyQualifiedName~<name>"`.
- **Release dry run**: `powershell -ExecutionPolicy Bypass -File release/release.ps1 -Version
  1.1.0 -DryRun`. It makes no network calls. A real run only when the user asks.
- **Real-world fixtures**: `tests/setup-fixtures.ps1 -Source <worlds folder>` copies the
  `.dat` files into the gitignored `tests/fixtures-private/`.
- **Test kit for another computer**: `tests/make-test-kit.ps1 -WorldsSource <folder> -Output
  <folder>` (zip by default, `-Unzipped` writes a folder). `tests/copy-host-worlds.ps1` runs
  on the host computer to fetch the worlds for the kit.
- **Lint**: none beyond `.editorconfig` (see the line length rule).
- **Type check**: n/a (the C# compiler does this).

Note: the Visual Studio project must be kept in sync with every change (see Important
Patterns).

## Architecture

### High-Level Structure

WinForms desktop app, loosely layered. Logic that can be tested without a window lives in
small `*Logic` / helper classes; the forms only call them.

- **UI**: `MainForm.cs` (main window, quick-load world lists, update checker, Open and Save
  drop-downs), `Page.cs` (one tab per open file: 36 inventory slots, armor, offhand and an
  Ender Chest inner tab), `ItemSlot.cs` / `DeleteItemSlot.cs` (slot controls with drag/drop
  and the count font), `EditForm.cs` (book editor), `EnchantForm.cs` (enchantment editor),
  `ItemDataForm.cs` (name, lore, color, skull owner editor), `PlayerChooserForm.cs` (player
  file for a world without one in `level.dat`), `SettingsForm.cs` (font size, scale preset,
  keep in front, worlds folder), `AboutForm.cs`.
- **Settings and scaling**: `Settings.cs` (key=value settings file, never throws),
  `ScaleCalculator.cs` (pure scale math), `UiScaler.cs` (applies the scale to forms),
  `CountFont.cs` (Segoe UI Bold item count font).
- **Logic helpers (unit tested)**: `BackupLogic.cs` (timestamped `.backup` files, keeps the
  newest 10), `SaveLogic.cs` (save to world and path decisions), `WorldsLogic.cs` (worlds
  folder and world list), `FrontLogic.cs` (keep-in-front rule), `DeferLogic.cs` (closes a
  drop-down, then runs a dialog from the message queue), `EnchantLogic.cs` (enchantment
  ids), `BookLogic.cs` (book pages and signing), `TabLogic.cs` (open, reload and save of
  tabs), `DragLogic.cs` (what a slot makes of dragged data).
- **Formats**: `Formats/` detects a file's era (`EraDetector.cs`, `DataVersionPolicy.cs`) and
  holds one adapter per editable era (`EraAAdapter.cs`, `EraBAdapter.cs`, shared
  `EraAdapterBase.cs`), including conversion between versions. `BookText.cs` handles JSON
  book pages.
- **Saves**: `Saves/WorldFile.cs` (open, era check, baseline) and `Saves/SafeWriter.cs`
  (lock and changed-file checks, backup, verified temporary file, replace).
- **Diagnostics**: `Logger.cs` (log file), `Diagnostics.cs` (diagnostics report, self test,
  error dialogs), `Inspector.cs` (`--inspect` report without user data), `CommandLine.cs`
  (`--selftest`, `--diagnostics`, `--inspect`, `--log`), `VersionInfo.cs` (release versus dev
  version, informational version).
- **Model**: `Item.cs` wraps an `NbtTag` compound and works through its era's adapter;
  `Model/PlayerInventory.cs` loads and writes the `Inventory` and `EnderItems` lists.
- **Data**: `Data.cs` parses `include/items.txt` (items, groups, enchantments, images) and
  `include/legacy-ids.txt` (numeric id to 1.8-1.12 name). `include/` is copied beside the exe
  by the csproj.
- **NBT**: `NBT/*.cs` (reader, writer, tag classes) with `Utility/` big-endian helpers.
- `Program.cs` is the entry point (also handles the old `-update` / `-finish` self-update
  arguments). `Platform.cs` detects the OS.
- **Release tooling**: `release/release.ps1` and `release/ReleaseLib.ps1` (local build,
  package, draft release with `gh`), `.github/workflows/release.yml` (final check and
  publish; manual trigger only), `reviews/` (review sign-off records), `tests/human/`
  (human test guide and record).

### Task Orchestration Workflow

This project uses a Sonnet-manager orchestration pattern. See `PROGRAMMING_WORKFLOW.md` in
the solution folder for details on how work is routed:
- Simple tasks (code search, routine reviews, simple debugging, low-complexity features) →
  Haiku agents
- Moderate/complex feature implementation, complex code review, moderate debugging → Sonnet
  agents
- Architecture planning → Plan agent (Opus)
- Debugging (difficult) → Plan agent (Opus)

Sonnet acts as manager, managing context, delegating to agents, and synthesizing results.
Opus is the highest model tier used.

Claude Code's Workflow tool (multi-agent scripts) may be used only when the user opts in and
the token cost stays low; see "Using the Workflow Tool" in `PROGRAMMING_WORKFLOW.md`.

### Key Directories

- **Solution folder**: the repository root; holds `INVedit.sln`, `INVedit.csproj`,
  `CLAUDE.md`, `ROADMAP.md` and the three `*_WORKFLOW.md` files. Session memory goes in the
  `memory/` subfolder here.
- `include/`: item data and textures (`items.txt` plus ~700 PNG textures; currently
  1.7.4-era numeric data, and `legacy-ids.txt`).
- `Formats/`, `Model/`, `Saves/`: era detection and adapters, the inventory model, safe save.
- `images/`: UI icons.
- `screens/`: screenshots.
- `NBT/` and `Utility/`: low-level NBT and big-endian helper code.
- `Properties/`: AssemblyInfo (the single version source).
- `tests/`: xUnit project `tests/INVedit.Tests`, test scripts, `tests/human/` (human guide
  and records), `tests/fixtures-private/` (gitignored real worlds).
- `release/`, `.github/workflows/`, `reviews/`: release tooling and review records.
- `memory/`: session log, update plan and notes for continuity.

### Data Model / State Management

Items are NBT compounds (`id`, `Count`, `Slot`, `Damage`, and an optional `tag` holding
enchantments `ench`, display name/lore, book fields, and skull owner) wrapped by `Item`. Era A
(1.7) has a Short `id`; era B (1.8 to 1.12) has a `minecraft:` String `id` and JSON
written-book pages. The catalog is numeric; adapters map it to names. Slots are 0-8 hotbar,
9-35 main, 100-103 armor boots..head, -106 offhand (1.9 and later) and 0-26 in `EnderItems`.
`PlayerInventory` keeps the original lists: unshown entries and unknown keys stay as they are.
A `level.dat` player is at root -> Data -> Player; a player or `.inv` file has it at the root.
A `.inv` also records its era (and version) in the root. Eras C-E (1.13 and later) are
refused. User settings live in `%APPDATA%\INVedit\settings.ini`.

### External Dependencies

- Only `System.Resources.Extensions` (NuGet) plus the .NET Framework assemblies (System,
  System.Core, System.Drawing, System.Windows.Forms). Tests add xUnit and the test SDK.
- Minecraft's own data (item list, textures) is the key external dependency; how it is
  sourced for newer versions is still an open decision (see ROADMAP.md).
- Silk Icons (Mark James) and Minecraft sprites (Mojang) are third-party assets noted in the
  README.

## Important Patterns

- **CLAUDE.md rules**: Rules in this file cannot be contradicted without asking the user
  first. This is the most important pattern to follow.
- **Line length**: every line in project documents, scripts and code is at most 100
  characters; generated files (`*.Designer.cs`, `*.resx`, `bin/`, `obj/`) are the only
  exception; fix lines whenever a file is edited (no mass reformat). `.editorconfig` sets
  `max_line_length = 100`. Markdown tables, code blocks and long URLs cannot wrap and are
  tolerated.
- **Document the code**: XML doc comments on all C# classes and members, why-comments on
  tricky logic, comment-based help on PowerShell scripts and functions; document code
  whenever a file is edited.
- **Issue and feature tracking**: All issues and features are tracked in GitHub. The user
  creates GitHub records at the beginning. Check the repository issues/pull requests for
  context before starting work.
- **Session restore protocol**: On session restore, always check GitHub for any new issues,
  PRs, or updates that may affect current work.
- **Planning before building**: Always create and share a detailed plan with the user before
  starting implementation. Get approval on the approach and architecture before writing
  code.
- **Release gates**: Only release/deploy when explicitly asked by the user. Do not initiate
  releases automatically. A code review must be done before every release.
- **Memory management**: Save session memory and context to the solution folder for
  continuity across sessions.
- **Tool access**: Ask for permission before requesting access to required tools, folders,
  or connections.
- **Code review before testing**: Code must be reviewed (by an agent) before any testing is
  run. Review issues are fixed first, then tests are run.
- **Testing discipline**: Create robust tests for each step. Tests must pass before moving
  on to the next step.
- **Build locally, publish with a workflow**: Release files are built locally, then a GitHub
  workflow is used to publish them. GitHub never builds the release.
- **Where tests run**: Dev builds are tested and run locally. Releases are also tested
  locally first (full automated suite plus human test plans); then the draft release package
  gets a **final check on GitHub** (GitHub Actions, Windows runner) before publishing. GitHub
  is never used to test or run dev work. All tests live under `tests/` and are linked into
  the Visual Studio test project.
- **Test scripts and human test plans**: Every feature needs a testing script. Anything that
  must be done by a human is written up as a testing plan for the human. See
  TESTING_WORKFLOW.md.
- **Diagnostic data**: Every program must provide a way to output diagnostic data (e.g.,
  logging, a diagnostics/debug mode, or a status/health report) so issues can be
  investigated and debugged. Include this when planning and building a program.
- **Self-update**: Every program must be able to update itself (e.g., check GitHub releases
  for a newer version and install it). Include this when planning and building a program,
  and keep it compatible with the release process below.
- **Keep the Visual Studio project up to date**: Every change must keep the Visual Studio
  solution and project files (`INVedit.sln`, `INVedit.csproj`, and any added projects such
  as test projects) in sync — add, remove, or rename entries for source files, resources,
  content/include files, references, and build settings whenever the corresponding files
  change, so the solution always opens and builds cleanly in Visual Studio. This includes
  tests: every test lives under `tests/` and shows in the Visual Studio test project
  (`tests/INVedit.Tests`), including test scripts (`tests/*.ps1`, `tests/release/`) and the
  human test guide (`tests/human/`), linked as non-built items. Release scripts and workflow
  files (`release/`, `.github/workflows/`) are also kept visible in the solution. Check this
  at every review and before every commit.
- **Orchestrator delegates everything**: The orchestrator (Sonnet) never does work directly;
  all work goes through agents running in the background, so the orchestrator is always
  available for user input.
- **Task orchestration workflow**: Follow the Sonnet-manager orchestration pattern. See
  PROGRAMMING_WORKFLOW.md for how work is routed to Haiku (simple tasks), Sonnet (moderate
  tasks), and Opus via the Plan agent (architecture, difficult debugging) based on task type
  and complexity. Multi-agent Workflow tool scripts are allowed only when the user opts in
  and the token cost stays low (see "Using the Workflow Tool" in PROGRAMMING_WORKFLOW.md).

## Common Pitfalls

- **Only eras A and B are edited** (1.7 to 1.12): 1.13 and later, and files whose format
  cannot be told, are refused. Do not open them another way until ROADMAP.md's era exists.
- **Eras differ**: go through the adapters in `Formats/`, never write an id or a book page
  directly. A String `id` in a 1.7 file is unreadable to the game (the 1.1.0 bug), and
  `include/items.txt` is still 1.7.4 numeric, so 1.8-1.12 items added later have no icon.
- **No world lock before 1.13**: for eras A and B only the changed-file check protects
  against a running game.
- **Built-in updater**: it still uses plain HTTP to old mirrors with no integrity check and
  has bugs (the `MainForm.cs` local variable `current` shadows a field); it is slated to be
  replaced by a GitHub Releases updater.
- **Test worlds are private**: real worlds never go into git; they live in the gitignored
  `tests/fixtures-private/`. Committed fixtures must hold no user data.
- **Repo noise**: the committed `.vs/` folder should be cleaned up.

## Testing Strategy

See `TESTING_WORKFLOW.md` in the solution folder for comprehensive testing guidance.

The testing approach includes:
- Automated tests exist: the xUnit project `tests/INVedit.Tests` (a few hundred tests: NBT,
  scaling, settings, backups, save logic, editors, version rules, scripts) and the release
  script self-tests in `tests/release/`. Run both with `tests/run-tests.ps1`.
- Round-trip tests read the real worlds in `tests/fixtures-private/` (gitignored; filled by
  `tests/setup-fixtures.ps1` or the `INVEDIT_TEST_WORLDS` variable) and skip with a notice
  when none exist. Committed fixtures must be generic.
- The single living human test guide is `tests/human/TEST-GUIDE.txt`, rewritten for the
  feature under test (see TESTING_WORKFLOW.md); results go in
  `tests/human/release-v<version>.md`.
- The test kit (`tests/make-test-kit.ps1`) packages the app, copies of the worlds and the
  guide so the human tests can run on another computer.

Key principle: Tests must pass before moving to the next step. Sonnet manages testing tasks,
delegating to Haiku (simple), Sonnet (complex), and Opus (strategy, difficult cases) agents
based on complexity.

## GitHub Integration

- All issues, features, and bugs are tracked in GitHub Issues
- On session restore, check GitHub for new issues, pull requests, or updates
- Reference GitHub issue/PR numbers when committing code
- Keep descriptions in GitHub synchronized with actual implementation status

## Deployment / Release Process

Releases are initiated only when explicitly requested by the user. Do not deploy
automatically.

See `RELEASE_WORKFLOW.md` in the solution folder for the full release workflow. Files are
built locally by the release script, then a GitHub workflow tests them and publishes the
release, including the tag.

The release process follows these steps:
1. **Code review**: Have an agent review the code going into the release; fix any issues
   before continuing
2. **Create release script**: Build a release script that automates the packaging and
   deployment process (only on first release; update as needed for solution changes)
3. **Local release test**: Run the full automated test suite locally on the release build
   and confirm all human test plan items for the release are passed (or explicitly waived by
   the user). Stop on any failure.
4. **Run script (local build)**: `release/release.ps1` builds and packages locally (zip +
   SHA256 + test bundle), pushes the commit, creates a draft GitHub release with the GitHub
   CLI (`gh`, logged in via `gh auth login`; no token variable), uploads the assets, and
   triggers the GitHub release workflow. Its hard gates refuse to continue unless: clean
   tree on master, version matches and tag is free, an APPROVED review record exists in
   `reviews/`, the human test record passes (or is waived in writing by the user), the tests
   pass, and `gh` is installed, logged in, and has the `repo` and `workflow` scopes.
5. **Final check on GitHub**: The workflow downloads the draft package, verifies the
   checksum, and runs the packaged self-test and prebuilt test suite on a Windows runner; if
   anything fails, the release stays a draft.
6. **Publish (workflow)**: Only if the final check passes, the workflow creates the
   annotated tag, pushes it, and publishes the release. GitHub never builds.

Do not publish until the code review is done, local release testing passes, the GitHub final
check passes, and the user explicitly approves.

## Memory and Continuity

Session context and memory should be saved to the solution folder for continuity across
sessions. This includes:
- Design decisions and architectural notes
- Session summaries
- Important context that aids future sessions

When starting a task, create memory of what's being done so that if token limit is hit, the
next session will know what was in progress.

## Troubleshooting

### App won't start / missing items.txt or images
`Program.cs` needs `items.txt` beside the exe and loads `include/` textures from there. The
build copies `include/` next to the exe; if you moved the exe, move the `include/` folder
with it.

### A saved world/inventory looks corrupted or items vanish
Before a save overwrites a `.dat` or `.inv` file, a timestamped backup is written next to it
(`<file>.<yyyyMMdd-HHmmss>.backup`, newest 10 kept, see `BackupLogic.cs`); restore from the
newest one. Offhand and unknown slots are kept. Then check which Minecraft version the file is
from (1.13 and later are refused). The log file (see `Logger.cs`), `INVedit.exe --diagnostics
<file>` and `INVedit.exe --inspect <file>` help to investigate.
