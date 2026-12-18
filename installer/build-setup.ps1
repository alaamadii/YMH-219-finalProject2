<#
.SYNOPSIS
    Builds the single-file Windows installer ProjectBrainLite-Setup.exe
    bundling the Release win-x64 publish output of ProjectBrain.Desktop.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $repoRoot 'src\ProjectBrain.Desktop\bin\Release\net10.0-windows\win-x64\publish'
$payloadDir = Join-Path $repoRoot 'src\ProjectBrain.Setup\Payload'
$payloadZip = Join-Path $payloadDir 'ProjectBrainLite.zip'
$setupOutDir = Join-Path $repoRoot 'artifacts\setup'

Write-Host '[1/3] Publishing ProjectBrain.Desktop (Release win-x64)...'
dotnet publish (Join-Path $repoRoot 'src\ProjectBrain.Desktop\ProjectBrain.Desktop.csproj') -c Release -r win-x64 /p:PublishProfile=LocalWin64
if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }

Write-Host '[2/3] Packaging application payload into ProjectBrainLite.zip...'
New-Item -ItemType Directory -Path $payloadDir -Force | Out-Null
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $payloadZip -CompressionLevel Optimal

Write-Host '[3/3] Building single-file installer ProjectBrainLite-Setup.exe...'
New-Item -ItemType Directory -Path $setupOutDir -Force | Out-Null
dotnet publish (Join-Path $repoRoot 'src\ProjectBrain.Setup\ProjectBrain.Setup.csproj') `
    -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true `
    -o $setupOutDir
if ($LASTEXITCODE -ne 0) { throw 'Setup publish failed.' }

$exePath = Join-Path $setupOutDir 'ProjectBrainLite-Setup.exe'
$sizeMb = [Math]::Round((Get-Item $exePath).Length / 1MB, 2)
Write-Host "Setup installer ready: $exePath ($sizeMb MB)"
