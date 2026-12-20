# Release Workflow

A release is built and packaged locally by a release script, uploaded to GitHub as a draft, then tested, tagged, and published by a GitHub workflow. Releases happen only when the user explicitly asks for one.

## Preconditions (all required)

Code review must pass before anything else in the release happens. **Release testing happens in two stages: locally first (full automated suite and human test plans), then a final check on GitHub against the draft package before publishing.** GitHub workflows run only against draft release packages, never on ordinary pushes or pull requests. Dev builds are tested and run locally during development (see TESTING_WORKFLOW.md); dev work is never run on GitHub.

1. The user explicitly asked for a release
2. **Code review passes first**: an agent reviews the release code and all issues are fixed
3. The user has approved the version number and release notes
4. Git working tree is clean and on the release branch
5. Human test plans for the release are completed by the user (or the user explicitly approves skipping an item in writing)
6. The full automated test suite passes locally on the release build (a failing test blocks the release; there is no override)

After the local gates pass, the package is uploaded to a **draft** release, given a final check on GitHub (see below), and published only if that passes.

If any precondition fails, stop and report to the user. Do not work around it. If code changes after the review, the review is repeated.

## Release Script

- **Created once** on the first release, then **updated** as the solution changes (never recreated from scratch)
- Lives in the solution folder (e.g., `release/`) and is checked into the repository
- Written in the project's scripting language (PowerShell on Windows unless the project uses something else)
- Built by an agent (Sonnet) and code reviewed before first use

### What the script does

1. **Validate**: clean working tree, correct branch, tag `v<version>` does not already exist locally or on GitHub, and a code review sign-off exists for the current commit (see "Review sign-off records"). The script refuses to continue if any of these fail
2. **Version**: read the version from the project's single version source; use semantic versioning (`MAJOR.MINOR.PATCH`); confirm it matches the requested release
3. **Build**: produce a clean Release build.
3a. **Local release test**: run the full automated test suite (`tests/run-tests.ps1`) against the release build and run `INVedit.exe --selftest` from the packaged output; verify every human test plan for the release is marked passed (or waived by the user in writing) in `tests/human/release-v<version>.md`. Stop on any failure; nothing is pushed or uploaded.
4. **Package**: create `INVedit-v<version>.zip`, `INVedit-v<version>.zip.sha256` (format `<hex>  <file name>`), and the prebuilt test bundle `INVedit-v<version>-tests.zip`
5. **Push commit**: push the release commit(s) to GitHub
6. **Create draft release**: `gh release create v<version> --draft --target <commit> --notes-file ...` (the repository comes from the `origin` remote; the draft carries no tag until the workflow publishes it)
7. **Upload assets**: `gh release upload` the zip, checksum, and test bundle to the draft release
8. **Trigger the GitHub release workflow**: start the workflow with `gh workflow run release.yml` (`workflow_dispatch`), passing the version and draft release ID. The script waits for the result with `gh run list` / `gh run view`. The workflow (not the script) does steps 9 to 11 on GitHub:
9. **Final check on GitHub** (workflow, `runs-on: windows-latest`): download the draft's assets, verify the checksum, extract, run `INVedit.exe --selftest` and the prebuilt test bundle (`dotnet vstest` on the test dll). No building on GitHub
10. **Tag and publish** (workflow): only if the tests pass, create an annotated git tag `v<version>` on the release commit, push it, and publish the draft release
11. **Verify** (workflow): confirm the release is published, the tag points to the right commit, and the published assets match the checksum
12. **Report**: the script prints a summary with the release URL, or, if the workflow failed, the failing output and a link to the workflow run (the release stays a draft)

### Script requirements

