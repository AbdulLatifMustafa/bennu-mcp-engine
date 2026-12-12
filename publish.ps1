# ==============================================================================
# Bennu MCP Server — Automated Clean Build & Release Script (publish.ps1)
# ==============================================================================

param(
    [string]$TargetDeployDir = (Join-Path $PSScriptRoot "dist\bennu-win-x64"),
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"

$SolutionDir = $PSScriptRoot
$SolutionFile = Join-Path $SolutionDir "CodexEngine.sln"
$ProjectFile = Join-Path $SolutionDir "src\CodexEngine\CodexEngine.csproj"
$LibSourceDir = Join-Path $SolutionDir "lib"
$TempPublishDir = Join-Path $SolutionDir "publish_out\single_file"

Write-Host "======================================================================" -ForegroundColor Cyan
Write-Host "  Starting Automated Clean Build & Release for Bennu MCP Server       " -ForegroundColor Cyan
Write-Host "======================================================================" -ForegroundColor Cyan

# 1. Stop any running Bennu process
Write-Host "`n[Step 1/6] Stopping running Bennu.exe processes..." -ForegroundColor Yellow
Stop-Process -Name "Bennu" -Force -ErrorAction SilentlyContinue

# 2. Run Test Suite
Write-Host "`n[Step 2/6] Running Unit & Integration Test Suite..." -ForegroundColor Yellow
dotnet test $SolutionFile -c Release
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Test suite failed! Build aborted." -ForegroundColor Red
    exit 1
}
Write-Host "[SUCCESS] All test suite assertions passed successfully!" -ForegroundColor Green

# 3. Clean Previous Publish Temp Dir
Write-Host "`n[Step 3/6] Cleaning build outputs..." -ForegroundColor Yellow
if (Test-Path $TempPublishDir) {
    Remove-Item -Path $TempPublishDir -Recurse -Force
}

# 4. Perform Single-File Release Publish
Write-Host "`n[Step 4/6] Publishing Single-File Release Binary..." -ForegroundColor Yellow
$scFlag = if ($SelfContained) { "true" } else { "false" }
dotnet publish $ProjectFile -c Release -r win-x64 --self-contained $scFlag -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $TempPublishDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Single-file publish failed! Build aborted." -ForegroundColor Red
    exit 1
}

# 5. Synchronize Target Deployment Directory
Write-Host "`n[Step 5/6] Deploying to $TargetDeployDir..." -ForegroundColor Yellow
if (-not (Test-Path $TargetDeployDir)) {
    New-Item -ItemType Directory -Force -Path $TargetDeployDir | Out-Null
}

# Remove existing loose binaries except runtime folders (lib, data, Log, backups)
Get-ChildItem -Path $TargetDeployDir -Exclude 'lib', 'data', 'Log', 'backups' | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

# Copy new single-file binary and PDB with retry logic for file locks
$copied = $false
for ($attempt = 1; $attempt -le 5; $attempt++) {
    try {
        Stop-Process -Name "Bennu" -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 300
        Copy-Item -Path "$TempPublishDir\*" -Destination $TargetDeployDir -Recurse -Force
        $copied = $true
        break
    } catch {
        Write-Host "[RETRY] Binary file locked (attempt $attempt/5). Retrying in 600ms..." -ForegroundColor Yellow
        Start-Sleep -Milliseconds 600
    }
}

if (-not $copied) {
    Write-Host "[ERROR] Could not deploy to $TargetDeployDir because Bennu.exe is locked by an active process." -ForegroundColor Red
    exit 1
}

# Ensure lib/ folder with Tree-Sitter grammars is present in deployment
$TargetLibDir = Join-Path $TargetDeployDir "lib"
if (Test-Path $LibSourceDir) {
    Write-Host "Synchronizing Tree-Sitter language grammars to $TargetLibDir..." -ForegroundColor Yellow
    Copy-Item -Path $LibSourceDir -Destination $TargetDeployDir -Recurse -Force
}

# Clean temp directory
Remove-Item -Path $TempPublishDir -Recurse -Force -ErrorAction SilentlyContinue

# 6. Perform Smoke Test Verification
Write-Host "`n[Step 6/6] Executing Smoke Test Verification on Published Bennu.exe..." -ForegroundColor Yellow
$DeployedExe = Join-Path $TargetDeployDir "Bennu.exe"

$json = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"publish-smoke-test","version":"1.0"}}}'
$byteCount = [System.Text.Encoding]::UTF8.GetByteCount($json)
$headers = "Content-Length: " + $byteCount + "`r`n`r`n"

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $DeployedExe
$psi.Arguments = "--stdio"
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.CreateNoWindow = $true

$proc = [System.Diagnostics.Process]::Start($psi)
$utf8 = [System.Text.UTF8Encoding]::new($false)
$inStream = $proc.StandardInput.BaseStream
$outStream = $proc.StandardOutput.BaseStream
$frameBytes = $utf8.GetBytes($headers + $json)
$inStream.Write($frameBytes, 0, $frameBytes.Length)
$inStream.Flush()

$deadline = [DateTime]::UtcNow.AddSeconds(15)
$hdrBytes = New-Object System.Collections.Generic.List[byte]
$one = New-Object byte[] 1
while ([DateTime]::UtcNow -lt $deadline) {
    $t = $outStream.ReadAsync($one, 0, 1)
    if (-not $t.Wait(3000) -or $t.Result -le 0) { break }
    $hdrBytes.Add($one[0])
    $n = $hdrBytes.Count
    if ($n -ge 4 -and $hdrBytes[$n - 4] -eq 13 -and $hdrBytes[$n - 3] -eq 10 -and $hdrBytes[$n - 2] -eq 13 -and $hdrBytes[$n - 1] -eq 10) { break }
}

$hdrText = $utf8.GetString($hdrBytes.ToArray())
$bodyMatched = $false
if ($hdrText -match 'Content-Length:\s*(\d+)') {
    $expectedLen = [int]$Matches[1]
    $respBuf = New-Object byte[] $expectedLen
    $off = 0
    while ($off -lt $expectedLen -and [DateTime]::UtcNow -lt $deadline) {
        $rt = $outStream.ReadAsync($respBuf, $off, ($expectedLen - $off))
        if (-not $rt.Wait(3000) -or $rt.Result -le 0) { break }
        $off += $rt.Result
    }
    $bodyMatched = ($off -eq $expectedLen)
}

$inStream.Close()
$null = $proc.WaitForExit(3000)
try { if (-not $proc.HasExited) { $proc.Kill() } } catch {}

if ($hdrText.StartsWith("Content-Length:") -and $bodyMatched) {
    Write-Host "[SUCCESS] Smoke Test Passed! Exact Content-Length stdio framing verified." -ForegroundColor Green
} else {
    Write-Host "[WARNING] Smoke test output framing did not return complete Content-Length frame." -ForegroundColor Red
}

Write-Host "`n======================================================================" -ForegroundColor Green
Write-Host "  Bennu MCP Server Published Successfully!                              " -ForegroundColor Green
Write-Host "======================================================================" -ForegroundColor Green
Write-Host "Target Folder: $TargetDeployDir" -ForegroundColor White
Write-Host "Executable:    $DeployedExe" -ForegroundColor White
