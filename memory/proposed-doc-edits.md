# Proposed workflow-document edits (NOT applied)

Proposed only — none of this has been applied to the workflow documents. D4/D5 applies the user's decision: test releases locally first; GitHub is the final check. D6 is resolved (the session model is Sonnet). D8 was already applied to CLAUDE.md with "TBD" markers for undecided items; reconcile with the final build decision (the planner proposed: Build `dotnet build INVedit.sln -c Debug`; Run `dotnet run --project src/INVedit`; Tests `pwsh tests/run-tests.ps1`; Single test `dotnet test tests/INVedit.Tests --filter "FullyQualifiedName~<Name>"`; Lint `dotnet format INVedit.sln --verify-no-changes`; solution layout per update-plan.md; pitfalls: never discard or retype NBT, save only through the safe writer, Mojang assets never committed or shipped, bump the DataVersion window only after new fixtures pass, keep the Visual Studio project in sync; Troubleshooting entries "World won't save (session.lock)" and "No icons (jar not found -> set the Minecraft jar path)").

## D1 - TESTING_WORKFLOW.md "Tools and Commands" (replace placeholders)
- Run all tests (Windows): `pwsh tests/run-tests.ps1` (or Test Explorer in Visual Studio)
- Run all tests (Linux agent): `bash tests/run-tests.sh` (Core + non-Windows tests)
- Run tests for a file/class: `dotnet test tests/INVedit.Tests --filter "FullyQualifiedName~NbtRoundTripTests"`
- Run with coverage: `dotnet test tests/INVedit.Tests --collect:"XPlat Code Coverage"`
- Headless app self-test: `INVedit.exe --selftest --log selftest.log` (exit 0 = pass)
- Debug a failing test: Visual Studio Test Explorer "Debug", or check tests/logs/<timestamp>.log
- "Locally" means anywhere except GitHub; UI-dependent tests run only on Windows; each Windows checkpoint is listed in the phase plan.

## D2 - TESTING_WORKFLOW.md, add under "Test scripts"
Automated tests live in the `tests/INVedit.Tests` project, which is part of `INVedit.sln` and kept in sync per the Visual Studio rule. Real-format fixture files (anonymized) live in `tests/INVedit.Tests/fixtures/`.

## D3 - Review sign-off record (RELEASE_WORKFLOW.md step 1 and TESTING_WORKFLOW.md "Code Review Tests")
Review sign-off record: every review writes `reviews/<yyyy-mm-dd>-<scope>-<shortsha>.md` containing `Reviewed-Commit: <full sha>`, `Reviewer: <agent type/model>`, `Verdict: APPROVED | BLOCKED`, findings, and fixes. A commit "has a sign-off" when an APPROVED record names it, or names an ancestor and the only changes since are under `reviews/`, `memory/`, or `tests/human/` results. The release script checks this with `git diff --name-only <reviewed>..HEAD`.

## D4/D5 - Release testing: local first, GitHub final check (user's decision)
CLAUDE.md, "Where tests run", replace with:
- **Where tests run**: Dev builds are tested and run locally. Releases are also tested locally first (full automated suite plus human test plans); then the draft release package gets a **final check on GitHub** (GitHub Actions, Windows runner) before publishing. GitHub is never used to test or run dev work.

CLAUDE.md "Deployment / Release Process", replace steps 3-4 and the closing paragraph with:
3. **Local release test**: Run the full automated test suite locally on the release build and confirm all human test plan items for the release are passed (or explicitly waived by the user). Stop on any failure.
4. **Run script (local build)**: Build and package locally (zip + SHA256), push the commit, create a draft GitHub release through the API, upload the assets, and trigger the GitHub release workflow.
5. **Final check on GitHub**: The workflow downloads the draft's package, verifies the checksum, and runs the packaged self-test and prebuilt test suite on a Windows runner; if anything fails, the release stays a draft.
6. **Publish (workflow)**: Only if the final check passes, the workflow creates the annotated tag, pushes it, and publishes the release. GitHub never builds.
Closing paragraph: Do not publish until the code review is done, local release testing passes, the GitHub final check passes, and the user explicitly approves.

TESTING_WORKFLOW.md "Where Tests Run", replace the Releases bullet with:
- **Releases: tested locally, then a final check on GitHub.** The release build is tested locally first (full automated suite via the release script, plus all human test plans for the release). Then the package is uploaded to a draft GitHub release and a GitHub Actions workflow on a Windows runner runs the final check (checksum, `--selftest`, prebuilt test suite) against the packaged files. It is published only if that passes. See RELEASE_WORKFLOW.md.

RELEASE_WORKFLOW.md "Preconditions" intro, replace the bolded sentence with:
**Release testing happens in two stages: locally first (full automated suite and human test plans), then a final check on GitHub against the draft package before publishing.** GitHub workflows run only against draft release packages, never on ordinary pushes or pull requests.

RELEASE_WORKFLOW.md "What the script does": replace step 3 and insert 3a:
3. **Build**: produce a clean Release build.
3a. **Local release test**: run the full automated test suite (`tests/run-tests.ps1`) against the release build and run `INVedit.exe --selftest` from the packaged output; verify every human test plan for the release is marked passed (or waived by the user in writing in `tests/human/release-v<version>.md`). Stop on any failure — nothing is pushed or uploaded.
Step 9 becomes: **Final check on GitHub** (workflow, `runs-on: windows-latest`): download the draft's assets, verify the checksum, extract, run `INVedit.exe --selftest` and `dotnet test` on the prebuilt test bundle `INVedit-v<version>-tests.zip` (no building on GitHub).
Script requirements: replace the "No local release testing" bullet with: **Local test gate, GitHub final check**: the script runs the full test suite locally before pushing anything; the GitHub workflow is the final check before publishing. Both must pass. Dry-run bullet: "runs steps 1 to 4 (including 3a)".
Release Flow diagram: insert after "dry run -> user approves": `GATE 2 (local): full automated suite + human test plans -- Fail --> fix, back to GATE 1`; rename the GitHub gate to `GATE 3 (final check on GitHub)`.

## D6 - Model names
Resolved by the user (session runs on Sonnet). Optional: add at the top of PROGRAMMING_WORKFLOW.md: "Model tiers: Manager (default Sonnet), Worker (default Haiku), Specialist (default Opus, highest tier). If the session's orchestrator runs on a different model, it follows the Manager rules unchanged; never exceed the Specialist tier."

## D7 - RELEASE_WORKFLOW.md, new "Token setup" section
Token setup (one time, Windows): create a fine-grained personal access token limited to this repository with Contents (read/write), Actions (read/write), Issues and Pull requests (read), Metadata (read). Store it as a user environment variable: `[Environment]::SetEnvironmentVariable("GITHUB_TOKEN","<token>","User")`, then restart the terminal/VS. Never paste it into chat, files, or logs. The workflow itself uses the built-in Actions `GITHUB_TOKEN` with `permissions: contents: write`.
