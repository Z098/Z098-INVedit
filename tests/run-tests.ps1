<#
.SYNOPSIS
  Builds INVedit.sln and runs the automated tests. Exit code 0 only if every test passed and at least one test ran.
.DESCRIPTION
  Writes tests/logs/<timestamp>.log (gitignored). The last output line is either
  "RESULT: PASSED total=N" or "RESULT: FAILED <reason>"; the release script checks both the exit code and this line.
  Also runs the release-script self-tests (tests/release/release.selftests.ps1) unless -SkipReleaseScriptTests.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [switch]$SkipBuild,
    [switch]$SkipReleaseScriptTests
)

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir ((Get-Date).ToString('yyyyMMdd-HHmmss') + '.log')

function Write-Log([string]$Text) {
    Write-Host $Text
    Add-Content -LiteralPath $log -Value $Text -Encoding UTF8
}

function Stop-Run([string]$Reason) {
    Write-Log "RESULT: FAILED $Reason"
    exit 1
}

Set-Location $root
Write-Log "run-tests started $(Get-Date -Format o), configuration $Configuration"

try {
    if (-not $SkipBuild) {
        Write-Log '--- dotnet build INVedit.sln'
        $global:LASTEXITCODE = $null
        $out = & dotnet build INVedit.sln -c $Configuration --nologo 2>&1 | ForEach-Object { "$_" }
        $code = $LASTEXITCODE
        $out | ForEach-Object { Add-Content -LiteralPath $log -Value $_ -Encoding UTF8 }
        if ($null -eq $code -or $code -ne 0) { Stop-Run "build failed (exit $code); see $log" }
        Write-Log 'build ok'
    }

    Write-Log '--- dotnet test tests/INVedit.Tests'
    $global:LASTEXITCODE = $null
    # A hung test (for example behind a dialog) ends the run instead of blocking it.
    $out = & dotnet test tests/INVedit.Tests -c $Configuration --no-build --nologo `
        --blame-hang-timeout 3m --blame-hang-dump-type none --results-directory $logDir 2>&1 |
        ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $out | ForEach-Object { Write-Host $_; Add-Content -LiteralPath $log -Value $_ -Encoding UTF8 }
    if ($null -eq $code -or $code -ne 0) { Stop-Run "dotnet test failed (exit $code); see $log" }

    $total = 0; $failed = 0
    foreach ($line in $out) {
        if ($line -match 'Failed:\s*(\d+).*Passed:\s*(\d+).*Total:\s*(\d+)') {
            $failed += [int]$Matches[1]; $total += [int]$Matches[3]
        }
    }
    if ($failed -gt 0) { Stop-Run "$failed test(s) failed; see $log" }
    if ($total -le 0) { Stop-Run "no tests were run (total=0); see $log" }

    if (-not $SkipReleaseScriptTests) {
        Write-Log '--- release script self-tests'
        $global:LASTEXITCODE = $null
        $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'release\release.selftests.ps1') 2>&1 | ForEach-Object { "$_" }
        $code = $LASTEXITCODE
        $out | ForEach-Object { Write-Host $_; Add-Content -LiteralPath $log -Value $_ -Encoding UTF8 }
        if ($null -eq $code -or $code -ne 0) { Stop-Run "release script self-tests failed (exit $code); see $log" }
    }

    Write-Log "RESULT: PASSED total=$total"
    exit 0
}
catch {
    Stop-Run ("exception: " + $_.Exception.Message)
}
