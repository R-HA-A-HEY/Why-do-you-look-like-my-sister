@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup\Manage.ps1" -Mode Models
if errorlevel 1 (
  pause
  exit /b 1
)
pause
