# Builds a self-contained single-file executable for Windows x64.
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $repoRoot "src\GammaToggleApp\GammaToggleApp.csproj"
$outDir = Join-Path $repoRoot "publish\singlefile"

Write-Host "Publishing GammaToggleApp (win-x64, single-file)..." -ForegroundColor Cyan

dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o $outDir

if ($LASTEXITCODE -ne 0) {
    throw "Publish failed with exit code $LASTEXITCODE"
}

$exe = Join-Path $outDir "GammaToggleApp.exe"
$portableMarker = Join-Path $outDir "portable.txt"
New-Item -ItemType File -Path $portableMarker -Force | Out-Null
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
$zip = Join-Path $outDir "GammaToggleApp-v$version-Portable.zip"
Compress-Archive -LiteralPath $exe,$portableMarker -DestinationPath $zip -Force

Write-Host ""
Write-Host "Done:" -ForegroundColor Green
Write-Host "  $exe"
Write-Host "  $zip"
Write-Host "  Portable marker created: $portableMarker"