- **Dry-run mode**: runs steps 1 to 4 (including 3a) and shows what steps 5 to 12 would do, without pushing, uploading, triggering, or publishing anything
- **Build locally, publish by workflow**: the files are always built and packaged on the local machine by the script. The GitHub workflow never builds; it only tests the uploaded package and publishes it. Publishing is done by the workflow, not by the script
- **GitHub release workflow**: the project has a GitHub workflow that tests a draft release's package and then tags and publishes it. It runs only when triggered by the script (never on ordinary pushes or pull requests). Created and updated together with the script
- **Local test gate, GitHub final check**: the script runs the full test suite locally before pushing anything; the GitHub workflow is the final check before publishing. Both must pass
- **Authentication and GitHub access**: every GitHub call from the script goes through the GitHub CLI (`gh`) using the user's own `gh auth login` session; no token variable is used, and no token is ever hardcoded, logged, or committed. A pre-flight gate (4b) requires `gh` on PATH, a successful `gh auth status`, and the scopes `repo` and `workflow` (if the scopes cannot be read it warns and continues)
- **Release notes**: built from the GitHub issues and PRs closed since the previous tag, and shown to the user for approval before publishing
- **Diagnostics**: logs every step to a log file and exits with a non-zero code on any failure (per the CLAUDE.md diagnostic data rule)
- **Self-update compatibility**: asset names and release tags follow a fixed pattern so the program's self-update can find and verify the newest release (per the CLAUDE.md self-update rule)
- **Failure handling**: if GitHub testing fails or the script fails midway, it reports exactly what was and was not completed. The release stays a draft and no tag is created. It does not delete drafts, tags, or releases on its own; ask the user first

## GitHub CLI setup (one time, Windows)

