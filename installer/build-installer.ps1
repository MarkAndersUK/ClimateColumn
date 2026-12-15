<#
.SYNOPSIS
  Builds artifacts\installer\ClimateColumn-<version>-setup.exe: both programs compiled to machine
  code and the HITRAN line lists, in an Inno Setup installer.

.DESCRIPTION
  1. Publishes the CLI with Native AOT - one native exe, no .NET needed.
  2. Publishes the charts app as a self-contained ReadyToRun single file. WinForms cannot be
     Native AOT (its desktop runtime contains C++/CLI, which crashes at startup under AOT), so
     this is its nearest equivalent: code precompiled to machine code, runtime bundled.
  3. Runs a smoke test on the CLI - the documented default equilibrium, the same numbers CI
     checks - so a broken native build cannot be packaged.
  4. Compiles installer\ClimateColumn.iss with Inno Setup, bundling the six HITRAN line lists
     from data\ (fetch them first with scripts\fetch-hitran.ps1 -Molecule all).

  Needs Inno Setup 6 (winget install JRSoftware.InnoSetup) and, for Native AOT on Windows, the
  Visual Studio C++ build tools. The Visual Studio Installer folder is put on PATH here, because
  the .NET 8 AOT compiler finds the linker through vswhere.exe, which lives there.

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

# The installer bundles the six line lists the programs read; without them it would install
# programs with nothing to chart. Checked first, so a missing file fails in seconds, not after
# both publishes.
$lineLists = 'hitran-co2-15um.csv', 'hitran-h2o-rot.csv', 'hitran-h2o-bend.csv',
             'hitran-o3-9.6um.csv', 'hitran-ch4-7.7um.csv', 'hitran-n2o-7.8um.csv'
$missing = $lineLists | Where-Object { -not (Test-Path (Join-Path $root "data\$_")) }
if ($missing) {
    throw "HITRAN line lists missing from data\: $($missing -join ', '). " +
          'Fetch them with: .\scripts\fetch-hitran.ps1 -Molecule all'
}

$vsInstaller ="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if (Test-Path $vsInstaller) { $env:PATH = "$vsInstaller;$env:PATH" }

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

function Invoke-Checked([string] $what, [scriptblock] $command) {
    Write-Host "== $what"
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

Invoke-Checked 'publish the CLI (Native AOT)' {
    dotnet publish "$root\src\ClimateColumn.Cli" -c Release -r win-x64 -p:PublishAot=true `
        -p:Version=$Version -o "$publish\cli" --nologo -v q
}

Invoke-Checked 'publish the charts app (self-contained ReadyToRun)' {
    dotnet publish "$root\src\ClimateColumn.Charts" -c Release -r win-x64 --self-contained `
        -p:PublishReadyToRun=true -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:Version=$Version -o "$publish\charts" --nologo -v q
}

Write-Host '== smoke-test the native CLI'
$run = & "$publish\cli\climatecolumn.exe" | Out-String
foreach ($expected in 'surface temperature       :    286.797 K',
                      'outgoing longwave (TOA)   :    238.175 W/m2',
                      'convecting layer top      :       4.31 km') {
    if (-not $run.Contains($expected)) { throw "native CLI did not reproduce '$expected'" }
}
Write-Host '   286.797 K, 238.175 W/m2, 4.31 km - as documented'

Invoke-Checked 'compile the installer' {
    & $iscc /Q "/DAppVersion=$Version" "/DPublishDir=$publish" "/DRepoRoot=$root" "$PSScriptRoot\ClimateColumn.iss"
}

$setup = Join-Path $root "artifacts\installer\ClimateColumn-$Version-setup.exe"
Write-Host ("wrote {0} ({1:N1} MB)" -f $setup, ((Get-Item $setup).Length / 1MB)) -ForegroundColor Green
