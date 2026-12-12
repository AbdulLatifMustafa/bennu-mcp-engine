@echo off
setlocal
if exist "%~dp0dist\bennu-win-x64\Bennu.exe" (
    "%~dp0dist\bennu-win-x64\Bennu.exe" %*
) else if exist "%~dp0publish_out\Bennu.exe" (
    "%~dp0publish_out\Bennu.exe" %*
) else (
    echo [ERROR] Bennu.exe not found. Build it first with: powershell -ExecutionPolicy Bypass -File "%~dp0publish.ps1" 1>&2
    exit /b 1
)
