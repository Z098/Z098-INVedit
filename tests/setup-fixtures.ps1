<#
.SYNOPSIS
  Copies level.dat and the player .dat files of each real test world into the private (gitignored) fixtures folder.
.DESCRIPTION
  -Source is a folder holding world folders (for example 1_7_10, 1_21_4). For each world folder only level.dat and
  every .dat file under playerdata/ or players/ is copied, keeping the relative path, into
  <Destination>/<world folder>/. Idempotent (unchanged files are skipped). The source is never modified.
  Refuses if the destination is not inside the repository or not ignored by git (so real data cannot be committed).
  Only file names are printed; nothing from inside the files is read.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [string]$Destination
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Destination) { $Destination = Join-Path $PSScriptRoot 'fixtures-private' }
if (-not (Test-Path -LiteralPath $Source -PathType Container)) { Write-Error "Source folder not found: $Source"; exit 2 }
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$destFull = (Resolve-Path -LiteralPath $Destination).Path.TrimEnd('\')
$srcFull = (Resolve-Path -LiteralPath $Source).Path.TrimEnd('\')
if ($destFull.StartsWith($srcFull + '\', [StringComparison]::OrdinalIgnoreCase) -or $destFull -eq $srcFull) { Write-Error 'Destination must not be inside the source.'; exit 2 }
if (-not $destFull.StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase)) { Write-Error 'REFUSED: destination is outside the repository.'; exit 2 }
$probe = Join-Path $destFull '.probe'
& git -C $repo check-ignore -q -- $probe
if ($LASTEXITCODE -ne 0) { Write-Error 'REFUSED: destination is not ignored by git (real world data must never be committed).'; exit 2 }

$copied = 0; $skipped = 0
foreach ($world in Get-ChildItem -LiteralPath $srcFull -Directory) {
    $files = @()
    $lvl = Join-Path $world.FullName 'level.dat'
    if (Test-Path -LiteralPath $lvl) { $files += Get-Item -LiteralPath $lvl }
    foreach ($sub in 'playerdata', 'players') {
        $d = Join-Path $world.FullName $sub
        if (Test-Path -LiteralPath $d) { $files += Get-ChildItem -LiteralPath $d -Recurse -File | Where-Object { $_.Extension -ieq '.dat' } }
    }
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($world.FullName.Length + 1)
        $target = Join-Path (Join-Path $destFull $world.Name) $rel
        if ((Test-Path -LiteralPath $target) -and ((Get-Item -LiteralPath $target).Length -eq $f.Length) -and
            ((Get-FileHash -LiteralPath $target).Hash -eq (Get-FileHash -LiteralPath $f.FullName).Hash)) { $skipped++; continue }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $f.FullName -Destination $target -Force
        Write-Host "copied $($world.Name)\$rel"
        $copied++
    }
}
Write-Host "setup-fixtures: copied $copied, unchanged $skipped"
exit 0
