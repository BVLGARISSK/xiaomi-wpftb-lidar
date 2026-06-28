@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Xiaomi_WPFTB_visualizer.ps1" -Baud 500000 -MaxRangeMm 4000
if errorlevel 1 pause
