param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",
    [switch]$Test,
    [string]$OutputName = "xagent.exe"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw ".NET Framework C# compiler (csc.exe) was not found. Windows 10/11 ships it."
}

$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$out = Join-Path $dist $OutputName

$sources = Get-ChildItem (Join-Path $root "src") -Recurse -Filter *.cs |
    Sort-Object FullName |
    ForEach-Object { $_.FullName }

$cscArgs = @(
    "/nologo",
    "/target:exe",
    "/platform:anycpu",
    "/out:$out",
    "/warn:4",
    "/reference:System.dll",
    "/reference:System.Core.dll"
)
if ($Configuration -eq "Release") {
    $cscArgs += "/optimize+"
} else {
    $cscArgs += @("/debug+", "/define:DEBUG")
}

$icon = Join-Path $root "assets\xagent.ico"
if (Test-Path $icon) {
    $cscArgs += "/win32icon:$icon"
}

$cscArgs += $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}

Write-Host "Built $out"

if ($Test) {
    & $out --selftest
    if ($LASTEXITCODE -ne 0) {
        throw "Self-test failed with exit code $LASTEXITCODE"
    }
}
