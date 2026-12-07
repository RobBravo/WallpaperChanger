<#
Builds the Microsoft Store package. The defaults are the public values that Partner Center shows under "Product
identity", and DisplayName must be a name reserved there. The Store signs the package, so this script does not.
#>
[CmdletBinding()]
param(
    [string]$IdentityName = "RobertoBravo.WallpaperChangerbyMonitor",
    [string]$Publisher = "CN=1A0A8623-6D30-4534-9230-BE036CCBCFD0",
    [string]$PublisherDisplayName = "Roberto Bravo",
    [string]$DisplayName = "WallpaperChanger by Monitor"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repositoryRoot "src\WallpaperChanger.App\WallpaperChanger.App.csproj"
$iconPath = Join-Path $repositoryRoot "src\WallpaperChanger.App\Assets\WallpaperChanger.ico"
$templatePath = Join-Path $repositoryRoot "installer\store\AppxManifest.template.xml"
$outputDirectory = Join-Path $repositoryRoot "artifacts\store"
$layoutDirectory = Join-Path $outputDirectory "layout"
$assetsDirectory = Join-Path $layoutDirectory "Assets"
$packagePath = Join-Path $outputDirectory "WallpaperChanger.msix"

$toolsDirectory = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin\*\x64\makeappx.exe") -ErrorAction Ignore |
    Sort-Object { [version]$_.Directory.Parent.Name } |
    Select-Object -Last 1 -ExpandProperty DirectoryName
if (-not $toolsDirectory) {
    throw "The Windows SDK was not found. Install it with: winget install --id Microsoft.WindowsSDK.10.0.26100 --exact"
}

# The setup program and the package share one version. The Store reserves the fourth number.
$setupScript = Get-Content -Raw -LiteralPath (Join-Path $repositoryRoot "installer\WallpaperChanger.iss")
if ($setupScript -notmatch '#define MyAppVersion "(\d+\.\d+\.\d+)"') {
    throw "The version was not found in WallpaperChanger.iss."
}
$version = "$($Matches[1]).0"

if (Test-Path -LiteralPath $layoutDirectory) {
    Remove-Item -LiteralPath $layoutDirectory -Recurse -Force
}

& dotnet publish $projectPath --configuration Release --output $layoutDirectory -p:PublishSingleFile=false -p:DebugSymbols=false -p:DebugType=None
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

New-Item -ItemType Directory -Force -Path $assetsDirectory | Out-Null
Add-Type -AssemblyName System.Drawing
$icon = [System.Drawing.Icon]::new($iconPath, 256, 256)
$source = $icon.ToBitmap()

function Save-Logo([string]$Name, [int]$CanvasSize, [double]$IconShare = 1) {
    $canvas = [System.Drawing.Bitmap]::new($CanvasSize, $CanvasSize)
    $graphics = [System.Drawing.Graphics]::FromImage($canvas)
    $graphics.InterpolationMode = "HighQualityBicubic"
    $graphics.PixelOffsetMode = "HighQuality"
    $size = [int]($CanvasSize * $IconShare)
    $offset = [int](($CanvasSize - $size) / 2)
    $graphics.DrawImage($source, $offset, $offset, $size, $size)
    $graphics.Dispose()
    $canvas.Save((Join-Path $assetsDirectory $Name), [System.Drawing.Imaging.ImageFormat]::Png)
    $canvas.Dispose()
}

foreach ($scale in 100, 200) {
    Save-Logo "StoreLogo.scale-$scale.png" (50 * $scale / 100)
    Save-Logo "Square44x44Logo.scale-$scale.png" (44 * $scale / 100)
    Save-Logo "Square150x150Logo.scale-$scale.png" (150 * $scale / 100) 0.6
}
foreach ($size in 16, 24, 32, 48, 256) {
    Save-Logo "Square44x44Logo.targetsize-$size.png" $size
    # Without these variants, the taskbar draws the icon on a colored plate.
    Save-Logo "Square44x44Logo.targetsize-${size}_altform-unplated.png" $size
    Save-Logo "Square44x44Logo.targetsize-${size}_altform-lightunplated.png" $size
}
$source.Dispose()
$icon.Dispose()

$manifest = Get-Content -Raw -LiteralPath $templatePath
$values = @{
    IdentityName = $IdentityName
    Publisher = $Publisher
    PublisherDisplayName = $PublisherDisplayName
    DisplayName = $DisplayName
    Version = $version
}
foreach ($name in $values.Keys) {
    $manifest = $manifest.Replace("`$$name`$", [System.Security.SecurityElement]::Escape($values[$name]))
}
$manifestPath = Join-Path $layoutDirectory "AppxManifest.xml"
[System.IO.File]::WriteAllText($manifestPath, $manifest)

$priConfigPath = Join-Path $outputDirectory "priconfig.xml"
& "$toolsDirectory\makepri.exe" createconfig /cf $priConfigPath /dq es /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "makepri createconfig failed with exit code $LASTEXITCODE."
}
# Keep every image in this package instead of splitting them into resource packages.
$priConfig = [xml](Get-Content -Raw -LiteralPath $priConfigPath)
$packaging = $priConfig.SelectSingleNode("/resources/packaging")
if ($packaging) {
    [void]$packaging.ParentNode.RemoveChild($packaging)
    $priConfig.Save($priConfigPath)
}
& "$toolsDirectory\makepri.exe" new /pr $layoutDirectory /cf $priConfigPath /mn $manifestPath /of (Join-Path $layoutDirectory "resources.pri") /o | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "makepri new failed with exit code $LASTEXITCODE."
}

& "$toolsDirectory\makeappx.exe" pack /d $layoutDirectory /p $packagePath /o | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "makeappx failed with exit code $LASTEXITCODE."
}

Write-Output "Created $packagePath ($version)"
