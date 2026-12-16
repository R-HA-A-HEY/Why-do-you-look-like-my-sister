@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup\Manage.ps1" -Mode Start
if errorlevel 1 (
  pause
  exit /b 1
)
exit /b 0
