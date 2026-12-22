# Run this script on Windows (PowerShell) with .NET 8 SDK installed.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "Restoring NuGet packages..."
dotnet restore NovinAccounting.sln

Write-Host "Running tests..."
dotnet test NovinAccounting.sln -c Release --no-restore

Write-Host "Publishing self-contained Windows x64 single-file EXE..."
$publishDir = Join-Path $root "publish\win-x64"
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }

dotnet publish "src\NovinAccounting.Desktop\NovinAccounting.Desktop.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishProfile=win-x64 `
    -o $publishDir

$exePath = Join-Path $publishDir "NovinAccounting.exe"
if (!(Test-Path $exePath)) {
    throw "Publish finished but NovinAccounting.exe was not found at $exePath"
}

$zipPath = Join-Path $root "publish\NovinAccounting-win-x64.zip"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath

Write-Host "Done!"
Write-Host "EXE: $exePath"
Write-Host "ZIP: $zipPath"
