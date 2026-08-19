@echo off
setlocal

cd /d "%~dp0"
powershell -ExecutionPolicy Bypass -File ".\scripts\build-installer.ps1"

if errorlevel 1 (
    echo.
    echo Installer build failed.
    pause
)
