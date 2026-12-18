param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root "dist\xagent.exe"
if (-not (Test-Path $exe)) {
    throw "Build first: build\build.bat"
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = (Get-Item $exe).VersionInfo.FileVersion
    if ($Version -match '^(\d+\.\d+\.\d+)') {
        $Version = $Matches[1]
    }
}

$stage = Join-Path $root "dist\package\xagent-$Version-windows"
if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item -ItemType Directory -Force $stage | Out-Null

Copy-Item $exe $stage
Copy-Item (Join-Path $root "README.md") $stage
Copy-Item (Join-Path $root "LICENSE") $stage

$zip = Join-Path $root "dist\xagent-$Version-windows.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip

Write-Host "Wrote $zip"
