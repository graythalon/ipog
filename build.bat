@echo off
setlocal
cd /d "%~dp0"

echo ===================================================
echo  weepogs -- Native Windows Build
echo ===================================================
echo.

set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF

if not exist "%CSC%" (
    echo [ERROR] Microsoft .NET Framework 4.8 C# compiler not found at:
    echo %CSC%
    exit /b 1
)

set SOURCES=src\Program.cs src\MainWindow.cs src\Models\TrackItem.cs src\Models\Playlist.cs src\Models\IpodDevice.cs src\Models\IpodHardwareProbe.cs src\Models\AlbumArtGroup.cs src\Database\ItunesDbHash58.cs src\Database\ItunesDbParser.cs src\Database\ItunesDbWriter.cs src\Database\ArtworkDbManager.cs src\Storage\IpodFileManager.cs src\Storage\OnlineArtworkFetcher.cs src\Converter\TranscodePreset.cs src\Converter\VideoConverter.cs src\UI\ThemeManager.cs src\UI\ModernControls.cs

set ICON_FLAGS=
if exist "assets\weepogs.ico" set ICON_FLAGS=/win32icon:assets\weepogs.ico
set RES_FLAGS=
if exist "assets\weepogs.png" set RES_FLAGS=/resource:assets\weepogs.png,weepogs.png

echo Compiling weepogs.exe...
if exist "weepogs.old.exe" del /f /q "weepogs.old.exe" >nul 2>&1
if exist "weepogs.exe" move /y "weepogs.exe" "weepogs.old.exe" >nul 2>&1

"%CSC%" /target:winexe /out:weepogs.exe /optimize+ %ICON_FLAGS% %RES_FLAGS% /lib:"%WPF%" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Data.dll /r:System.Xml.dll /r:System.Web.Extensions.dll %SOURCES%

set ERR=%ERRORLEVEL%
if exist "weepogs.old.exe" del /f /q "weepogs.old.exe" >nul 2>&1

if %ERR% equ 0 (
    echo.
    echo SUCCESS: weepogs.exe built at %~dp0weepogs.exe
) else (
    echo.
    echo [ERROR] Compilation failed with code %ERR%.
    exit /b %ERR%
)

endlocal
