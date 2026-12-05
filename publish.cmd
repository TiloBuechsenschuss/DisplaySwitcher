@echo off
rem Erzeugt eine feste Kopie der App als einzelne Exe in dist\ (braucht die .NET 10 Desktop Runtime).
setlocal
cd /d "%~dp0"

tasklist /fi "imagename eq DisplaySwitcher.exe" 2>nul | find /i "DisplaySwitcher.exe" >nul
if not errorlevel 1 (
    echo DisplaySwitcher laeuft noch. Bitte zuerst ueber das Tray-Menue beenden.
    pause
    exit /b 1
)

dotnet publish src\DisplaySwitcher -c Release -o dist -p:PublishSingleFile=true -p:SelfContained=false -p:DebugType=none
if errorlevel 1 (
    pause
    exit /b 1
)

echo.
echo Fertig: %~dp0dist\DisplaySwitcher.exe
pause
