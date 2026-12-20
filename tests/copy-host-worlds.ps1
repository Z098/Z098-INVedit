<#
.SYNOPSIS
  Copies Minecraft worlds from MultiMC instance folders into the INVedit test folder (RUN THIS ON THE HOST COMPUTER).
.DESCRIPTION
  What this does:
   - Reads 'Minecraft folder on Z098.txt' (one folder per line; blank lines, lines starting with #
     and surrounding quotes are ignored). Default location: next to this script.
   - Each list line is normally the EXACT world folder on the host (a folder containing level.dat), e.g.
     ...\instances\1.12.21\.minecraft\saves\1_12_2 ; it is copied as-is to <Destination>\worlds\<that folder's name>.
     A line may also be a saves folder (every world in it is copied under its own folder name) or, as a fallback, a MultiMC
     instance folder (see below). 'path = name' at the end of a line (split on the LAST ' = ') renames the result.
   - Instance-folder lines only: the Minecraft version (used for the world name) comes from, in order: -VersionOverride (hashtable,
     key = instance folder name or full path), a 'path = 1.12.2' override on the list line (split on the LAST ' = '),
     <instance>\mmc-pack.json (component net.minecraft), <instance>\instance.cfg (IntendedVersion), else the folder name
     (with a warning). So an instance folder '1.12.21' that really is Minecraft 1.12.2 is named 1_12_2. If two instances
     resolve to the same version the second becomes <version>_<foldername>. The list file itself is never edited.
   - For each instance it finds the saves folder (<instance>\.minecraft\saves or <instance>\minecraft\saves) and copies
     every world folder that contains level.dat to <Destination>\worlds\<name>, where <name> is the Minecraft version
     with dots replaced by underscores (1.7.10 -> 1_7_10). An instance with several worlds gets <name>_<worldfolder>.
   - Default copies the whole world folder (session.lock and *.tmp are left out). -SmallOnly copies only level.dat plus
     playerdata\*.dat, players\*.dat and players\data\*.dat (relative paths kept).
   - The source is only read, never changed. An existing destination world folder is skipped unless -RefreshWorlds
     (then only that world folder is replaced). -DryRun shows what would happen and copies nothing.
   - Prints a summary per instance and writes copy-host-worlds.log (file/folder names only) into -Destination.
     Exit code 0 = every listed instance had a world; 3 = at least one instance had none; 2 = refused / bad setup.
  WARNING: copied worlds contain the real player name and UUID. Keep them off GitHub and never commit them.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\copy-host-worlds.ps1 -SmallOnly
#>
[CmdletBinding()]
param(
    [string]$ListFile,
    [string]$Destination,
    [switch]$RefreshWorlds,
    [switch]$SmallOnly,
    [switch]$DryRun,
    [hashtable]$VersionOverride = @{}
)
$ErrorActionPreference = 'Stop'
if (-not $Destination) { $Destination = $PSScriptRoot }
if (-not $ListFile) { $ListFile = Join-Path $PSScriptRoot 'Minecraft folder on Z098.txt' }

