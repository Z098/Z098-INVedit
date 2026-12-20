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
$savedToken = $env:GITHUB_TOKEN

function Test-Case([string]$Name, [scriptblock]$Body) {
    $script:Rel.DryRun = $false; $script:Rel.NetworkCalls = 0; $script:Rel.Transport = $null; $script:Rel.GitNetwork = $null; $script:Rel.LogFile = $null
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

# ---- dry run: no network ----
Test-Case 'DryRun makes no network call (every network step is a no-op)' {
    $calls = New-Object System.Collections.ArrayList
    $script:Rel.DryRun = $true
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) [void]$calls.Add("$m $u"); @{ Status = 200; Content = '{}' } }
    $script:Rel.GitNetwork = { param($repo, $a) [void]$calls.Add('git'); [pscustomobject]@{ ExitCode = 0; Output = '' } }
    $r = New-TestRepo
    Assert-VersionAndTag -Repo $r -Version '1.1.0'
    [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null)
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0'
    Push-ReleaseCommit -Repo $r | Out-Null
    New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha ('a' * 40) -Notes 'n' | Out-Null
    Add-ReleaseAsset -Slug 'o/r' -Release $null -File 'x.zip' | Out-Null
    Start-ReleaseWorkflow -Slug 'o/r' -Version '1.1.0' -ReleaseId 1 | Out-Null
    Wait-ReleaseWorkflow -Slug 'o/r' -Since (Get-Date) | Out-Null
    Assert-True ($calls.Count -eq 0) "network calls were made: $($calls -join '; ')"
    Assert-True ($script:Rel.NetworkCalls -eq 0) 'NetworkCalls counter is 0'
}
Test-Case 'DryRun: the low-level network functions refuse outright' {
    $script:Rel.DryRun = $true
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $threw = $false; try { Invoke-GitHubApi -Method GET -Uri 'https://api.github.com/x' } catch { $threw = $true }
    Assert-True $threw 'Invoke-GitHubApi must throw in dry-run'
    $threw = $false; try { Invoke-GitNetwork -Repo $tmpRoot -GitArgs @('push') } catch { $threw = $true }
    Assert-True $threw 'Invoke-GitNetwork must throw in dry-run'
    $env:GITHUB_TOKEN = $savedToken
}

