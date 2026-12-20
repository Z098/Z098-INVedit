# Release library: gate checks, packaging, and GitHub calls for release.ps1.
# Dot-source this file. PowerShell 5.1 compatible. Every gate THROWS a message starting with "GATE FAILED" when it
# refuses; release.ps1 turns any throw into a non-zero exit code. Nothing here deletes drafts, tags, or releases.
# The token is read only from $env:GITHUB_TOKEN and is scrubbed from every log line.

Set-StrictMode -Version 2.0

if (-not (Get-Variable -Name Rel -Scope Script -ErrorAction SilentlyContinue)) {
    $script:Rel = @{
        DryRun       = $false   # when true, no network call is allowed at all
        NetworkCalls = 0        # incremented only by the two low-level network functions
        LogFile      = $null
        Transport    = $null    # injectable HTTP transport (tests); $null = real HTTP
        GitNetwork   = $null    # injectable git network runner (tests); $null = real git
    }
}

function Write-RelLog {
    param([string]$Message)
    $m = $Message
    $t = $env:GITHUB_TOKEN
    if ($t -and $t.Length -ge 8) { $m = $m.Replace($t, '***') }
    $line = '{0}  {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $m
    Write-Host $line
    if ($script:Rel.LogFile) { Add-Content -LiteralPath $script:Rel.LogFile -Value $line -Encoding UTF8 }
}

function Stop-Gate {
    param([string]$Gate, [string]$Message)
    throw "GATE FAILED [$Gate]: $Message"
}

# ---------- native process helper (no stderr -> ErrorRecord problems in PS 5.1) ----------

function ConvertTo-ArgString {
    param([string[]]$Arguments)
    $parts = foreach ($a in $Arguments) {
        if ($null -eq $a) { $a = '' }
        if ($a -eq '' -or $a -match '[\s"]') {
            $e = $a -replace '(\\*)"', '$1$1\"'
            $e = $e -replace '(\\+)$', '$1$1'
            '"' + $e + '"'
        } else { $a }
    }
    $parts -join ' '
}

function Invoke-Native {
    param([string]$File, [string[]]$Arguments = @(), [string]$WorkDir = (Get-Location).Path)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $File
    $psi.Arguments = ConvertTo-ArgString $Arguments
    $psi.WorkingDirectory = $WorkDir
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $p = New-Object System.Diagnostics.Process
    $p.StartInfo = $psi
    [void]$p.Start()
    $o = $p.StandardOutput.ReadToEndAsync()
    $e = $p.StandardError.ReadToEndAsync()
    $p.WaitForExit()
    $text = $o.Result + $e.Result
    [pscustomobject]@{ ExitCode = $p.ExitCode; Output = $text.TrimEnd() }
}

function Invoke-Git {
    param([string]$Repo, [string[]]$GitArgs)
    Invoke-Native -File 'git' -Arguments (@('-C', $Repo) + $GitArgs) -WorkDir $Repo
}

# ---------- gate 1: clean tree, on master ----------

function Assert-CleanTreeOnBranch {
    param([string]$Repo, [string]$Branch = 'master')
    $b = Invoke-Git $Repo @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($b.ExitCode -ne 0) { Stop-Gate 'git' "not a git repository or no commits: $($b.Output)" }
    if ($b.Output.Trim() -ne $Branch) { Stop-Gate 'branch' "must be on '$Branch' (currently '$($b.Output.Trim())')." }
    $s = Invoke-Git $Repo @('status', '--porcelain')
    if ($s.ExitCode -ne 0) { Stop-Gate 'git' "git status failed: $($s.Output)" }
    if ($s.Output.Trim().Length -gt 0) {
        $lines = @($s.Output -split "`r?`n")
        $shown = ($lines | Select-Object -First 8) -join '; '
        Stop-Gate 'clean-tree' "working tree is not clean ($($lines.Count) change(s): $shown). Commit or stash first."
    }
    $h = Invoke-Git $Repo @('rev-parse', 'HEAD')
    return $h.Output.Trim()
}

