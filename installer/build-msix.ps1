<#
.SYNOPSIS
  Builds artifacts\msix\ClimateColumn-<version>-x64.msix: both programs compiled to machine code
  and the HITRAN line lists, as a signed MSIX package.

.DESCRIPTION
  1. Publishes both programs with publish-native.ps1 (the same build build-installer.ps1 uses),
     which also smoke-tests the native CLI and checks the six line lists are in data\.
  2. Lays out the package: the two exes, data\ with the six line lists, the licence, logos drawn
     here (so the repository holds no binary images for them), and installer\msix\AppxManifest.xml
     with the version and publisher filled in.
  3. Packs it with makeappx and signs it with signtool, both from the Windows SDK.

  Windows installs an MSIX only if it is signed by a certificate the PC trusts, and only if the
  manifest's publisher equals that certificate's subject. By default this signs with a
  code-signing certificate in the current user's store whose subject is -Publisher. A
  self-signed certificate works on PCs that trust it (Trusted People); for anyone else's PC the
  package needs a certificate from a public authority, or to go through the Microsoft Store,
  which signs it.

.PARAMETER Version
  Three-part version, as for build-installer.ps1; MSIX wants four parts, so ".0" is appended.

.PARAMETER Publisher
  The manifest's publisher, and the subject of the certificate to sign with.

.PARAMETER CertificateThumbprint
  Sign with this certificate from CurrentUser\My instead of looking one up by subject.

.PARAMETER Unsigned
  Leave the package unsigned. It cannot be installed until signed, but this is what the Store
  wants uploaded.
#>
[CmdletBinding()]
param(
    [string] $Version = '1.0.0',
    [string] $Publisher = 'CN=Mark Anders',
    [string] $CertificateThumbprint,
    [switch] $Unsigned
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'artifacts\msix'
$publish = Join-Path $out 'publish'
$layout = Join-Path $out 'layout'

$packageVersion = if ($Version.Split('.').Count -eq 3) { "$Version.0" } else { $Version }
if ($packageVersion -notmatch '^\d+\.\d+\.\d+\.\d+$') { throw "version '$Version' is not n.n.n or n.n.n.n" }

# The newest Windows SDK that has the packaging tools.
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory |
    Where-Object { $_.Name -match '^10\.' -and (Test-Path "$($_.FullName)\x64\makeappx.exe") } |
    Sort-Object { [version] $_.Name } | Select-Object -Last 1
if (-not $sdk) { throw 'makeappx.exe not found - install the Windows SDK (winget install Microsoft.WindowsSDK.10.0.26100)' }
$makeappx = "$($sdk.FullName)\x64\makeappx.exe"
$signtool = "$($sdk.FullName)\x64\signtool.exe"

# Find the certificate before the slow publish, so a missing one fails at once.
if (-not $Unsigned) {
    $certificate = if ($CertificateThumbprint) {
        Get-Item "Cert:\CurrentUser\My\$CertificateThumbprint"
    } else {
        Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
            Where-Object { $_.Subject -eq $Publisher -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
            Sort-Object NotAfter | Select-Object -Last 1
    }
    if (-not $certificate) {
        throw "No code-signing certificate with subject '$Publisher' in CurrentUser\My. " +
              'Pass -CertificateThumbprint, or -Unsigned for an unsigned package.'
    }
    if ($certificate.Subject -ne $Publisher) {
        throw "Certificate subject '$($certificate.Subject)' does not match publisher '$Publisher'; pass -Publisher to match."
    }
}

$lineLists = & "$PSScriptRoot\publish-native.ps1" -OutputDirectory $publish -Version $Version

Write-Host '== lay out the package'
if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
New-Item -ItemType Directory -Force -Path "$layout\data", "$layout\Assets" | Out-Null
Copy-Item "$publish\cli\climatecolumn.exe", "$publish\charts\climatecolumn-charts.exe" $layout
foreach ($file in $lineLists) { Copy-Item (Join-Path $root "data\$file") "$layout\data" }
Copy-Item (Join-Path $root 'LICENSE') "$layout\LICENSE.txt"

# The logo: a temperature profile on the charts app's dark plane - falling with height through the
# troposphere, then turning warmer above the tropopause - in the theme's warm series colour.
function New-Logo([int] $size, [string] $path) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.ColorTranslator]::FromHtml('#1a1a19'))
    $s = $size / 100.0
    $grid = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#383835')), ([math]::Max(1, 2 * $s))
    foreach ($y in 25, 50, 75) { $g.DrawLine($grid, [float](14 * $s), [float]($y * $s), [float](86 * $s), [float]($y * $s)) }
    $line = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#d95926')), ([math]::Max(2, 9 * $s))
    $line.StartCap = 'Round'; $line.EndCap = 'Round'; $line.LineJoin = 'Round'
    $points = [System.Drawing.PointF[]] @(
        (New-Object System.Drawing.PointF ([float](74 * $s)), ([float](88 * $s))),
        (New-Object System.Drawing.PointF ([float](42 * $s)), ([float](50 * $s))),
        (New-Object System.Drawing.PointF ([float](36 * $s)), ([float](30 * $s))),
        (New-Object System.Drawing.PointF ([float](48 * $s)), ([float](12 * $s))))
    $g.DrawCurve($line, $points, 0.8)
    $g.Dispose()
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}
New-Logo 50 "$layout\Assets\StoreLogo.png"
New-Logo 44 "$layout\Assets\Square44x44Logo.png"
New-Logo 150 "$layout\Assets\Square150x150Logo.png"

$manifest = Get-Content "$PSScriptRoot\msix\AppxManifest.xml" -Raw
$manifest = $manifest.Replace('$VERSION$', $packageVersion).Replace('$PUBLISHER$', [Security.SecurityElement]::Escape($Publisher))
[IO.File]::WriteAllText("$layout\AppxManifest.xml", $manifest, (New-Object Text.UTF8Encoding $false))

$package = Join-Path $out "ClimateColumn-$Version-x64.msix"
Write-Host '== pack'
& $makeappx pack /o /h SHA256 /d $layout /p $package | Out-Null
if ($LASTEXITCODE -ne 0) { & $makeappx pack /o /h SHA256 /d $layout /p $package; throw "makeappx failed (exit $LASTEXITCODE)" }

if ($Unsigned) {
    Write-Host '   left unsigned (-Unsigned): it cannot be installed until signed' -ForegroundColor Yellow
} else {
    Write-Host "== sign with $($certificate.Subject) ($($certificate.Thumbprint))"
    & $signtool sign /q /fd SHA256 /sha1 $certificate.Thumbprint /s My $package | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "signtool failed (exit $LASTEXITCODE)" }
}

Write-Host ("wrote {0} ({1:N1} MB)" -f $package, ((Get-Item $package).Length / 1MB)) -ForegroundColor Green
