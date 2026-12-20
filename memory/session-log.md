# INVedit session log

## 2026-12-18 — Planning the port to current Minecraft Java (cloud Claude session)

### State at end of session
- Task: update Z098 INVedit (https://github.com/Z098/Z098-INVedit, GitHub HEAD e7b6260 "Update README.md") so it works with current Minecraft Java Edition. Original: C# WinForms, .NET Framework 4.8, Minecraft 1.7.4 data. An unfinished May 2024 commit (c52fb1a) began a 1.20.4 migration (item ids changed to strings).
- NO source code was changed and NOTHING on GitHub was changed (only a read-only clone was made in the cloud session).
- The user's own Visual Studio project is elsewhere on their PC; this folder holds only CLAUDE.md and the three *_WORKFLOW.md files plus this memory/ folder. The analysis below was made from a fresh GitHub clone, so verify it against the user's local project (it may differ from GitHub HEAD).
- The user will implement in Claude Code inside Visual Studio on their Windows PC (not in the cloud session). The user will add these documents to their VS project.

### Done
- CLAUDE.md: added rule "Keep the Visual Studio project up to date" (after the Self-update rule); filled the template placeholders for this project. Undecided items are marked "TBD — pending approved update plan".
- Codebase map and an update plan (Opus Plan agent) were produced: see update-plan.md and proposed-doc-edits.md in this folder.
- The workflow documents (PROGRAMMING/TESTING/RELEASE) were NOT edited.

### Decisions made by the user
- Release testing: test locally first; the GitHub workflow on the draft release is the FINAL check before publishing. This reverses "release testing only on GitHub / never locally" in CLAUDE.md, TESTING_WORKFLOW.md and RELEASE_WORKFLOW.md. Replacement text is in proposed-doc-edits.md (not applied yet).
- Model: the manager is Sonnet (session was switched to Sonnet); "Sonnet-manager" wording stays as is.
- GitHub token/access: the user will set it up later, in Claude Code (not in the cloud session). Not done.
- Work location: Claude Code in Visual Studio on the user's Windows PC.

### Known problems in the 1.7-era code (from the code map)
- Offhand (-106) and unknown slots are dropped on save (Inventory.cs:18-21).
- NbtTag.Save uses File.OpenWrite (no truncate) -> stale trailing bytes after a smaller save (NbtTag.cs:91).
- NBT reader supports tag types 1-11 only; LongArray (12) throws; list element types limited to 1-10 (NbtReader.cs:59,80-81). Compound is a Dictionary (key order lost); strings are UTF-8 not Java modified UTF-8; bug NbtTag.cs:189 uses keys[0] instead of keys[i].
- 2024 half-migration: setting a String on a TAG_Short "id" silently changes the tag type (Item.cs:27, EditForm.cs:114, NbtTagValue.cs); items.txt still 1.7.4 numeric; "ench"/"lvl"/Damage are old-format fields.
- Updater: plain HTTP to copy.mcft.net and mirror.mcmyadmin.com, no hash check; Program.cs:25 switch tests args[0]; MainForm.cs:508 local `current` shadows a field; MainForm.cs:567 rethrows in an event handler.
- No logging anywhere; errors only as MessageBox; some exceptions swallowed. No tests. include/ assets loaded relative to cwd and csproj has no CopyToOutputDirectory.

### Open decisions (waiting on the user)
- A: build/test setup. Planner recommends retargeting to modern .NET (net10.0) with a cross-platform Core library + WinForms app + xUnit tests (needs the .NET 10 Desktop Runtime, or self-contained ~70-150 MB). Alternative: stay on .NET Framework 4.8 and build/test only in Visual Studio. In Claude Code on Windows either works.
- A2: packaging (framework-dependent vs self-contained). E: version window (4325-5136 only, or also 3837-4324). F: names/textures read at runtime from the user's own Minecraft jar (recommended) vs other. H: scrub player UUID/name from committed test fixtures. C: confirm canonical GitHub repo (Z098/Z098-INVedit?) and grant GitHub access in Claude Code. C2: GITHUB_TOKEN for the release script.
- Approve the proposed workflow-document edits (proposed-doc-edits.md).
- Confirm: do tests run in an agent's Linux container count as "local"? (moot if everything runs in Claude Code on Windows). Windows-only tests that report "not run" on Linux may conflict with the "no skipped tests" rule.

### Next
1. User answers the open decisions (start with A). 2. Apply approved edits to the workflow documents and finish CLAUDE.md TBDs. 3. Phase 0 of update-plan.md (fixtures from the user's own Minecraft client, setup). 4. Create GitHub issues per phase once GitHub access is set up.

## 2026-12-19 — VS 2026 csproj/designer fix session (local Claude Code session, ended early — VS MCP connection dropped, user restarting)

### Open decisions — user's answers this session
- A (build/test setup): "The vs project should already have that" — user's intent is the existing local VS project already has a working build/test setup; did NOT choose the update-plan's net10.0 Core+WinForms+xUnit split. Treat the current local project structure as the baseline, not the planner's net10.0 recommendation, unless the user says otherwise.
- A2 (packaging): "how vs current packages it" — follow whatever the current/modernized csproj's normal publish/packaging behavior is; no self-contained/framework-dependent decision forced yet.
- C/C2 (GitHub repo + token): "should exist" — user believes GitHub access should already be set up. Verified this session: git remote origin = https://github.com/Z098/Z098-INVedit (matches canonical repo, confirms C). Git-level push/pull/fetch already works via a stored Windows Credential Manager credential (account "Z098", via Git Credential Manager and "GitHub for Visual Studio" — `git ls-remote --heads origin` succeeded). However NO usable GitHub REST API token exists yet: `gh` CLI is not installed (not on PATH in Bash or PowerShell), and `$env:GITHUB_TOKEN` is not set. Windows Credential Manager entries are opaque (DPAPI-protected, usable only by git's credential helper) — the token inside cannot be extracted for API calls (issues, PRs, releases, Actions). C2 is therefore still NOT done. User was asked to choose between installing `gh` + `gh auth login`, or creating a fine-grained PAT as `GITHUB_TOKEN`, or skipping — user instead said the VS connection had dropped and asked to save progress and restart, so this choice is still unanswered. Ask again next session.
- E (DataVersion window): "include older versions" — user wants the support window wider than the planner's recommended 4325-5136 (1.21.5-26.4) only. Still needs a concrete lower bound confirmed with the user (e.g. does "older" mean down to 3837/1.20.5, the 1.13 flattening era, or all the way back to 1.7.4?) — not yet pinned down.
- F (names/textures sourcing): "determine" — user wants this investigated/decided, not pre-committed to the planner's "read from the user's own Minecraft client jar at runtime" recommendation. Not yet investigated this session.
- H (scrub player UUID/name from fixtures): "determine" — same, needs investigation/decision, not done yet.

### Done this session
- Converted `INVedit.csproj` from the old VS2013/SharpDevelop-era non-SDK format to a modern SDK-style project: `<Project Sdk="Microsoft.NET.Sdk.WindowsDesktop">`, `TargetFramework=net481`, `UseWindowsForms=true`. Removed the non-portable `SourceAnalysisOverrideSettingsFile` path and the x86/x64/AnyCPU platform duplication (now AnyCPU only).
- Fixed resulting build errors in order: duplicate EmbeddedResource items (`EnableDefaultEmbeddedResourceItems=false`), binary resources in .resx needing `GenerateResourceUsePreserializedResources=true` + a `System.Resources.Extensions` PackageReference (net481 needs this package for non-string resx resources), duplicate assembly attributes (`GenerateAssemblyInfo=false`, since `Properties\AssemblyInfo.cs` already has them).
- Reached a clean `dotnet build INVedit.csproj` → "Build succeeded, 0 Warnings, 0 Errors" with include/ textures and items.txt correctly copied to bin\Debug\net481\.
- Added `.gitignore` (excludes `.vs/`, bin/, obj/, user files, etc. — the "repo noise" CLAUDE.md flags).
- Investigated why the WinForms Designer tab won't open for MainForm.cs in VS 2026 (user reports no "Open With"/"Reopen With" option in Solution Explorer either). Tried adding `[System.ComponentModel.DesignerCategory("")]` to MainForm/AboutForm/EditForm/EnchantForm/ItemDataForm to force code-only view as a workaround — this broke the build (~244 `CS0103: InitializeComponent does not exist` errors). Reverted the attribute additions, but the build STILL failed the same way afterward, and separately a `Compile Include=` vs `Compile Update=` mistake for the six *.Designer.cs DependentUpon metadata entries caused an `NETSDK1022 duplicate Compile items` error (only EditForm.Designer.cs and Resources.Designer.cs flagged as duplicates, which is odd and unexplained). Last fix applied: switched those entries to `Compile Update=` (correct for SDK-style auto-glob projects) — this was NOT yet verified with a rebuild before the session was interrupted.
- **Delegated to a background Sonnet agent** (per PROGRAMMING_WORKFLOW.md's moderate-debugging routing) to: (1) confirm no DesignerCategory leftovers remain in the 5 form files, (2) clear stale `obj/`/`bin/` build cache, (3) re-run `dotnet build` to check if `Compile Update=` + clean cache fixes it, (4) if still broken, diff the six Designer.cs files against git to rule out accidental corruption and dig into why only 2 of 6 were flagged as duplicates, (5) fix the real root cause without reverting the SDK-style migration or touching Designer.cs file contents, (6) separately investigate (read-only, no code changes) why the Designer surface itself won't open in VS 2026 — theory to check: custom non-Form controls (`Page.cs`, `ItemSlot.cs`, `DeleteItemSlot.cs`) that MainForm/Page use may have a designer-time-host incompatibility with SDK-style WinForms projects in this VS version, which is a known rough edge in some VS/SDK-style combinations requiring a VS-side workaround rather than a code fix.
- **This agent was still running in the background (agent id acd16644b93217c64 — internal, not for user-facing reference) when the session was interrupted by the VS MCP connection dropping.** Its result has NOT yet been seen. Next session: check whether this agent finished and resume/re-launch as needed; do not assume its outcome.

### Environment note
- The VS MCP tools (`mcp__vs-debug__*`, `mcp__vs-semantic__*`) and `mcp__ide__executeCode`/`mcp__ide__getDiagnostics` disconnected mid-session (their MCP server(s) went away). This is why the user is restarting the session — Claude Code's connection to Visual Studio itself was lost, separate from the INVedit project's own build/designer problems. On restart, verify the VS MCP connection is back before relying on it again.

### Next
1. Check on / resume the background csproj-fix agent (acd16644b93217c64) — see if it finished fixing the build and found a root cause for the Designer-tab issue.
2. Re-ask the user to choose a path for GitHub API access (install `gh` + `gh auth login`, vs. a fine-grained PAT as `GITHUB_TOKEN`) — they were asked but the session ended before they answered.
3. Pin down E (how far back the DataVersion window should go) with a concrete option list.
4. Investigate F (names/textures sourcing) and H (fixture UUID/name scrubbing) — not yet started.
5. Once build+designer are confirmed fixed, continue with the update-plan.md phases per the user's "A: should already have that" steer (re-check whether the planner's net10.0 Core/App/Tests split still applies, or whether the user wants to keep the current single-project net481 structure the csproj fix produced).

## 2026-12-19 (later)
- User decided E = all five format eras (1.7-26.4), each read and saved in its own era's format; recorded in update-plan.md section 1 and 2.
- User said PLAN approved (update-plan.md status line updated).
- Open decisions remaining: A, A2, C2 (GitHub API token), F, H.
- Fixes to csproj/designer build are still unverified.

## 2026-12-19 (later) — Phase 2 started
- Doc edits (Workflow tool rules, 4-agent cap) committed as 261330a. Decision A: net481 xUnit test project (tests/INVedit.Tests).
- Phase 2 NBT engine workflow running: run id wf_b3566a24-bad (4 agents: implement, tests, Opus review, fix+test). Script: C:\Users\Curtis\.claude\projects\F--Projects-vs2026-Z098-INVedit\0d924321-0258-4d5c-a3a2-f828212302cd\workflows\scripts\phase2-nbt-engine-wf_b3566a24-bad.js (resume with resumeFromRunId). Results uncommitted until reviewed.
