$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
dotnet publish .\DigitaktIICompanion.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o .\publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
Write-Host "Self-contained win-x64 publish created in .\publish"
