@echo off
rem SpireLegacy uninstall (your legacy progress file is kept). Double-click me.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Uninstall %*
echo.
pause
