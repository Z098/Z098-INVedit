<#
.SYNOPSIS
  Builds, tests, packages and uploads a release as a DRAFT, then triggers the GitHub release workflow.
.DESCRIPTION
  Run only when the user asks for a release. See RELEASE_WORKFLOW.md.
  HARD GATES (each stops the script with a non-zero exit code; nothing is pushed or uploaded until all pass):
    1 clean git tree on master
    2 AssemblyInfo version == -Version and tag v<Version> does not exist (locally or on the remote)
    3 code-review sign-off record in reviews/ with Verdict: APPROVED for this commit
    4 human test record tests/human/release-v<Version>.md all Pass (or -WaiveHumanTests '<written reason from the user>')
    4b gh is on PATH, logged in, with repo and workflow scopes (a dry-run only checks that gh is on PATH)
    5 tests/run-tests.ps1 passes on the Release build, and INVedit.exe --selftest passes from the packaged output
  Then: package, push, create DRAFT release, upload assets, trigger workflow, wait, report.
  All GitHub access goes through the GitHub CLI (gh) using your own `gh auth login` session (scopes repo and workflow);
  no token variable is needed. Drafts, tags and releases are never deleted.
.PARAMETER Version
  MAJOR.MINOR.PATCH, must equal the version in Properties\AssemblyInfo.cs.
.PARAMETER DryRun
  Runs every gate and the build/test/package steps; prints what the remaining steps would do; makes no network call.
.PARAMETER NotesFile
  Release notes (markdown). Without it, notes are generated from closed issues/PRs since the previous release
  (all of them for the first release).
.PARAMETER WaiveHumanTests
  Written reason from the USER for releasing without the human test record. Never supply this on your own.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [switch]$DryRun,
    [string]$NotesFile,
    [string]$WaiveHumanTests
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

. (Join-Path $PSScriptRoot 'ReleaseLib.ps1')
$script:Rel.DryRun = [bool]$DryRun
$script:Rel.LogFile = Join-Path $logDir ((Get-Date).ToString('yyyyMMdd-HHmmss') + '.log')

