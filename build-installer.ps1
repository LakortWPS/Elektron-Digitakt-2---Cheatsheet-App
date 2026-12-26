[CmdletBinding()]
param(
    # Publish the self-contained app and skip installer compilation, even if ISCC is installed.
    [switch]$PublishOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $root

# This runs first so users still get a distributable publish folder without Inno Setup.
& (Join-Path $root 'publish-win-x64.ps1')
if ($LASTEXITCODE -ne 0) {
    throw "Self-contained publish failed with exit code $LASTEXITCODE."
}

if ($PublishOnly) {
    Write-Host "Publish-only build complete: $(Join-Path $root 'publish')"
    return
}

# Prefer PATH, then check common machine-wide and per-user Inno Setup 7/6 locations.
$isccCommand = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
$isccPath = $null
if ($isccCommand) {
    $isccPath = $isccCommand.Source
}

if (-not $isccPath) {
    $installRoots = @(
        $env:ProgramFiles,
        ${env:ProgramFiles(x86)},
        $(if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Programs' })
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique

    foreach ($installRoot in $installRoots) {
        foreach ($version in @('7', '6')) {
            $candidate = Join-Path $installRoot "Inno Setup $version\ISCC.exe"
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                $isccPath = $candidate
                break
            }
        }
        if ($isccPath) { break }
    }
}

if (-not $isccPath) {
    Write-Warning @'
Inno Setup compiler (ISCC.exe) was not found. The self-contained app was published,
but no installer was created. Install Inno Setup 6 or 7 from https://jrsoftware.org/isinfo.php,
then rerun .\build-installer.ps1. The compiler can be on PATH or in a standard install
location. To publish without an installer, use .\build-installer.ps1 -PublishOnly.
'@
    Write-Host "Publish output: $(Join-Path $root 'publish')"
    return
}

$installerScript = Join-Path $root 'installer.iss'
& $isccPath $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compilation failed with exit code $LASTEXITCODE (compiler: $isccPath)."
}

Write-Host "Installer created in $(Join-Path $root 'installer-output')"
