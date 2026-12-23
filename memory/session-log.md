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
- Phase 2 NBT engine workflow running: run id wf_b3566a24-bad (4 agents: implement, tests, Opus review, fix+test). Script: %USERPROFILE%\.claude\projects\F--Projects-vs2026-Z098-INVedit\0d924321-0258-4d5c-a3a2-f828212302cd\workflows\scripts\phase2-nbt-engine-wf_b3566a24-bad.js (resume with resumeFromRunId). Results uncommitted until reviewed.

## 2026-12-19 (later) — Phase 3 human test results (user)
- Step 2 (force an error with bad.inv): PASSED. The Error dialog appeared.
- Steps 1, 3-10: no results reported yet.
- Feature request (user, from testing, NOT yet planned): the UI must scale up for higher resolutions. Design direction from the user: the user sets a font size and the UI scales based on that (a user setting, not only automatic DPI scaling). Plan after Phase 3 testing is done.
- Step 1 of the Phase 3 guide is setup, not a test (user). Results table starts at step 2.
- Scaling feature, refined by the user (still not planned): fixed preset scaling sizes, plus a user-settable font size with a default of 12.

## UI scaling review (uncommitted feature)
- Reviewed git diff and new files (Settings, ScaleCalculator, UiScaler, SettingsForm, form edits, csproj/test csproj). No defects found needing code changes: baselines make repeated applies non-compounding, fonts/images/ImageLists are disposed on replace, settings load/save never throw and log, SettingsForm.resx/Designer and the guide (via tests/human glob) are included in the projects.
- Build: 0 warnings, 0 errors. Tests: 170 passed, 0 failed.
- Remaining: user must run tests/human/TEST-GUIDE.txt (visual/drag-drop/multi-form checks). Not committed.

## Human test guide consolidation
- Per user decision, human tests use ONE living guide tests/human/TEST-GUIDE.txt (currently the UI scaling test). Removed 00-capture-fixtures.md, 03-diagnostics.md, 03-diagnostics-guide.txt, 04-ui-scaling-guide.txt. Updated TESTING_WORKFLOW.md, CLAUDE.md, ROADMAP.md, NbtTests.cs comment, update-plan.md, memory note.
- NOTE: 04-ui-scaling-guide.txt was untracked and I deleted it before copying; steps 1-4 and part of 5 were recovered verbatim from a saved tool output, the rest of step 5 and steps 6-10 plus the results table were re-written from the spec. Review TEST-GUIDE.txt. Not committed.

## 2026-12-20 - UI scaling human test results (user, TEST-GUIDE.txt)
- Step 1 (setup): user reports it passed. Remaining steps: no results yet.
- Answered: fixture worlds should be one per era (1.7.10, 1.12.2, 1.20.4, 1.21.4, 26.4), optionally plus first version of each era; scaling test works with any file.

