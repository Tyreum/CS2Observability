# Package CS2Observability for release deployment.
# Usage: .\scripts\package-release.ps1 [-Configuration Release]

param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\CS2Observability\CS2Observability.csproj"
$outDir = Join-Path $root "src\CS2Observability\bin\$Configuration\net8.0"
$distDir = Join-Path $root "dist"

Write-Host "Building $Configuration..."
dotnet build $project -c $Configuration

$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version
if (-not $version) {
    $version = "unknown"
}

$packageName = "CS2Observability-$version"
$stageDir = Join-Path $distDir $packageName
$zipPath = Join-Path $distDir "$packageName.zip"

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir | Out-Null

$files = @(
    "CS2Observability.dll",
    "Prometheus.NetStandard.dll",
    "Microsoft.Extensions.ObjectPool.dll",
    "Microsoft.Extensions.Http.dll"
)

foreach ($file in $files) {
    $src = Join-Path $outDir $file
    if (-not (Test-Path $src)) {
        throw "Missing build output: $src"
    }
    Copy-Item $src $stageDir
}

Copy-Item (Join-Path $root "examples\CS2Observability.json") $stageDir

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath)

Write-Host "Created $zipPath"
Write-Host "Deploy contents of $stageDir to addons/counterstrikesharp/plugins/CS2Observability/"
