# Self-tests for the release script gates (Pester v5 is not installed, so this is a small plain-PowerShell harness).
# Run directly or via tests/run-tests.ps1. Exit code 0 = all passed. Uses temporary git repositories only;
# makes no network call and never touches the real repository.
$ErrorActionPreference = 'Stop'
$testsRoot = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $testsRoot
$releaseDir = Join-Path $repoRoot 'release'
. (Join-Path $releaseDir 'ReleaseLib.ps1')

$tmpRoot = Join-Path ([IO.Path]::GetTempPath()) ('invedit-reltest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmpRoot | Out-Null
$script:pass = 0; $script:fail = 0

function Test-Case([string]$Name, [scriptblock]$Body) {
    $script:Rel.DryRun = $false; $script:Rel.NetworkCalls = 0; $script:Rel.Gh = $null; $script:Rel.GhFound = $null; $script:Rel.GitNetwork = $null; $script:Rel.LogFile = $null
    try { & $Body; $script:pass++; Write-Host "  PASS  $Name" }
    catch { $script:fail++; Write-Host "  FAIL  $Name -> $($_.Exception.Message)" }
}
function Expect-Gate([scriptblock]$Body, [string]$Gate, [string]$Contains = '') {
    $msg = $null
    try { & $Body } catch { $msg = $_.Exception.Message }
    if ($null -eq $msg) { throw "expected GATE FAILED [$Gate] but nothing was refused" }
    if ($msg -notlike "GATE FAILED [[]$Gate[]]*") { throw "expected GATE FAILED [$Gate], got: $msg" }
    if ($Contains -and $msg -notlike "*$Contains*") { throw "message lacks '$Contains': $msg" }
}
function Assert-True($c, [string]$m) { if (-not $c) { throw "assertion failed: $m" } }

function G($repo, [string[]]$a) {
    $r = Invoke-Git $repo (@('-c', 'user.name=t', '-c', 'user.email=t@t', '-c', 'commit.gpgsign=false', '-c', 'core.autocrlf=false') + $a)
    if ($r.ExitCode -ne 0) { throw "git $($a -join ' ') failed: $($r.Output)" }
    return $r.Output
}
function New-TestRepo([string]$Version = '1.1.0') {
    $p = Join-Path $tmpRoot ([guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path (Join-Path $p 'Properties') | Out-Null
    [void](Invoke-Git $p @('init', '-q'))
    [void](G $p @('symbolic-ref', 'HEAD', 'refs/heads/master'))
    Set-Content -LiteralPath (Join-Path $p 'Properties\AssemblyInfo.cs') -Value "[assembly: AssemblyVersion(`"$Version`")]" -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $p 'code.cs') -Value 'class A {}' -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $p '.gitignore') -Value "release/logs/`nrelease/out/" -Encoding UTF8
    [void](G $p @('add', '-A')); [void](G $p @('commit', '-q', '-m', 'init'))
    return $p
}
function Add-Review($repo, [string]$Sha, [string]$Verdict, [string]$Name = 'r1') {
    New-Item -ItemType Directory -Force -Path (Join-Path $repo 'reviews') | Out-Null
    Set-Content -LiteralPath (Join-Path $repo "reviews\$Name.md") -Value "Reviewed-Commit: $Sha`nReviewer: test`nVerdict: $Verdict`n" -Encoding UTF8
}
function Head($repo) { (G $repo @('rev-parse', 'HEAD')).Trim() }

Write-Host 'Release script self-tests'

# ---- gate 1: tree and branch ----
Test-Case 'refuses a dirty tree (untracked file)' {
    $r = New-TestRepo; Set-Content (Join-Path $r 'x.txt') 'x'
    Expect-Gate { Assert-CleanTreeOnBranch -Repo $r } 'clean-tree' 'not clean'
}
Test-Case 'refuses a dirty tree (modified tracked file)' {
    $r = New-TestRepo; Add-Content (Join-Path $r 'code.cs') 'x'
    Expect-Gate { Assert-CleanTreeOnBranch -Repo $r } 'clean-tree'
}
Test-Case 'refuses when not on master' {
    $r = New-TestRepo; [void](G $r @('checkout', '-q', '-b', 'feature'))
    Expect-Gate { Assert-CleanTreeOnBranch -Repo $r } 'branch' 'master'
}
Test-Case 'accepts a clean master and returns the commit' {
    $r = New-TestRepo; $s = Assert-CleanTreeOnBranch -Repo $r
    Assert-True ($s -eq (Head $r)) 'sha returned'
}

# ---- gate 2: version and tag ----
Test-Case 'refuses a wrong version' {
    $r = New-TestRepo '1.0.2'
    Expect-Gate { Assert-VersionAndTag -Repo $r -Version '1.1.0' -SkipRemote } 'version' '1.0.2'
}
Test-Case 'refuses a malformed version' {
    $r = New-TestRepo
    Expect-Gate { Assert-VersionAndTag -Repo $r -Version '1.1' -SkipRemote } 'version'
}
Test-Case 'accepts four-part AssemblyVersion x.y.z.0' {
    $r = New-TestRepo '1.1.0.0'; Assert-VersionAndTag -Repo $r -Version '1.1.0' -SkipRemote
}
Test-Case 'refuses an existing local tag' {
    $r = New-TestRepo; [void](G $r @('tag', '-a', 'v1.1.0', '-m', 'x'))
    Expect-Gate { Assert-VersionAndTag -Repo $r -Version '1.1.0' -SkipRemote } 'tag' 'locally'
}
Test-Case 'refuses an existing remote tag' {
    $r = New-TestRepo
    $script:Rel.GitNetwork = { param($repo, $a) [pscustomobject]@{ ExitCode = 0; Output = "abc123`trefs/tags/v1.1.0" } }
    Expect-Gate { Assert-VersionAndTag -Repo $r -Version '1.1.0' } 'tag' 'remote'
}
Test-Case 'refuses when the remote tag query fails' {
    $r = New-TestRepo
    $script:Rel.GitNetwork = { param($repo, $a) [pscustomobject]@{ ExitCode = 128; Output = 'fatal' } }
    Expect-Gate { Assert-VersionAndTag -Repo $r -Version '1.1.0' } 'tag'
}
Test-Case 'accepts a free tag (first release: no tags anywhere)' {
    $r = New-TestRepo
    $script:Rel.GitNetwork = { param($repo, $a) [pscustomobject]@{ ExitCode = 0; Output = '' } }
    Assert-VersionAndTag -Repo $r -Version '1.1.0'
    Assert-True ($null -eq (Get-PreviousTag -Repo $r)) 'no previous tag on a first release'
}

# ---- gate 3: review sign-off ----
Test-Case 'refuses when reviews/ does not exist' {
    $r = New-TestRepo; Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}
Test-Case 'refuses a BLOCKED review' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'BLOCKED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}
Test-Case 'refuses the unfilled template verdict "APPROVED | BLOCKED"' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'APPROVED | BLOCKED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}
Test-Case 'refuses lowercase verdict' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'approved'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}
Test-Case 'refuses a record naming a commit that does not exist' {
    $r = New-TestRepo; Add-Review $r ('a' * 40) 'APPROVED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}
Test-Case 'accepts APPROVED for an ancestor when only reviews/ changed since' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'APPROVED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Assert-ReviewSignoff -Repo $r
}
Test-Case 'accepts memory/ and tests/human/ changes after the review' {
    $r = New-TestRepo; $s = Head $r; Add-Review $r $s 'APPROVED'
    New-Item -ItemType Directory -Force -Path (Join-Path $r 'memory'), (Join-Path $r 'tests\human') | Out-Null
    Set-Content (Join-Path $r 'memory\n.md') 'n'; Set-Content (Join-Path $r 'tests\human\release-v1.1.0.md') 'n'
    [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Assert-ReviewSignoff -Repo $r
}
Test-Case 'refuses when code changed after the review' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'APPROVED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Add-Content (Join-Path $r 'code.cs') '// change'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'code'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review' 'changed after the review'
}
# A code file moved into memory/ must count as a code change (git diff --no-renames)
Test-Case 'refuses when a code file was renamed into memory/ after the review' {
    $r = New-TestRepo; Add-Review $r (Head $r) 'APPROVED'
    [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    New-Item -ItemType Directory -Force -Path (Join-Path $r 'memory') | Out-Null
    [void](G $r @('mv', 'code.cs', 'memory/code.cs'))
    [void](G $r @('commit', '-q', '-m', 'move code'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review' 'changed after the review'
}
Test-Case 'refuses when a BLOCKED record names the same commit as an APPROVED one' {
    $r = New-TestRepo; $s = Head $r; Add-Review $r $s 'APPROVED' 'a'; Add-Review $r $s 'BLOCKED' 'b'
    [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    Expect-Gate { Assert-ReviewSignoff -Repo $r } 'review'
}

# ---- gate 4: human test record ----
function New-HumanRecord($repo, [string]$Body) {
    New-Item -ItemType Directory -Force -Path (Join-Path $repo 'tests\human') | Out-Null
    Set-Content -LiteralPath (Join-Path $repo 'tests\human\release-v1.1.0.md') -Value $Body -Encoding UTF8
}
Test-Case 'refuses a missing human test record without a waiver' {
    $r = New-TestRepo; Expect-Gate { Assert-HumanTests -Repo $r -Version '1.1.0' } 'human-tests'
}
Test-Case 'refuses a record with a failed step' {
    $r = New-TestRepo; New-HumanRecord $r "| Step | Result | Notes |`n|---|---|---|`n| 1 | Pass | |`n| 2 | Fail | broke |"
    Expect-Gate { Assert-HumanTests -Repo $r -Version '1.1.0' } 'human-tests' 'Fail'
}
Test-Case 'refuses a pending or lowercase result' {
    $r = New-TestRepo; New-HumanRecord $r "| Step | Result | Notes |`n|---|---|---|`n| 1 | pass | |"
    Expect-Gate { Assert-HumanTests -Repo $r -Version '1.1.0' } 'human-tests'
}
Test-Case 'refuses a record with no result rows' {
    $r = New-TestRepo; New-HumanRecord $r "# nothing`n| Step | Result | Notes |`n|---|---|---|"
    Expect-Gate { Assert-HumanTests -Repo $r -Version '1.1.0' } 'human-tests'
}
Test-Case 'accepts a record where every step is Pass' {
    $r = New-TestRepo; New-HumanRecord $r "| Step | Result | Notes |`n|---|---|---|`n| 1 | Pass | |`n| 2 | Pass | ok |"
    Assert-HumanTests -Repo $r -Version '1.1.0'
}
Test-Case 'refuses a one-word waiver' {
    $r = New-TestRepo; Expect-Gate { Assert-HumanTests -Repo $r -Version '1.1.0' -WaiveReason 'skip' } 'human-tests'
}
Test-Case 'accepts a written waiver' {
    $r = New-TestRepo; Assert-HumanTests -Repo $r -Version '1.1.0' -WaiveReason 'User approved skipping on 2026-12-20 because X'
}

# ---- gate 5: tests must pass ----
Test-Case 'refuses a failing test run (exit code 1)' {
    Expect-Gate { Assert-TestResult -Name 'suite' -ExitCode 1 -Output 'RESULT: PASSED total=5' -PassPattern 'RESULT: PASSED total=[1-9]' } 'tests' 'FAILED'
}
Test-Case 'refuses a missing exit code' {
    Expect-Gate { Assert-TestResult -Name 'suite' -ExitCode $null -Output 'RESULT: PASSED total=5' -PassPattern 'PASSED' } 'tests'
}
Test-Case 'refuses exit 0 without a pass line (zero tests)' {
    Expect-Gate { Assert-TestResult -Name 'suite' -ExitCode 0 -Output 'RESULT: PASSED total=0' -PassPattern '(?m)^RESULT: PASSED total=[1-9]\d*\s*$' } 'tests'
}
Test-Case 'accepts exit 0 with a pass line' {
    Assert-TestResult -Name 'suite' -ExitCode 0 -Output "x`nRESULT: PASSED total=12" -PassPattern '(?m)^RESULT: PASSED total=[1-9]\d*\s*$'
}
Test-Case 'a real child process that fails is refused (simulated run-tests)' {
    $f = Join-Path $tmpRoot 'fake-fail.ps1'; Set-Content $f 'Write-Host "RESULT: FAILED"; exit 1'
    $res = Invoke-Native -File 'powershell.exe' -Arguments @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $f)
    Expect-Gate { Assert-TestResult -Name 'suite' -ExitCode $res.ExitCode -Output $res.Output -PassPattern 'RESULT: PASSED' } 'tests'
}
Test-Case 'a real child process that passes is accepted' {
    $f = Join-Path $tmpRoot 'fake-pass.ps1'; Set-Content $f 'Write-Host "RESULT: PASSED total=3"; exit 0'
    $res = Invoke-Native -File 'powershell.exe' -Arguments @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $f)
    Assert-TestResult -Name 'suite' -ExitCode $res.ExitCode -Output $res.Output -PassPattern '(?m)^RESULT: PASSED total=[1-9]\d*\s*$'
}

# ---- gh helpers for the tests: a mock gh runner; nothing here ever starts the real gh ----
function Gh-Ok([string]$Out = '')  { [pscustomobject]@{ ExitCode = 0; Output = $Out } }
function Gh-Err([string]$Out = '') { [pscustomobject]@{ ExitCode = 1; Output = $Out } }
$script:okStatus = "github.com`n  Logged in to github.com account someone (keyring)`n  - Token: gho_************************************`n  - Token scopes: 'gist', 'read:org', 'repo', 'workflow'"

# ---- dry run: no network, no gh write ----
Test-Case 'DryRun makes no gh or git call at all (every network step is a no-op)' {
    $calls = New-Object System.Collections.ArrayList
    $script:Rel.DryRun = $true
    $script:Rel.GhFound = $true
    $script:Rel.Gh = { param($a) [void]$calls.Add('gh ' + ($a -join ' ')); [pscustomobject]@{ ExitCode = 0; Output = '{}' } }
    $script:Rel.GitNetwork = { param($repo, $a) [void]$calls.Add('git'); [pscustomobject]@{ ExitCode = 0; Output = '' } }
    $r = New-TestRepo
    Assert-GhReady
    Assert-VersionAndTag -Repo $r -Version '1.1.0'
    [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null)
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0'
    Push-ReleaseCommit -Repo $r | Out-Null
    New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha ('a' * 40) -Notes 'n' | Out-Null
    Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'x.zip' | Out-Null
    Start-ReleaseWorkflow -Slug 'o/r' -Version '1.1.0' -ReleaseId 1 | Out-Null
    Wait-ReleaseWorkflow -Slug 'o/r' -Since (Get-Date) | Out-Null
    Assert-True ($calls.Count -eq 0) "calls were made: $($calls -join '; ')"
    Assert-True ($script:Rel.NetworkCalls -eq 0) 'NetworkCalls counter is 0'
}
Test-Case 'DryRun: the low-level network functions refuse outright' {
    $script:Rel.DryRun = $true
    $hit = $false; $script:Rel.Gh = { param($a) $script:hit = $true; Gh-Ok }
    foreach ($b in @({ Invoke-GitHubApi -Method GET -Path 'repos/o/r' }, { Invoke-GhNetwork -GhArgs @('release', 'create', 'v1') }, { Invoke-GitNetwork -Repo $tmpRoot -GitArgs @('push') })) {
        $threw = $false; try { & $b } catch { $threw = $true }
        Assert-True $threw "must throw in dry-run: $b"
    }
    Assert-True (-not $hit) 'gh runner was never reached'
}

# ---- gh pre-flight gate ----
Test-Case 'gh missing from PATH is refused with install and login guidance (real run and dry-run)' {
    $script:Rel.GhFound = $false
    Expect-Gate { Assert-GhReady } 'gh' 'gh auth login'
    $script:Rel.DryRun = $true
    Expect-Gate { Assert-GhReady } 'gh' 'cli.github.com'
}
Test-Case 'gh not logged in is refused and tells the user to run gh auth login' {
    $script:Rel.GhFound = $true
    $script:Rel.Gh = { param($a) Gh-Err 'You are not logged into any GitHub hosts. To log in, run: gh auth login' }
    Expect-Gate { Assert-GhReady } 'gh-auth' 'gh auth login'
}
Test-Case 'a token without the workflow scope is refused with the refresh command' {
    $script:Rel.GhFound = $true
    $script:Rel.Gh = { param($a) Gh-Ok "  - Token scopes: 'gist', 'read:org', 'repo'" }
    Expect-Gate { Assert-GhReady } 'gh-scopes' 'gh auth refresh -s workflow'
}
Test-Case 'a token without the repo scope is refused' {
    $script:Rel.GhFound = $true
    $script:Rel.Gh = { param($a) Gh-Ok "  - Token scopes: 'workflow'" }
    Expect-Gate { Assert-GhReady } 'gh-scopes' 'gh auth refresh -s repo'
}
Test-Case 'a token with repo and workflow passes (quoted and unquoted scope lists)' {
    $script:Rel.GhFound = $true
    $script:Rel.Gh = { param($a) Gh-Ok $script:okStatus }
    Assert-GhReady
    $script:Rel.Gh = { param($a) Gh-Ok "Token scopes: gist, repo, workflow" }
    Assert-GhReady
}
Test-Case 'scopes that cannot be determined only warn' {
    $script:Rel.GhFound = $true
    $script:Rel.LogFile = Join-Path $tmpRoot 'warn.log'
    $script:Rel.Gh = { param($a) Gh-Ok "github.com`n  Logged in to github.com account someone (keyring)" }
    Assert-GhReady
    Assert-True ((Get-Content $script:Rel.LogFile -Raw) -like '*WARNING*scopes*') 'warning logged'
}
Test-Case 'the pre-flight only asks gh auth status and never logs its token line' {
    $script:Rel.GhFound = $true
    $seen = New-Object System.Collections.ArrayList
    $script:Rel.LogFile = Join-Path $tmpRoot 'pre.log'
    $script:Rel.Gh = { param($a) [void]$seen.Add($a -join ' '); Gh-Ok "Token: gho_abcdefghijklmnop123456`n  - Token scopes: 'repo', 'workflow'" }
    Assert-GhReady
    Assert-True ($seen.Count -eq 1 -and $seen[0] -eq 'auth status') "calls: $($seen -join ';')"
    Write-RelLog 'oops gho_abcdefghijklmnop123456 and ghp_1234567890abcdef and github_pat_ABCDEF123456'
    $t = Get-Content $script:Rel.LogFile -Raw
    Assert-True ($t -notlike '*abcdefghijklmnop*' -and $t -notlike '*1234567890abcdef*' -and $t -notlike '*ABCDEF123456*') "log: $t"
}
Test-Case 'no GITHUB_TOKEN environment variable is needed anywhere in the pre-flight and notes paths' {
    $saved = $env:GITHUB_TOKEN; $env:GITHUB_TOKEN = $null
    try {
        $script:Rel.GhFound = $true
        $script:Rel.Gh = { param($a) if ($a[0] -eq 'auth') { Gh-Ok $script:okStatus } elseif ($a -join ' ' -like '*releases/latest*') { Gh-Err 'gh: Not Found (HTTP 404)' } else { Gh-Ok '[]' } }
        Assert-GhReady
        [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null)
    } finally { $env:GITHUB_TOKEN = $saved }
}

# ---- first release paths (all through gh) ----
Test-Case 'first release: gh 404 on releases/latest means none; notes cover all closed issues' {
    $calls = New-Object System.Collections.ArrayList
    $script:Rel.Gh = {
        param($a)
        $j = $a -join ' '; [void]$calls.Add($j)
        if ($j -like '*releases/latest*') { return (Gh-Err "{`"message`":`"Not Found`"}`ngh: Not Found (HTTP 404)") }
        if ($j -like '*issues?*') { return (Gh-Ok '[{"number":3,"title":"Fix book","closed_at":"2026-01-01T00:00:00Z"},{"number":4,"title":"A PR","pull_request":{"url":"x"},"closed_at":"2026-01-02T00:00:00Z"}]') }
        return (Gh-Err 'unexpected')
    }
    $n = Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null
    Assert-True ($n -like '*Issue #3: Fix book*' -and $n -like '*PR #4: A PR*') "notes: $n"
    Assert-True (-not ($calls | Where-Object { $_ -like '*since=*' })) 'first release must not filter by since'
    Assert-True (-not ($calls | Where-Object { $_ -notlike 'api -X GET *' })) "only GETs: $($calls -join ';')"
}
Test-Case 'first release: "no releases found" text is also treated as none' {
    $script:Rel.Gh = { param($a) if (($a -join ' ') -like '*latest*') { Gh-Err 'no releases found' } else { Gh-Ok '[]' } }
    Assert-True ((Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null) -eq 'Release v1.1.0.') 'plain note'
}
Test-Case 'a gh failure other than 404 is NOT treated as "no release"' {
    $script:Rel.Gh = { param($a) Gh-Err 'gh: Server Error (HTTP 500)' }
    $threw = $false; try { [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null) } catch { $threw = $true }
    Assert-True $threw 'HTTP 500 must throw'
}
Test-Case 'later release: notes use the previous release date' {
    $calls = New-Object System.Collections.ArrayList
    $script:Rel.Gh = { param($a) $j = $a -join ' '; [void]$calls.Add($j); if ($j -like '*/latest*') { Gh-Ok '{"published_at":"2026-01-01T00:00:00Z"}' } else { Gh-Ok '[]' } }
    [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.2.0' -NotesFile $null)
    Assert-True ($calls | Where-Object { $_ -like '*since=2026-01-01*' }) 'since filter used'
}
Test-Case 'a notes file wins and a missing one is refused' {
    $f = Join-Path $tmpRoot 'notes.md'; Set-Content $f 'My notes'
    $n = Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $f
    Assert-True ($n.Trim() -eq 'My notes') 'notes file used'
    Expect-Gate { Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile (Join-Path $tmpRoot 'nope.md') } 'notes'
}
Test-Case 'first release: no existing release passes; an existing draft is refused (never deleted)' {
    $script:Rel.Gh = { param($a) Gh-Ok '[]' }
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0'
    $oneDraft = '[{"id":9,"tag_name":"v1.1.0",' +
        '"name":"INVedit v1.1.0","draft":true}]'
    $script:Rel.Gh = {
        param($a)
        if ($a[2] -ne 'GET') { throw "no non-GET call allowed: $($a -join ' ')" }
        Gh-Ok $oneDraft
    }
    Expect-Gate { Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0' } 'release' 'id 9'
}
Test-Case 'first release: the draft is created with gh release create --draft, tag v1.1.0, the release commit and the notes' {
    $script:sent = New-Object System.Collections.ArrayList
    $script:notesSeen = $null
    $script:Rel.Gh = {
        param($a)
        [void]$script:sent.Add($a -join ' ')
        if ($a[0] -eq 'release') { $i = [array]::IndexOf($a, '--notes-file'); $script:notesSeen = Get-Content -LiteralPath $a[$i + 1] -Raw; return (Gh-Ok 'https://github.com/o/r/releases/tag/untagged-abc') }
        if ($a[0] -eq 'api') {
            $t = '"target_commitish":"' + ('b' * 40) + '","html_url":"https://x/y"'
            $j = '[{"id":42,"tag_name":"v1.1.0","name":"INVedit v1.1.0","draft":true,'
            return (Gh-Ok ($j + $t + '}]'))
        }
        return (Gh-Err 'unexpected')
    }
    $rel = New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha ('b' * 40) -Notes 'my notes'
    Assert-True ($rel.id -eq 42) 'release id read back'
    $create = $script:sent[0]
    Assert-True ($create -like 'release create v1.1.0 --draft --target bbbbbbbb*' -and $create -like '* -R o/r') "create: $create"
    Assert-True ($script:notesSeen.Trim() -eq 'my notes') 'notes passed via file'
    Assert-True (-not ($script:sent | Where-Object { $_ -like 'release delete*' -or $_ -like 'release edit*' -or $_ -like '*--draft=false*' -or $_ -like '*--latest*' })) 'no delete/publish'
}
Test-Case 'a draft whose id cannot be read back throws (and nothing is deleted)' {
    $script:sent = New-Object System.Collections.ArrayList
    $script:Rel.Gh = { param($a) [void]$script:sent.Add($a -join ' '); if ($a[0] -eq 'release') { Gh-Ok 'https://x' } else { Gh-Ok '[]' } }
    $threw = $false
    $b40 = 'b' * 40
    try { New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha $b40 -Notes 'n' `
        -Attempts 2 -DelaySeconds 0 | Out-Null }
    catch { $threw = $_.Exception.Message -like '*NOT deleted*' }
    Assert-True $threw 'must explain the draft was left alone'
}
Test-Case 'a failing gh release create throws' {
    $script:Rel.Gh = { param($a) Gh-Err 'HTTP 422 tag exists' }
    $threw = $false; try { New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha ('b' * 40) -Notes 'n' | Out-Null } catch { $threw = $true }
    Assert-True $threw 'must throw'
}
Test-Case 'asset upload goes through gh release upload on the draft tag' {
    $script:sent = New-Object System.Collections.ArrayList
    $script:Rel.Gh = { param($a) [void]$script:sent.Add($a -join ' '); Gh-Ok '' }
    Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'C:\out\INVedit-v1.1.0.zip' | Out-Null
    Assert-True ($script:sent[0] -eq 'release upload v1.1.0 C:\out\INVedit-v1.1.0.zip -R o/r') "upload: $($script:sent[0])"
    $script:Rel.Gh = { param($a) Gh-Err 'boom' }
    $threw = $false; try { Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'x.zip' | Out-Null } catch { $threw = $true }
    Assert-True $threw 'failed upload throws'
}
# ---- draft id lookup and resume (reuse of an existing draft) ----
$script:shaA = 'a' * 40
$script:shaB = 'b' * 40
# One release object as the API returns it (a draft's html_url is "untagged-...", with no tag).
# -TagName overrides tag_name (a draft may report "untagged-<hex>"); -Name overrides the name.
function New-RelJson([int]$Id, [string]$Tag, [bool]$Draft, [string]$Sha, [string[]]$Assets = @(),
                     [string]$TagName = '', [string]$Name = '') {
    if (-not $Name) { $Name = "INVedit $Tag" }
    $tn = if ($TagName) { $TagName } else { $Tag }
    $d = if ($Draft) { 'true' } else { 'false' }
    $u = if ($Draft) { 'untagged-721a373ce608a0a24c3d' } else { $Tag }
    # Assets carry the real field set of the API (id, name, size, state, browser_download_url).
    $n = 0
    $as = '[' + (($Assets | ForEach-Object {
        $n++
        '{"id":' + (9000 + $n) + ',"name":"' + $_ + '","size":1234,"state":"uploaded",' +
            '"browser_download_url":"https://github.com/o/r/releases/download/' + $u + '/' +
            $_ + '"}'
    }) -join ',') + ']'
    '{"id":' + $Id + ',"tag_name":"' + $tn + '","target_commitish":"' + $Sha + '",' +
        '"name":"' + $Name + '","draft":' + $d + ',"prerelease":false,' +
        '"assets":' + $as + ',' +
        '"html_url":"https://github.com/o/r/releases/tag/' + $u + '"}'
}
function New-RelList([string[]]$Items) { '[' + ($Items -join ',') + ']' }
# Installs a mock gh that records every call in $script:sent and answers with $Reply.
function Use-Gh([scriptblock]$Reply) {
    $script:sent = New-Object System.Collections.ArrayList
    $script:reply = $Reply
    $script:Rel.Gh = { param($a) [void]$script:sent.Add($a -join ' '); & $script:reply $a }
}
function Test-OnlyGets { -not ($script:sent | Where-Object { $_ -notlike 'api -X GET *' }) }
# A plain local repo: the gate needs -Repo whenever -Sha is given (the sha never has to exist in it).
$script:plainRepo = New-TestRepo
function Get-Reusable {
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0' -Sha $shaB -Repo $script:plainRepo
}
function New-TestDraft {
    New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha $shaB -Notes 'n' -Attempts 3 -DelaySeconds 0
}
function Test-Throws([scriptblock]$Body, [string]$Like) {
    try { & $Body } catch { return ($_.Exception.Message -like $Like) }
    return $false
}

Test-Case 'id lookup: finds the draft by tag + draft + commit despite an untagged-... html_url' {
    $json = New-RelList @((New-RelJson 7 'v1.0.0' $false $shaA),
        (New-RelJson 489 'v1.1.0' $true $shaB))
    $m = Select-DraftRelease -List ($json | ConvertFrom-Json) -Version '1.1.0' -Sha $shaB
    Assert-True ($m.id -eq 489) 'matched id 489'
    Assert-True ($m.html_url -like '*untagged-*') 'fixture really has an untagged url'
}
Test-Case 'id lookup: zero matches gives null (wrong commit, published, empty list)' {
    $l = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaA), (New-RelJson 2 'v1.1.0' $false $shaB))
    $l = $l | ConvertFrom-Json
    Assert-True ($null -eq (Select-DraftRelease -List $l -Version '1.1.0' -Sha $shaB)) 'no match'
    Assert-True ($null -eq (Select-DraftRelease -List @() -Version '1.1.0' -Sha $shaB)) 'empty'
}
Test-Case 'id lookup: two matching drafts throw and name both ids' {
    $l = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaB), (New-RelJson 2 'v1.1.0' $true $shaB))
    $l = $l | ConvertFrom-Json
    $sel = { Select-DraftRelease -List $l -Version '1.1.0' -Sha $shaB }
    $ok = Test-Throws $sel '*more than one draft*1, 2*'
    Assert-True $ok 'two matches must throw'
}
Test-Case 'id lookup: follows pagination until a short page' {
    $filler = (1..100 | ForEach-Object { New-RelJson (1000 + $_) "v0.$_" $false $shaA }) -join ','
    $last = New-RelList @((New-RelJson 489 'v1.1.0' $true $shaB))
    Use-Gh { param($a) if ($a[3] -like '*page=1') { Gh-Ok "[$filler]" } else { Gh-Ok $last } }
    $all = Get-ReleaseList -Slug 'o/r'
    Assert-True ($all.Count -eq 101) "count $($all.Count)"
    Assert-True ($script:sent.Count -eq 2) "calls: $($script:sent.Count)"
    Assert-True ($script:sent[1] -like '*page=2') 'second call asks for page 2'
    $m = Select-DraftRelease -List $all -Version '1.1.0' -Sha $shaB
    Assert-True ($null -ne $m) 'found on page 2'
}
Test-Case 'draft creation retries until the new draft is listed, then returns its id' {
    $script:n = 0
    $listed = New-RelList @((New-RelJson 489 'v1.1.0' $true $shaB))
    Use-Gh {
        param($a)
        if ($a[0] -eq 'release') { return (Gh-Ok 'https://github.com/o/r/releases/tag/untagged-x') }
        $script:n++
        if ($script:n -lt 3) { Gh-Ok '[]' } else { Gh-Ok $listed }
    }
    $rel = New-TestDraft
    Assert-True ($rel.id -eq 489 -and $script:n -eq 3) "id $($rel.id) after $($script:n) lists"
}
Test-Case 'draft creation: two matching drafts throw and nothing is deleted' {
    $two = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaB), (New-RelJson 2 'v1.1.0' $true $shaB))
    Use-Gh { param($a) if ($a[0] -eq 'release') { Gh-Ok 'u' } else { Gh-Ok $two } }
    Assert-True (Test-Throws { New-TestDraft | Out-Null } '*more than one draft*') 'must throw'
    Assert-True (-not ($script:sent | Where-Object { $_ -like '*delete*' })) 'no delete'
}
Test-Case 'resume: a draft for the same commit is reused (logged), only GET calls are made' {
    $script:Rel.LogFile = Join-Path $tmpRoot 'reuse.log'
    $one = New-RelList @((New-RelJson 489 'v1.1.0' $true $shaB))
    Use-Gh { param($a) Gh-Ok $one }
    $d = Get-Reusable
    Assert-True ($d.id -eq 489) 'returns the draft'
    $log = Get-Content $script:Rel.LogFile -Raw
    Assert-True ($log -like '*reusing existing draft id 489*') 'logged'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'resume: a published release for the tag is refused even for the same commit' {
    $one = New-RelList @((New-RelJson 5 'v1.1.0' $false $shaB))
    Use-Gh { param($a) Gh-Ok $one }
    Expect-Gate { Get-Reusable } 'release' 'published release'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'resume: a draft for another commit is refused and not deleted' {
    $one = New-RelList @((New-RelJson 6 'v1.1.0' $true $shaA))
    Use-Gh { param($a) Gh-Ok $one }
    Expect-Gate { Get-Reusable } 'release' 'not this release commit'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'resume: other tags do not matter; no release at all gives null' {
    $one = New-RelList @((New-RelJson 3 'v1.0.0' $false $shaA))
    Use-Gh { param($a) Gh-Ok $one }
    Assert-True ($null -eq (Get-Reusable)) 'null'
}
Test-Case 'resume: notes go through the API (PATCH) for a draft, never for a published release' {
    Use-Gh { param($a) Gh-Ok '{"id":489}' }
    $draft = [pscustomobject]@{ id = 489; draft = $true }
    $pub = [pscustomobject]@{ id = 5; draft = $false }
    Update-DraftNotes -Slug 'o/r' -Release $draft -Notes 'new' | Out-Null
    $c = $script:sent[0]
    Assert-True ($c -like 'api -X PATCH repos/o/r/releases/489 --input *') $c
    $upd = { Update-DraftNotes -Slug 'o/r' -Release $pub -Notes 'x' }
    $refused = Test-Throws $upd '*not a draft*'
    Assert-True $refused 'refused'
    Assert-True ($script:sent.Count -eq 1) 'no second call'
}
Test-Case 'asset upload uses --clobber only when asked (reusing a draft)' {
    Use-Gh { param($a) Gh-Ok '' }
    Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'a.zip' | Out-Null
    Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'a.zip' -Clobber | Out-Null
    Assert-True ($script:sent[0] -notlike '*--clobber*') 'fresh draft: no clobber'
    $want = 'release upload v1.1.0 a.zip -R o/r --clobber'
    Assert-True ($script:sent[1] -eq $want) $script:sent[1]
}
Test-Case 'dry-run: the resume gate, notes update and clobber upload make zero network calls' {
    $script:Rel.DryRun = $true
    $script:Rel.Gh = { param($a) throw 'gh must not be called' }
    Assert-True ($null -eq (Get-Reusable)) 'null in dry-run'
    $draft = [pscustomobject]@{ id = 1; draft = $true }
    Update-DraftNotes -Slug 'o/r' -Release $draft -Notes 'n' | Out-Null
    Add-ReleaseAsset -Slug 'o/r' -Tag 'v1.1.0' -File 'a.zip' -Clobber | Out-Null
    Assert-True ($script:Rel.NetworkCalls -eq 0) 'NetworkCalls is 0'
}
# ---- reuse of a draft whose target is an ancestor of the release commit ----
# Temp repo: c1 -> c2 (HEAD, the release commit); 'side' is a commit not reachable from c2.
function New-AncestryRepo {
    $r = New-TestRepo
    $c1 = Head $r
    Add-Content (Join-Path $r 'code.cs') 'y'; [void](G $r @('commit', '-qam', 'c2'))
    $c2 = Head $r
    [void](G $r @('checkout', '-q', '-b', 'side', $c1))
    Add-Content (Join-Path $r 'code.cs') 'z'; [void](G $r @('commit', '-qam', 'side'))
    $side = Head $r
    [void](G $r @('checkout', '-q', 'master'))
    [pscustomobject]@{ Repo = $r; C1 = $c1; C2 = $c2; Side = $side }
}
function Get-Moved($a, [string]$Target) {
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 -Repo $a.Repo
}
Test-Case 'ancestor draft: target an ancestor (full or short sha) is returned for reuse' {
    $a = New-AncestryRepo
    foreach ($t in @($a.C1, $a.C1.Substring(0, 7))) {
        $one = New-RelList @((New-RelJson 489 'v1.1.0' $true $t))
        Use-Gh { param($x) Gh-Ok $one }
        Assert-True ((Get-Moved $a $t).id -eq 489) "reusable for target $t"
        Assert-True (Test-OnlyGets) 'only GET calls'
    }
}
Test-Case 'ancestor draft: target equal to the release commit is reused (full or short)' {
    $a = New-AncestryRepo
    foreach ($t in @($a.C2, $a.C2.Substring(0, 7))) {
        $one = New-RelList @((New-RelJson 489 'v1.1.0' $true $t))
        Use-Gh { param($x) Gh-Ok $one }
        Assert-True ((Get-Moved $a $t).id -eq 489) "reusable for target $t"
    }
}
Test-Case 'ancestor draft: a non-ancestor target is refused, nothing deleted' {
    $a = New-AncestryRepo
    $one = New-RelList @((New-RelJson 6 'v1.1.0' $true $a.Side))
    Use-Gh { param($x) Gh-Ok $one }
    Expect-Gate { Get-Moved $a $a.Side } 'release' 'nor an ancestor'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'ancestor draft: unknown and garbage targets are refused' {
    $a = New-AncestryRepo
    foreach ($t in @(('c' * 40), 'master', 'not a sha; rm -rf', '')) {
        $one = New-RelList @((New-RelJson 6 'v1.1.0' $true $t))
        Use-Gh { param($x) Gh-Ok $one }
        Expect-Gate { Get-Moved $a $t } 'release' 'nor an ancestor'
    }
}
Test-Case 'ancestor draft: published release or several drafts still refuse' {
    $a = New-AncestryRepo
    $pub = New-RelList @((New-RelJson 5 'v1.1.0' $false $a.C1))
    Use-Gh { param($x) Gh-Ok $pub }
    Expect-Gate { Get-Moved $a $a.C1 } 'release' 'published release'
    $two = New-RelList @((New-RelJson 1 'v1.1.0' $true $a.C1), (New-RelJson 2 'v1.1.0' $true $a.C1))
    Use-Gh { param($x) Gh-Ok $two }
    Expect-Gate { Get-Moved $a $a.C1 } 'release' 'more than one draft'
}
Test-Case 'ancestor draft: PATCH body holds only target_commitish and body, no token' {
    $script:bodies = New-Object System.Collections.ArrayList
    $script:Rel.Gh = {
        param($a)
        $i = [array]::IndexOf($a, '--input')
        if ($i -ge 0) { [void]$script:bodies.Add([IO.File]::ReadAllText($a[$i + 1])) }
        Gh-Ok '{"id":489}'
    }
    $draft = [pscustomobject]@{ id = 489; draft = $true }
    Update-DraftNotes -Slug 'o/r' -Release $draft -Notes 'notes' -Target $shaB | Out-Null
    $o = $script:bodies[0] | ConvertFrom-Json
    $names = @($o.PSObject.Properties.Name | Sort-Object) -join ','
    Assert-True ($names -eq 'body,target_commitish') "keys: $names"
    Assert-True ($o.target_commitish -eq $shaB -and $o.body -eq 'notes') 'values'
    Assert-True ($script:bodies[0] -notmatch '(?i)token|ghp_|authorization') 'no token'
}
Test-Case 'ancestor draft: PATCH with a target is refused for a published release' {
    Use-Gh { param($x) Gh-Ok '{}' }
    $pub = [pscustomobject]@{ id = 5; draft = $false }
    $go = { Update-DraftNotes -Slug 'o/r' -Release $pub -Notes 'x' -Target $shaB }
    Assert-True (Test-Throws $go '*not a draft*') 'refused'
    Assert-True ($script:sent.Count -eq 0) 'no call made'
}
Test-Case 'ancestor draft: re-read confirms the moved target, a mismatch aborts' {
    $d = [pscustomobject]@{ id = 489; draft = $true }
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaB) }
    Assert-True ((Assert-DraftTarget -Slug 'o/r' -Release $d -Sha $shaB).id -eq 489) 'matches'
    Assert-True ($script:sent[0] -eq 'api -X GET repos/o/r/releases/489') $script:sent[0]
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaA) }
    $chk = { Assert-DraftTarget -Slug 'o/r' -Release $d -Sha $shaB }
    Assert-True (Test-Throws $chk '*targets*not*') 'target mismatch'
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $false $shaB) }
    Assert-True (Test-Throws $chk '*draft*') 'not a draft'
}
Test-Case 'ancestor draft: dry-run makes zero network calls (gate, PATCH, re-read)' {
    $script:Rel.DryRun = $true
    $script:Rel.Gh = { param($x) throw 'gh must not be called' }
    $a = New-AncestryRepo
    Assert-True ($null -eq (Get-Moved $a $a.C1)) 'null in dry-run'
    $d = [pscustomobject]@{ id = 1; draft = $true }
    Update-DraftNotes -Slug 'o/r' -Release $d -Notes 'n' -Target $a.C2 | Out-Null
    Assert-DraftTarget -Slug 'o/r' -Release $d -Sha $a.C2 | Out-Null
    Assert-True ($script:Rel.NetworkCalls -eq 0) 'NetworkCalls is 0'
}
Test-Case 'a token in gh output never reaches the log during draft lookup' {
    $script:Rel.LogFile = Join-Path $tmpRoot 'lookup.log'
    $listed = New-RelList @((New-RelJson 489 'v1.1.0' $true $shaB))
    Use-Gh {
        param($a)
        if ($a[0] -eq 'release') { Gh-Ok 'made with token ghp_selftest_token_value' }
        else { Gh-Ok $listed }
    }
    New-TestDraft | Out-Null
    Assert-True ((Get-Content $script:Rel.LogFile -Raw) -notlike '*ghp_selftest*') 'no token in log'
}
Test-Case 'workflow dispatch uses gh workflow run with version and release id' {
    $script:sent = New-Object System.Collections.ArrayList
    $script:Rel.Gh = { param($a) [void]$script:sent.Add($a -join ' '); Gh-Ok '' }
    Start-ReleaseWorkflow -Slug 'o/r' -Version '1.1.0' -ReleaseId 42 | Out-Null
    $c = $script:sent[0]
    Assert-True ($c -like 'workflow run release.yml -R o/r --ref master*' -and $c -like '*-f version=1.1.0*' -and $c -like '*-f release_id=42*') "dispatch: $c"
}
Test-Case 'waiting for the workflow reports the completed run via gh run list / view' {
    $now = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    $script:Rel.Gh = {
        param($a)
        if ($a[1] -eq 'list') { return (Gh-Ok "[{`"databaseId`":77,`"status`":`"completed`",`"conclusion`":`"success`",`"createdAt`":`"$now`",`"url`":`"u`"}]") }
        if ($a[1] -eq 'view') { return (Gh-Ok '{"status":"completed","conclusion":"success","url":"https://x/runs/77"}') }
        Gh-Err 'unexpected'
    }
    $run = Wait-ReleaseWorkflow -Slug 'o/r' -Since (Get-Date).AddMinutes(-1) -PollSeconds 0
    Assert-True ($run.conclusion -eq 'success' -and $run.id -eq 77 -and $run.html_url -eq 'https://x/runs/77') 'run reported'
}
# One fake run JSON object for the 'gh run list' mock
function Run-Json([int]$Id, [string]$Conclusion, [string]$Created, [string]$Sha) {
    "{`"databaseId`":$Id,`"status`":`"completed`",`"conclusion`":`"$Conclusion`"," +
    "`"createdAt`":`"$Created`",`"url`":`"u$Id`",`"headSha`":`"$Sha`"}"
}
Test-Case 'waiting picks OUR run, not an older or other-commit concurrent dispatch' {
    $script:r_ours = 'a' * 40; $script:r_other = 'b' * 40
    $t0 = (Get-Date).ToUniversalTime()
    $script:r_old = $t0.AddMinutes(-10).ToString('yyyy-MM-ddTHH:mm:ssZ')
    $script:r_t1 = $t0.AddSeconds(2).ToString('yyyy-MM-ddTHH:mm:ssZ')
    $script:r_t2 = $t0.AddSeconds(4).ToString('yyyy-MM-ddTHH:mm:ssZ')
    $script:viewed = New-Object System.Collections.ArrayList
    $script:Rel.Gh = {
        param($a)
        if ($a[1] -eq 'list') {
            return (Gh-Ok ('[' + (@(
                (Run-Json 3 'failure' $script:r_t2 $script:r_other),
                (Run-Json 2 'success' $script:r_t1 $script:r_ours),
                (Run-Json 1 'failure' $script:r_old $script:r_ours)) -join ',') + ']'))
        }
        if ($a[1] -eq 'view') {
            [void]$script:viewed.Add($a[2])
            return (Gh-Ok ("{`"status`":`"completed`",`"conclusion`":`"success`"," +
                          "`"url`":`"https://x/runs/$($a[2])`"}"))
        }
        Gh-Err 'unexpected'
    }
    $run = Wait-ReleaseWorkflow -Slug 'o/r' -Since $t0.ToLocalTime() -PollSeconds 0 `
        -HeadSha $script:r_ours
    Assert-True ($run.id -eq 2 -and $script:viewed[0] -eq '2') "picked run $($run.id)"
    $script:viewed.Clear()
    $run2 = Wait-ReleaseWorkflow -Slug 'o/r' -Since $t0.ToLocalTime() -PollSeconds 0
    Assert-True ($run2.id -eq 2) "without a sha the earliest run is used (got $($run2.id))"
}
Test-Case 'a failed gh api call throws with the status text and logs no token' {
    $script:Rel.LogFile = Join-Path $tmpRoot 'fail.log'
    $script:Rel.Gh = { param($a) Gh-Err 'gh: Bad credentials (HTTP 401) token ghp_selftest_token_value' }
    $msg = $null; try { Invoke-GitHubApi -Method GET -Path 'repos/o/r/x' } catch { $msg = $_.Exception.Message }
    Write-RelLog "failed: $msg"
    Assert-True ($msg -like '*401*') "message: $msg"
    Assert-True ((Get-Content $script:Rel.LogFile -Raw) -notlike '*ghp_selftest*') 'token scrubbed from the log'
}

# ---- packaging ----
Test-Case 'zip uses forward slashes, drops .pdb, and the checksum file has the agreed format' {
    $src = Join-Path $tmpRoot 'pkg'; New-Item -ItemType Directory -Force -Path (Join-Path $src 'include') | Out-Null
    Set-Content (Join-Path $src 'INVedit.exe') 'exe'; Set-Content (Join-Path $src 'INVedit.pdb') 'pdb'; Set-Content (Join-Path $src 'include\items.txt') 'i'
    $zip = Join-Path $tmpRoot 'INVedit-v1.1.0.zip'
    New-ZipFromDirectory -SourceDir $src -ZipPath $zip -ExcludeExtensions @('.pdb')
    $hash = New-Sha256File -File $zip
    $z = [System.IO.Compression.ZipFile]::OpenRead($zip); $names = @($z.Entries | ForEach-Object { $_.FullName }); $z.Dispose()
    Assert-True ($names -contains 'include/items.txt' -and $names -contains 'INVedit.exe' -and -not ($names -contains 'INVedit.pdb')) "entries: $names"
    $line = [IO.File]::ReadAllText("$zip.sha256")
    Assert-True ($line -ceq "$hash  INVedit-v1.1.0.zip`n" -and $hash -match '^[0-9a-f]{64}$') "sha line: $line"
}

