# Release Workflow

A release is built and packaged locally by a release script, uploaded to GitHub as a draft, then tested, tagged, and published by a GitHub workflow. Releases happen only when the user explicitly asks for one.

## Preconditions (all required)

Code review must pass before anything else in the release happens, and the release package must pass testing on GitHub before it is published. **Release testing is done only on GitHub, never locally.** Dev builds are still tested and run locally during development (see TESTING_WORKFLOW.md). Testing or running anything on GitHub, including the GitHub test workflow, is only for releases: it should be set to run only against draft release packages, not on ordinary pushes or pull requests.

1. The user explicitly asked for a release
2. **Code review passes first**: an agent reviews the release code and all issues are fixed
3. The user has approved the version number and release notes
4. Git working tree is clean and on the release branch
5. Human test plans for the release are completed by the user (or the user explicitly approves skipping an item)

Release testing then happens on GitHub (see below): the package is uploaded to a **draft** release, tested there, and published only if the tests pass.

If any precondition fails, stop and report to the user. Do not work around it. If code changes after the review, the review is repeated.

## Release Script

- **Created once** on the first release, then **updated** as the solution changes (never recreated from scratch)
- Lives in the solution folder (e.g., `release/`) and is checked into the repository
- Written in the project's scripting language (PowerShell on Windows unless the project uses something else)
- Built by an agent (Sonnet) and code reviewed before first use

### What the script does

1. **Validate**: clean working tree, correct branch, tag `v<version>` does not already exist locally or on GitHub, and a code review sign-off exists for the current commit. The script refuses to continue if any of these fail
2. **Version**: read the version from the project's single version source; use semantic versioning (`MAJOR.MINOR.PATCH`); confirm it matches the requested release
3. **Build**: produce a clean build (no tests are run locally)
4. **Package**: create the zip package `<name>-v<version>.zip` and a SHA256 checksum file
5. **Push commit**: push the release commit(s) to GitHub
6. **Create draft release**: call the GitHub API (`POST /repos/{owner}/{repo}/releases`) with `draft: true`, `tag_name`, `target_commitish`, release name, and release notes
7. **Upload assets**: upload the zip and checksum to the draft release through the API
8. **Trigger the GitHub release workflow**: start the workflow (e.g., GitHub Actions `workflow_dispatch`) through the API, passing the version and draft release ID. The script waits for the result. The workflow (not the script) does steps 9 to 11 on GitHub:
9. **Test on GitHub** (workflow): download the draft's asset, verify the checksum, extract it, and run the test suite / smoke test against the packaged files
10. **Tag and publish** (workflow): only if the tests pass, create an annotated git tag `v<version>` on the release commit, push it, and publish the draft release
11. **Verify** (workflow): confirm the release is published, the tag points to the right commit, and the published assets match the checksum
12. **Report**: the script prints a summary with the release URL, or, if the workflow failed, the failing output and a link to the workflow run (the release stays a draft)

### Script requirements

- **Dry-run mode**: runs steps 1 to 4 and shows what steps 5 to 12 would do, without pushing, uploading, triggering, or publishing anything
- **Build locally, publish by workflow**: the files are always built and packaged on the local machine by the script. The GitHub workflow never builds; it only tests the uploaded package and publishes it. Publishing is done by the workflow, not by the script
- **GitHub release workflow**: the project has a GitHub workflow that tests a draft release's package and then tags and publishes it. It runs only when triggered by the script (never on ordinary pushes or pull requests). Created and updated together with the script
- **No local release testing**: the script never runs the test suite on the local machine for a release
- **Authentication**: GitHub token comes from an environment variable (e.g., `GITHUB_TOKEN`); never hardcoded, never logged, never committed
- **Release notes**: built from the GitHub issues and PRs closed since the previous tag, and shown to the user for approval before publishing
- **Diagnostics**: logs every step to a log file and exits with a non-zero code on any failure (per the CLAUDE.md diagnostic data rule)
- **Self-update compatibility**: asset names and release tags follow a fixed pattern so the program's self-update can find and verify the newest release (per the CLAUDE.md self-update rule)
- **Failure handling**: if GitHub testing fails or the script fails midway, it reports exactly what was and was not completed. The release stays a draft and no tag is created. It does not delete drafts, tags, or releases on its own; ask the user first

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
Agent: run script locally (build → package → push commit → draft release → upload → trigger workflow)
    ↓
GATE 2 (on GitHub only): release workflow tests the draft package ── Fail ──→ stays draft, report to user, fix, back to GATE 1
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
