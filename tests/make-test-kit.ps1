<#
.SYNOPSIS
  Builds the Debug app and creates a test kit for another computer: ONE zip (default) or a
  plain folder (-Unzipped).
.DESCRIPTION
  Contents: build\ (exe, dlls, items.txt, include\), worlds\<name>\ full copies of each world
  folder under -WorldsSource, TEST-GUIDE.txt, copy-host-worlds.ps1 and README-TESTKIT.txt.
  The test guide uses the 1.7.10, 1.8.9 and 1.12.2 worlds (editable formats A and B) and the
  1.20.4, 1.21.4 and 26.4.1 worlds (which must be refused); a missing one gives a warning.
  The kit contains real player data: -Output must be OUTSIDE the repository and the kit must
  not be committed or shared.
  Default: writes INVedit-testkit-<InformationalVersion>.zip into -Output.
  -Unzipped: writes the same layout straight into -Output (no zip). Each run refreshes the app
  files, TEST-GUIDE.txt and README-TESTKIT.txt, but a worlds\<name> folder that already exists
  is left alone (it may hold test edits) unless -RefreshWorlds is passed.
  The source worlds are never modified.
.PARAMETER WorldsSource
  A folder holding world folders, for example 1_7_10, 1_8_9 and 1_12_2.
.PARAMETER Output
  Where the zip, or the unzipped kit, is written. Outside the repository.
.PARAMETER SkipBuild
  Uses the Debug build that is already there.
.PARAMETER Unzipped
  Writes a folder instead of a zip.
.PARAMETER RefreshWorlds
  With -Unzipped, replaces world folders that already exist in the kit.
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
if (-not (Test-Path -LiteralPath $WorldsSource -PathType Container)) {
    Write-Error "WorldsSource not found: $WorldsSource"; exit 2
}
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$outFull = (Resolve-Path -LiteralPath $Output).Path.TrimEnd('\')
if ($outFull.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Error 'REFUSED: -Output must be outside the repository.'; exit 2
}

# The folder names copy-host-worlds.ps1 gives the versions the guide uses.
$guideWorlds = '1_7_10', '1_8_9', '1_12_2', '1_20_4', '1_21_4', '26_4_1'
$missing = @($guideWorlds | Where-Object {
    -not (Test-Path -LiteralPath (Join-Path $WorldsSource $_) -PathType Container) })
if ($missing.Count -gt 0) {
    Write-Warning "worlds used by TEST-GUIDE.txt are missing: $($missing -join ', ')"
}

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

<#
.SYNOPSIS
  The text of README-TESTKIT.txt.
.PARAMETER ver
  The app version.
.PARAMETER unz
  True for an unzipped kit.
#>
function New-Readme($ver, $unz) {
    $first = if ($unz) {
        '1. This folder is the test kit: run build\INVedit.exe (nothing to unzip).'
    } else {
        "1. Unzip this file to any folder (for example C:\INVeditTest).`r`n" +
        '   Do not run the exe from inside the zip.'
    }
@"
INVEDIT TEST KIT $ver
=====================
$first
2. No Visual Studio or .NET SDK is needed. You only need Windows with .NET Framework 4.8.1
   or later.
3. Run build\INVedit.exe (the app is in the build folder).
4. Open TEST-GUIDE.txt and follow it step by step.
5. ALWAYS test on a COPY of a world: copy a folder from worlds\ first and open the copy.
   Never open the originals.
6. This kit contains real player data. Do not commit it, upload it or share it.
7. To send results back, just send the step numbers and Pass/Fail results (and short notes).
   Do not send world files.
8. To fetch worlds from the host computer (not needed for testing): on the HOST computer, in
   this folder, run
   powershell -ExecutionPolicy Bypass -File .\copy-host-worlds.ps1
   (it reads the world folders in 'Minecraft folder on Z098.txt').
9. Add -SmallOnly to copy just level.dat and the player files, or -RefreshWorlds to replace
   worlds that already exist here. Each world is copied to worlds\<its folder name>, for
   example 1_12_2. Copied worlds hold real player data.
"@
}

<#
.SYNOPSIS
  Copies the built app, without debug symbols, into a new build folder.
.PARAMETER folder
  The folder to create.
#>
function Copy-App($folder) {
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    Copy-Item -Path (Join-Path $bin '*') -Destination $folder -Recurse -Force -Exclude '*.pdb'
    Get-ChildItem -LiteralPath $folder -Recurse -Filter '*.pdb' -File | Remove-Item -Force
}

<#
.SYNOPSIS
  Writes the guide, the host copy script and the readme at the top of a kit.
.PARAMETER folder
  The kit folder.
.PARAMETER unz
  True for an unzipped kit.
#>
function Copy-Documents($folder, $unz) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'human\TEST-GUIDE.txt') `
        -Destination $folder -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'copy-host-worlds.ps1') `
        -Destination $folder -Force
    New-Readme $ver $unz |
        Set-Content -LiteralPath (Join-Path $folder 'README-TESTKIT.txt') -Encoding UTF8
}

if ($Unzipped) {
    # Remove ONLY the known app files/folders of the old flat layout (app at the top level).
    $oldFiles = 'INVedit.exe', 'INVedit.exe.config', 'items.txt', 'items.png', 'terrain.png',
        'special.png'
    $oldDirs = 'include', 'blocks', 'clay', 'flowers', 'glass', 'items', 'panes', 'special'
    $removed = @()
    foreach ($f in Get-ChildItem -LiteralPath $outFull -File -ErrorAction SilentlyContinue) {
        if ($oldFiles -contains $f.Name -or $f.Extension -eq '.dll') {
            Remove-Item -LiteralPath $f.FullName -Force; $removed += $f.Name
        }
    }
    foreach ($d in $oldDirs) {
        $dp = Join-Path $outFull $d
        if (Test-Path -LiteralPath $dp -PathType Container) {
            Remove-Item -LiteralPath $dp -Recurse -Force; $removed += "$d\"
        }
    }
    if ($removed.Count -gt 0) {
        Write-Host ('removed old flat-layout app files from the top level: ' +
            ($removed -join ', '))
    }
    $buildDir = Join-Path $outFull 'build'
    if (Test-Path -LiteralPath $buildDir) { Remove-Item -LiteralPath $buildDir -Recurse -Force }
    Copy-App $buildDir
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
    Copy-Documents $outFull $true
    $size = (Get-ChildItem -LiteralPath $outFull -Recurse -File |
        Measure-Object Length -Sum).Sum
    Write-Host "test kit folder: $outFull ($([math]::Round($size / 1MB, 1)) MB)"
    exit 0
}

$stage = Join-Path ([IO.Path]::GetTempPath()) `
    ('invedit-testkit-' + [guid]::NewGuid().ToString('N'))
$kit = Join-Path $stage "INVedit-testkit-$ver"
try {
    Copy-App (Join-Path $kit 'build')
    $worlds = Join-Path $kit 'worlds'
    New-Item -ItemType Directory -Force -Path $worlds | Out-Null
    foreach ($w in Get-ChildItem -LiteralPath $WorldsSource -Directory) {
        Copy-Item -LiteralPath $w.FullName -Destination (Join-Path $worlds $w.Name) `
            -Recurse -Force
    }
    Copy-Documents $kit $false
    $zip = Join-Path $outFull "INVedit-testkit-$ver.zip"
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory(
        $kit, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
    Write-Host "test kit: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
}
finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
exit 0