$script:logLines = New-Object System.Collections.Generic.List[string]
function Say([string]$m) { Write-Host $m; $script:logLines.Add(('{0:s} {1}' -f (Get-Date), $m)) }
function Fail([string]$m, [int]$code) { Say "REFUSED: $m"; Save-Log; exit $code }
function Save-Log {
    if ($DryRun -or -not $script:logOk -or -not (Test-Path -LiteralPath $Destination -PathType Container)) { return }
    try { Add-Content -LiteralPath (Join-Path $Destination 'copy-host-worlds.log') -Value $script:logLines -Encoding UTF8 } catch { }
}
function Full([string]$p) { return [IO.Path]::GetFullPath($p).TrimEnd('\') }
function IsUnder([string]$child, [string]$parent) {
    return ($child + '\').StartsWith($parent + '\', [StringComparison]::OrdinalIgnoreCase)
}
function SafeName([string]$s) { return ([regex]::Replace($s, '[^A-Za-z0-9_\-]', '_')) }

if (-not (Test-Path -LiteralPath $ListFile -PathType Leaf)) { Fail "list file not found: $(Split-Path -Leaf $ListFile)" 2 }
$destFull = Full $Destination

# Destination must not be inside a Minecraft instance.
$probe = $destFull
while ($probe) {
    $leaf = Split-Path -Leaf $probe
    if ($leaf -in @('.minecraft', 'minecraft', 'saves') -or (Test-Path -LiteralPath (Join-Path $probe 'instance.cfg')) -or (Test-Path -LiteralPath (Join-Path $probe 'mmc-pack.json'))) {
        Fail 'the destination is inside a Minecraft instance folder' 2
    }
    $parent = Split-Path -Parent $probe
    if (-not $parent -or $parent -eq $probe) { break }
    $probe = $parent
}

$instances = @()
foreach ($raw in (Get-Content -LiteralPath $ListFile)) {
    $line = $raw.Trim().Trim([char]0xFEFF).Trim().Trim('"', "'").Trim()
    if (-not $line -or $line.StartsWith('#')) { continue }
    $ov = $null
    $ix = $line.LastIndexOf(' = ')
    if ($ix -gt 0) { $ov = $line.Substring($ix + 3).Trim().Trim('"', "'").Trim(); $line = $line.Substring(0, $ix).Trim().Trim('"', "'").Trim() }
    $instances += [pscustomobject]@{ Path = $line; Override = $ov }
}
if ($instances.Count -eq 0) { Fail 'the list file has no instance folders' 2 }
foreach ($e in $instances) {
    $i = $e.Path
    $ifull = $null
    try { $ifull = Full $i } catch { }
    if ($ifull -and ((IsUnder $destFull $ifull) -or (IsUnder $ifull $destFull))) { Fail "source and destination overlap for instance '$(Split-Path -Leaf $i)'" 2 }
}

$script:logOk = $true
$worldsRoot = Join-Path $destFull 'worlds'
if (-not $DryRun) {
    try {
        New-Item -ItemType Directory -Force -Path $worldsRoot | Out-Null
        $t = Join-Path $worldsRoot ('.write-test-' + [guid]::NewGuid().ToString('N'))
        Set-Content -LiteralPath $t -Value 'x'
        Remove-Item -LiteralPath $t -Force
    } catch { Fail 'the destination is not writable' 2 }
}

function Get-FilesToCopy([string]$world) {
    $files = @()
    if ($SmallOnly) {
        $lv = Join-Path $world 'level.dat'
        if (Test-Path -LiteralPath $lv -PathType Leaf) { $files += Get-Item -LiteralPath $lv }
        foreach ($rel in 'playerdata', 'players', 'players\data') {
            $d = Join-Path $world $rel
            if (Test-Path -LiteralPath $d -PathType Container) { $files += Get-ChildItem -LiteralPath $d -File -Filter '*.dat' }
        }
    } else {
        $files = @(Get-ChildItem -LiteralPath $world -Recurse -File -Force | Where-Object { $_.Name -ne 'session.lock' -and $_.Extension -ne '.tmp' })
    }
    return $files
}

function Copy-WorldFiles([string]$world, [string]$target) {
    $worldFull = Full $world
    $count = 0; $bytes = 0L
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    foreach ($f in (Get-FilesToCopy $world)) {
        $rel = $f.FullName.Substring($worldFull.Length).TrimStart('\')
        $to = Join-Path $target $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $to) | Out-Null
        Copy-Item -LiteralPath $f.FullName -Destination $to -Force
        $count++; $bytes += $f.Length
    }
    return @($count, $bytes)
}

$mode = if ($SmallOnly) { 'small (level.dat + player files)' } else { 'full world folders' }
Say "copy-host-worlds: $($instances.Count) instance(s), mode: $mode$(if ($DryRun) { ', DRY RUN' })$(if ($RefreshWorlds) { ', refresh' })"
function Get-InstanceVersion($entry, [string]$leaf) {
    $key = $null
    foreach ($k in @($entry.Path, $leaf)) { if ($VersionOverride.ContainsKey($k)) { $key = $k; break } }
    if ($key) { return @([string]$VersionOverride[$key], 'override') }
    if ($entry.Override) { return @($entry.Override, 'override') }
    $pack = Join-Path $entry.Path 'mmc-pack.json'
    if (Test-Path -LiteralPath $pack -PathType Leaf) {
        try {
            $j = Get-Content -LiteralPath $pack -Raw | ConvertFrom-Json
            $c = @($j.components | Where-Object { $_.uid -eq 'net.minecraft' })
            if ($c.Count -gt 0 -and $c[0].version) { return @([string]$c[0].version, 'mmc-pack.json') }
        } catch { }
    }
    $cfg = Join-Path $entry.Path 'instance.cfg'
    if (Test-Path -LiteralPath $cfg -PathType Leaf) {
        $m = Get-Content -LiteralPath $cfg | Where-Object { $_ -match '^\s*IntendedVersion\s*=\s*(\S+)' } | Select-Object -First 1
        if ($m -and $m -match '=\s*(\S+)') { return @($Matches[1], 'instance.cfg') }
    }
    return @($leaf, 'folder name')
}
$summary = @(); $usedVersions = @{}; $usedNames = @{}; $anyMissing = $false

foreach ($entry in $instances) {
    $inst = $entry.Path
    $leaf = Split-Path -Leaf $inst.TrimEnd('\', '/')
    $row = [ordered]@{ Instance = $leaf; Status = ''; Worlds = ''; SizeMB = 0 }
    if (-not (Test-Path -LiteralPath $inst -PathType Container)) {
        Say "MISSING folder: $leaf"; $row.Status = 'folder missing'; $anyMissing = $true
        $summary += [pscustomobject]$row; continue
    }
    $plan = @()
    function Get-WorldDirs([string]$d) { return @(Get-ChildItem -LiteralPath $d -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'level.dat') -PathType Leaf }) }
    if (Test-Path -LiteralPath (Join-Path $inst 'level.dat') -PathType Leaf) {
        # The line is the exact world folder: copy as-is under its own name (or the ' = name' override).
        $n = if ($entry.Override) { SafeName $entry.Override } else { SafeName $leaf }
        Say "$leaf : world folder, copied as $n"
        $plan += [pscustomobject]@{ Src = (Full $inst); Name = $n }
    } else {
        $kids = Get-WorldDirs $inst
        if ($kids.Count -gt 0) {
            # The line is a saves folder: each world in it keeps its own folder name.
            Say "$leaf : saves folder with $($kids.Count) world(s)"
            foreach ($k in $kids) {
                $n = if ($entry.Override) { if ($kids.Count -gt 1) { (SafeName $entry.Override) + '_' + (SafeName $k.Name) } else { SafeName $entry.Override } } else { SafeName $k.Name }
                $plan += [pscustomobject]@{ Src = $k.FullName; Name = $n }
            }
        } else {
            # Fallback: the line is a MultiMC instance folder; name worlds after its Minecraft version.
            $ver = Get-InstanceVersion $entry $leaf
            $base = SafeName ($ver[0] -replace '\.', '_')
            Say "instance $leaf -> Minecraft $($ver[0]) (from $($ver[1]))"
            if ($ver[1] -eq 'folder name') { Say "WARNING: no mmc-pack.json/instance.cfg version or override for '$leaf'; using the folder name." }
            if ($usedVersions.ContainsKey($base)) {
                $base = "${base}_$(SafeName $leaf)"
                Say "NOTE: another instance already resolved to this version; naming this one $base."
            }
            $usedVersions[$base] = $true
            $saves = $null
            foreach ($c in '.minecraft\saves', 'minecraft\saves') {
                $p = Join-Path $inst $c
                if (Test-Path -LiteralPath $p -PathType Container) { $saves = $p; break }
            }
            if (-not $saves) {
                Say "MISSING saves folder for $leaf (looked for .minecraft\saves and minecraft\saves)"; $row.Status = 'no saves folder'; $anyMissing = $true
                $summary += [pscustomobject]$row; continue
            }
            $worlds = Get-WorldDirs $saves
            if ($worlds.Count -gt 1) { Say "$leaf has $($worlds.Count) worlds; naming them ${base}_<worldfolder>" }
            foreach ($w in $worlds) {
                $plan += [pscustomobject]@{ Src = $w.FullName; Name = $(if ($worlds.Count -gt 1) { "${base}_$(SafeName $w.Name)" } else { $base }) }
            }
        }
    }
    if ($plan.Count -eq 0) {
        Say "MISSING world: no folder with level.dat for $leaf"; $row.Status = 'no world'; $anyMissing = $true
        $summary += [pscustomobject]$row; continue
    }
    $names = @(); $total = 0L; $copied = 0; $skipped = 0
    foreach ($w in $plan) {
        $name = $w.Name
        $target = Join-Path $worldsRoot $name
        if ((Full $target) -eq (Full $w.Src)) { Fail 'source and destination are the same folder' 2 }
        if ($usedNames.ContainsKey($name)) { Say "SKIPPED $name (name already used by another instance in this run)"; $skipped++; continue }
        $usedNames[$name] = $true
        $exists = Test-Path -LiteralPath $target
        if ($exists -and -not $RefreshWorlds) { Say "world skipped (already exists): $name"; $names += "$name (skipped)"; $skipped++; continue }
        if ($DryRun) {
            $fs = @(Get-FilesToCopy $w.Src); $sz = ($fs | Measure-Object Length -Sum).Sum
            Say "DRY RUN: would $(if ($exists) { 'refresh' } else { 'copy' }) $(Split-Path -Leaf $w.Src) -> $name ($($fs.Count) files)"
            $names += $name; $total += [long]$sz; $copied++; continue
        }
        if ($exists) {
            # Replace only this world folder: stage first, then swap (only ever deletes inside our own worlds folder).
            $stage = Join-Path $worldsRoot ('.staging-' + $name)
            if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
            $r = Copy-WorldFiles $w.Src $stage
            if ((Split-Path -Parent (Full $target)) -ne (Full $worldsRoot)) { Fail 'internal check: refresh target outside worlds folder' 2 }
            Remove-Item -LiteralPath $target -Recurse -Force
            Move-Item -LiteralPath $stage -Destination $target
            Say "world refreshed: $name ($($r[0]) files)"
        } else {
            $r = Copy-WorldFiles $w.Src $target
            Say "world created: $name ($($r[0]) files)"
        }
        $names += $name; $total += $r[1]; $copied++
    }
    $row.Status = "found, $copied copied, $skipped skipped"
    $row.Worlds = ($names -join '; ')
    $row.SizeMB = [math]::Round($total / 1MB, 1)
    $summary += [pscustomobject]$row
}

Say 'SUMMARY'
Say ((($summary | Format-Table -AutoSize -Wrap | Out-String) -split "`r?`n" | Where-Object { $_.Trim() }) -join "`n")
Say 'NOTE: copied worlds contain the real player name and UUID. Keep them off GitHub; do not commit or share them.'
if ($anyMissing) { Say 'RESULT: at least one listed instance had no world (see MISSING lines).'; Save-Log; exit 3 }
Say 'RESULT: ok'
Save-Log
exit 0
