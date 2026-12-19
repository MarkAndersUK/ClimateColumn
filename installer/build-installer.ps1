<#
.SYNOPSIS
  Builds artifacts\installer\ClimateColumn-<version>-setup.exe: both programs compiled to machine
  code and the HITRAN line lists, in an Inno Setup installer.

.DESCRIPTION
  Publishes both programs with publish-native.ps1 - the CLI as Native AOT, the charts app as
  self-contained ReadyToRun, smoke-tested - then compiles installer\ClimateColumn.iss with Inno
  Setup, bundling the six HITRAN line lists from data\ (fetch them first with
  scripts\fetch-hitran.ps1 -Molecule all). build-msix.ps1 packages the same programs as MSIX.

  Needs Inno Setup 6 (winget install JRSoftware.InnoSetup) and the Visual Studio C++ build tools
  for Native AOT.

.PARAMETER Version
  The version shown in Windows' installed-apps list and in the file name.
#>
[CmdletBinding()]
param(
    [string] $Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $root 'artifacts\installer\publish'

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found - install it with: winget install JRSoftware.InnoSetup' }

$null = & "$PSScriptRoot\publish-native.ps1" -OutputDirectory $publish -Version $Version

function Invoke-Checked([string] $what, [scriptblock] $command) {
    Write-Host "== $what"
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

Invoke-Checked 'compile the installer' {
    & $iscc /Q "/DAppVersion=$Version" "/DPublishDir=$publish" "/DRepoRoot=$root" "$PSScriptRoot\ClimateColumn.iss"
}

$setup = Join-Path $root "artifacts\installer\ClimateColumn-$Version-setup.exe"
Write-Host ("wrote {0} ({1:N1} MB)" -f $setup, ((Get-Item $setup).Length / 1MB)) -ForegroundColor Green
