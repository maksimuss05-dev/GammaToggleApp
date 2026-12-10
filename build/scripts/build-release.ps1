# Build the standalone application and the branded Windows Installer package.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$installerDir = Join-Path $repoRoot 'build\installer'
$releaseDir = Join-Path $repoRoot 'release'
$project = Join-Path $repoRoot 'src\GammaToggleApp\GammaToggleApp.csproj'
$iconPath = Join-Path $repoRoot 'src\GammaToggleApp\Assets\GT.ico'
$version = [version]([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version

function New-GtBanner([string]$fileName, [int]$height) {
    $bitmap = [Drawing.Bitmap]::new(493, $height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    # Read the original PNG frame: GDI+ Icon.ToBitmap can misread PNG-compressed ICOs.
    $ico = [IO.File]::ReadAllBytes($iconPath)
    $frames = [BitConverter]::ToUInt16($ico, 4)
    $imageStream = $null
    for ($i = 0; $i -lt $frames; $i++) {
        $entry = 6 + 16 * $i
        if ($ico[$entry] -eq 0 -and $ico[$entry + 1] -eq 0) {
            $length = [BitConverter]::ToInt32($ico, $entry + 8)
            $offset = [BitConverter]::ToInt32($ico, $entry + 12)
            $imageStream = [IO.MemoryStream]::new($ico, $offset, $length, $false)
            break
        }
    }
    if (!$imageStream) { throw 'GT.ico must contain a 256px PNG frame.' }
    $logo = [Drawing.Image]::FromStream($imageStream)
    $frame = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#38566B'))
    $accent = [Drawing.Drawing2D.LinearGradientBrush]::new(
        [Drawing.Rectangle]::new(0, 0, 493, $height),
        [Drawing.ColorTranslator]::FromHtml('#80FFF2'), [Drawing.ColorTranslator]::FromHtml('#AE88FF'), 0)
    $font = [Drawing.Font]::new('Segoe UI', 13, [Drawing.FontStyle]::Bold, [Drawing.GraphicsUnit]::Pixel)
    try {
        $graphics.Clear([Drawing.ColorTranslator]::FromHtml('#101216'))
        $graphics.SmoothingMode = 'AntiAlias'
        $graphics.InterpolationMode = 'HighQualityBicubic'
        $graphics.PixelOffsetMode = 'HighQuality'
        $graphics.TextRenderingHint = 'AntiAliasGridFit'
        $graphics.DrawRectangle($frame, 0, 0, 492, ($height - 1))
        if ($height -eq 312) {
            # WiX reserves the right side for localized, accessible native text.
            $graphics.DrawLine($frame, 166, 16, 166, 296)
            $graphics.DrawImage($logo, [Drawing.Rectangle]::new(34, 69, 100, 100))
            $graphics.DrawString("GAMMA TOGGLE v$($version.ToString(2))", $font, [Drawing.Brushes]::WhiteSmoke, 18, 186)
            $graphics.FillRectangle($accent, 19, 216, 128, 2)
            $graphics.DrawBezier($frame, 10, 290, 65, 289, 79, 236, 153, 230)
        } else {
            $graphics.DrawImage($logo, [Drawing.Rectangle]::new(436, 8, 42, 42))
            $graphics.FillRectangle($accent, 0, ($height - 2), 493, 2)
        }
        $bitmap.Save((Join-Path $installerDir $fileName), [Drawing.Imaging.ImageFormat]::Bmp)
    } finally {
        $font.Dispose()
        $accent.Dispose()
        $frame.Dispose()
        $logo.Dispose()
        $imageStream.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

[void][IO.Directory]::CreateDirectory($releaseDir)
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $releaseDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
$portableExe = Join-Path $releaseDir 'GammaToggleApp-Portable.exe'
Move-Item -LiteralPath (Join-Path $releaseDir 'GammaToggleApp.exe') -Destination $portableExe -Force

# The portable bundle uses .NET compression. For the MSI, let its solid LZX
# cabinet compress across assembly boundaries, including the shared runtime.
$stage = Join-Path $repoRoot 'src\GammaToggleApp\obj\release-package'
$payloadDir = Join-Path $stage 'payload'
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:SharedInstallerHost=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=false -o $payloadDir
if ($LASTEXITCODE -ne 0) { throw "MSI payload publish failed ($LASTEXITCODE)" }
$payload = Join-Path $payloadDir 'GammaToggleApp.exe'

New-GtBanner 'banner_dialog.bmp' 312
New-GtBanner 'banner_top.bmp' 58
$msi = Join-Path $releaseDir 'GammaToggleApp-Setup.msi'
Push-Location -LiteralPath $installerDir
try {
    $wixVersion = (wix --version).Split('+')[0].Trim()
    wix build -ext "WixToolset.UI.wixext/$wixVersion" -arch x64 -culture ru-RU -loc Installer.ru-RU.wxl `
        -d "GammaToggleAppExe=$payload" -o $msi Package.wxs Folders.wxs Components.wxs
    if ($LASTEXITCODE -ne 0) { throw "WiX build failed ($LASTEXITCODE)" }
} finally {
    Pop-Location
}
Write-Host "MSI: $msi"

# Only the small Windows launcher surrounds the finished MSI. The wizard
# runs from the identical verified .NET 8 host that MSI installs.
function Get-PayloadHash([string]$path) {
    $stream = [IO.File]::OpenRead($path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [Convert]::ToBase64String($sha.ComputeHash($stream)) }
    finally { $sha.Dispose(); $stream.Dispose() }
}
$metadata = Join-Path $stage 'PayloadHashes.cs'
@"
[assembly: System.Reflection.AssemblyVersion("$version")]
[assembly: System.Reflection.AssemblyProduct("Gamma Toggle")]
[assembly: System.Reflection.AssemblyDescription("Gamma Toggle Installer")]
internal static class PayloadHashes {
    internal const string Package = "$(Get-PayloadHash $msi)";
    internal const string Host = "$(Get-PayloadHash $payload)";
}
"@ | Set-Content -LiteralPath $metadata -Encoding ASCII
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setup = Join-Path $releaseDir 'GammaToggleApp-Setup.exe'
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    /reference:System.Windows.Forms.dll "/win32icon:$iconPath" "/resource:$msi,GammaToggleApp-Setup.msi" `
    "/out:$setup" $metadata (Join-Path $installerDir 'SetupLauncher.cs')
if ($LASTEXITCODE -ne 0) { throw "Installer launcher build failed ($LASTEXITCODE)" }
foreach ($file in $setup, $msi) {
    Write-Host ('{0}: {1:N2} MiB' -f (Split-Path -Leaf $file), ((Get-Item $file).Length / 1MB))
}