# ---- release.ps1 wiring of the reuse path (the v1.1.0 blocker B1 / review M1) ----
# release.ps1 itself needs a full build and test run, so its lookup and write steps live in
# two library functions (Get-ReusableDraft, Publish-ReleaseDraft) that it calls. These tests
# run exactly that sequence in a temp repo against a mock gh that records every call.
Test-Case 'wiring: -Sha without -Repo throws instead of silently refusing ancestors' {
    Use-Gh { param($x) Gh-Ok '[]' }
    $go = { Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0' -Sha $shaB }
    Assert-True (Test-Throws $go '*needs -Repo*') 'must throw'
    $go2 = { Get-ReusableDraft -Repo '' -Slug 'o/r' -Version '1.1.0' -Sha $shaB }
    Assert-True (Test-Throws $go2 '*needs -Repo*') 'wrapper must throw too'
    Assert-True ($script:sent.Count -eq 0) 'no gh call before the throw'
}
Test-Case 'wiring: release.ps1 reaches the gate only through Get-ReusableDraft' {
    $text = Get-Content -LiteralPath (Join-Path $releaseDir 'release.ps1') -Raw
    Assert-True ($text -notmatch 'Assert-NoExistingRelease') 'no direct gate call'
    Assert-True ($text -match 'Get-ReusableDraft -Repo \$repo') 'wrapper gets -Repo $repo'
    Assert-True ($text -match 'Publish-ReleaseDraft') 'publish step is the tested function'
}
# Mock gh for draft 489 whose target is $script:wDraftTarget; after the PATCH it reports the
# release commit. Records every call in $script:sent and the PATCH body in $script:wBody.
function Use-WiringGh([string]$DraftTarget, [string]$Moved, [bool]$Draft = $true) {
    $script:wDraftTarget = $DraftTarget; $script:wMoved = $Moved; $script:wDraft = $Draft
    $script:wBody = $null
    $script:wAssets = @('a.zip', 'a.zip.sha256', 'a-tests.zip')
    Use-Gh {
        param($x)
        $c = $x -join ' '
        $i = [array]::IndexOf($x, '--input')
        if ($i -ge 0) { $script:wBody = [IO.File]::ReadAllText($x[$i + 1]) }
        if ($c -like 'api -X GET repos/o/r/releases/489') {
            return (Gh-Ok (New-RelJson 489 'v1.1.0' $true $script:wMoved $script:wAssets))
        }
        if ($c -like 'api -X GET repos/o/r/releases*') {
            return (Gh-Ok (New-RelList @((New-RelJson 489 'v1.1.0' $script:wDraft $script:wDraftTarget))))
        }
        return (Gh-Ok '{"id":489}')
    }
}
Test-Case 'wiring: ancestor draft -> gates, reuse, PATCH, re-read, clobber upload, dispatch' {
    $a = New-AncestryRepo
    $script:Rel.LogFile = Join-Path $tmpRoot 'wiring.log'
    Use-WiringGh $a.C1 $a.C2
    $sha = Assert-CleanTreeOnBranch -Repo $a.Repo -Branch 'master'
    Assert-True ($sha -eq $a.C2) 'gate 1 returns the release commit'
    $reuse = Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $sha
    Assert-True ($reuse.id -eq 489) 'ancestor draft returned for reuse'
    Assert-True (Test-OnlyGets) 'lookup is read-only'
    $files = @('a.zip', 'a.zip.sha256', 'a-tests.zip')
    $rel = Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $sha -Notes 'N' -Reuse $reuse `
        -Files $files
    Assert-True ($rel.id -eq 489) 'returns the reused draft'
    $log = Get-Content $script:Rel.LogFile -Raw
    Assert-True ($log -like '*reusing existing draft id 489*') 'reuse logged'
    Assert-True ($log -like "*moving its target from $($a.C1) to $sha*") 'target move logged'
    $s = @($script:sent)
    Assert-True ($s.Count -eq 8) "8 gh calls, got $($s.Count): $($s -join ' | ')"
    Assert-True ($s[0] -like 'api -X GET repos/o/r/releases?*') "list: $($s[0])"
    Assert-True ($s[1] -like 'api -X PATCH repos/o/r/releases/489 --input *') "patch: $($s[1])"
    Assert-True ($s[2] -eq 'api -X GET repos/o/r/releases/489') "re-read: $($s[2])"
    for ($k = 0; $k -lt 3; $k++) {
        $want = "release upload untagged-721a373ce608a0a24c3d $($files[$k]) -R o/r --clobber"
        Assert-True ($s[3 + $k] -eq $want) "upload $k : $($s[3 + $k])"
    }
    Assert-True ($s[6] -eq 'api -X GET repos/o/r/releases/489') "asset re-read: $($s[6])"
    $wf = 'workflow run release.yml *-f version=1.1.0*-f release_id=489'
    Assert-True ($s[7] -like $wf) $s[7]
    $vtag = $s | Where-Object { $_ -like 'release upload v1.1.0*' }
    Assert-True (-not $vtag) 'the upload never uses the v1.1.0 tag'
    $o = $script:wBody | ConvertFrom-Json
    $keys = @($o.PSObject.Properties.Name | Sort-Object) -join ','
    Assert-True ($keys -eq 'body,target_commitish') "PATCH keys: $keys"
    Assert-True ($o.target_commitish -eq $sha -and $o.body -eq 'N') 'PATCH values'
}
Test-Case 'wiring: a draft already at the release commit is reused without moving its target' {
    $a = New-AncestryRepo
    Use-WiringGh $a.C2 $a.C2
    $reuse = Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $a.C2
    Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 -Notes 'N' -Reuse $reuse `
        -Files @('a.zip') | Out-Null
    $o = $script:wBody | ConvertFrom-Json
    Assert-True (@($o.PSObject.Properties.Name) -join ',' -eq 'body') 'body only, no target'
    $reread = @($script:sent | Where-Object { $_ -eq 'api -X GET repos/o/r/releases/489' })
    Assert-True ($reread.Count -eq 2) 'one re-read after the PATCH, one after the uploads'
    Assert-True ($script:sent[-2] -eq 'api -X GET repos/o/r/releases/489') 'that re-read is last'
}
Test-Case 'wiring: a draft on a non-ancestor commit is refused with no write' {
    $a = New-AncestryRepo
    Use-WiringGh $a.Side $a.C2
    Expect-Gate { Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 } `
        'release' 'nor an ancestor'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'wiring: a published release for the tag is refused with no write' {
    $a = New-AncestryRepo
    Use-WiringGh $a.C1 $a.C2 $false
    Expect-Gate { Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 } `
        'release' 'published release'
    Assert-True (Test-OnlyGets) 'only GET calls'
}
Test-Case 'wiring: no existing release creates a new draft and uploads without --clobber' {
    $a = New-AncestryRepo
    $script:a = $a   # the mock below runs in another scope
    $script:n = 0
    Use-Gh {
        param($x)
        if ($x[0] -eq 'release' -and $x[1] -eq 'create') { return (Gh-Ok 'https://x/untagged-1') }
        if ($x[0] -eq 'api' -and $x[3] -eq 'repos/o/r/releases/77') {
            return (Gh-Ok (New-RelJson 77 'v1.1.0' $true $script:a.C2 @('a.zip')))
        }
        if ($x[0] -eq 'api' -and $x[3] -like 'repos/o/r/releases?*') {
            $script:n++
            if ($script:n -eq 1) { return (Gh-Ok '[]') }
            return (Gh-Ok (New-RelList @((New-RelJson 77 'v1.1.0' $true $script:a.C2))))
        }
        return (Gh-Ok '')
    }
    $none = Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $a.C2
    Assert-True ($null -eq $none) 'no existing release gives null'
    $rel = Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 -Notes 'N' -Reuse $null `
        -Files @('a.zip')
    Assert-True ($rel.id -eq 77) 'new draft id'
    $up = @($script:sent | Where-Object { $_ -like 'release upload*' })
    Assert-True ($up.Count -eq 1 -and $up[0] -notlike '*--clobber*') "upload: $up"
    $want = 'release upload untagged-721a373ce608a0a24c3d a.zip *'
    Assert-True ($up[0] -like $want) "untagged tag: $up"
    Assert-True ($script:sent[-1] -like 'workflow run*release_id=77') $script:sent[-1]
}
# ---- upload names the draft by its untagged-... tag (gh cannot find a draft by v<Version>) ----
Test-Case 'upload tag: taken from the verified draft html_url, never v<Version>' {
    $d = (New-RelJson 489 'v1.1.0' $true $shaB) | ConvertFrom-Json
    $t = Get-DraftUploadTag -Release $d -Version '1.1.0'
    Assert-True ($t -ceq 'untagged-721a373ce608a0a24c3d') "tag: $t"
    $pub = (New-RelJson 5 'v1.1.0' $false $shaB) | ConvertFrom-Json
    $g1 = { Get-DraftUploadTag -Release $pub -Version '1.1.0' }
    Assert-True (Test-Throws $g1 '*not a draft*') 'published refused'
    $other = (New-RelJson 6 'v1.0.0' $true $shaB) | ConvertFrom-Json
    $g2 = { Get-DraftUploadTag -Release $other -Version '1.1.0' }
    Assert-True (Test-Throws $g2 '*not v1.1.0*') 'wrong tag refused'
    $bad = (New-RelJson 7 'v1.1.0' $true $shaB) | ConvertFrom-Json
    $bad.html_url = 'https://github.com/o/r/releases/tag/evil;name'
    $g3 = { Get-DraftUploadTag -Release $bad -Version '1.1.0' }
    Assert-True (Test-Throws $g3 '*cannot derive*') 'odd url refused'
}
# ---- both real draft shapes (v<ver> right after create, untagged-<hex> later) ----
$script:uTag = 'untagged-721a373ce608a0a24c3d'
Test-Case 'untagged form: lookup selects it; other-name draft ignored; mixed forms count' {
    $l = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaB @() $uTag 'Other name'),
        (New-RelJson 489 'v1.1.0' $true $shaB @() $uTag))
    $m = Select-DraftRelease -List ($l | ConvertFrom-Json) -Version '1.1.0' -Sha $shaB
    Assert-True ($m.id -eq 489 -and $m.tag_name -ceq $uTag) 'untagged draft 489 chosen'
    $two = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaB @() $uTag),
        (New-RelJson 2 'v1.1.0' $true $shaB))
    $sel = { Select-DraftRelease -List ($two | ConvertFrom-Json) -Version '1.1.0' -Sha $shaB }
    Assert-True (Test-Throws $sel '*more than one draft*') 'mixed forms count together'
}
Test-Case 'untagged form: reuse works, foreign-name draft ignored, publish and pairs refuse' {
    $one = New-RelList @((New-RelJson 489 'v1.1.0' $true $shaB @() $uTag))
    Use-Gh { param($a) Gh-Ok $one }
    Assert-True ((Get-Reusable).id -eq 489) 'untagged draft reused'
    Assert-True (Test-OnlyGets) 'only GET calls'
    $oth = New-RelList @((New-RelJson 9 'v1.1.0' $true $shaA @() $uTag 'Something else'))
    Use-Gh { param($a) Gh-Ok $oth }
    Assert-True ($null -eq (Get-Reusable)) 'other-name draft ignored'
    $pub = New-RelList @((New-RelJson 5 'v1.1.0' $false $shaB),
        (New-RelJson 489 'v1.1.0' $true $shaB @() $uTag))
    Use-Gh { param($a) Gh-Ok $pub }
    Expect-Gate { Get-Reusable } 'release' 'published release'
    $two = New-RelList @((New-RelJson 1 'v1.1.0' $true $shaB @() $uTag),
        (New-RelJson 2 'v1.1.0' $true $shaB))
    Use-Gh { param($a) Gh-Ok $two }
    Expect-Gate { Get-Reusable } 'release' 'more than one draft'
}
Test-Case 'untagged form: upload uses the untagged name and no second draft is created' {
    $d = (New-RelJson 489 'v1.1.0' $true $shaB @() $uTag) | ConvertFrom-Json
    Assert-True ((Get-DraftUploadTag -Release $d -Version '1.1.0') -ceq $uTag) 'untagged name'
    Use-Gh {
        param($x)
        if ($x[0] -eq 'api') {
            return (Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaB @('a.zip') $uTag))
        }
        return (Gh-Ok 'ok')
    }
    Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $shaB -Notes 'N' -Reuse $d `
        -Files @('C:\out\a.zip') | Out-Null
    $up = @($script:sent | Where-Object { $_ -like 'release upload*' })
    Assert-True ($up.Count -eq 1 -and $up[0] -like "release upload $uTag *") "upload: $up"
    Assert-True (-not ($script:sent | Where-Object { $_ -like 'release create*' })) 'no create'
}
Test-Case 'real captured draft shape (public metadata only): reused, upload tag untagged-hex' {
    $sha = 'ca2e57170d227979ebb5f8a60336cb20a3c6b8d6'
    $real = '{"id":489985834,"html_url":"https://github.com/Z098/Z098-INVedit/releases/tag/' +
        'untagged-721a373ce608a0a24c3d","tag_name":"untagged-721a373ce608a0a24c3d",' +
        '"target_commitish":"' + $sha + '","name":"INVedit v1.1.0",' +
        '"draft":true,"prerelease":false,"published_at":null,"assets":[]}'
    Use-Gh { param($a) Gh-Ok "[$real]" }
    $d = Assert-NoExistingRelease -Slug 'Z098/Z098-INVedit' -Version '1.1.0' -Sha $sha `
        -Repo $script:plainRepo
    Assert-True ($d.id -eq 489985834) 'real draft selected'
    $t = Get-DraftUploadTag -Release $d -Version '1.1.0'
    Assert-True ($t -ceq 'untagged-721a373ce608a0a24c3d') "tag $t"
}
# ---- the workflow's own tag check (release.yml) and a re-labelled draft ----
# The workflow cannot run here, so the tag-check expression is cut out of the yaml text and
# evaluated against sample tag names (B1: it once refused the untagged-<hex> form).
function Get-WorkflowTagOk([string]$Tag, [string]$Version = '1.1.0') {
    $yml = Get-Content -LiteralPath (Join-Path $releaseDir '..\.github\workflows\release.yml') -Raw
    # The expression may continue on the next line after a trailing -or.
    $m = [regex]::Match($yml, '(?m)^\s*\$tagOk = (.+?(?:-or\s*\r?\n.+)?)\r?$')
    if (-not $m.Success) { throw 'release.yml has no $tagOk expression' }
    $expr = $m.Groups[1].Value -replace '\r?\n', ' '
    $rel = [pscustomobject]@{ tag_name = $Tag }
    $env:VERSION = $Version
    try { return [bool](Invoke-Expression $expr) } finally { Remove-Item Env:VERSION }
}
Test-Case 'workflow tag check: accepts v<ver> and untagged-<hex>, refuses everything else' {
    Assert-True (Get-WorkflowTagOk 'v1.1.0') 'v1.1.0'
    Assert-True (Get-WorkflowTagOk 'untagged-721a373ce608a0a24c3d') 'real untagged form'
    foreach ($bad in @('v1.1.1', 'main', '', 'untagged-', 'untagged-XYZ', 'untagged-ab cd',
            "untagged-ab`n", 'V1.1.0', 'v1.1.0-beta')) {
        Assert-True (-not (Get-WorkflowTagOk $bad)) "refused: '$bad'"
    }
    $yml = Get-Content -LiteralPath (Join-Path $releaseDir '..\.github\workflows\release.yml') -Raw
    Assert-True ($yml -match 'draft\) \{ throw') 'draft=true check kept'
    Assert-True ($yml -match "a\[0\]\.state -ne 'uploaded'") 'asset state check kept'
    $other = $yml -notmatch '(?m)^\s+(push|pull_request|schedule):'
    Assert-True ($yml -match 'workflow_dispatch:' -and $other) 'manual trigger only'
    Assert-True ($yml -match 'timeout-minutes: 10' -and $yml -match 'contents: write') 'limits kept'
}
Test-Case 'workflow yaml: every run block parses as PowerShell' {
    $yml = Get-Content -LiteralPath (Join-Path $releaseDir '..\.github\workflows\release.yml')
    $blocks = @(); $cur = $null
    foreach ($l in $yml) {
        if ($l -match '^\s+run: \|\s*$') {
            $cur = New-Object System.Collections.ArrayList; continue
        }
        if ($null -ne $cur) {
            if ($l -match '^ {10}' -or $l.Trim() -eq '') { [void]$cur.Add($l) }
            else { $blocks += ,($cur -join "`n"); $cur = $null }
        }
    }
    if ($null -ne $cur) { $blocks += ,($cur -join "`n") }
    Assert-True ($blocks.Count -eq 7) "7 run blocks, got $($blocks.Count)"
    foreach ($b in $blocks) {
        $errs = $null
        [void][System.Management.Automation.Language.Parser]::ParseInput($b, [ref]$null, [ref]$errs)
        Assert-True ($errs.Count -eq 0) "parse errors: $($errs | ForEach-Object { $_.Message })"
    }
}
# M1 of the 6fe8950 review: pwsh does not throw on a failing gh, so the publish step must check
# $LASTEXITCODE after every native call. These are structural text tests of the yaml.
function Get-WorkflowLines { @(Get-Content -LiteralPath (Join-Path $releaseDir '..\.github\workflows\release.yml')) }
function Get-StepLines([string]$StepName) {
    $in = $false; $out = @()
    foreach ($l in (Get-WorkflowLines)) {
        if ($l -match '^\s+- name: ') { $in = ($l -like "*$StepName*"); continue }
        if ($in) { $out += $l }
    }
    return $out
}
function Test-ExitCodeAfter([string[]]$Lines, [string]$Pattern) {
    $n = 0
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -match '^\s*#' -or $Lines[$i] -notmatch $Pattern) { continue }
        $n++
        if ($i + 1 -ge $Lines.Count -or $Lines[$i + 1] -notmatch '\$LASTEXITCODE -ne 0\) \{ throw') {
            throw "no exit-code check after: $($Lines[$i].Trim())"
        }
    }
    return $n
}
Test-Case 'workflow: every gh api call in tag-and-publish is followed by an exit-code check' {
    $s = Get-StepLines 'Tag and publish'
    Assert-True ($s.Count -gt 5) 'step found'
    $n = Test-ExitCodeAfter $s '\bgh api\b'
    Assert-True ($n -eq 4) "tag, ref, re-read and PATCH calls checked (found $n)"
}
Test-Case 'workflow: every gh api and curl call in every step is followed by an exit-code check' {
    $n = Test-ExitCodeAfter (Get-WorkflowLines) '(\bgh api\b|\bcurl\.exe\b)'
    Assert-True ($n -ge 12) "checked $n calls"
}
Test-Case 'workflow: tag sha is validated before the ref, and PATCH comes after the re-read' {
    $s = (Get-StepLines 'Tag and publish') -join "`n"
    $iSha = $s.IndexOf('$tagSha -notmatch'); $iRef = $s.IndexOf('git/refs')
    $iRead = $s.IndexOf('git/ref/tags'); $iPatch = $s.IndexOf('-X PATCH')
    Assert-True ($iSha -ge 0 -and $iSha -lt $iRef) 'sha validated before creating the ref'
    Assert-True ($iRef -lt $iRead -and $iRead -lt $iPatch) 'ref created, re-read, then PATCH'
    Assert-True ($s -match '\[0-9a-f\]\{40\}') '40-hex check present'
    Assert-True ($s -match 'does not match the tag object; not published') 'confirm before PATCH'
}
Test-Case 'workflow: the existing-tag check is an exact ref match, not a prefix match' {
    $s = (Get-StepLines 'Validate inputs') -join "`n"
    Assert-True ($s -match '\$_\.ref -ceq "refs/tags/v\$env:VERSION"') 'exact ref compare'
    Assert-True ($s -match 'already exists; refusing') 'still refuses when the tag exists'
    # evaluate the filter on sample refs
    $sample = @('refs/tags/v1.1.0-rc1', 'refs/tags/v1.1.01', 'refs/tags/v1.1.0')
    $env:VERSION = '1.1.0'
    try {
        $hit = @($sample | ForEach-Object { [pscustomobject]@{ ref = $_ } } |
            Where-Object { $_.ref -ceq "refs/tags/v$env:VERSION" })
        $none = @(@('refs/tags/v1.1.0-rc1') | ForEach-Object { [pscustomobject]@{ ref = $_ } } |
            Where-Object { $_.ref -ceq "refs/tags/v$env:VERSION" })
    } finally { Remove-Item Env:VERSION }
    Assert-True ($hit.Count -eq 1 -and $none.Count -eq 0) 'exact match only'
}
Test-Case 'workflow: the validate and tag-and-publish steps have no line over 100 characters' {
    $long = @((Get-StepLines 'Validate inputs') + (Get-StepLines 'Tag and publish') |
        Where-Object { $_.Length -gt 100 })
    Assert-True ($long.Count -eq 0) "long lines: $($long.Count): $($long | Select-Object -First 1)"
}
Test-Case 'publish: draft reported as v<ver> before the PATCH and untagged-hex after it' {
    $d = (New-RelJson 489 'v1.1.0' $true $shaB @()) | ConvertFrom-Json   # tag_name v1.1.0
    Use-Gh {
        param($x)
        if ($x[0] -eq 'api') {
            return (Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaB @('a.zip') $uTag))   # re-labelled
        }
        return (Gh-Ok 'ok')
    }
    Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $shaB -Notes 'N' -Reuse $d `
        -Files @('C:\out\a.zip') | Out-Null
    $up = @($script:sent | Where-Object { $_ -like 'release upload*' })
    Assert-True ($up.Count -eq 1 -and $up[0] -like "release upload $uTag *") "upload: $up"
}Test-Case 'upload: a non-draft release is refused before any gh call' {
    Use-Gh { param($x) Gh-Ok '{}' }
    $pub = (New-RelJson 5 'v1.1.0' $false $shaB) | ConvertFrom-Json
    $go = { Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $shaB -Notes 'N' `
        -Reuse $pub -Files @('a.zip') }
    Assert-True (Test-Throws $go '*not a draft*') 'refused'
    Assert-True ($script:sent.Count -eq 0) "no gh call: $($script:sent -join '|')"
}
Test-Case 'post-upload check: passes with all assets, fails when missing or not a draft' {
    $d = [pscustomobject]@{ id = 489 }
    $files = @('C:\out\a.zip', 'C:\out\a.zip.sha256')
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaB @('a.zip', 'a.zip.sha256')) }
    Assert-True ($null -ne (Assert-DraftAssets -Slug 'o/r' -Release $d -Files $files)) 'passes'
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $true $shaB @('a.zip')) }
    $g1 = { Assert-DraftAssets -Slug 'o/r' -Release $d -Files $files }
    Assert-True (Test-Throws $g1 '*a.zip.sha256*') 'missing asset'
    Use-Gh { param($x) Gh-Ok (New-RelJson 489 'v1.1.0' $false $shaB @('a.zip', 'a.zip.sha256')) }
    Assert-True (Test-Throws $g1 '*no longer a draft*') 'not a draft'
    Assert-True (Test-OnlyGets) 'read-only'
}
Test-Case 'upload: a missing asset after upload stops before the workflow dispatch' {
    $a = New-AncestryRepo
    Use-WiringGh $a.C2 $a.C2
    $script:wAssets = @('a.zip')
    $reuse = Get-ReusableDraft -Repo $a.Repo -Slug 'o/r' -Version '1.1.0' -Sha $a.C2
    $go = { Publish-ReleaseDraft -Slug 'o/r' -Version '1.1.0' -Sha $a.C2 -Notes 'N' `
        -Reuse $reuse -Files @('a.zip', 'b.zip') }
    Assert-True (Test-Throws $go '*lacks asset*b.zip*') 'throws'
    Assert-True (-not ($script:sent | Where-Object { $_ -like 'workflow run*' })) 'no dispatch'
}

# ---- the real script: exit codes ----
function New-ScriptRepo {
    $r = New-TestRepo
    New-Item -ItemType Directory -Force -Path (Join-Path $r 'release') | Out-Null
    Copy-Item (Join-Path $releaseDir 'release.ps1'), (Join-Path $releaseDir 'ReleaseLib.ps1') (Join-Path $r 'release')
    [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'scripts'))
    return $r
}
function Run-Release($repo, [string[]]$a) {
    Invoke-Native -File 'powershell.exe' -Arguments (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repo 'release\release.ps1')) + $a) -WorkDir $repo
}
Test-Case 'release.ps1 -DryRun exits non-zero on a dirty tree' {
    $r = New-ScriptRepo; Set-Content (Join-Path $r 'dirty.txt') 'x'
    $res = Run-Release $r @('-Version', '1.1.0', '-DryRun')
    Assert-True ($res.ExitCode -ne 0 -and $res.Output -like '*GATE FAILED [[]clean-tree[]]*') "exit $($res.ExitCode): $($res.Output)"
}
Test-Case 'release.ps1 -DryRun exits non-zero without a review record' {
    $r = New-ScriptRepo
    $res = Run-Release $r @('-Version', '1.1.0', '-DryRun')
    Assert-True ($res.ExitCode -ne 0 -and $res.Output -like '*GATE FAILED [[]review[]]*') "exit $($res.ExitCode): $($res.Output)"
}
Test-Case 'release.ps1 exits non-zero on a wrong version and on a malformed version' {
    $r = New-ScriptRepo
    $res = Run-Release $r @('-Version', '2.0.0', '-DryRun')
    Assert-True ($res.ExitCode -ne 0 -and $res.Output -like '*GATE FAILED [[]version[]]*') "exit $($res.ExitCode): $($res.Output)"
    $res = Run-Release $r @('-Version', 'abc', '-DryRun')
    Assert-True ($res.ExitCode -ne 0) 'malformed version must fail'
}
Test-Case 'release.ps1 (real run) with a review but no human record stops at the human-test gate' {
    $r = New-ScriptRepo; Add-Review $r (Head $r) 'APPROVED'; [void](G $r @('add', '-A')); [void](G $r @('commit', '-q', '-m', 'rev'))
    $res = Run-Release $r @('-Version', '1.1.0', '-DryRun')
    Assert-True ($res.ExitCode -ne 0 -and $res.Output -like '*GATE FAILED [[]human-tests[]]*') "exit $($res.ExitCode): $($res.Output)"
}

# ---- gate: dev builds are refused ----
function New-StampedExe([string]$Informational) {
    $f = Join-Path $tmpRoot ([guid]::NewGuid().ToString('N') + '.exe')
    $src = "using System.Reflection; [assembly: AssemblyInformationalVersion(`"$Informational`")] class P { static void Main() {} }"
    Add-Type -TypeDefinition $src -OutputAssembly $f -OutputType ConsoleApplication
    return $f
}
Test-Case 'refuses an exe whose version has a -dev suffix' {
    $e = New-StampedExe '1.1.0-dev7'
    Expect-Gate { Assert-ReleaseExeVersion -ExePath $e -Version '1.1.0' } 'dev-build' 'dev build'
}
Test-Case 'refuses an exe whose version differs from the release version' {
    $e = New-StampedExe '1.0.9'
    Expect-Gate { Assert-ReleaseExeVersion -ExePath $e -Version '1.1.0' } 'dev-build' 'expected exactly'
}
Test-Case 'accepts an exe whose version is exactly the release version' {
    $e = New-StampedExe '1.1.0'
    Assert-ReleaseExeVersion -ExePath $e -Version '1.1.0'
}
Test-Case 'refuses a missing exe' {
    Expect-Gate { Assert-ReleaseExeVersion -ExePath (Join-Path $tmpRoot 'nope.exe') -Version '1.1.0' } 'dev-build' 'not found'
}

# ---- cleanup and summary ----
try { Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue } catch { }
Write-Host "Release script self-tests: $($script:pass) passed, $($script:fail) failed"
if ($script:fail -gt 0) { exit 1 }
if ($script:pass -le 0) { exit 1 }
exit 0