# ---------- gate 2: version and tag ----------

function Get-AssemblyVersion {
    param([string]$Repo)
    $f = Join-Path $Repo 'Properties\AssemblyInfo.cs'
    if (-not (Test-Path -LiteralPath $f)) { Stop-Gate 'version' "Properties\AssemblyInfo.cs not found in $Repo." }
    $m = [regex]::Match((Get-Content -LiteralPath $f -Raw), '(?m)^\s*\[assembly:\s*AssemblyVersion\("([^"]+)"\)\]')
    if (-not $m.Success) { Stop-Gate 'version' 'AssemblyVersion not found in Properties\AssemblyInfo.cs.' }
    $v = $m.Groups[1].Value
    if ($v -match '^(\d+\.\d+\.\d+)\.0$') { $v = $Matches[1] }
    return $v
}

function Assert-VersionAndTag {
    param([string]$Repo, [string]$Version, [switch]$SkipRemote)
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { Stop-Gate 'version' "'$Version' is not MAJOR.MINOR.PATCH." }
    $have = Get-AssemblyVersion $Repo
    if ($have -ne $Version) { Stop-Gate 'version' "AssemblyInfo.cs says $have but -Version is $Version. Bump the version and commit first." }
    $t = Invoke-Git $Repo @('tag', '--list', "v$Version")
    if ($t.ExitCode -ne 0) { Stop-Gate 'tag' "git tag failed: $($t.Output)" }
    if ($t.Output.Trim() -ne '') { Stop-Gate 'tag' "tag v$Version already exists locally." }
    if ($SkipRemote -or $script:Rel.DryRun) {
        Write-RelLog "remote tag check skipped (dry-run makes no network call); the real run checks origin for v$Version."
    } else {
        $r = Invoke-GitNetwork -Repo $Repo -GitArgs @('ls-remote', '--tags', 'origin', "refs/tags/v$Version")
        if ($r.ExitCode -ne 0) { Stop-Gate 'tag' "could not query remote tags: $($r.Output)" }
        if ($r.Output.Trim() -ne '') { Stop-Gate 'tag' "tag v$Version already exists on the remote." }
    }
}

# ---------- gate 3: code review sign-off ----------

