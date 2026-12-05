@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Monitor-Interaktiv.ps1"
if errorlevel 1 pause