try {
    Write-RelLog "release.ps1 Version=$Version DryRun=$([bool]$DryRun) log=$($script:Rel.LogFile)"

    # ---- gates 1-4 ----
    $sha = Assert-CleanTreeOnBranch -Repo $repo -Branch 'master'
    Write-RelLog "GATE 1 ok: clean tree on master at $sha"
    Assert-VersionAndTag -Repo $repo -Version $Version
    Write-RelLog "GATE 2 ok: version $Version, tag v$Version is free"
    Assert-ReviewSignoff -Repo $repo
    Write-RelLog 'GATE 3 ok: code review sign-off'
    Assert-HumanTests -Repo $repo -Version $Version -WaiveReason $WaiveHumanTests
    Write-RelLog 'GATE 4 ok: human tests'

    Assert-GhReady
    Write-RelLog 'GATE 4b ok: GitHub CLI ready'
    $slug = $null
    $reuse = $null
    if (-not $DryRun) {
        $slug = Get-RepoSlug -Repo $repo
        $reuse = Assert-NoExistingRelease -Slug $slug -Version $Version -Sha $sha
        $rid = if ($reuse) { $reuse.id } else { 'none' }
        Write-RelLog "GitHub repository $slug; reusable draft: $rid"
    } else {
        $slug = try { Get-RepoSlug -Repo $repo } catch { '<owner>/<repo>' }
    }
    $prev = Get-PreviousTag -Repo $repo
    if ($prev) { Write-RelLog "previous tag: $prev" } else { Write-RelLog 'no previous tag: this is the first release' }

    # ---- build ----
    Write-RelLog 'building INVedit.sln (Release)'
    $b = Invoke-Native -File 'dotnet' -Arguments @('build', 'INVedit.sln', '-c', 'Release', '--no-incremental', '--nologo') -WorkDir $repo
    Add-Content -LiteralPath $script:Rel.LogFile -Value $b.Output -Encoding UTF8
    if ($b.ExitCode -ne 0) { Stop-Gate 'build' "Release build failed (exit $($b.ExitCode)); see the log." }
    $appDir = Join-Path $repo 'bin\Release\net481'
    $exe = Join-Path $appDir 'INVedit.exe'
    if (-not (Test-Path -LiteralPath $exe)) { Stop-Gate 'build' "$exe was not produced." }
    $fv = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion
    if ($fv -notlike "$Version*") { Stop-Gate 'build' "built exe has version $fv, expected $Version." }
    Assert-ReleaseExeVersion -ExePath $exe -Version $Version

    # ---- gate 5a: full automated test suite on the release build ----
    Write-RelLog 'running tests/run-tests.ps1 -Configuration Release'
    $t = Invoke-Native -File 'powershell.exe' -Arguments @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repo 'tests\run-tests.ps1'), '-Configuration', 'Release') -WorkDir $repo
    Add-Content -LiteralPath $script:Rel.LogFile -Value $t.Output -Encoding UTF8
    Assert-TestResult -Name 'automated test suite' -ExitCode $t.ExitCode -Output $t.Output -PassPattern '(?m)^RESULT: PASSED total=[1-9]\d*\s*$'
    Write-RelLog 'GATE 5a ok: automated test suite passed'

    # ---- package ----
    $out = Join-Path $PSScriptRoot "out\v$Version"
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $zip = Join-Path $out "INVedit-v$Version.zip"
    $testsZip = Join-Path $out "INVedit-v$Version-tests.zip"
    New-ZipFromDirectory -SourceDir $appDir -ZipPath $zip -ExcludeExtensions @('.pdb')
    $hash = New-Sha256File -File $zip
    New-ZipFromDirectory -SourceDir (Join-Path $repo 'tests\INVedit.Tests\bin\Release\net481') -ZipPath $testsZip
    Write-RelLog "packaged $zip (sha256 $hash) and $testsZip"

    # ---- gate 5b: --selftest from the packaged output (extract the zip we are about to ship) ----
    $verify = Join-Path $out 'verify'
    [System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $verify)
    $stLog = Join-Path $out 'selftest.log'
    $st = Invoke-Native -File (Join-Path $verify 'INVedit.exe') -Arguments @('--selftest', '--log', $stLog) -WorkDir $verify
    $stText = if (Test-Path -LiteralPath $stLog) { Get-Content -LiteralPath $stLog -Raw } else { '' }
    Assert-TestResult -Name 'packaged INVedit.exe --selftest' -ExitCode $st.ExitCode -Output $stText -PassPattern 'selftest PASSED'
    Write-RelLog 'GATE 5b ok: packaged --selftest passed'
    Remove-Item -LiteralPath $verify -Recurse -Force

    # ---- nothing may have changed while we built and tested ----
    $sha2 = Assert-CleanTreeOnBranch -Repo $repo -Branch 'master'
    if ($sha2 -ne $sha) { Stop-Gate 'clean-tree' "HEAD moved during the release ($sha -> $sha2)." }

    $notes = Get-ReleaseNotes -Slug $slug -Version $Version -NotesFile $NotesFile

    if ($DryRun) {
        Write-RelLog '--- DRY RUN: all gates, build, tests and packaging passed. The real run would now:'
        Assert-NoExistingRelease -Slug $slug -Version $Version -Sha $sha -Repo $repo | Out-Null
        Push-ReleaseCommit -Repo $repo | Out-Null
        New-DraftRelease -Slug $slug -Version $Version -Sha $sha -Notes $notes | Out-Null
        foreach ($f in @($zip, "$zip.sha256", $testsZip)) { Add-ReleaseAsset -Slug $slug -Tag "v$Version" -File $f | Out-Null }
        Start-ReleaseWorkflow -Slug $slug -Version $Version -ReleaseId '<release id>' | Out-Null
        Wait-ReleaseWorkflow -Slug $slug -Since (Get-Date) | Out-Null
        Write-RelLog "DRY RUN complete. Network calls made: $($script:Rel.NetworkCalls). Assets are in $out"
        exit 0
    }

    # ---- real run: only reached when every gate passed ----
    Push-ReleaseCommit -Repo $repo | Out-Null
    if ($reuse) {
        $release = $reuse   # resume: target is this commit or an ancestor (checked by the gate)
        $old = Get-Target $release
        if ($old -ine $sha) {
            Write-RelLog ("reusing existing draft id $($release.id), " +
                "moving its target from $old to $sha")
            Update-DraftNotes -Slug $slug -Release $release -Notes $notes -Target $sha | Out-Null
            Assert-DraftTarget -Slug $slug -Release $release -Sha $sha | Out-Null
        } else {
            Update-DraftNotes -Slug $slug -Release $release -Notes $notes | Out-Null
        }
        Write-RelLog "reusing existing draft id $($release.id) $($release.html_url)"
    } else {
        $release = New-DraftRelease -Slug $slug -Version $Version -Sha $sha -Notes $notes
        Write-RelLog "draft release created: id $($release.id) $($release.html_url)"
    }
    foreach ($f in @($zip, "$zip.sha256", $testsZip)) {
        Add-ReleaseAsset -Slug $slug -Tag "v$Version" -File $f -Clobber:([bool]$reuse) | Out-Null
    }
    $started = Get-Date
    Start-ReleaseWorkflow -Slug $slug -Version $Version -ReleaseId $release.id | Out-Null
    Write-RelLog 'workflow dispatched; waiting for the result'
    $run = Wait-ReleaseWorkflow -Slug $slug -Since $started -HeadSha $sha
    if ($run.conclusion -eq 'success') {
        Write-RelLog "RELEASE PUBLISHED: https://github.com/$slug/releases/tag/v$Version"
        exit 0
    }
    Write-RelLog "WORKFLOW $($run.conclusion). The release stays a DRAFT (id $($release.id)). Run: $($run.html_url)"
    exit 2
}
catch {
    Write-RelLog ("RELEASE STOPPED: " + $_.Exception.Message)
    Write-RelLog 'Nothing further was done. No drafts, tags or releases were deleted.'
    exit 1
}
