@echo off
title weepogs - iPod Media & Video Suite
cd /d "%~dp0"

if not exist "weepogs.exe" (
    echo [INFO] First time launch: Compiling native Windows executable...
    call build.bat
)

if exist "weepogs.exe" (
    start "" "weepogs.exe"
    exit /b 0
)

pause