Install the GitHub CLI (https://cli.github.com/), open a new terminal, and run `gh auth login` (GitHub.com, HTTPS, browser login). The login must include the `repo` and `workflow` scopes; if `gh auth status` lacks one, run `gh auth refresh -s repo -s workflow`. No token environment variable is needed or used. The release script never prints tokens and scrubs token-shaped text from its log. `git push` uses your normal git credentials (`gh auth setup-git` makes git use the gh login). The GitHub workflow itself uses the built-in Actions token with `permissions: contents: write`; nothing there depends on a local variable.

## Running the release script

Only when the user asks for a release, and after the review record and human test record exist:

```
powershell -File release\release.ps1 -Version 1.1.0 -DryRun        # all gates + build + tests + package, no network
powershell -File release\release.ps1 -Version 1.1.0 -NotesFile notes.md   # the real run
```

- Hard gates, each refuses with a `GATE FAILED [name]` message and a non-zero exit code: clean tree on `master`; `AssemblyInfo.cs` version equals `-Version` and tag `v<version>` is free (local and remote); review sign-off; human test record (or `-WaiveHumanTests '<the user's written reason>'`, which an agent must never supply on its own); `tests/run-tests.ps1 -Configuration Release` passes with at least one test; packaged `INVedit.exe --selftest` passes; and the gh pre-flight (gate 4b: `gh` on PATH, logged in, scopes `repo` and `workflow`). A dry-run makes no `gh` call at all (it only checks that `gh` is on PATH) and no git network call. There is no switch that skips the test gate.
- Exit codes: 0 success, 1 a gate or step failed (nothing further done), 2 the GitHub workflow failed (release stays a draft).
- Logs: `release/logs/<timestamp>.log` (gitignored). Packages: `release/out/v<version>/` (gitignored).
- First release: with no previous tag or release, notes cover all closed issues and pull requests (or just the notes file) and the "latest release" lookup (`gh api repos/<slug>/releases/latest`) treats a 404 / "no releases found" as "none".
- Release script self-tests live in `tests/release/release.selftests.ps1` and run as part of `tests/run-tests.ps1`.
- The GitHub workflow `.github/workflows/release.yml` is `workflow_dispatch` only, one job on
  `windows-latest`, `timeout-minutes: 10`, a concurrency group that queues duplicates (never
  cancels a run mid-publish), `permissions: contents: write`. It never builds. It creates the
  annotated tag through the API and publishes the draft only after the checksum, `--selftest`
  and the test bundle all pass.

## Recovering from a failed publish

The workflow's last mutating step makes the tag in three moves: create the annotated tag
object, create the ref `refs/tags/v<version>`, then PATCH the draft to published. Every `gh`
call is followed by an exit-code check, the ref is re-read, and the PATCH runs only after that.
If the run dies after the ref exists but before the PATCH succeeds, this is left on GitHub:

- the release is still a draft (or, if only the verify step failed, published);
- the annotated tag object and `refs/tags/v<version>` exist and point at the release commit;
- a re-run stops at "Tag v<version> already exists; refusing".

Nothing is deleted automatically, by the workflow or by an agent. Stop and tell the user, who
decides. Inspect with read-only commands (replace `<slug>`, `<id>`, `<ver>`):

```
gh run list -R <slug> --workflow release.yml --limit 5
gh run view <run-id> -R <slug> --log-failed
gh api repos/<slug>/releases/<id>                    # draft? tag_name? assets?
gh api repos/<slug>/git/matching-refs/tags/v<ver>    # which tag refs exist
gh api repos/<slug>/git/ref/tags/v<ver>              # the ref and its tag object sha
gh api repos/<slug>/git/tags/<tag-object-sha>        # the object it points at
```

Options for the user: if the tag points at the release commit, publish the draft by hand with
that tag; or delete the tag ref and re-run the workflow. Either is the user's decision.

## Review sign-off records

Every review writes `reviews/<yyyy-mm-dd>-<scope>-<shortsha>.md` containing these lines (one per line, exact keys):

```
Reviewed-Commit: <full 40-character sha>
Reviewer: <agent type/model>
Verdict: APPROVED        (or BLOCKED; exactly one word)
```

followed by findings and fixes. A commit has a sign-off when an APPROVED record names it, or names an ancestor and the only changes since are under `reviews/`, `memory/`, or `tests/human/`. Any code change after the review requires a new review. The script checks this with `git diff --name-only <reviewed> HEAD`.

## Human test record

`tests/human/release-v<version>.md` holds a table `| Step | Result | Notes |` where every Result is exactly `Pass`. It is filled in from the user's reports in `tests/human/TEST-GUIDE.txt`.
## Orchestration

The orchestrator (Sonnet) never runs any of this directly. It delegates each stage to an agent in the background and stays available for the user.

| Stage | Agent (Model) |
|-------|---------------|
| Pre-release code review | general-purpose (Sonnet); Explore (Haiku) for pattern/convention checks |
| Create or update release script | general-purpose (Sonnet) |
| Review of the script itself | general-purpose (Sonnet) |
| Create or update GitHub test workflow | general-purpose (Sonnet) |
| Draft release notes from issues/PRs | general-purpose (Haiku) |
| Dry run and real run of the script (includes GitHub testing) | general-purpose (Haiku) |
| Diagnose a failed release or GitHub test failure | Sonnet, escalate to Plan (Opus) if difficult |

## Release Flow

```
User asks for a release
    ↓
Sonnet confirms version number with the user
    ↓
GATE 1: Agent code review of release code ── Issues ──→ fix, re-review
    ↓ Approved
(Nothing below runs until the review passes)
    ↓
Agent: create or update the release script and GitHub test workflow (code reviewed)
    ↓
Agent: draft release notes → user approves
    ↓
Agent: dry run of script → user approves
    ↓
GATE 2 (local): full automated suite + human test plans ── Fail ──→ fix, back to GATE 1
    ↓ All pass

Agent: run script locally (build → package → push commit → draft release → upload → trigger workflow)
    ↓
GATE 3 (final check on GitHub): release workflow checks the draft package ── Fail ──→ stays draft, report to user, fix, back to GATE 1
    ↓ All pass
Workflow on GitHub: tag → push tag → publish → verify
    ↓
Sonnet reports the release URL to the user
    ↓
Agent: save release record to memory in the solution folder
```

## After the Release

- Close or update the related GitHub issues and reference the release
- Save a release record (version, date, commit, notes) to memory in the solution folder
