@echo off
if "%~1"=="" (
    echo Drag a four-player safety .sav or an exported seat folder onto Migrate-Four.cmd.
) else (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Migrate-Four.ps1" -Source "%~1"
)
pause