# ---- first release paths ----
Test-Case 'first release: notes cover all closed issues; no previous release does not error' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $uris = New-Object System.Collections.ArrayList
    $script:Rel.Transport = {
        param($m, $u, $h, $b, $f, $c)
        [void]$uris.Add($u)
        if ($u -like '*/releases/latest') { return @{ Status = 404; Content = '{"message":"Not Found"}' } }
        if ($u -like '*/issues*') { return @{ Status = 200; Content = '[{"number":3,"title":"Fix book","closed_at":"2026-01-01T00:00:00Z"},{"number":4,"title":"A PR","pull_request":{"url":"x"},"closed_at":"2026-01-02T00:00:00Z"}]' } }
        return @{ Status = 500; Content = 'unexpected' }
    }
    $n = Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null
    Assert-True ($n -like '*Issue #3: Fix book*' -and $n -like '*PR #4: A PR*') "notes: $n"
    Assert-True (-not ($uris | Where-Object { $_ -like '*since=*' })) 'first release must not filter by since'
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'first release: empty issue list gives a plain note' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) if ($u -like '*/latest') { @{ Status = 404; Content = '' } } else { @{ Status = 200; Content = '[]' } } }
    $n = Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $null
    Assert-True ($n -eq 'Release v1.1.0.') "notes: $n"
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'later release: notes use the previous release date' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $uris = New-Object System.Collections.ArrayList
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) [void]$uris.Add($u); if ($u -like '*/latest') { @{ Status = 200; Content = '{"published_at":"2026-01-01T00:00:00Z"}' } } else { @{ Status = 200; Content = '[]' } } }
    [void](Get-ReleaseNotes -Slug 'o/r' -Version '1.2.0' -NotesFile $null)
    Assert-True ($uris | Where-Object { $_ -like '*since=2026-01-01*' }) 'since filter used'
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'a notes file wins and a missing one is refused' {
    $f = Join-Path $tmpRoot 'notes.md'; Set-Content $f 'My notes'
    $n = Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile $f
    Assert-True ($n.Trim() -eq 'My notes') 'notes file used'
    Expect-Gate { Get-ReleaseNotes -Slug 'o/r' -Version '1.1.0' -NotesFile (Join-Path $tmpRoot 'nope.md') } 'notes'
}
Test-Case 'first release: no existing release passes; an existing draft is refused (never deleted)' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) @{ Status = 200; Content = '[]' } }
    Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0'
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) if ($m -ne 'GET') { throw "no non-GET call allowed: $m" }; @{ Status = 200; Content = '[{"id":9,"tag_name":"v1.1.0","draft":true}]' } }
    Expect-Gate { Assert-NoExistingRelease -Slug 'o/r' -Version '1.1.0' } 'release' 'id 9'
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'first release: the draft is created with draft=true, tag v1.1.0 and the release commit' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $sent = @{}
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) $sent.Method = $m; $sent.Uri = $u; $sent.Body = $b; $sent.Auth = $h.Authorization; @{ Status = 201; Content = '{"id":42,"html_url":"https://x/y","upload_url":"u"}' } }
    $rel = New-DraftRelease -Slug 'o/r' -Version '1.1.0' -Sha ('b' * 40) -Notes 'notes'
    Assert-True ($rel.id -eq 42) 'release returned'
    $body = $sent.Body | ConvertFrom-Json
    Assert-True ($sent.Method -eq 'POST' -and $sent.Uri -eq 'https://api.github.com/repos/o/r/releases') 'POST /releases'
    Assert-True ($body.draft -eq $true -and $body.tag_name -eq 'v1.1.0' -and $body.target_commitish -eq ('b' * 40)) 'draft body'
    Assert-True ($sent.Auth -eq 'Bearer ghp_selftest_token_value') 'token sent as bearer'
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'workflow dispatch passes version and release id' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $sent = @{}
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) $sent.Uri = $u; $sent.Body = $b; @{ Status = 204; Content = '' } }
    Start-ReleaseWorkflow -Slug 'o/r' -Version '1.1.0' -ReleaseId 42 | Out-Null
    $body = $sent.Body | ConvertFrom-Json
    Assert-True ($sent.Uri -like '*/actions/workflows/release.yml/dispatches' -and $body.inputs.version -eq '1.1.0' -and $body.inputs.release_id -eq '42') 'dispatch body'
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'a failed API call throws and the token is not in the message' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) @{ Status = 401; Content = 'Bad credentials' } }
    $msg = $null; try { Invoke-GitHubApi -Method GET -Uri 'https://api.github.com/x' } catch { $msg = $_.Exception.Message }
    Assert-True ($msg -and $msg -like '*401*' -and $msg -notlike '*ghp_selftest*') "message: $msg"
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'the token is scrubbed from log files' {
    $env:GITHUB_TOKEN = 'ghp_selftest_token_value'
    $script:Rel.LogFile = Join-Path $tmpRoot 'scrub.log'
    Write-RelLog 'auth header was Bearer ghp_selftest_token_value ok' | Out-Null
    $t = Get-Content $script:Rel.LogFile -Raw
    Assert-True ($t -notlike '*ghp_selftest*' -and $t -like '*Bearer ****') "log: $t"
    $env:GITHUB_TOKEN = $savedToken
}
Test-Case 'a missing token stops before any request' {
    $env:GITHUB_TOKEN = $null
    $hit = $false; $script:Rel.Transport = { param($m, $u, $h, $b, $f, $c) $script:hit = $true; @{ Status = 200; Content = '{}' } }
    Expect-Gate { Invoke-GitHubApi -Method GET -Uri 'https://api.github.com/x' } 'token'
    $env:GITHUB_TOKEN = $savedToken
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
$env:GITHUB_TOKEN = $savedToken
try { Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue } catch { }
Write-Host "Release script self-tests: $($script:pass) passed, $($script:fail) failed"
if ($script:fail -gt 0) { exit 1 }
if ($script:pass -le 0) { exit 1 }
exit 0
