@echo off
rem SpireLegacy: build the mod and pack a ZIP for friends onto your Desktop. Double-click me.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Share %*
echo.
pause
