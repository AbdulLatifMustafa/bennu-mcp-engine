# Bennu-v1 Generic Single-File Publisher (Local Project Folder)
# Generates a standalone, self-contained Bennu.exe directly inside Desktop\Bennu

# Resolve Desktop dynamically
$desktopPath = [System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::Desktop)
$outputPath = Join-Path $desktopPath "Bennu"

Write-Host "Starting Bennu-v1 Single-File compilation..." -ForegroundColor Cyan

dotnet publish "$PSScriptRoot\CodexEngine.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $outputPath

if ($LASTEXITCODE -eq 0) {
    Write-Host "Success! Bennu-v1 is published at $outputPath\Bennu.exe" -ForegroundColor Green
} else {
    Write-Host "Publish failed with exit code $LASTEXITCODE" -ForegroundColor Red
}
