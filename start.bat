@echo off
title PodFlow - iPod Media & Video Suite
cd /d "%~dp0"

if not exist "PodFlow.exe" (
    echo [INFO] First time launch: Compiling native Windows executable...
    call build.bat
)

if exist "PodFlow.exe" (
    start "" "PodFlow.exe"
    exit /b 0
)

pause