function Assert-ReviewSignoff {
    param([string]$Repo)
    $dir = Join-Path $Repo 'reviews'
    $files = @()
    if (Test-Path -LiteralPath $dir) { $files = @(Get-ChildItem -LiteralPath $dir -Filter '*.md' -File | Where-Object { $_.Name -ne 'README.md' }) }
    if ($files.Count -eq 0) { Stop-Gate 'review' 'no code-review sign-off record found in reviews/. A review must be done and recorded (see RELEASE_WORKFLOW.md, "Review sign-off records").' }
    $allowed = @('reviews/', 'memory/', 'tests/human/')
    $blocked = @{}
    $notes = New-Object System.Collections.ArrayList
    $ok = $false
    foreach ($f in $files) {
        $text = Get-Content -LiteralPath $f.FullName -Raw
        $c = [regex]::Match($text, '(?m)^\s*Reviewed-Commit:\s*([0-9a-fA-F]{40})\s*$')
        $v = [regex]::Match($text, '(?m)^\s*Verdict:\s*(\S+)\s*$')
        if (-not $c.Success -or -not $v.Success) { [void]$notes.Add("$($f.Name): missing a valid Reviewed-Commit or Verdict line"); continue }
        $sha = $c.Groups[1].Value.ToLowerInvariant()
        if ($v.Groups[1].Value -cne 'APPROVED') {
            $blocked[$sha] = $true
            [void]$notes.Add("$($f.Name): verdict is '$($v.Groups[1].Value)', not APPROVED")
            continue
        }
        $ex = Invoke-Git $Repo @('cat-file', '-e', "$sha^{commit}")
        if ($ex.ExitCode -ne 0) { [void]$notes.Add("$($f.Name): commit $sha is not in this repository"); continue }
        $anc = Invoke-Git $Repo @('merge-base', '--is-ancestor', $sha, 'HEAD')
        if ($anc.ExitCode -ne 0) { [void]$notes.Add("$($f.Name): reviewed commit $($sha.Substring(0,7)) is not HEAD or an ancestor of HEAD"); continue }
        $d = Invoke-Git $Repo @('diff', '--name-only', $sha, 'HEAD')
        if ($d.ExitCode -ne 0) { [void]$notes.Add("$($f.Name): git diff failed"); continue }
        $changed = @($d.Output -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
        $bad = @($changed | Where-Object { $p = $_; -not ($allowed | Where-Object { $p.StartsWith($_) }) })
        if ($bad.Count -gt 0) {
            [void]$notes.Add("$($f.Name): code changed after the review ($($bad.Count) file(s), e.g. $($bad[0])); review again")
            continue
        }
        if ($blocked.ContainsKey($sha)) { continue }
        $ok = $true
        Write-RelLog "review sign-off: $($f.Name) approves $($sha.Substring(0,7)); only reviews/memory/tests-human changed since"
    }
    foreach ($sha in $blocked.Keys) {
        # a BLOCKED record naming a commit voids any approval of the very same commit
        foreach ($f in $files) {
            $text = Get-Content -LiteralPath $f.FullName -Raw
            $c = [regex]::Match($text, '(?m)^\s*Reviewed-Commit:\s*([0-9a-fA-F]{40})\s*$')
            $v = [regex]::Match($text, '(?m)^\s*Verdict:\s*(\S+)\s*$')
            if ($c.Success -and $v.Success -and $v.Groups[1].Value -ceq 'APPROVED' -and $c.Groups[1].Value.ToLowerInvariant() -eq $sha) { $ok = $false }
        }
    }
    if (-not $ok) { Stop-Gate 'review' ("no APPROVED review sign-off covers the current commit. " + ($notes -join ' | ')) }
}

# ---------- gate 4: human test record ----------

function Assert-HumanTests {
    param([string]$Repo, [string]$Version, [string]$WaiveReason)
    if ($WaiveReason -and $WaiveReason.Trim().Length -gt 0) {
        if ($WaiveReason.Trim().Length -lt 15) { Stop-Gate 'human-tests' '-WaiveHumanTests needs a real written reason (at least 15 characters) from the user.' }
        Write-RelLog "human tests WAIVED by the user. Reason: $($WaiveReason.Trim())"
        return
    }
    $f = Join-Path $Repo "tests\human\release-v$Version.md"
    if (-not (Test-Path -LiteralPath $f)) { Stop-Gate 'human-tests' "tests/human/release-v$Version.md not found. The user must complete the human test guide and record the results, or waive it in writing with -WaiveHumanTests '<reason>'." }
    $rows = 0
    foreach ($line in (Get-Content -LiteralPath $f)) {
        $l = $line.Trim()
        if (-not $l.StartsWith('|')) { continue }
        if ($l -match '^\|[\s:|\-]+$') { continue }   # separator row
        $cells = @($l.Trim('|').Split('|') | ForEach-Object { $_.Trim() })
        if ($cells.Count -lt 2) { continue }
        if ($cells[1] -ieq 'Result') { continue }      # header row
        $rows++
        if ($cells[1] -cne 'Pass') { Stop-Gate 'human-tests' "human test '$($cells[0])' is '$($cells[1])', not Pass (in $($f))." }
    }
    if ($rows -eq 0) { Stop-Gate 'human-tests' "tests/human/release-v$Version.md has no result rows. Use a table: | Step | Result | Notes | with Result = Pass." }
    Write-RelLog "human tests: $rows result row(s), all Pass"
}

# ---------- gate 5: tests must pass ----------

function Assert-TestResult {
    # ExitCode must be an integer 0; Output must match PassPattern (when given); a missing result never counts as a pass.
    param([string]$Name, $ExitCode, [string]$Output, [string]$PassPattern)
    if ($null -eq $ExitCode -or -not ($ExitCode -is [int])) { Stop-Gate 'tests' "$Name returned no exit code; treated as FAILED." }
    if ($ExitCode -ne 0) { Stop-Gate 'tests' "$Name FAILED (exit code $ExitCode). A release is not allowed while tests fail." }
    if ($PassPattern -and ($null -eq $Output -or $Output -notmatch $PassPattern)) { Stop-Gate 'tests' "$Name did not report a pass line ('$PassPattern'); treated as FAILED." }
}

# ---------- packaging ----------

function New-ZipFromDirectory {
    param([string]$SourceDir, [string]$ZipPath, [string[]]$ExcludeExtensions = @())
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
    $src = (Resolve-Path -LiteralPath $SourceDir).Path.TrimEnd('\')
    $zip = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($f in (Get-ChildItem -LiteralPath $src -Recurse -File)) {
            if ($ExcludeExtensions -contains $f.Extension.ToLowerInvariant()) { continue }
            $entry = $f.FullName.Substring($src.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
}

function New-Sha256File {
    # Writes "<hex>  <file name>" (lowercase hex, two spaces, LF, no BOM) to <file>.sha256 and returns the hex.
    param([string]$File)
    $hash = (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant()
    $line = "$hash  $([System.IO.Path]::GetFileName($File))`n"
    [System.IO.File]::WriteAllText("$File.sha256", $line, (New-Object System.Text.UTF8Encoding($false)))
    return $hash
}

# ---------- network (all of it goes through these two functions; they refuse in dry-run) ----------

function Invoke-GitNetwork {
    param([string]$Repo, [string[]]$GitArgs)
    if ($script:Rel.DryRun) { throw 'BUG: network git call attempted during a dry-run.' }
    $script:Rel.NetworkCalls++
    if ($script:Rel.GitNetwork) { return (& $script:Rel.GitNetwork $Repo $GitArgs) }
    Invoke-Git $Repo $GitArgs
}

function Get-DefaultTransport {
    {
        param($Method, $Uri, $Headers, $Body, $InFile, $ContentType)
        try {
            $p = @{ Method = $Method; Uri = $Uri; Headers = $Headers; UseBasicParsing = $true }
            if ($InFile) { $p.InFile = $InFile; $p.ContentType = $ContentType }
            elseif ($Body) { $p.Body = $Body; $p.ContentType = 'application/json' }
            $r = Invoke-WebRequest @p
            return @{ Status = [int]$r.StatusCode; Content = $r.Content }
        } catch [System.Net.WebException] {
            $resp = $_.Exception.Response
            if ($resp) {
                $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
                return @{ Status = [int]$resp.StatusCode; Content = $sr.ReadToEnd() }
            }
            throw
        }
    }
}

function Invoke-GitHubApi {
    param([string]$Method, [string]$Uri, $Body, [string]$InFile, [string]$ContentType, [switch]$AllowNotFound)
    if ($script:Rel.DryRun) { throw 'BUG: network call attempted during a dry-run.' }
    $token = $env:GITHUB_TOKEN
    if (-not $token) { Stop-Gate 'token' 'environment variable GITHUB_TOKEN is not set (see RELEASE_WORKFLOW.md, "Token setup").' }
    if ($Uri -notmatch '^https://') { throw "Refusing non-HTTPS URI." }
    $script:Rel.NetworkCalls++
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $headers = @{
        Authorization          = "Bearer $token"
        Accept                 = 'application/vnd.github+json'
        'User-Agent'           = 'INVedit-release-script'
        'X-GitHub-Api-Version' = '2022-11-28'
    }
    $json = $null
    if ($null -ne $Body) { $json = ($Body | ConvertTo-Json -Depth 6 -Compress) }
    $transport = $script:Rel.Transport
    if (-not $transport) { $transport = Get-DefaultTransport }
    $r = & $transport $Method $Uri $headers $json $InFile $ContentType
    Write-RelLog "HTTP $Method $($Uri -replace '\?.*$','') -> $($r.Status)"
    if ($r.Status -eq 404 -and $AllowNotFound) { return $null }
    if ($r.Status -lt 200 -or $r.Status -ge 300) {
        $msg = "$($r.Content)"
        if ($msg.Length -gt 400) { $msg = $msg.Substring(0, 400) }
        throw "GitHub API $Method $($Uri -replace '\?.*$','') failed with HTTP $($r.Status): $msg"
    }
    if ($r.Content) { return ($r.Content | ConvertFrom-Json) }
    return $true
}

function Get-RepoSlug {
    param([string]$Repo)
    $u = Invoke-Git $Repo @('remote', 'get-url', 'origin')
    if ($u.ExitCode -ne 0) { Stop-Gate 'remote' "no 'origin' remote: $($u.Output)" }
    $m = [regex]::Match($u.Output.Trim(), 'github\.com[:/]([^/\s]+)/([^/\s]+?)(?:\.git)?/?$')
    if (-not $m.Success) { Stop-Gate 'remote' "origin is not a github.com repository: $($u.Output)" }
    return "$($m.Groups[1].Value)/$($m.Groups[2].Value)"
}

# ---------- previous release / notes (first release must work: nothing exists yet) ----------

function Get-PreviousTag {
    param([string]$Repo)
    $t = Invoke-Git $Repo @('tag', '--list', 'v*', '--sort=-v:refname')
    if ($t.ExitCode -ne 0) { return $null }
    $first = @($t.Output -split "`r?`n" | Where-Object { $_.Trim() -ne '' }) | Select-Object -First 1
    if ($first) { return $first.Trim() }
    return $null
}

function Get-ReleaseNotes {
    param([string]$Slug, [string]$Version, [string]$NotesFile)
    if ($NotesFile) {
        if (-not (Test-Path -LiteralPath $NotesFile)) { Stop-Gate 'notes' "-NotesFile '$NotesFile' not found." }
        $n = Get-Content -LiteralPath $NotesFile -Raw
        if (-not $n -or $n.Trim().Length -eq 0) { Stop-Gate 'notes' "-NotesFile '$NotesFile' is empty." }
        return $n
    }
    if ($script:Rel.DryRun) { return "(dry-run) notes would be generated from closed issues and pull requests since the previous release (all of them if this is the first release)." }
    $latest = Invoke-GitHubApi -Method GET -Uri "https://api.github.com/repos/$Slug/releases/latest" -AllowNotFound
    $uri = "https://api.github.com/repos/$Slug/issues?state=closed&per_page=100"
    $since = $null
    if ($latest -and $latest.PSObject.Properties['published_at'] -and $latest.published_at) {
        $since = $latest.published_at
        $uri += "&since=$since"
    } else {
        Write-RelLog 'no previous release found: this is the first release; notes cover all closed issues and pull requests.'
    }
    $items = Invoke-GitHubApi -Method GET -Uri $uri
    $lines = New-Object System.Collections.ArrayList
    foreach ($i in @($items)) {
        if ($null -eq $i) { continue }
        if ($since -and $i.PSObject.Properties['closed_at'] -and $i.closed_at -and ([datetime]$i.closed_at) -le ([datetime]$since)) { continue }
        $kind = if ($i.PSObject.Properties['pull_request'] -and $i.pull_request) { 'PR' } else { 'Issue' }
        [void]$lines.Add("- $kind #$($i.number): $($i.title)")
    }
    if ($lines.Count -eq 0) { return "Release v$Version." }
    return "Release v$Version`n`n" + ($lines -join "`n")
}

# ---------- GitHub release steps ----------

function Assert-NoExistingRelease {
    param([string]$Slug, [string]$Version)
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would check GitHub for an existing release/draft for v$Version."; return }
    $list = Invoke-GitHubApi -Method GET -Uri "https://api.github.com/repos/$Slug/releases?per_page=100"
    foreach ($r in @($list)) {
        if ($null -ne $r -and $r.tag_name -eq "v$Version") {
            Stop-Gate 'release' "a release or draft for v$Version already exists on GitHub (id $($r.id)). Not deleting anything; ask the user."
        }
    }
}

function Push-ReleaseCommit {
    param([string]$Repo, [string]$Branch = 'master')
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would run: git push origin $Branch"; return $null }
    $r = Invoke-GitNetwork -Repo $Repo -GitArgs @('push', 'origin', $Branch)
    if ($r.ExitCode -ne 0) { throw "git push failed: $($r.Output)" }
    return $true
}

function New-DraftRelease {
    param([string]$Slug, [string]$Version, [string]$Sha, [string]$Notes)
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would create a DRAFT release v$Version targeting $Sha"; return $null }
    $body = @{ tag_name = "v$Version"; target_commitish = $Sha; name = "INVedit v$Version"; body = $Notes; draft = $true; prerelease = $false }
    return (Invoke-GitHubApi -Method POST -Uri "https://api.github.com/repos/$Slug/releases" -Body $body)
}

function Add-ReleaseAsset {
    param([string]$Slug, $Release, [string]$File)
    $name = [System.IO.Path]::GetFileName($File)
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would upload asset $name"; return $null }
    $type = if ($name.EndsWith('.zip')) { 'application/zip' } else { 'text/plain' }
    $uri = "https://uploads.github.com/repos/$Slug/releases/$($Release.id)/assets?name=$([uri]::EscapeDataString($name))"
    return (Invoke-GitHubApi -Method POST -Uri $uri -InFile $File -ContentType $type)
}

function Start-ReleaseWorkflow {
    param([string]$Slug, [string]$Version, $ReleaseId, [string]$Branch = 'master')
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would dispatch release.yml (version=$Version, release_id=$ReleaseId)"; return $null }
    $body = @{ ref = $Branch; inputs = @{ version = $Version; release_id = "$ReleaseId" } }
    return (Invoke-GitHubApi -Method POST -Uri "https://api.github.com/repos/$Slug/actions/workflows/release.yml/dispatches" -Body $body)
}

function Wait-ReleaseWorkflow {
    param([string]$Slug, [datetime]$Since, [int]$TimeoutMinutes = 15, [int]$PollSeconds = 10)
    if ($script:Rel.DryRun) { Write-RelLog 'DRYRUN would wait for the workflow run and report its result'; return $null }
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    $runId = $null
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds $PollSeconds
        $runs = Invoke-GitHubApi -Method GET -Uri "https://api.github.com/repos/$Slug/actions/workflows/release.yml/runs?event=workflow_dispatch&per_page=5"
        $cand = @($runs.workflow_runs | Where-Object { ([datetime]$_.created_at).ToUniversalTime() -ge $Since.ToUniversalTime().AddSeconds(-30) }) | Select-Object -First 1
        if ($cand) {
            $runId = $cand.id
            if ($cand.status -eq 'completed') { return $cand }
            Write-RelLog "workflow run $runId is $($cand.status)"
        }
    }
    throw "timed out waiting for the workflow run (run id: $runId). The release stays a draft; check the Actions tab."
}

# ---------- gate: a release must never ship a dev build ----------

function Assert-ReleaseExeVersion {
    # The built exe's informational (product) version must be exactly the release version: no "-dev<N>" suffix.
    param([string]$ExePath, [string]$Version)
    if (-not (Test-Path -LiteralPath $ExePath)) { Stop-Gate 'dev-build' "$ExePath not found." }
    $pv = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($ExePath).ProductVersion
    if ($pv -like '*-dev*') { Stop-Gate 'dev-build' "the built exe is a dev build ($pv). Releases must be built with -c Release (no -dev suffix)." }
    if ($pv -ne $Version) { Stop-Gate 'dev-build' "the built exe reports product version '$pv', expected exactly $Version." }
    Write-RelLog "built exe version $pv (no dev suffix)"
}
