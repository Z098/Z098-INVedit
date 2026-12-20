# Release library: gate checks, packaging, and GitHub calls for release.ps1.
# Dot-source this file. PowerShell 5.1 compatible. Every gate THROWS a message starting with "GATE FAILED" when it
# refuses; release.ps1 turns any throw into a non-zero exit code. Nothing here deletes drafts, tags, or releases.
# ALL GitHub access goes through the GitHub CLI (gh) using the user's own `gh auth login` session; no token variable is
# read or required, and token-shaped strings are scrubbed from every log line.

Set-StrictMode -Version 2.0

if (-not (Get-Variable -Name Rel -Scope Script -ErrorAction SilentlyContinue)) {
    $script:Rel = @{
        DryRun       = $false   # when true, no network call is allowed at all
        NetworkCalls = 0        # incremented only by the low-level network functions (Invoke-GitNetwork, Invoke-GhNetwork)
        LogFile      = $null
        Gh           = $null    # injectable gh runner (tests): { param($ghArgs) @{ExitCode=..;Output=..} }; $null = real gh
        GhFound      = $null    # test override for 'gh is on PATH' ($true/$false); $null = look on PATH
        GitNetwork   = $null    # injectable git network runner (tests); $null = real git
    }
}

function Write-RelLog {
    param([string]$Message)
    $m = $Message
    # Never let anything token-shaped reach the console or the log (gh masks tokens itself; this is belt and braces).
    $m = [regex]::Replace($m, '(gh[pousr]_|github_pat_)[A-Za-z0-9_]{6,}', '***')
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
        $d = Invoke-Git $Repo @('diff', '--name-only', '--no-renames', $sha, 'HEAD')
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

function Test-GhOnPath {
    if ($null -ne $script:Rel.GhFound) { return [bool]$script:Rel.GhFound }
    return [bool](Get-Command gh -ErrorAction SilentlyContinue)
}

function Invoke-GhRunner {
    param([string[]]$GhArgs)
    if ($script:Rel.Gh) { return (& $script:Rel.Gh $GhArgs) }
    $env:GH_PROMPT_DISABLED = '1'
    Invoke-Native -File 'gh' -Arguments $GhArgs
}

function Invoke-GhNetwork {
    # Choke point 2 of 2: every gh call that talks to GitHub goes through here. Refuses outright in dry-run.
    param([string[]]$GhArgs)
    if ($script:Rel.DryRun) { throw 'BUG: gh call attempted during a dry-run.' }
    $script:Rel.NetworkCalls++
    $shown = ($GhArgs -join ' ')
    if ($shown.Length -gt 160) { $shown = $shown.Substring(0, 160) + '...' }
    Write-RelLog "gh $shown"
    return (Invoke-GhRunner $GhArgs)
}

function Get-GhScopes {
    # Returns the token scopes listed by `gh auth status`, or $null when they cannot be determined.
    param([string]$Text)
    $m = [regex]::Match("$Text", '(?im)^\s*-?\s*Token scopes:\s*(.*)$')
    if (-not $m.Success) { return $null }
    $items = @($m.Groups[1].Value -split ',' | ForEach-Object { $_.Trim().Trim("'", '"', ' ') } | Where-Object { $_ -ne '' -and $_ -ne 'none' })
    if ($items.Count -eq 0) { return $null }
    return $items
}

function Assert-GhReady {
    # Pre-flight gate: gh on PATH, logged in, token has repo + workflow scopes. In a dry-run only the PATH check runs
    # (no gh call at all: the login/scope check contacts GitHub, so the real run does it before anything is changed).
    if (-not (Test-GhOnPath)) {
        Stop-Gate 'gh' 'the GitHub CLI (gh) was not found on PATH. Install it from https://cli.github.com/ , open a new terminal, then run: gh auth login'
    }
    if ($script:Rel.DryRun) {
        Write-RelLog 'gh found on PATH. Dry-run: login and token-scope check skipped (the real run requires `gh auth login` with scopes repo and workflow).'
        return
    }
    $script:Rel.NetworkCalls++
    $r = Invoke-GhRunner @('auth', 'status')
    if ($r.ExitCode -ne 0) {
        Stop-Gate 'gh-auth' 'gh is not logged in (`gh auth status` failed). Run: gh auth login   (then run the release script again)'
    }
    $scopes = Get-GhScopes $r.Output
    if ($null -eq $scopes) {
        Write-RelLog 'WARNING: could not determine the gh token scopes from `gh auth status`; continuing. If a later step is refused, run: gh auth refresh -s repo -s workflow'
        return
    }
    $missing = @('repo', 'workflow' | Where-Object { $scopes -notcontains $_ })
    if ($missing.Count -gt 0) {
        $fix = ($missing | ForEach-Object { "-s $_" }) -join ' '
        Stop-Gate 'gh-scopes' "the gh token lacks the required scope(s): $($missing -join ', '). Run: gh auth refresh $fix"
    }
    Write-RelLog 'gh is logged in with scopes repo and workflow'
}

function Invoke-GitHubApi {
    # `gh api` wrapper. Path is relative, e.g. repos/o/r/releases. Returns parsed JSON, $true for an empty body,
    # $null for 404 when -AllowNotFound. Any other failure throws.
    param([string]$Method = 'GET', [string]$Path, $Body, [switch]$AllowNotFound)
    $a = @('api', '-X', $Method, $Path)
    $tmp = $null
    try {
        if ($null -ne $Body) {
            $tmp = Join-Path ([IO.Path]::GetTempPath()) ('invedit-gh-' + [guid]::NewGuid().ToString('N') + '.json')
            [IO.File]::WriteAllText($tmp, ($Body | ConvertTo-Json -Depth 6 -Compress), (New-Object System.Text.UTF8Encoding($false)))
            $a += @('--input', $tmp)
        }
        $r = Invoke-GhNetwork $a
    } finally { if ($tmp -and (Test-Path -LiteralPath $tmp)) { Remove-Item -LiteralPath $tmp -Force } }
    $clean = $Path -replace '\?.*$', ''
    if ($r.ExitCode -ne 0) {
        if ($AllowNotFound -and "$($r.Output)" -match '(?i)HTTP 404|Not Found|no releases found') { return $null }
        $msg = "$($r.Output)"
        if ($msg.Length -gt 400) { $msg = $msg.Substring(0, 400) }
        throw "gh api $Method $clean failed (exit $($r.ExitCode)): $msg"
    }
    if ($r.Output -and "$($r.Output)".Trim().Length -gt 0) { return ($r.Output | ConvertFrom-Json) }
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
    $latest = Invoke-GitHubApi -Method GET -Path "repos/$Slug/releases/latest" -AllowNotFound
    $uri = "repos/$Slug/issues?state=closed&per_page=100"
    $since = $null
    if ($latest -and $latest.PSObject.Properties['published_at'] -and $latest.published_at) {
        $since = $latest.published_at
        $uri += "&since=$since"
    } else {
        Write-RelLog 'no previous release found: this is the first release; notes cover all closed issues and pull requests.'
    }
    $items = Invoke-GitHubApi -Method GET -Path $uri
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

function Get-ReleaseList {
    <#
    .SYNOPSIS
        Returns every release (drafts included) of the repository (paginated).
    .DESCRIPTION
        Read-only (GET). Stops at the first short page; gives up after $MaxPages pages
        (1000 releases).
    #>
    param([string]$Slug, [int]$MaxPages = 10)
    $all = New-Object System.Collections.ArrayList
    for ($page = 1; $page -le $MaxPages; $page++) {
        $path = "repos/$Slug/releases?per_page=100&page=$page"
        $chunk = @(Invoke-GitHubApi -Method GET -Path $path)
        foreach ($c in $chunk) { if ($null -ne $c -and $c -isnot [bool]) { [void]$all.Add($c) } }
        if ($chunk.Count -lt 100) { break }
    }
    return @($all)
}

function Get-Target {
    <#
    .SYNOPSIS
        Returns a release's target_commitish, or '' when the property is absent (strict-mode safe).
    #>
    param($Release)
    $p = $Release.PSObject.Properties['target_commitish']
    if ($p) { return "$($p.Value)" }
    return ''
}

function Test-OurDraft {
    <#
    .SYNOPSIS
        True when $Release is the draft this script makes for v<Version>.
    .DESCRIPTION
        A draft is ours when draft = true, its name is exactly "INVedit v<Version>" and its
        tag_name is v<Version> or untagged-<hex>. GitHub reports a draft under either form
        (v1.1.0 right after create, untagged-<hex> later; live runs). A non-draft is never ours.
    #>
    param($Release, [string]$Version)
    if ($null -eq $Release -or $Release.draft -ne $true) { return $false }
    $tag = "$($Release.tag_name)"
    if ($tag -cne "v$Version" -and $tag -cnotmatch '^untagged-[0-9a-f]+$') { return $false }
    $np = $Release.PSObject.Properties['name']
    return [bool]($np -and "$($np.Value)" -ceq "INVedit v$Version")
}

function Select-DraftRelease {
    <#
    .SYNOPSIS
        Picks our draft for v<Version> that targets commit $Sha from a release list.
    .DESCRIPTION
        Matches Test-OurDraft (draft, name "INVedit v<Version>", tag v<Version> or untagged-<hex>)
        and target_commitish = $Sha. The html_url is never used.
        Returns the single match, or $null for none. Throws when more than one matches.
    #>
    param($List, [string]$Version, [string]$Sha)
    $hits = @(@($List) | Where-Object {
        (Test-OurDraft $_ $Version) -and "$(Get-Target $_)" -ieq $Sha })
    if ($hits.Count -gt 1) {
        $ids = ($hits | ForEach-Object { $_.id }) -join ', '
        throw "more than one draft for v$Version targets $Sha (ids $ids). Nothing was deleted."
    }
    if ($hits.Count -eq 1) { return $hits[0] }
    return $null
}

function Resolve-CommitSha {
    <#
    .SYNOPSIS
        Resolves a short or full commit sha to the full sha in $Repo; '' when it is not a commit.
    .DESCRIPTION
        Only 7-40 hex characters are accepted, so a branch name or other garbage is never passed
        to git. The commit must exist locally (git rev-parse --verify <sha>^{commit}).
    #>
    param([string]$Repo, [string]$Ref)
    if ($Ref -notmatch '^[0-9a-fA-F]{7,40}$') { return '' }
    $r = Invoke-Git $Repo @('rev-parse', '--verify', '--quiet', "$Ref^{commit}")
    if ($r.ExitCode -ne 0) { return '' }
    return "$($r.Output)".Trim().ToLowerInvariant()
}

function Test-CommitAncestor {
    <#
    .SYNOPSIS
        True when commit $Ancestor is an ancestor of (or equal to) $Descendant in $Repo.
    .DESCRIPTION
        Both values are resolved with Resolve-CommitSha first; an unknown commit gives $false.
        Uses git merge-base --is-ancestor (exit 0 = yes, 1 = no).
    #>
    param([string]$Repo, [string]$Ancestor, [string]$Descendant)
    $a = Resolve-CommitSha -Repo $Repo -Ref $Ancestor
    $d = Resolve-CommitSha -Repo $Repo -Ref $Descendant
    if (-not $a -or -not $d) { return $false }
    $r = Invoke-Git $Repo @('merge-base', '--is-ancestor', $a, $d)
    return ($r.ExitCode -eq 0)
}

function Assert-NoExistingRelease {
    <#
    .SYNOPSIS
        Gate: refuses when a release for v<Version> exists, except a draft that may be reused.
    .DESCRIPTION
        A published release (any non-draft) for the tag always refuses; it is never touched.
        Our drafts are found by Test-OurDraft (either tag form); other drafts are ignored.
        A single draft is returned for reuse only when -Sha is given and the draft's
        target_commitish equals it, or (with -Repo) is a commit that exists locally and is an
        ancestor of -Sha. The caller then moves the draft's target (Update-DraftNotes -Target).
        Any other draft (unknown or non-ancestor target) or several drafts refuse. Nothing is
        deleted. Returns $null when there is no release for the tag. A dry-run makes no call.
    #>
    param([string]$Slug, [string]$Version, [string]$Sha = '', [string]$Repo = '')
    # -Sha without -Repo would silently accept only an exact match and never reuse an
    # ancestor draft (the v1.1.0 wiring bug), so it is a programming error: fail loudly.
    if ($Sha -and -not $Repo) {
        throw 'BUG: Assert-NoExistingRelease needs -Repo whenever -Sha is given.'
    }
    if ($script:Rel.DryRun) {
        Write-RelLog "DRYRUN would check GitHub for an existing release/draft for v$Version."
        Write-RelLog "DRYRUN would reuse a draft targeting this commit or an ancestor of it."
        return $null
    }
    $all = @(Get-ReleaseList -Slug $Slug)
    foreach ($r in $all) {
        if ($r.draft -ne $true -and $r.tag_name -eq "v$Version") {
            Stop-Gate 'release' ("a published release for v$Version exists (id $($r.id)); " +
                'it is never touched. Ask the user.')
        }
    }
    # Other drafts (another name or tag) are ignored, never matched.
    $found = @($all | Where-Object { Test-OurDraft $_ $Version })
    if ($found.Count -eq 0) { return $null }
    if ($found.Count -gt 1) {
        $ids = ($found | ForEach-Object { $_.id }) -join ', '
        Stop-Gate 'release' "more than one draft for v$Version exists (ids $ids). Ask the user."
    }
    $d = $found[0]
    $target = Get-Target $d
    $ok = $false
    if ($Sha -and $target -ieq $Sha) { $ok = $true }
    elseif ($Sha -and $Repo) {
        $ok = ((Resolve-CommitSha -Repo $Repo -Ref $target) -ieq $Sha) -or
            (Test-CommitAncestor -Repo $Repo -Ancestor $target -Descendant $Sha)
    }
    if (-not $ok) {
        Stop-Gate 'release' ("a draft for v$Version (id $($d.id)) targets '$target', which is " +
            "not this release commit $Sha nor an ancestor of it. It is not deleted; ask.")
    }
    Write-RelLog "reusing existing draft id $($d.id)"
    return $d
}

function Get-ReusableDraft {
    <#
    .SYNOPSIS
        The release.ps1 lookup step: the draft to reuse for v<Version>, or $null for none.
    .DESCRIPTION
        Thin wrapper that always passes -Repo to Assert-NoExistingRelease, so a draft whose
        target is an ancestor of $Sha is reusable. release.ps1 calls only this wrapper.
    #>
    param([string]$Repo, [string]$Slug, [string]$Version, [string]$Sha)
    return Assert-NoExistingRelease -Slug $Slug -Version $Version -Sha $Sha -Repo $Repo
}

function Publish-ReleaseDraft {
    <#
    .SYNOPSIS
        The release.ps1 GitHub write steps after the push: draft, assets, workflow dispatch.
    .DESCRIPTION
        With -Reuse (a draft from Get-ReusableDraft): PATCH its notes (and target_commitish
        when it differs from $Sha), re-read it (Assert-DraftTarget, always; the upload tag is
        taken from the re-read object), then upload the assets with --clobber. Without it a
        new draft is created and the assets are uploaded plainly. The upload names the draft
        by its untagged-... tag (Get-DraftUploadTag); Assert-DraftAssets then re-reads it
        and checks every asset is there. Finally dispatches the workflow with the draft's id.
        Returns the draft release object. Does not push and does not wait for the run.
    #>
    param([string]$Slug, [string]$Version, [string]$Sha, [string]$Notes,
          $Reuse, [string[]]$Files)
    if ($Reuse) {
        $release = $Reuse   # resume: target is this commit or an ancestor (checked by the gate)
        $old = Get-Target $release
        if ($old -ine $Sha) {
            Write-RelLog ("reusing existing draft id $($release.id), " +
                "moving its target from $old to $Sha")
            Update-DraftNotes -Slug $Slug -Release $release -Notes $Notes -Target $Sha | Out-Null
        } else {
            Update-DraftNotes -Slug $Slug -Release $release -Notes $Notes | Out-Null
        }
        # Re-read after the PATCH (also when only the notes changed): the draft must still
        # target $Sha, and the upload tag comes from this fresh object, so a draft that GitHub
        # re-labelled by the PATCH (v<ver> <-> untagged-<hex>) is still found by gh.
        $fresh = Assert-DraftTarget -Slug $Slug -Release $release -Sha $Sha
        if ($fresh) { $release = $fresh }
        Write-RelLog "reusing existing draft id $($release.id) $($release.html_url)"
    } else {
        $release = New-DraftRelease -Slug $Slug -Version $Version -Sha $Sha -Notes $Notes
        Write-RelLog "draft release created: id $($release.id) $($release.html_url)"
    }
    # gh finds a DRAFT only by its untagged-... name, never by v<Version> (v1.1.0 live run).
    $upTag = Get-DraftUploadTag -Release $release -Version $Version
    foreach ($f in $Files) {
        Add-ReleaseAsset -Slug $Slug -Tag $upTag -File $f -Clobber:([bool]$Reuse) | Out-Null
    }
    Assert-DraftAssets -Slug $Slug -Release $release -Files $Files | Out-Null
    Start-ReleaseWorkflow -Slug $Slug -Version $Version -ReleaseId $release.id | Out-Null
    return $release
}

function Push-ReleaseCommit {
    param([string]$Repo, [string]$Branch = 'master')
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would run: git push origin $Branch"; return $null }
    $r = Invoke-GitNetwork -Repo $Repo -GitArgs @('push', 'origin', $Branch)
    if ($r.ExitCode -ne 0) { throw "git push failed: $($r.Output)" }
    return $true
}

function New-DraftRelease {
    <#
    .SYNOPSIS
        Creates the draft release v<Version> at commit $Sha; returns its id, html_url, tag_name.
    .DESCRIPTION
        `gh release create` does not print the numeric id (the workflow needs it) and the new draft
        can take a moment to show up in the list, so the draft is looked up by draft = true AND
        tag_name = v<Version> AND target_commitish = $Sha, retrying $Attempts times, $DelaySeconds
        apart. Zero matches after the last try, or more than one, throws; nothing is deleted.
    #>
    param([string]$Slug, [string]$Version, [string]$Sha, [string]$Notes,
          [int]$Attempts = 6, [int]$DelaySeconds = 3)
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would run: gh release create v$Version --draft --target $Sha"; return $null }
    $nf = Join-Path ([IO.Path]::GetTempPath()) ('invedit-notes-' + [guid]::NewGuid().ToString('N') + '.md')
    try {
        [IO.File]::WriteAllText($nf, $Notes, (New-Object System.Text.UTF8Encoding($false)))
        $r = Invoke-GhNetwork @('release', 'create', "v$Version", '--draft', '--target', $Sha, '--title', "INVedit v$Version", '--notes-file', $nf, '-R', $Slug)
    } finally { if (Test-Path -LiteralPath $nf) { Remove-Item -LiteralPath $nf -Force } }
    if ($r.ExitCode -ne 0) { throw "gh release create failed (exit $($r.ExitCode)): $($r.Output)" }
    $url = @("$($r.Output)" -split "`r?`n" | Where-Object { $_.Trim() -ne '' }) | Select-Object -Last 1
    $m = $null
    for ($i = 1; $i -le $Attempts -and -not $m; $i++) {
        $m = Select-DraftRelease -List (Get-ReleaseList -Slug $Slug) -Version $Version -Sha $Sha
        if (-not $m -and $i -lt $Attempts) {
            Write-RelLog "draft not listed yet (try $i of $Attempts); waiting $DelaySeconds s"
            if ($DelaySeconds -gt 0) { Start-Sleep -Seconds $DelaySeconds }
        }
    }
    if (-not $m) {
        throw "the draft for v$Version was created ($url) but its id could not be read back " +
            "after $Attempts tries. It was NOT deleted; check GitHub."
    }
    return [pscustomobject]@{ id = $m.id; html_url = $m.html_url; tag_name = $m.tag_name
        draft = $m.draft; target_commitish = (Get-Target $m) }
}

function Update-DraftNotes {
    <#
    .SYNOPSIS
        Replaces the notes (and optionally the target commit) of an existing DRAFT release.
    .DESCRIPTION
        Refuses (throws) unless the release object says draft = true, so a published release
        can never be edited. The PATCH body holds only 'body' and, when -Target is given,
        'target_commitish'; no credential is ever put in it. Used only when reusing a draft.
    #>
    param([string]$Slug, $Release, [string]$Notes, [string]$Target = '')
    if ($script:Rel.DryRun) { Write-RelLog 'DRYRUN would update draft notes'; return $null }
    if ($Release.draft -ne $true) {
        throw "refusing to edit release $($Release.id): it is not a draft."
    }
    $path = "repos/$Slug/releases/$($Release.id)"
    $body = [ordered]@{ body = $Notes }
    if ($Target) { $body['target_commitish'] = $Target }
    [void](Invoke-GitHubApi -Method PATCH -Path $path -Body $body)
    return $true
}

function Assert-DraftTarget {
    <#
    .SYNOPSIS
        Re-reads a release (GET) and throws unless it is still a draft targeting $Sha.
    .DESCRIPTION
        Run after moving a draft's target and before uploading assets, so the assets can never
        end up on a draft that points at another commit. Returns the re-read release.
    #>
    param([string]$Slug, $Release, [string]$Sha)
    if ($script:Rel.DryRun) { Write-RelLog 'DRYRUN would re-read the draft target'; return $null }
    $r = Invoke-GitHubApi -Method GET -Path "repos/$Slug/releases/$($Release.id)"
    $now = Get-Target $r
    if ($r.draft -ne $true -or $now -ine $Sha) {
        throw ("after the update, draft $($Release.id) targets '$now' (draft: $($r.draft)), " +
            "not $Sha. Nothing was uploaded or deleted; check GitHub.")
    }
    return $r
}

function Add-ReleaseAsset {
    <#
    .SYNOPSIS
        Uploads one file to the draft release with `gh release upload`.
    .DESCRIPTION
        -Clobber adds --clobber (replace a same-named asset). Pass it only when reusing an existing
        draft after a partial run; a fresh draft has no assets to replace.
    #>
    param([string]$Slug, [string]$Tag, [string]$File, [switch]$Clobber)
    $name = [System.IO.Path]::GetFileName($File)
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would run: gh release upload $Tag $name"; return $null }
    $a = @('release', 'upload', $Tag, $File, '-R', $Slug)
    if ($Clobber) { $a += '--clobber' }
    $r = Invoke-GhNetwork $a
    if ($r.ExitCode -ne 0) { throw "gh release upload $name failed (exit $($r.ExitCode)): $($r.Output)" }
    return $true
}

function Get-DraftUploadTag {
    <#
    .SYNOPSIS
        The name `gh release upload` needs for a verified DRAFT: the last segment of its html_url.
    .DESCRIPTION
        gh looks a draft up by the untagged-<hex> name in its URL (releases/tag/untagged-...);
        v<Version> gives "release not found" (v1.1.0 live run; `gh release view untagged-...`
        finds it). Throws unless the release is draft = true with tag_name v<Version> and the
        segment is untagged-<hex> or exactly v<Version>. Dry-run: returns v<Version> (unused).
    #>
    param($Release, [string]$Version)
    if ($script:Rel.DryRun) { return "v$Version" }
    if ($Release.draft -ne $true) {
        throw "refusing to upload to release $($Release.id): it is not a draft."
    }
    $tn = "$($Release.tag_name)"
    if ($tn -cne "v$Version" -and $tn -cnotmatch '^untagged-[0-9a-f]+$') {
        throw "draft $($Release.id) has tag '$tn', not v$Version or untagged-<hex>."
    }
    $m = [regex]::Match("$($Release.html_url)", '/tag/([^/?#]+)$')
    $seg = if ($m.Success) { $m.Groups[1].Value } else { '' }
    if ($seg -notmatch '^untagged-[0-9a-f]+$' -and $seg -cne "v$Version") {
        throw "cannot derive the upload tag of draft $($Release.id) from '$($Release.html_url)'."
    }
    return $seg
}

function Assert-DraftAssets {
    <#
    .SYNOPSIS
        Re-reads the draft (GET by id) and throws unless it is still a draft holding every file.
    .DESCRIPTION
        Run after the uploads and before the workflow dispatch. Compares the asset names of the
        re-read release with the leaf names of -Files. Returns the re-read release.
    #>
    param([string]$Slug, $Release, [string[]]$Files)
    if ($script:Rel.DryRun) { Write-RelLog 'DRYRUN would re-read the draft assets'; return $null }
    $r = Invoke-GitHubApi -Method GET -Path "repos/$Slug/releases/$($Release.id)"
    if ($r.draft -ne $true) {
        throw "release $($Release.id) is no longer a draft after the uploads; check GitHub."
    }
    $have = @(@($r.assets) | ForEach-Object { "$($_.name)" })
    $missing = @($Files | ForEach-Object { [IO.Path]::GetFileName($_) } |
        Where-Object { $have -cnotcontains $_ })
    if ($missing.Count -gt 0) {
        throw "draft $($Release.id) lacks asset(s) after upload: $($missing -join ', ')."
    }
    return $r
}

function Start-ReleaseWorkflow {
    param([string]$Slug, [string]$Version, $ReleaseId, [string]$Branch = 'master')
    if ($script:Rel.DryRun) { Write-RelLog "DRYRUN would run: gh workflow run release.yml (version=$Version, release_id=$ReleaseId)"; return $null }
    $r = Invoke-GhNetwork @('workflow', 'run', 'release.yml', '-R', $Slug, '--ref', $Branch, '-f', "version=$Version", '-f', "release_id=$ReleaseId")
    if ($r.ExitCode -ne 0) { throw "gh workflow run failed (exit $($r.ExitCode)): $($r.Output)" }
    return $true
}

function ConvertTo-UtcTime {
    <#
    .SYNOPSIS
      Converts a createdAt value from gh JSON to UTC. Windows PowerShell 5.1 turns ISO strings into
      DateTime during ConvertFrom-Json, newer versions leave strings; both are handled.
    .PARAMETER Value
      A DateTime, DateTimeOffset or ISO-8601 string.
    .OUTPUTS
      [datetime] in UTC.
    #>
    param($Value)
    if ($Value -is [datetime]) { return $Value.ToUniversalTime() }
    if ($Value -is [datetimeoffset]) { return $Value.UtcDateTime }
    return ([datetimeoffset]::Parse("$Value", [Globalization.CultureInfo]::InvariantCulture,
        [Globalization.DateTimeStyles]::AssumeUniversal)).UtcDateTime
}
function Wait-ReleaseWorkflow {
    <#
    .SYNOPSIS
      Waits for OUR release workflow run to finish and returns it.
    .DESCRIPTION
      Our run is the one created at/after the dispatch time (small clock-skew allowance) and,
      when HeadSha is given, on that commit. Of several matches the EARLIEST is ours (a later
      one is a concurrent dispatch). Once chosen, the run id is kept for the rest of the wait.
    .PARAMETER Slug
      owner/repo.
    .PARAMETER Since
      Time captured just before the dispatch.
    .PARAMETER HeadSha
      Commit the run must be on; empty means any commit.
    .PARAMETER TimeoutMinutes
      Give up (throw) after this long. The release stays a draft.
    .PARAMETER PollSeconds
      Pause between polls (0 in tests).
    .OUTPUTS
      Object with id, status, conclusion and html_url.
    .EXAMPLE
      Wait-ReleaseWorkflow -Slug 'o/r' -Since $started -HeadSha $sha
    #>
    param([string]$Slug, [datetime]$Since, [int]$TimeoutMinutes = 15, [int]$PollSeconds = 10,
          [string]$HeadSha = '')
    if ($script:Rel.DryRun) { Write-RelLog 'DRYRUN would run: gh run list / gh run view until the workflow run completes'; return $null }
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    $runId = $null
    $since = $Since.ToUniversalTime().AddSeconds(-5)
    while ((Get-Date) -lt $deadline) {
        if ($PollSeconds -gt 0) { Start-Sleep -Seconds $PollSeconds }
        if ($null -eq $runId) {
            $r = Invoke-GhNetwork @('run', 'list', '-R', $Slug, '--workflow', 'release.yml',
                '--event', 'workflow_dispatch', '--limit', '10',
                '--json', 'databaseId,status,conclusion,createdAt,url,headSha')
            if ($r.ExitCode -ne 0) {
                Write-RelLog "gh run list failed (exit $($r.ExitCode)); retrying"; continue
            }
            # PS 5.1 does not unroll a JSON array, so flatten it
            $runs = @($r.Output | ConvertFrom-Json | ForEach-Object { $_ })
            $cand = @($runs | Where-Object {
                $null -ne $_ -and
                (ConvertTo-UtcTime $_.createdAt) -ge $since -and
                ($HeadSha -eq '' -or "$($_.headSha)" -eq $HeadSha)
            } | Sort-Object { ConvertTo-UtcTime $_.createdAt }) | Select-Object -First 1
            if ($cand) { $runId = $cand.databaseId }
        }
        if ($null -ne $runId) {
            $v = Invoke-GhNetwork @('run', 'view', "$runId", '-R', $Slug, '--json', 'status,conclusion,url')
            if ($v.ExitCode -eq 0) {
                $s = $v.Output | ConvertFrom-Json
                if ($s.status -eq 'completed') { return [pscustomobject]@{ id = $runId; status = $s.status; conclusion = $s.conclusion; html_url = $s.url } }
                Write-RelLog "workflow run $runId is $($s.status)"
            }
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
