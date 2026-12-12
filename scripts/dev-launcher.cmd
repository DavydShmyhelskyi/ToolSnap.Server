@chcp 65001 >nul
@echo off
rem Запуск лаунчера ToolSnap подвійним кліком.
rem З параметром -DryRun лише друкує, що було б зроблено.
if /i "%~1"=="-DryRun" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File "%~dp0dev-launcher.ps1" -DryRun
    pause
    exit /b
)
start "" /min powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File "%~dp0dev-launcher.ps1"
