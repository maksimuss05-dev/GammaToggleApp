# Builds both the portable executable and the MSI installer for GammaToggleApp
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $repoRoot
$project = Join-Path $repoRoot "src\GammaToggleApp\GammaToggleApp.csproj"
$releaseDir = Join-Path $repoRoot "release"
$installerDir = Join-Path $repoRoot "build\installer"

Write-Host "=== GammaToggleApp Release Build ===" -ForegroundColor Cyan
Write-Host "Repo root: $repoRoot"
Write-Host "Release dir: $releaseDir"
Write-Host ""

# Clean the release directory
Write-Host "Cleaning release directory..." -ForegroundColor Yellow
Remove-Item -Recurse -Force $releaseDir\* -ErrorAction Ignore
if (-not (Test-Path $releaseDir)) {
    New-Item -ItemType Directory -Path $releaseDir | Out-Null
}

# Build portable executable (self-contained single-file)
Write-Host ""
Write-Host "Building portable executable..." -ForegroundColor Cyan
dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o $releaseDir

if ($LASTEXITCODE -ne 0) {
    throw "Portable build failed with exit code $LASTEXITCODE"
}

# Rename the portable exe to match expected naming
$portableExe = Join-Path $releaseDir "GammaToggleApp.exe"
$finalPortable = Join-Path $releaseDir "GammaToggleApp-Portable.exe"
if (Test-Path $finalPortable) {
    Remove-Item -Force $finalPortable -ErrorAction Ignore
}
if (Test-Path $portableExe) {
    Move-Item -Path $portableExe -Destination $finalPortable -Force
    Write-Host "Portable executable created: $finalPortable" -ForegroundColor Green
} else {
    throw "Portable executable not found at $portableExe"
}

# Build MSI installer using WiX v4+ (direct build to MSI)
Write-Host ""
Write-Host "Building MSI installer..." -ForegroundColor Cyan

$msiSourceExe = $finalPortable
$msiOut = Join-Path $releaseDir "GammaToggleApp-Setup.msi"

Write-Host "Building MSI directly..." -ForegroundColor Yellow
Set-Location $installerDir
& wix build -ext WixToolset.UI.wixext -arch x64 -d "GammaToggleAppExe=$msiSourceExe" `
    -o $msiOut `
    (Join-Path $installerDir "Package.wxs"),
    (Join-Path $installerDir "Folders.wxs"),
    (Join-Path $installerDir "Components.wxs")
Set-Location $repoRoot

if ($LASTEXITCODE -ne 0) {
    throw "WiX build failed with exit code $LASTEXITCODE"
}

Write-Host ""
Write-Host "=== Build Complete ===" -ForegroundColor Green
Write-Host "Portable: $finalPortable"
Write-Host "MSI:      $msiOut"

# Verify files exist
if ((Test-Path -LiteralPath $finalPortable -PathType Leaf) -and (Test-Path -LiteralPath $msiOut -PathType Leaf)) {
    $portableSize = (Get-Item $finalPortable).Length / 1MB
    $msiSize = (Get-Item $msiOut).Length / 1MB
    Write-Host ""
    Write-Host "File sizes:" -ForegroundColor Cyan
    Write-Host ("  GammaToggleApp-Portable.exe: {0:N1} MB" -f $portableSize)
    Write-Host ("  GammaToggleApp-Setup.msi:    {0:N1} MB" -f $msiSize)
    exit 0
} else {
    throw "One or more output files missing!"
}
