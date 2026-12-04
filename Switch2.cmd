@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Monitor3-Umschalten.ps1" -Ziel HDMI2
timeout /t 3 >nul
