<#
.SYNOPSIS
  Publishes both programs as machine code into one folder, for build-installer.ps1 (setup.exe)
  and build-msix.ps1 (MSIX) to package.

.DESCRIPTION
  1. Checks the six HITRAN line lists the programs read are in data\. Both installers bundle
     them; without them the programs would install with nothing to chart. Checked first, so a
     missing file fails in seconds, not after both publishes.
  2. Publishes the CLI with Native AOT - one native exe, no .NET needed - into <out>\cli.
  3. Publishes the charts app as a self-contained ReadyToRun single file into <out>\charts.
     WinForms cannot be Native AOT (its desktop runtime contains C++/CLI, which crashes at
     startup under AOT), so this is its nearest equivalent: code precompiled to machine code,
     runtime bundled.
  4. Runs a smoke test on the CLI - the documented default equilibrium, the same numbers CI
     checks - so a broken native build cannot be packaged.

  Native AOT on Windows needs the Visual Studio C++ build tools. The Visual Studio Installer
  folder is put on PATH here, because the .NET 8 AOT compiler finds the linker through
  vswhere.exe, which lives there.

  Returns the names of the six line lists, so the caller can package exactly those.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [string] $Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$lineLists = 'hitran-co2-15um.csv', 'hitran-h2o-rot.csv', 'hitran-h2o-bend.csv',
             'hitran-o3-9.6um.csv', 'hitran-ch4-7.7um.csv', 'hitran-n2o-7.8um.csv'
$missing = $lineLists | Where-Object { -not (Test-Path (Join-Path $root "data\$_")) }
if ($missing) {
    throw "HITRAN line lists missing from data\: $($missing -join ', '). " +
          'Fetch them with: .\scripts\fetch-hitran.ps1 -Molecule all'
}

$vsInstaller = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if (Test-Path $vsInstaller) { $env:PATH = "$vsInstaller;$env:PATH" }

if (Test-Path $OutputDirectory) { Remove-Item $OutputDirectory -Recurse -Force }

function Invoke-Checked([string] $what, [scriptblock] $command) {
    Write-Host "== $what"
    & $command | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

Invoke-Checked 'publish the CLI (Native AOT)' {
    dotnet publish "$root\src\ClimateColumn.Cli" -c Release -r win-x64 -p:PublishAot=true `
        -p:Version=$Version -o "$OutputDirectory\cli" --nologo -v q
}

Invoke-Checked 'publish the charts app (self-contained ReadyToRun)' {
    dotnet publish "$root\src\ClimateColumn.Charts" -c Release -r win-x64 --self-contained `
        -p:PublishReadyToRun=true -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:Version=$Version -o "$OutputDirectory\charts" --nologo -v q
}

Write-Host '== smoke-test the native CLI'
$run = & "$OutputDirectory\cli\climatecolumn.exe" | Out-String
foreach ($expected in 'surface temperature       :    286.797 K',
                      'outgoing longwave (TOA)   :    238.175 W/m2',
                      'convecting layer top      :       4.31 km') {
    if (-not $run.Contains($expected)) { throw "native CLI did not reproduce '$expected'" }
}
Write-Host '   286.797 K, 238.175 W/m2, 4.31 km - as documented'

$lineLists
