$distExe = Join-Path $PSScriptRoot "dist\bennu-win-x64\Bennu.exe"
$legacyExe = Join-Path $PSScriptRoot "publish_out\Bennu.exe"

if (Test-Path $distExe) {
    & $distExe @args
} elseif (Test-Path $legacyExe) {
    & $legacyExe @args
} else {
    Write-Error "Bennu.exe not found. Build it first with: powershell -ExecutionPolicy Bypass -File .\publish.ps1"
    exit 1
}