- DECISION (user, 2026-12-20): real test inventories/worlds (fixtures captured from the user's own client) stay OFF GitHub. Only generic, synthetic test inventories may be committed. This resolves H (no scrubbing needed for committed files). Pending: add tests/fixtures-private/ (or similar) to .gitignore when Phase 0 resumes; tests that need real fixtures must skip-with-notice or be local-only, and the release GitHub check must not depend on them.
- DECISION (user, 2026-12-20): committed generic test inventories must contain NO data tied to a specific user (no real player name, UUID, world name, seed, coordinates, paths, or account data). Use placeholders/zeroed UUID and neutral names; add a test that scans committed fixtures for such data.
- TODO (user, 2026-12-20): README on GitHub must tell developers they need to provide their own Minecraft worlds/inventories for real-file testing (real fixtures are not in the repo). Not yet written; README.md unchanged. Include where to put them (the gitignored private fixtures folder) and the no-user-data rule for any generic fixtures they contribute.
- Scaling test: step 2 PASSED (user).
- Scaling test note (user): tested with the 1.7.10 world. Later-version worlds do not display correctly in the app; expected, since the per-era item model and editors (Phases 5, 6, 8) are not built yet. Item Editor fields are empty/disabled unless an item is selected; colour/player boxes use 1.7 numeric ids only. Not a scaling defect.
- Scaling test step 3 (user, 1.7.10 world): a-d PASS. e (Enchantment Editor): user sees no enchantments listed until they check then uncheck 'unsafe/allow' box. f (Book Editor): layout looks right, but signing the book blanks and greys the top two text boxes (title, author). g (About): PASS. Code check (read-only): git diff shows scaling did NOT change the Update/enable logic in EnchantForm.cs or EditForm.cs (only UiScaler.Attach and column-width scaling added), so e and f look like pre-existing behaviour, not scaling regressions. Needs clarification from user: which item was selected and which control was empty (e); whether Signed was checked or unchecked (f). Unchecking Signed blanks and greys title/author by design (EditForm.BoxSignedCheckedChanged); checking it should enable them. Possible fix goes with Phase 8 (editors). Not built.
- Step 3f clarified (user): the Signed toggle gives no clear indication whether it is checked, and the Title/Author text should be KEPT either way (not blanked) when signing/unsigning. Code: boxSigned is a CheckBox with Appearance=Button (pressed look is subtle; unchanged by scaling); EditForm.BoxSignedCheckedChanged clears title/author text and removes the tags on unsign. PLAN (not built): make signed state obvious (e.g. normal checkbox or label 'Signed: yes/no'); keep the title/author text in the boxes when unsigned (greyed but visible) and restore it to the NBT when re-signed. Do with the Phase 8 editors, or earlier as a small fix if the user wants.
- Step 3f corrected (user): CHECKING Signed on a book blanks Title/Author AND greys them, so they cannot be typed in. Blank is expected for a new signature, grey is a BUG (handler enables them, then slot.CallChanged -> MainForm.Change -> EditForm.Update re-evaluates Enabled from item.ID == 387). Suspect: Item.ID setter writes a String onto a TAG_Short id (known 2024 half-migration pitfall, Item.cs:24-28), so the ID/type seen by Update differs from what the handler wrote. Not confirmed (read-only analysis). PLAN: first write a failing unit test reproducing sign -> Update (ID 386 short id -> 387), then fix; fold into Phase 5/8 or as a small standalone fix. Not built.
- Scaling test step 4 (user): font 24. b (editors/About): same issues as step 3 e/f (Enchantment Editor empty until the unsafe box is toggled; signing a book greys Title/Author), no new scaling issues. c-e (type 40 -> 32, type 3 -> 8): PASS (3 becomes 8 confirmed). Step 4 overall: Pass with the same notes. Action a not explicitly reported (assumed done).
- Scaling test step 5 (presets, no compounding): PASS (user).
- Scaling test step 6 (sharp images/text): PASS except one change request (user): the item-count font does not scale up nicely (still crisp). Code: ItemSlot.cs:13-14,46-47 use GenericMonospace Bold 10 pt scaled by factor, drawn as a hand-made outline/shadow via 8 offset DrawString calls (lines 259-273, 314-321) with S() pixel offsets. PLAN (not built): choose a better count font (e.g. a pixel-style/bold sans such as Consolas or Segoe UI Bold, or an embedded blocky font), size it from slot size not factor alone, and draw the shadow/outline with one offset scaled by S(); add a visual check to TEST-GUIDE step 6 at 125/200/300 percent.
- Scaling test step 7 (font 32 at 300 percent): PASS (user).
- Scaling test note (user, step 8 period): INVedit appears to stay in front; user wants that changed. Code check (read-only): no TopMost anywhere in the project; MainForm.OnDragDrop calls BringToFront (only on file drop). Editor/About/Settings windows are shown with Show(this) (owned by the main window, ShowInTaskbar=false), so they always stay above the main window but not above other apps. Need clarification: which window stays in front, over what. Not changed.
- FEATURE REQUEST (user): make 'stay in front' an option in Settings (Settings.cs / settings.ini / SettingsForm). PLAN (not built): add bool setting (e.g. EditorsStayInFront, default = current behaviour: editor/About/Settings windows owned by main window; off = independent windows with own taskbar buttons) and possibly a separate 'main window always on top' (TopMost) checkbox if the user wants it; apply live from OnOK like font/scale; add tests for settings load/save/default/corrupt and a TEST-GUIDE step. Awaiting user choice of which windows the option controls.
- Scaling test step 9 (user): action c (save under a NEW name) gave an error about having to replace/use an existing file. Code (read-only): MainForm.Save refuses to create a NEW .dat (message 'You can't create a new Minecraft level/player file. Select an existing one instead.', MainForm.cs:219-225); only a new .inv can be created; .dat can only overwrite an existing file (with .backup copy). So this is original behaviour, and TEST-GUIDE step 9 was wrong to say 'new name or as a copy' for a .dat. Likely not a scaling defect. TODO: fix guide step 9 (use a new .inv name, or copy the .dat in Explorer first and save over the copy); consider friendlier wording/Save As copy support later. Awaiting user confirmation of file type and exact message.
- TEST-GUIDE step 9 rewritten per user choice: save under a new .inv name (INVedit cannot create a new .dat). Step 9 needs a re-run by the user.
- Scaling test step 9 (user): saving a new .inv worked (PASS with the rewritten wording). Requests/notes: (1) saving to a world (.dat) should be a SEPARATE save option from plain Save/Save As. (2) The drop-down on the Open and Save split buttons 'doesn't work'. Code (read-only): both drop-downs list worlds found in %APPDATA%\.minecraft\saves (MainForm.cs:21,535-576, one entry per folder with level.dat; Save entries call Save(page, level.dat)). If the user's worlds are elsewhere (test worlds are in a Desktop folder; other launchers use other folders) the list is simply empty. Needs confirmation of what the user saw (no arrow menu / empty menu / error). PLAN (not built): add a Settings option for the Minecraft/saves folder (default .minecraft\saves) plus 'Browse'; give 'Save to world...' its own toolbar button/menu item with a clear confirm + backup message; keep Save/Save As for .inv only; also scan the user's saves folder choice for the Open drop-down. Candidate for the Phase 6 UI rewiring or a small earlier task.
- Step 9 fully PASSED (user). Drop-down arrows on Open/Save do nothing on click. Explained (checked read-only): this machine has no %APPDATA%\.minecraft\saves folder, so the lists are empty and a WinForms drop-down with zero items shows nothing. Not a crash; design gap: no empty-state message and no way to choose another saves folder. PLAN: when the saves folder is missing/empty, show a disabled item 'No worlds found in <folder> - set the worlds folder in Settings'; add the saves-folder setting (see previous entry). Not built.
- Scaling test step 10 (settings persist after restart): PASS (user).
- Scaling test step 11 (Cancel changes nothing): PASS (user).
- Scaling test step 12 (Reset to defaults): PASS (user).
- Scaling test step 13 (missing settings.ini): PASS (user).
- Scaling test step 14 (corrupt settings.ini): PASS (user). SUMMARY: steps 2,4,5,7,9,10-14 PASS; 3 and 6 pass with notes; step 8 (drag/drop at 200 percent) result NOT reported. Follow-up list (nothing built): (a) item-count font scaling, (b) 'stay in front' option in Settings, (c) worlds-folder setting + empty-state message + separate 'Save to world', (d) Enchantment Editor empty until unsafe toggled, (e) book Signed greys Title/Author + signed state not visible + keep text, (f) later-version worlds unsupported until Phases 5/6/8, (g) README note on own test worlds, (h) fixtures gitignore + no-user-data scan.
- Scaling test step 8 (drag/drop at 200 percent): PASS (user; reported after the summary). All 14 steps now have results: every step passes; steps 3 and 6 carry the notes above.
- DECISIONS for next build (user, 2026-12-20): item count font = Segoe UI Bold (system font, nothing bundled; fall back to a generic bold sans if missing); 'stay in front' option default OFF (editors independent) with NO extra always-on-top box; plan approved. Order: part 1 (editor bugs, README, fixtures; agent running) then part 2 (count font, stay-in-front setting, worlds folder + empty message, separate Save to world, tests, TEST-GUIDE rewrite).
- DECISION UPDATE (user): the editor/About/Settings windows should ALWAYS be on top of the main window (keep current owned-window behaviour, no 'independent windows' mode). So the Settings option becomes 'Keep INVedit in front of other programs' (TopMost on main window and its owned windows), default OFF. Replaces the earlier 'independent editors' design. Interpretation to confirm with the user if wrong.

## 2026-12-20 - Enchantment/Book editor fixes, README, fixtures scan (v1.1.0, 1.7 format only)
- Enchantment Editor root cause: EnchantForm built ids with `tag["id"] + ""`, which is the tag dump 'TAG_Short("id"): 276', never the value, so no enchantment matched the item (empty names list, "Unknown enchantment" rows) until the unsafe box rebuilt the list from `slot.Item.ID`. Also ChangeLevel compared and wrote ids the same way (duplicates, string ids on 1.7 files). Fix: new EnchantLogic (IdText, SetLevel writes TAG_Short ids), form uses it; duplicate-id warning no longer throws afterwards.
- Book editor: Item.ID setter turned a TAG_Short id into a TAG_String; now keeps the stored type. Signed is a normal checkbox (layout adjusted). New BookLogic.SetSigned; title/author text stays in the boxes (greyed) when unsigned and is written back on re-sign. The greying itself did not reproduce in a form-level test (boxes enable on check); the string-id write and blank-on-unsign were the reproducible faults. Needs a human re-check in the real app.
- Data.Init now clears its tables so it can run more than once (tests and self test share it).
- README: developers bring their own worlds; .gitignore has tests/fixtures-private/; FixtureTests scan committed fixtures for real UUIDs, the Windows user name and user profile paths; private-world test prints a NOTICE and returns when no private folder/INVEDIT_TEST_WORLDS.
- Tests: 183 passed, 0 failed, 0 skipped (was 170 + earlier). Build 0 errors.
- REQUEST (user): test (dev) builds get a '-dev#' suffix on the version (e.g. 1.1.0-dev7); release builds have none. PLAN (not built, queued until the part-2 and release-script agents finish, since it touches INVedit.csproj, AboutForm, diagnostics): Debug builds increment a counter stored in an untracked, gitignored file (e.g. obj/devbuild.txt or .devbuild) via an MSBuild target and set AssemblyInformationalVersion to <AssemblyVersion>-dev<N>; Release configuration (used by release/release.ps1) produces plain 1.1.0 and the script refuses a version containing '-dev'. Show the full version in About, the diagnostics report, the log header and --selftest output. Tests: version formatting helper; release script gate rejects a dev build.

## 2026-12-20 - v1.1.0 part 2: count font, stay in front, worlds folder, Save to world
- Count font: Segoe UI Bold (fallback generic bold sans) via CountFont.cs; size from slot width (14 px per 48 px), outline/shadow offsets from scale, one shared outline routine; brushes/StringFormats now disposed in ItemSlot paint.
- Settings: KeepInFront (default off, bad value -> off + logged) and WorldsFolder (empty = default %APPDATA%\.minecraft\saves resolved at run time, never stored). SettingsForm(Settings) with ApplyTo, Browse, Reset. FrontLogic applies TopMost to main + owned editors; About/Settings shown owned.
- MainForm: Open/Save drop-downs use WorldsLogic (Path.Combine, disabled 'No worlds found' item); plain Save is .inv only (SaveLogic); 'Save to a world file...' item + confirm text, Save(...confirmed) keeps CreateBackup.
- Tests: new tests/INVedit.Tests/Part2Tests.cs; 245 passed, 0 failed (was 183). Build 0 errors, 0 warnings. TEST-GUIDE.txt rewritten for these features (steps 2-15).
- Notes: DrawToBitmap on an unshown ItemSlot crashes the test host, so tests call OnPaint by reflection. Unrelated untracked folders (.github, release, reviews, tests/release) were left out of the commit.

## 2026-12-20 - Release script and workflow built (not yet used)
- Created: release/release.ps1 + release/ReleaseLib.ps1 (gates, packaging, GitHub steps), .github/workflows/release.yml (workflow_dispatch only, 1 job, 10 min, concurrency cancel, contents: write, never builds), tests/run-tests.ps1 (build + dotnet test + release-script self-tests, tests/logs/, RESULT line), tests/release/release.selftests.ps1 (50 checks; Pester v5 is not installed so a plain harness), reviews/README.md (record format). Test project now links the scripts into Solution Explorer. FixtureTests no longer throws when run outside the repo (needed for the prebuilt test bundle on GitHub). Docs D1, D3-D5, D7 applied to RELEASE_WORKFLOW.md, TESTING_WORKFLOW.md, CLAUDE.md; README has a Releasing note; ROADMAP Versions wording fixed (1.0.2 was inherited upstream, v1.1.0 is the first release).
- Gates (refuse with GATE FAILED, non-zero exit): clean tree on master; version and free tag (local + remote); APPROVED review record in reviews/; human record tests/human/release-v<ver>.md all Pass or user's written -WaiveHumanTests; run-tests passes with >=1 test; packaged --selftest passes. First release handled (no tags, no releases).
- Verified locally: self-tests 50/50; full run-tests PASSED (183) on a clean HEAD worktree; prebuilt test bundle passes with `dotnet vstest` (183); packaged --selftest exit 0.
- NOTE: in the shared working tree the test host crashed after CountFontTests (another agent's in-progress Part2/Scaling tests); the gate correctly reported FAILED. Not caused by the release work.
- STILL NEEDED before v1.1.0 can be released (user asked for it): (1) set user env var GITHUB_TOKEN (RELEASE_WORKFLOW.md "Token setup"); (2) a review record reviews/<date>-<scope>-<sha>.md with Verdict: APPROVED for the release commit; (3) tests/human/release-v1.1.0.md with every step Pass (or a written waiver); (4) fix the test host crash; (5) release notes approval; (6) the user explicitly asking for the release. First real run needs the workflow to be on master (push) before dispatch; the script pushes first.
- User note not built: test builds should get a "-dev#" suffix; the release script only accepts MAJOR.MINOR.PATCH.

## 2026-12-20 - '-dev#' test-build suffix built
- Crash after CountFontTests NOT reproduced: 245 passed in 3 consecutive run-tests runs on a clean tree (it was another agent's in-progress edits).
- INVedit.csproj StampVersion/AddVersionStamp targets write obj/<cfg>/net481/VersionStamp.g.cs (AssemblyInformationalVersion). Debug: 1.1.0-dev<N>, N from gitignored .devbuild at the repo root, incremented only when sources changed (not on up-to-date or design-time builds; missing/corrupt file restarts at 1). Release: plain 1.1.0.
- VersionInfo.cs (Version, InformationalVersion, IsDevBuild) used by About, diagnostics report, log header, --selftest log. release.ps1 gate Assert-ReleaseExeVersion refuses a '-dev' or non-matching exe. Tests: 260 xUnit + 54 release self-tests pass in Debug and Release.

## 2026-12-20 - Release script switched from a hand-made GITHUB_TOKEN to the GitHub CLI (gh)
- User expected `gh`. ReleaseLib.ps1 now does ALL GitHub access through gh: `gh api` (releases list/latest, closed issues), `gh release create --draft --target <sha> --notes-file`, `gh release upload`, `gh workflow run release.yml -f version -f release_id`, `gh run list` / `gh run view` to wait. Repo slug still comes from the git origin remote. No GITHUB_TOKEN env var is read or required; Write-RelLog scrubs token-shaped strings (gh*_ / github_pat_). git push / ls-remote still use git (its own credentials; `gh auth setup-git` can make that use the gh login).
- Choke points: Invoke-GitNetwork and Invoke-GhNetwork (refuse in dry-run, count NetworkCalls). Invoke-GitHubApi is now a thin `gh api` wrapper over Invoke-GhNetwork. Test hooks: $script:Rel.Gh (mock runner) and $script:Rel.GhFound.
- New gate 4b (Assert-GhReady, after gate 4, before build/push): gh on PATH (gate 'gh'), `gh auth status` succeeds (gate 'gh-auth', tells the user to run `gh auth login`), scopes include repo and workflow (gate 'gh-scopes', tells the user `gh auth refresh -s workflow`); undeterminable scopes only warn. A dry-run checks only that gh is on PATH and makes no gh call (login/scope check contacts GitHub, so it is real-run only).
- First release: 404 / "no releases found" from `releases/latest` = none; other failures still throw.
- Self-tests rewritten around a mocked gh runner (gh missing, not logged in, missing workflow/repo scope, undeterminable scopes, dry-run makes zero gh/git calls, first release, draft/upload/dispatch/wait argument checks, token scrubbing). Docs updated: RELEASE_WORKFLOW.md (GitHub CLI setup), CLAUDE.md, README, proposed-doc-edits D7. Workflow release.yml unchanged (it already uses the built-in Actions token via GH_TOKEN; nothing depends on the local env var).
- Still needed before v1.1.0: review record, human test record, user's explicit go; the real run has never been executed against GitHub (the first real run is the first live test of the gh calls; the draft id lookup after `gh release create` and `gh release upload` on a draft tag are the least-proven steps).

## 2026-12-20 - Real fixtures wired, test kit
- tests/setup-fixtures.ps1 -Source <worlds folder> copies level.dat + playerdata/players *.dat per world into gitignored tests/fixtures-private/<world>/ (idempotent; refuses non-ignored or outside-repo destination; prints file names only). tests/make-test-kit.ps1 -WorldsSource -Output builds Debug and writes INVedit-testkit-<InformationalVersion>.zip (app, worlds/<name>/ full copies, TEST-GUIDE.txt, README-TESTKIT.txt) outside the repo; the zip holds real player data and is never committed.
- Fixture_RoundTripsByteIdentical and PrivateWorlds_LoadAsNbt now run against tests/fixtures-private or INVEDIT_TEST_WORLDS (placeholder when absent). Result for 1.7.10, 1.12.2, 1.20.4, 1.21.4 and 26.4.1 (10 files): all load and re-serialize byte-identical (decompressed payload). No era-detection code exists yet, so nothing asserted for it.
- Setup-script tests added (FixtureTests.cs). TEST-GUIDE.txt made path-neutral (kit exe, worlds\1_7_10 copy). 271 tests pass.
- PENDING (user, later): user will add a Y: drive and give a folder there for the other test computer; then re-run tests/make-test-kit.ps1 -Output <that folder> (kit currently only on the Desktop folder, 1.1.0-dev6).
- UPDATE (user): for the other test computer, put the testing files DIRECTLY in the folder the user will give (on the Y: drive), not a zip. PLAN (not built): add an -Unzipped (or -NoZip) mode to tests/make-test-kit.ps1 that writes the same layout (app files, worlds\<version>\, TEST-GUIDE.txt, README-TESTKIT.txt) straight into the target folder, refreshing the app/guide files on each run but never overwriting worlds the user already modified there (skip existing world folders unless -RefreshWorlds). Waiting for the Y: drive folder path.

## 2026-12-20 - Test kit -Unzipped mode
- tests/make-test-kit.ps1 gained -Unzipped (writes app files, worlds\<version>\, TEST-GUIDE.txt, README-TESTKIT.txt straight into -Output, no zip; zip stays the default) and -RefreshWorlds. Each -Unzipped run refreshes app files, guide and README; an existing worlds\<version> folder is skipped (printed "world skipped") unless -RefreshWorlds ("world refreshed"); new ones print "world created". Source worlds never modified; output inside the repo still refused. README-TESTKIT.txt now says no Visual Studio or .NET SDK needed (Windows + .NET Framework 4.8+) and to use a COPY of a world.
- Test added: MakeTestKitUnzippedTests (FixtureTests.cs; temp dirs, tiny fake worlds). 272 tests pass, release self-tests 65/65.
- Ran for real into the folder the user named on the shared Z: drive (vmaccess\INVedit): app, five worlds (1_7_10, 1_12_2, 1_20_4, 1_21_4, 26_4_1), guide, README; 83.7 MB. Copied exe --selftest exit 0. Re-run the same command to refresh app files without touching worlds the user has modified.

## 2026-12-20 - Test kit layout: build\ subfolder
- make-test-kit.ps1 (-Unzipped and zip) now writes TEST-GUIDE.txt + README-TESTKIT.txt at the top, worlds\<version>\ at the top (kept unless -RefreshWorlds), and the app in build\ (refreshed each run). -Unzipped removes only the known app files/folders of the old flat layout from the top level and reports it. TEST-GUIDE.txt and README updated (run build\INVedit.exe). MakeTestKitUnzippedTests extended (layout, old-flat cleanup keeps unknown files). 272 tests, release self-tests 65/65. Re-run for real into vmaccess\INVedit: old flat files removed, five worlds untouched, build\INVedit.exe --selftest exit 0.

## 2026-12-20 - copy-host-worlds.ps1 (fetch worlds from the host computer)
- tests/copy-host-worlds.ps1 is RUN ON THE HOST (the VM cannot see the real Minecraft folders; never run for real here, only tested against a fake MultiMC tree). It reads 'Minecraft folder on Z098.txt' (next to it); each line is normally the EXACT world folder (contains level.dat) and is copied as-is to <Destination>\worlds\<folder name>. Fallbacks: a saves folder (every world under its own name) or a MultiMC instance folder (version from -VersionOverride, 'path = x' line override, mmc-pack.json net.minecraft, instance.cfg IntendedVersion, else folder name with a warning; duplicate versions become <version>_<leaf>). ' = name' on a world/saves line renames. The user's list file is never edited.
- Full copy leaves out session.lock and *.tmp; -SmallOnly = level.dat + playerdata/players/players\data *.dat; existing destination worlds skipped unless -RefreshWorlds (stage then swap, deletes only inside worlds\); -DryRun copies and logs nothing; refuses destination inside an instance/minecraft/saves folder or overlapping a source; exit 0 ok, 3 a line had no world, 2 refused. Log copy-host-worlds.log (names only).
- Tests: CopyHostWorldsTests (9 cases incl. spaces in paths, source hash unchanged). make-test-kit.ps1 README (lines 8-9) and kit copy now include the script. Copied script + README lines placed in vmaccess\INVedit. 280 tests, release self-tests 65/65.
- v1.1.0 human test (user, TEST-GUIDE.txt from the test kit): step 1 (setup) passed; count font at 100 percent looks good (step 2: PASS). Remaining steps: no results yet.
- v1.1.0 human test step 3 (count font at 125 percent): PASS (user).
- v1.1.0 human test steps 4 (count font 200 percent) and 5 (300 percent): PASS (user).
- v1.1.0 human test steps 6-10: PASS (user).
- v1.1.0 human test step 11: PASS (user).
- v1.1.0 human test step 12: PASS. Step 13 (user): ISSUE - when 'Save to a world file...' is chosen, the Save drop-down menu stays on top of the file dialog. Cause (MainForm.cs ~583-601): the dialog (and the overwrite confirmation) is opened synchronously inside BtnSaveDropDownItemClicked while the drop-down is still open. PLAN (not built): call btnSave.HideDropDown() first and run the dialog/confirmation via BeginInvoke after the menu closes (same for the world-list items). Also check the confirm MessageBox in SaveToWorld for the same stacking. Add a TEST-GUIDE check. Steps 14-15 not reported yet.
- v1.1.0 human test steps 14 and 15: PASS (user). RESULT SO FAR: all steps 1-15 pass except step 13 (drop-down stays over the file dialog) - fix agent started; step 13 to be re-tested on the refreshed kit build.
- Step 13 fix (v1.1.0-dev7): new DeferLogic.AfterClose (DeferLogic.cs) closes the drop-down (HideDropDown + DropDown.Close) and runs the work from the form's message queue via BeginInvoke. Used in the Open and Save drop-down item-click handlers (file dialog, overwrite confirmation, Open work); SaveToWorld message boxes now owned by the form. TEST-GUIDE step 13 b/e EXPECT now say the menu is gone before the question / file window appears. DeferLogicTests added (3); 283 tests pass, release self-tests 65/65. Test kit build\ refreshed in vmaccess\INVedit (worlds kept), --selftest exit 0, exe 1.1.0-dev7. Step 13 needs re-test by the user.
- RULE REQUEST (user): documents must have lines of at most 100 characters. PLAN (queued until the fix agent finishes, to avoid edit conflicts): add the rule to CLAUDE.md, then reflow the project docs (*.md, tests/human/*.txt, README-TESTKIT text in tests/make-test-kit.ps1) to <=100 columns, leaving markdown tables, code blocks, long URLs and headings that cannot wrap; add a small check script/test that fails if a doc line exceeds 100 characters (excluding those exceptions).
- CLARIFICATION (user): the 100-character line limit applies to ALL documents in this project (every .md and .txt doc: root docs, memory/, reviews/, tests/human/, README, kit README text), not just a few.
- CLARIFICATION (user): the 100-character line limit ALSO applies to scripts and code (.cs, .ps1, .yml, project files). PLAN (not built; after the fix agent, then re-review): add .editorconfig (max_line_length = 100), CLAUDE.md rule, reflow hand-written .cs/.ps1/.yml/.md/.txt to <=100 columns with no behaviour change (build + full tests must pass; byte-identical output where relevant), EXCLUDE generated files (*.Designer.cs, *.resx, obj/bin) and mark other unavoidable exceptions (long string URLs, tables) explicitly; add a test that fails when a tracked non-generated text file has a line over 100 characters. Large mechanical change: do it as its own commit, after the v1.1.0 fixes and re-review so the review record stays valid or is redone.
- DECISIONS (user): generated files (*.Designer.cs, *.resx, bin/obj) are the ONLY exception to the 100-column limit. Also: the code must be DOCUMENTED. PLAN (not built): add a CLAUDE.md rule 'document the code': every class, public/internal member and non-trivial method gets an XML doc comment (<summary>, params, returns, exceptions where relevant) and tricky logic gets short why-comments; PowerShell scripts get a comment-based help header (.SYNOPSIS/.DESCRIPTION/.PARAMETER/.EXAMPLE) and function headers. Enable CS1591 (missing XML comment) as a build warning for non-generated code with GenerateDocumentationFile, and fix all warnings (build must stay 0 warnings). Do together with the 100-column pass in its own commit, no behaviour change.
- PLAN CHANGE (user): no repo-wide reformat sweep. Apply the 100-column limit and the code-documentation rule INCREMENTALLY: whenever a file is edited, bring the lines/code touched into compliance (wrap small files fully). Generated files stay excluded. Still add the CLAUDE.md rule and .editorconfig (max_line_length = 100); the check test should use a shrinking allow-list of not-yet-compliant files (new/edited files must be compliant, untouched legacy files are listed) so it can pass now and tighten over time. The running fix agent was told to follow the rules for files it edits.

## 2026-12-20 - Fixes for the BLOCKED independent review of 034048e
- User re-tested step 13 on 1.1.0-dev7: PASS. The independent review of 034048e was BLOCKED
  (reviews/2026-12-20-v1.1.0-034048e.md, left unedited). Findings fixed in this commit; a NEW
  independent review of the new HEAD is needed before release.
- MAJOR: BackupLogic.cs (new): every save to a .dat makes a NEW <file>.<yyyyMMdd-HHmmss>.backup
  ("-2", "-3" for the same second), keeps older ones, prunes to the newest 10 (prune failures only
  logged). If the backup cannot be made, MainForm.Save aborts before writing, with
  Diagnostics.ShowError. The backup is now made after the Inventory tag check, just before write.
- Minor: page.file set only after a successful save; --no-renames in Assert-ReviewSignoff (self-test
  added); release.yml cancel-in-progress false and \A..\z input checks; Wait-ReleaseWorkflow picks our
  run (time + head sha, earliest; self-test with fake runs; fixed PS 5.1 JSON array flattening);
  workflows linked into INVedit.Tests.csproj; tests redirect Settings/Logger to a temp folder via
  a module initializer (TestEnvironment.cs); csproj fails clearly on a missing AssemblyVersion;
  DeferLogic actions are guarded (Diagnostics.ErrorDialogOverride is the test hook).
- Privacy: account name scrubbed from tracked files (the review record itself still names it; it
  must not be edited). TEST-GUIDE no longer names a dev path; step 13 text updated for backups.
- tests/human/release-v1.1.0.md written (steps 2-15 Pass, reported by the user).
- New user rules: lines at most 100 characters in hand-written files, code documented.
- Independent re-review of a9cdde4: APPROVED (reviews/2026-12-20-v1.1.0-a9cdde4.md, 495bb63).
  User reports the step 13 re-test passed again after the dev10 kit refresh (build number not
  stated by the user); recorded in tests/human/release-v1.1.0.md. Release gates left: user asks
  for the release, approves notes; CLAUDE.md rules (100 columns, documented code) and
  .editorconfig still to be added. Not committed yet.

## 2026-12-20 - Documents updated for v1.1.0
- Docs only, no code change: CLAUDE.md brought up to date (commands, architecture, pitfalls,
  testing) with two new rules (100-character lines, document the code); .editorconfig added
  (not linked into any csproj or the sln: no repo-level file mechanism exists); README.md,
  ROADMAP.md and release/notes-v1.1.0.md written. Ready for review of the docs diff, then the
  release dry run.

## 2026-12-20 - Docs review fixes
- Fixed docs review findings: .NET Framework 4.8.1 (not 4.8) in CLAUDE.md, README, release
  notes and TEST-GUIDE; hash compare ignores case; removed stale screenshot line; test count
  no longer stated. Scripts still say 4.8 (not edited): tests/make-test-kit.ps1:45.

## 2026-12-20 - Fixed flaky PrivateWorlds_LoadAsNbt test
- Root cause: SetupFixturesScriptTests wrote its _selftest-<guid> dummy worlds into the real
  tests/fixtures-private while the scanner test ran in parallel. Now it uses gitignored
  tests/logs/_selftest-<guid>; FixtureScanner.WorldDatFiles skips _selftest-* folders (used by
  the private-world load test and the round-trip theory); regression test added.

## 2026-12-20 - Release resume support and draft id lookup fix
- Live failure: first real release.ps1 -Version 1.1.0 created draft id 489985834 (tag v1.1.0,
  target a495e4c) but the single immediate list call did not find it ("id could not be read
  back"). The list JSON shape is fine (tag_name v1.1.0, draft true, html_url untagged-...);
  re-running the lookup later finds it, so the cause was no retry (new draft not listed yet).
- Changed release/ReleaseLib.ps1: paginated Get-ReleaseList, Select-DraftRelease (draft + tag +
  target_commitish, fails on 0 or >1), New-DraftRelease retries 6x3s; Assert-NoExistingRelease
  now returns a reusable draft for the same commit (published release or draft for another
  commit still refuses); Update-DraftNotes (PATCH, draft only); Add-ReleaseAsset -Clobber.
  release.ps1 reuses the draft, updates notes, uploads with --clobber. Dry-run: zero network.
- 14 new self-tests (release script self-tests 81 pass). NOTE: a new commit changes HEAD, so
  the existing draft (target a495e4c) is a "different commit" and is still refused.

## 2026-12-20 - Reuse a draft whose target is an ancestor of the release commit
- release/ReleaseLib.ps1: Resolve-CommitSha, Test-CommitAncestor (git merge-base --is-ancestor,
  needs the commit locally; only 7-40 hex accepted), Assert-NoExistingRelease -Repo (draft target
  = release commit or an ancestor is reusable; non-ancestor/unknown/garbage target, published
  release, several drafts still refuse), Update-DraftNotes -Target (PATCH body only body +
  target_commitish), Assert-DraftTarget (re-reads the draft, aborts before upload on mismatch).
  release.ps1 logs "moving its target from <old> to <new>", PATCHes, re-reads, then uploads with
  --clobber. Nothing is deleted; dry-run makes zero network calls. 9 new self-tests (90 pass).

## 2026-12-20 - release tooling review B1 fix
- B1: release.ps1 called Assert-NoExistingRelease without -Repo, so ancestor-draft reuse could
  never work in a real run. Now release.ps1 calls Get-ReusableDraft (always passes -Repo) and
  Publish-ReleaseDraft (PATCH, re-read, --clobber upload, dispatch), both in ReleaseLib.ps1.
  Assert-NoExistingRelease now throws when -Sha is given without -Repo.
- M1: 8 new wiring self-tests (mock gh, temp repo): ancestor reuse sequence, no-move case,
  non-ancestor and published refusals, new-draft path, -Repo throw, release.ps1 static check.

## 2026-12-20 - draft upload fix (live "release not found")
- `gh release upload v1.1.0` cannot find a DRAFT; gh looks drafts up by the untagged-<hex> name
  in html_url. `gh release view untagged-... --json databaseId` (read-only) finds draft
  489985834, so upload (same lookup) takes that name.
- ReleaseLib.ps1: Get-DraftUploadTag (draft=true, tag v<ver>, url segment untagged-hex or v<ver>),
  Assert-DraftAssets (GET by id after uploads: still draft, all asset names present, before the
  workflow dispatch). New-DraftRelease also returns draft and target. --clobber kept.
- 4 new self-tests, wiring tests updated (101 release tests pass, total=297 reported).
- Only provable live: that `gh release upload untagged-... --clobber` really uploads.

## 2026-12-20 draft lookup accepts both tag forms (review B1 of 491e24f)
- Real draft 489985834 now reports tag_name untagged-721a373ce608a0a24c3d (it said v1.1.0 right
  after create), name "INVedit v1.1.0". New Test-OurDraft: draft + that name + tag v<ver> or
  untagged-<hex>. Used by Select-DraftRelease and Assert-NoExistingRelease (published release
  for the tag still refuses; other-name drafts ignored; several drafts refuse).
  Get-DraftUploadTag accepts either tag form. 105 release self-tests pass, total=297.

## 2026-12-20 workflow accepts the untagged draft (review B1 of ca0237c), M1
- release.yml validation: draft tag_name must be v<VERSION> or untagged-<hex> (-ceq / -cmatch with
  \A..\z); draft, sha, master and no-existing-tag checks unchanged. Download step also requires
  asset state 'uploaded'. Download already uses asset ids (API url), not tags, so drafts work.
- Publish-ReleaseDraft re-reads the draft after the PATCH (always) and takes the upload tag from
  that fresh object. Mock assets now carry id/name/size/state/browser_download_url.
- New self-tests: workflow tag expression cut from release.yml and run on samples; every run
  block parses as PowerShell (no yaml lib here); v<ver> before / untagged-hex after PATCH.
- Only provable live: the workflow run itself (curl asset download with redirect, vstest output
  format, tag + PATCH of the draft).

## 2026-12-20 review M1 of 6fe8950: native exit codes in release.yml
- Tag-and-publish step: exit-code check after every gh call (tag object, ref, ref re-read,
  PATCH); tag sha must be 40-hex before the ref; PATCH only after the ref re-read matches.
  Validate/download/verify steps also check $LASTEXITCODE before using gh/curl output.
- Existing-tag check is now an exact match on refs/tags/v<VERSION> (m2). Long lines wrapped.
- RELEASE_WORKFLOW.md: new section "Recovering from a failed publish" (no auto-delete).
- New structural self-tests in tests/release/release.selftests.ps1. Needs push + re-review.

## 2026-12-20 - GitHub final check: backup long-name test fixed
- Run 50659750153 failed 1 of 288: Create_BackupNameTooLong_Throws_SourceUntouched (no
  exception on the runner: long paths are enabled there, so the long backup name works).
- Replaced it with Create_NoFreeBackupName_Throws_... (counter 999 taken, so BackupLogic
  throws IOException on every machine) and made the long-name test accept either outcome
  (throws, or a correct copy) while the source stays untouched. No production change.
- Audit of the other tests found no further OS dependence (temp dirs, redirected
  settings/log folders, private fixtures skip, invariant parsing). Bundle run: 289 passed.

## 2026-12-20 - Release v1.1.0 published

- Release: https://github.com/Z098/Z098-INVedit/releases/tag/v1.1.0
- Tag v1.1.0 (annotated) on commit a20accf; workflow run 50660703333 (about 40 s).
- Assets: INVedit-v1.1.0.zip, INVedit-v1.1.0.zip.sha256, INVedit-v1.1.0-tests.zip.
- Downloaded zip SHA-256 matched the .sha256 file. Repository visibility: public.
- Live failures fixed on the way: draft id lookup, upload by untagged name, workflow tag
  check, native exit codes in the publish step, a long-path-dependent backup test.

## 2026-12-20 - Version support planned and approved

- Plan agent read the five private worlds (key names and types only). Findings: string ids
  start at 1.8; 26.4.1 (DataVersion 5141) has no Data.Player in level.dat.
- User decisions: split eras C, D, E into v1.3.0, v1.4.0, v1.5.0; v1.2.0 REFUSES eras C-E
  (not read-only); hybrid item data; richer fixtures plus a 1.8 world first; agent runs the
  data generator; stay on .NET Framework 4.8.1; keep the player-file choice.
- ROADMAP.md and memory/update-plan.md updated (52ffa8d). GitHub issues #1 (fixtures),
  #2 v1.2.0, #3 v1.3.0, #4 v1.4.0, #5 v1.5.0 filed.
- tests/human/FIXTURE-COMMANDS.txt (8442c8b) lists console commands per version; a copy is
  in Z:\vmaccess\INVedit. Untested in game; the 1.21.4 and 26.4.1 enchant forms are uncertain.
- Next: user adds the fixture items and a 1.8 world (issue #1); then v1.2.0 starts with a
  detailed plan, tests first, review before testing. Check Java for the data generator.
- Loose ends: make-test-kit.ps1 says .NET 4.8 (should be 4.8.1); Logger culture; unsettled
  licensing of shipped 1.7 PNGs; allow rule for release.ps1 still in settings.local.json.

## 2026-12-21 - Fixtures recreated and verified (issue #1)

- Private worlds recreated: 1.7.10, 1.8.9, 1.12.2, 1.20.4, 1.21.4, 26.4.1. Fixture tests:
  20 of 20 passed, 12 files. The worlds stay off GitHub.
- Every item each version supports is present: enchanted, named, written book, head, damaged
  tool, 4 armor, offhand (1.12.2+), ender chest (all versions).
- Data shape findings are folded into ROADMAP.md (eras section).
- Open: era A/B rule for a file with no items; compound SkullOwner is not covered.
- Next: detailed v1.2.0 plan for user approval before any code.

## 2026-12-21 - v1.2.0 plan approved; textures decision; v1.1.1 hotfix

- v1.2.0 plan approved with the recommended option for D1-D9, saved in
  memory/v1.2.0-plan.md. Changed after approval: D3 (dragging between tabs of different
  editable eras) is now ALLOWED when the item exists in both; the stack converts through the
  target era adapter. A missing item or feature is refused with a message, never dropped
  silently. This applies to every editable era pair, including later eras. Plan S4, S7,
  the S4/S7 tests and human test step 6 updated to match.
- v1.1.1 (in progress): hotfix for items added from the item list saved with text ids
  (plan bug 1). It goes before v1.2.0.
- Textures: Mojang textures will no longer be shipped. v1.3.0 reads textures and names from
  the user's installed game and supports custom texture/resource packs (moved from "Long
  term"). A freely licensed generic pack (being chosen) is bundled for when Minecraft is not
  available. Afterwards the old textures are removed from the repository and the v1.1.0
  downloads are replaced. Add a "not an official Minecraft product" notice.
- ROADMAP.md updated to match (versions, textures section, Phase 7, open decisions).
- Requested by the user: the v2.0.0 installer is already in the roadmap.
- Next: pick the generic texture pack; start v1.1.1 (hotfix) once the user asks for code.
- Decided: no v1.1.1 release. The item id hotfix is part of v1.2.0 on the v1.2.0 branch
  (ROADMAP.md and memory/v1.2.0-plan.md updated to match).

## 2026-12-21 - v1.2.0 step S1 done (NBT helpers)

- Item id hotfix committed as 2f4527b (new items saved with numeric ids in 1.7 files).
- Step S1 (NBT helpers) reviewed. 358 tests and 112 release self-tests passed.
  Committed as de7c92e.
- Next: S2 (era detection) started.

## 2026-12-21 - v1.2.0 step S2 done (era detection)

- Added format era detection (`Formats/`), synthetic NBT builders and tests.
- Review: blocked first, fixes approved (reviews/2026-12-21-v1.2.0-s2-bb5d3ec.md). 431 tests
  and 112 release self-tests passed; the fixture theory ran on all 6 private worlds.
- Carried forward: S4 must read a missing `Damage` as 0; S6 rules are in the plan.
- Next: S3 (legacy id map).

## 2026-12-21 - v1.2.0 step S3 done (legacy id map)

- Added include/legacy-ids.txt and its loader in Data.cs; formatted Data.cs separately.
- Id table and B enchantments cross-checked with two public lists: no errors.
- Review: blocked first, fixes approved (reviews/2026-12-21-v1.2.0-s3-d14dfe4.md). 464
  tests and 112 release self-tests passed.
- S4 notes added to memory/v1.2.0-plan.md.
- Next: S4 (stack and adapters).

## 2026-12-21 - v1.2.0 step S4 done (per-era item adapters)

- Added the era A and B item adapters and cross-era conversion (`Formats/`).
- Review: blocked first, fixes approved (reviews/2026-12-21-v1.2.0-s4-70eaf8a.md). Full suite
  passed (530 tests, release self-tests included in the run).
- Warning: dev builds must not be used on real 1.8 or later worlds until S7.
- S7 exit criteria from the review added to memory/v1.2.0-plan.md.
- Next: S5 (PlayerInventory).

## 2026-12-21 - v1.2.0 step S5 done (PlayerInventory)

- Added `Model/PlayerInventory.cs` and `Model/SlotKey.cs`; `Inventory.cs` removed. A save
  now changes only the slots that differ and keeps unknown slots, Count 0 entries, offhand
  and Ender Chest (bug 5 fixed). A changed slot keeps one entry (repeated ones removed).
- MainForm.cs line wrapping committed separately as a format-only commit.
- Review: blocked first (repeated slots brought deleted items back), fixes approved
  (reviews/2026-12-21-v1.2.0-s5-1e8f0f2.md). Full suite passed (550 tests).
- Notes for S6/S7/S9 are in the review record (era check, failed-load tab, baseline,
  .inv EnderItems on overwrite). Dev builds still not for real 1.8+ worlds.
- Next: S6 (opening and SafeWriter).

## 2026-12-21 - v1.2.0 step S6 done (opening and SafeWriter)

- Added `Saves/WorldFile.cs` (open, era check, missing-player chooser, baseline) and
  `Saves/SafeWriter.cs` (session.lock, baseline and era re-check, backup, checked temp file,
  File.Replace with fallback move, .inv era marker, offhand rule). Confirm text now says to
  close the world in Minecraft first.
- Review approved after fixes (reviews/2026-12-21-v1.2.0-s6-8e8f4ee.md). Open notes: no
  backup when overwriting another .inv (S7 prompt). Full suite passed (584 tests).
- Next: S7 (main window wiring). Dev builds still not for real 1.8+ worlds.

## 2026-12-21 - v1.2.0 step S7 done (main window wiring)

- Added `TabLogic.cs` (open, reload, save of tabs; no tab without a fully read file),
  `DragLogic.cs` (`CatalogDrag`, drag preparation through the target adapter),
  `PlayerChooserForm.cs`; wired `MainForm`, `Page`, `ItemSlot`, `DeleteItemSlot`.
- Saving into a world of another version converts items or refuses the whole save (D3);
  a .inv records its version (root DataVersion, or INVeditVersion=1.8); overwritten .inv
  files are backed up. Registry-name search in the item list.
- Review blocked first, fixes approved (reviews/2026-12-21-v1.2.0-s7-3ba51fe.md). Open:
  Alt split merges stacks with another Damage (pre-existing, for S8/S9). Full suite passed
  (603 tests).
- Next: S8 (editors). Dev builds still not for real 1.8+ worlds.

## 2026-12-21 - v1.2.0 step S8 done (editors)

- Enchantment, book and item data editors work on 1.7 and 1.8-1.12 items; selecting an item
  only reads it, and stored tag types are kept. Merge and split compare all item data.
- Review blocked first, fixes approved (reviews/2026-12-21-v1.2.0-s8-70a86a5.md). Open: a
  refused signing of damaged data shows the "formatted pages" message. Full suite passed
  (623 tests).
- Next: S9 (UI). Dev builds still not for real 1.8+ worlds.

## 2026-12-21 - v1.2.0 step S9 done (UI)

- Offhand slot (1.9 and later), Ender Chest inner tab, era label and a New split button (1.7 or
  1.8-1.12). A save replaces offhand and chest only when the tab holds them, and the
  confirmation says which world chest items are removed or replaced.
- Review approved after fixes (reviews/2026-12-21-v1.2.0-s9-aef5ed5.md). A test hang (window
  made on a non-STA thread) is fixed and run-tests.ps1 now ends hung tests. Full suite passed
  (637 tests).
- Open: closed tabs are not disposed; check the new layout in the human test.
- Next: S10 (diagnostics).

## 2026-12-21 - v1.2.0 step S10 done (diagnostics)

- `--inspect <file>` prints a scrubbed era report (exit 0 editable, 1 unreadable, 2 refused);
  self-test checks the id map and detection; open and save steps are logged; the diagnostics
  report lists the open tabs.
- Review approved (reviews/2026-12-21-v1.2.0-s10-986b150.md, minor findings only). Full suite
  passed (646 tests).
- Next: S11 (release preparation).

## 2026-12-21 - v1.2.0 step S11 done (release preparation)

- README, ROADMAP, CLAUDE.md and release/notes-v1.2.0.md describe 1.2.0 (bug note for the 1.1.0
  text-id loss included). TEST-GUIDE.txt rewritten for 1.7, 1.8.9 and 1.12.2 in game and the
  refusal of newer worlds; make-test-kit.ps1 warns about missing guide worlds.
- `--inspect X --log X` is refused (S10 finding 2); Diagnostics spacing fixed.
- Whole-release review approved (reviews/2026-12-21-v1.2.0-release-*.md); L1-L3 doc fixes
  done. Full suite passed (650 tests).
- Next: in-game human test (issue #2), then release only when the user asks.

## 2026-12-22 - Bundled texture pack decision (v1.3.0)

- Decision: the v1.3.0 bundled generic texture pack is Pixel Perfection Legacy, under
  CC BY-SA 4.0. The author is credited in the app and the README.
- CC BY-SA applies to the bundled textures. The Modrinth page says CC BY but links the
  BY-SA license, so BY-SA is used.
- The files the audit flagged are dropped. Coverage is 374 of 589 items.
- ROADMAP.md is not changed here; it is updated with the v1.3.0 work.

## 2026-12-22 - No bundled texture pack decision (supersedes the bundled pack decision)

- Decision: INVedit supports texture packs but does NOT bundle any pack. Textures come from
  the user's installed game or a pack the user chooses. With neither, the app shows simple
  self-drawn placeholder icons (name or letters on a colour).
- Pixel Perfection Legacy (release 26.4-104.0) covers 580 of 589 catalog items. It is missing
  chests, heads, banners, shulker boxes and the shield. Its licence is unclear: Modrinth says
  CC BY, the link says BY-SA, and the zip has no licence file.
- Pixel Perfection Legacy is used for testing only. It is kept in a gitignored folder
  (tests/fixtures-private/ or a new gitignored tests folder), never committed or shipped.
- Mojang textures must still be removed from the repo and from the v1.1.0 downloads in v1.3.0.
- ROADMAP.md is updated with the v1.3.0 work, not now (changes outside reviews/, memory/
  and tests/human/ break the release review gate).

## 2026-12-22 - v1.3.0 automatic texture pack plan (user request)

- Design: when INVedit opens a world and has no texture pack for that Minecraft version in
  %APPDATA%\INVedit\textures\<version>\, and Minecraft is installed, it builds the pack itself
  from the user's own game jar. It takes item and block textures, plus entity textures for
  chests, shulker boxes, banners, shield and heads. It is built once per version, with a
  progress message. Built packs are never uploaded or shipped.
- Jar search order:
  1. Standard .minecraft\versions\<ver>\<ver>.jar.
  2. MultiMC/Prism libraries\com\mojang\minecraft\<ver>\minecraft-<ver>-client.jar. The user
     confirmed MultiMC keeps the jar in its libraries folder, not the instance.
  3. A "choose the jar" fallback.
- Test copies: Z:\vmaccess\INVedit\Jars\<ver>\minecraft-<ver>-client.jar.
- Version: taken from the DataVersion range (1.8 and later). 1.7 files have no DataVersion,
  so the app uses whichever 1.7 jar is installed.
- No game installed: simple self-drawn placeholder icons, or a pack the user picks.
- Personal test packs (outside the repo) at C:\Users\Curtis\Desktop\Z098 INVedit texture
  packs\<ver>\ for 1.7.10, 1.8.9, 1.12.2, 1.20.4, 1.21.4 and 26.4.1. pack_format values are
  1, 1, 3, 22, 46 and 104. 26.4.1 may need min_format/max_format.
## 2026-12-22 - Version detection plan for v1.3.0 textures (test worlds)

- Six test worlds scanned: 1.7.10, 1.8.9, 1.12.2, 1.20.4, 1.21.4 and 26.4.1.
- level.dat Data.Version (Name, Id, Snapshot, Series) exists from 1.9 on. Seen in 1.12.2
  (Name 1.12.2, Id 1343), 1.20.4 (Id 3700), 1.21.4 (Id 4189) and 26.4.1 (Id 5141).
  Series is present from 1.20.4. Data.Version.Id equals DataVersion.
- 1.7.10 and 1.8.9 have neither Data.Version nor DataVersion. They only have the root
  version int (the Anvil marker), which is the same in every release.
- Decision: for 1.9 and later, read the exact version from Data.Version.Name and Id. Fall
  back to the DataVersion range when they are missing.
- Decision: for 1.7 and 1.8 era files, use the NEWEST installed jar of that era. The user
  chose this for 1.7; the same rule applies to 1.8 unless the user says otherwise.
- Plan item: Inspector.cs prints only DataVersion today. v1.3.0 --inspect must also print
  Data.Version.Name.
- Open: the 26.4.1 Data.Version.Name was not read cleanly in the scan. Decode it properly
  when building the detector and check it against that test world.


## 2026-12-22 Test texture packs

- The personal test texture packs are Mojang-derived and for personal use only.
- They live in the gitignored tests/fixtures-private/texturepacks/ and in
  Z:\vmaccess\INVedit\texturepacks\ (the shared test folder).
- They must never be committed, put in release assets, or posted anywhere.
- To do in v1.3.0: make tests/setup-fixtures.ps1 and make-test-kit.ps1 handle them, and
  make tests that need textures skip with a notice when they are absent (like worlds).

## 2026-12-22 - Texture build test plan (v1.3.0)

- Requirement: we must test INVedit's automatic texture pack building once it is
  implemented.
- Automated tests build a pack from each test jar into a temp folder. Jars are at
  Z:\vmaccess\INVedit\Jars\<ver>\minecraft-<ver>-client.jar, copied or pointed to by an
  environment variable. Skip with a notice when absent (like worlds).
- Compare the file lists and PNG counts with the personal reference packs in
  tests/fixtures-private/texturepacks/ (item/block/entity counts):
  1.7.10 214/349/15, 1.8.9 227/373/55, 1.12.2 343/478/132, 1.20.4 587/990/180,
  1.21.4 644/1039/189, 26.4.1 836/1322/186.
- Synthetic tiny jars, committed as generic fixtures, for the logic tests: jar search
  order, MultiMC libraries layout, version choice (Data.Version / DataVersion), newest jar
  for the 1.7 and 1.8 eras, corrupt or truncated jar, jar without textures, read-only cache
  folder, and cancel mid-build (no half-built pack left).
- Human test steps for TEST-GUIDE.txt:
  - Open each of the six test worlds with no cached pack: the pack builds once, with
    progress, and icons appear.
  - Reopen a world: no rebuild.
  - Delete the cache folder: it rebuilds.
  - Rename the jar: placeholder icons appear.
  - Choose-the-jar fallback.
  - MultiMC layout on the test computer.
- Never commit the jars, packs or extracted textures.
