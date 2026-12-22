@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package.ps1"
if errorlevel 1 (
  echo.
  echo BUILD / TEST / PACKAGE NIJE USPEO.
  pause
  exit /b 1
)
echo.
echo Finalni portable ZIP je u dist folderu.
pause
