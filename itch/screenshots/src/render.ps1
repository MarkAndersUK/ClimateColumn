# Regenerates the itch.io screenshots: runs the model for its inputs, builds the pages,
# and renders each one to a 1920x1080 PNG in the parent folder.
#
# Needs the .NET 8 SDK, Node, and Edge or Chrome. Everything this writes into src/ is
# generated (see src/.gitignore); only the scripts and the PNGs are tracked.
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$out = Split-Path $src -Parent
$repo = Resolve-Path (Join-Path $src '..\..\..')
$cli = Join-Path $repo 'src\ClimateColumn.Cli'

$browser = (Get-ChildItem "C:\Program Files*\Microsoft\Edge\Application\msedge.exe",
                          "C:\Program Files*\Google\Chrome\Application\chrome.exe" -ErrorAction SilentlyContinue |
            Select-Object -First 1).FullName
if (-not $browser) { throw 'Edge or Chrome is needed to render the screenshots.' }

# Model inputs. The main run is the default configuration with the convection comparison,
# and its printed output is what the terminal screenshot shows.
function Invoke-Model([string[]] $arguments) {
    & dotnet run --project $cli -- @arguments
    if ($LASTEXITCODE -ne 0) { throw "model run failed: $arguments" }
}
dotnet build $cli -v q | Out-Null
Invoke-Model @('--compare-convection', '--csv', (Join-Path $src 'profile.csv')) |
    Set-Content -Encoding utf8 (Join-Path $src 'run-output.txt')
Invoke-Model @('--convection', 'surface', '--csv', (Join-Path $src 'profile-surface.csv')) | Out-Null
Invoke-Model @('--convection', 'none', '--csv', (Join-Path $src 'profile-none.csv')) | Out-Null

node (Join-Path $src 'build.js')
if ($LASTEXITCODE -ne 0) { throw 'build.js failed' }

Get-ChildItem $src -Filter '0*.html' | ForEach-Object {
    $png = Join-Path $out ($_.BaseName + '.png')
    $url = 'file:///' + ($_.FullName -replace '\\', '/')
    & $browser --headless=new --disable-gpu --hide-scrollbars --force-dark-mode "--user-data-dir=$env:TEMP\cc-shot-profile" `
        --force-device-scale-factor=1.5 --window-size=1280,720 "--screenshot=$png" $url | Out-Null
    Start-Sleep -Milliseconds 800
    Write-Host "rendered $png"
}
