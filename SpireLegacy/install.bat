@echo off
rem SpireLegacy one-click install (in the source folder it builds first). Double-click me.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
echo.
pause
