@echo off
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
  echo.
  echo BUILD NIJE USPEO.
  pause
  exit /b 1
)
echo.
echo Ocular Orifice 1.5.4 build je gotov.
pause
