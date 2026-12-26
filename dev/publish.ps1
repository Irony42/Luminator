<#
.SYNOPSIS
    Builds a self-contained Luminator in dist\Luminator (no .NET install needed).
.DESCRIPTION
    Runs the tests first unless -SkipTests. Quit Luminator (right click on its icon) before publishing again.
#>
param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'dist\Luminator'

if (Get-Process Luminator -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$out\*" }) {
    throw 'Luminator is running from dist: quit it first (right click on its icon, Quitter).'
}
if (-not $SkipTests) {
    dotnet test (Join-Path $root 'Luminator.slnx') --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed: nothing published.' }
}
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish (Join-Path $root 'src\Luminator.App\Luminator.App.csproj') `
    -c Release -r win-x64 --self-contained true -o $out --nologo -v q -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

$size = (Get-ChildItem -Recurse -File $out | Measure-Object Length -Sum).Sum / 1MB
Write-Output ("Published to {0} ({1:N0} MB)" -f $out, $size)
