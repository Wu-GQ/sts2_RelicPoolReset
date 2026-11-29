#Requires -Version 5.1
<#
.SYNOPSIS
    Builds RelicPoolReset, runs its tests, and installs it into Slay the Spire 2.

.DESCRIPTION
    The Windows counterpart to scripts/bash/install_to_game.sh, for machines that only have Windows
    PowerShell. Behaviour is identical: test, build Release, copy the assembly and manifest into
    <game>/mods/RelicPoolReset.

.PARAMETER Sts2InstallDir
    Game folder. Defaults to STS2_INSTALL_DIR from the environment or from .env next to this repo.

.PARAMETER Configuration
    Build configuration. Defaults to Release.

.EXAMPLE
    powershell -NoProfile -File scripts/tools/install_mod.ps1
#>
[CmdletBinding()]
param(
    [string]$Sts2InstallDir,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$modId = 'RelicPoolReset'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not $Sts2InstallDir) {
    $envFile = Join-Path $projectRoot '.env'
    if (Test-Path $envFile) {
        foreach ($line in Get-Content $envFile) {
            if ($line -match '^\s*STS2_INSTALL_DIR\s*=\s*(.+?)\s*$') {
                $Sts2InstallDir = $Matches[1].Trim('"', "'")
                break
            }
        }
    }

    if (-not $Sts2InstallDir) {
        $Sts2InstallDir = $env:STS2_INSTALL_DIR
    }
}

if (-not $Sts2InstallDir) {
    throw "STS2_INSTALL_DIR is not set. Pass -Sts2InstallDir or create .env from .env.example."
}

$sts2Dll = Join-Path $Sts2InstallDir 'data_sts2_windows_x86_64\sts2.dll'
if (-not (Test-Path $sts2Dll)) {
    throw "Could not find sts2.dll under '$Sts2InstallDir\data_sts2_windows_x86_64'."
}

$project = Join-Path $projectRoot "$modId.csproj"
$tests = Join-Path $projectRoot "tests\$modId.Tests\$modId.Tests.csproj"

Write-Host '== Testing ==' -ForegroundColor Cyan
& dotnet test $tests -p:Sts2InstallDir=$Sts2InstallDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed.' }

Write-Host "== Building ($Configuration) ==" -ForegroundColor Cyan
& dotnet build $project -c $Configuration -p:Sts2InstallDir=$Sts2InstallDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$builtDll = Join-Path $projectRoot "bin\$Configuration\net9.0\$modId.dll"
if (-not (Test-Path $builtDll)) { throw "Build output not found at '$builtDll'." }

$distDir = Join-Path $projectRoot "dist\$modId"
if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

Copy-Item $builtDll (Join-Path $distDir "$modId.dll") -Force
Copy-Item (Join-Path $projectRoot 'mod_manifest.json') (Join-Path $distDir "$modId.json") -Force

$icon = Join-Path $projectRoot 'mod_image.png'
if (Test-Path $icon) { Copy-Item $icon (Join-Path $distDir 'mod_image.png') -Force }

$target = Join-Path $Sts2InstallDir "mods\$modId"
New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item (Join-Path $distDir '*') $target -Force

Write-Host "Installed to $target" -ForegroundColor Green
Get-ChildItem $target | Select-Object Name, Length | Format-Table -AutoSize
