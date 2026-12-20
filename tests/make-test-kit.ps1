<#
.SYNOPSIS
  Builds the Debug app and creates a test kit for another computer: ONE zip (default) or a plain folder (-Unzipped).
.DESCRIPTION
  Contents: the app (exe, dlls, items.txt, include/), worlds/<name>/ full copies of each world folder under
  -WorldsSource, TEST-GUIDE.txt and README-TESTKIT.txt. The kit contains real player data: -Output must be OUTSIDE the
  repository and the kit must not be committed or shared.
  Default: writes INVedit-testkit-<InformationalVersion>.zip into -Output.
  -Unzipped: writes the same layout straight into -Output (no zip). Each run refreshes the app files, TEST-GUIDE.txt and
  README-TESTKIT.txt, but a worlds\<name> folder that already exists is left alone (it may hold test edits) unless
  -RefreshWorlds is passed. The source worlds are never modified.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$WorldsSource,
    [Parameter(Mandatory)][string]$Output,
    [switch]$SkipBuild,
    [switch]$Unzipped,
    [switch]$RefreshWorlds
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath $WorldsSource -PathType Container)) { Write-Error "WorldsSource not found: $WorldsSource"; exit 2 }
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$outFull = (Resolve-Path -LiteralPath $Output).Path.TrimEnd('\')
if ($outFull.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { Write-Error 'REFUSED: -Output must be outside the repository.'; exit 2 }

if (-not $SkipBuild) {
    & dotnet build (Join-Path $repo 'INVedit.sln') -c Debug --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Error 'build failed'; exit 1 }
}
$bin = Join-Path $repo 'bin\Debug\net481'
$exe = Join-Path $bin 'INVedit.exe'
if (-not (Test-Path -LiteralPath $exe)) { Write-Error "Not built: $exe"; exit 1 }
$ver = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
if (-not $ver) { Write-Error 'No product version on exe'; exit 1 }
$ver = ($ver -split '\+')[0]

function New-Readme($ver, $unz) {
    $first = if ($unz) { '1. This folder is the test kit: run build\INVedit.exe (nothing to unzip).' } else { '1. Unzip this file to any folder (for example C:\INVeditTest). Do not run the exe from inside the zip.' }
@"
INVEDIT TEST KIT $ver
=====================
$first
2. No Visual Studio or .NET SDK is needed. You only need Windows with .NET Framework 4.8 or later.
3. Run build\INVedit.exe (the app is in the build folder).
4. Open TEST-GUIDE.txt and follow it step by step.
5. ALWAYS test on a COPY of a world: copy a folder from worlds\ first and open the copy. Never open the originals.
6. This kit contains real player data. Do not commit it, upload it or share it.
7. To send results back, just send the step numbers and Pass/Fail results (and short notes). Do not send world files.
8. To fetch worlds from the host computer (not needed for testing): on the HOST computer, in this folder, run
   powershell -ExecutionPolicy Bypass -File .\copy-host-worlds.ps1   (it reads the world folders in 'Minecraft folder on Z098.txt').
9. Add -SmallOnly to copy just level.dat and the player files, or -RefreshWorlds to replace worlds that already exist here.
   Each world is copied to worlds\<its folder name>, e.g. 1_12_2. Copied worlds hold real player data.
"@
}

if ($Unzipped) {
    # Remove ONLY the known app files/folders of the old flat layout (app directly at the top level).
    $oldFiles = 'INVedit.exe','INVedit.exe.config','items.txt','items.png','terrain.png','special.png'
    $oldDirs = 'include','blocks','clay','flowers','glass','items','panes','special'
    $removed = @()
    foreach ($f in Get-ChildItem -LiteralPath $outFull -File -ErrorAction SilentlyContinue) {
        if ($oldFiles -contains $f.Name -or $f.Extension -eq '.dll') { Remove-Item -LiteralPath $f.FullName -Force; $removed += $f.Name }
    }
    foreach ($d in $oldDirs) {
        $dp = Join-Path $outFull $d
        if (Test-Path -LiteralPath $dp -PathType Container) { Remove-Item -LiteralPath $dp -Recurse -Force; $removed += "$d\" }
    }
    if ($removed.Count -gt 0) { Write-Host "removed old flat-layout app files from the top level: $($removed -join ', ')" }
    $buildDir = Join-Path $outFull 'build'
    if (Test-Path -LiteralPath $buildDir) { Remove-Item -LiteralPath $buildDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
    Copy-Item -Path (Join-Path $bin '*') -Destination $buildDir -Recurse -Force -Exclude '*.pdb'
    Get-ChildItem -LiteralPath $buildDir -Recurse -Filter '*.pdb' -File | Remove-Item -Force
    $worlds = Join-Path $outFull 'worlds'
    New-Item -ItemType Directory -Force -Path $worlds | Out-Null
    foreach ($w in Get-ChildItem -LiteralPath $WorldsSource -Directory) {
        $dst = Join-Path $worlds $w.Name
        if (Test-Path -LiteralPath $dst) {
            if ($RefreshWorlds) {
                Remove-Item -LiteralPath $dst -Recurse -Force
                Copy-Item -LiteralPath $w.FullName -Destination $dst -Recurse -Force
                Write-Host "world refreshed: $($w.Name)"
            } else { Write-Host "world skipped (already exists): $($w.Name)" }
        } else {
            Copy-Item -LiteralPath $w.FullName -Destination $dst -Recurse -Force
            Write-Host "world created: $($w.Name)"
        }
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'human\TEST-GUIDE.txt') -Destination $outFull -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'copy-host-worlds.ps1') -Destination $outFull -Force
    New-Readme $ver $true | Set-Content -LiteralPath (Join-Path $outFull 'README-TESTKIT.txt') -Encoding UTF8
    $size = (Get-ChildItem -LiteralPath $outFull -Recurse -File | Measure-Object Length -Sum).Sum
    Write-Host "test kit folder: $outFull ($([math]::Round($size / 1MB, 1)) MB)"
    exit 0
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ('invedit-testkit-' + [guid]::NewGuid().ToString('N'))
$kit = Join-Path $stage "INVedit-testkit-$ver"
try {
    New-Item -ItemType Directory -Force -Path $kit | Out-Null
    Copy-Item -Path (Join-Path $bin '*') -Destination $kit -Recurse -Force -Exclude '*.pdb'
    $worlds = Join-Path $kit 'worlds'
    New-Item -ItemType Directory -Force -Path $worlds | Out-Null
    foreach ($w in Get-ChildItem -LiteralPath $WorldsSource -Directory) {
        Copy-Item -LiteralPath $w.FullName -Destination (Join-Path $worlds $w.Name) -Recurse -Force
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'human\TEST-GUIDE.txt') -Destination $kit -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'copy-host-worlds.ps1') -Destination $kit -Force
    New-Readme $ver $false | Set-Content -LiteralPath (Join-Path $kit 'README-TESTKIT.txt') -Encoding UTF8
    $zip = Join-Path $outFull "INVedit-testkit-$ver.zip"
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($kit, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
    Write-Host "test kit: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
}
finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force } }
exit 0
