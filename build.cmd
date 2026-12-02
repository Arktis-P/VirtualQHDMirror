@echo off
setlocal
cd /d "%~dp0"
set "MODE=%~1"
if not defined MODE set "MODE=qa"
if /i not "%MODE%"=="qa" if /i not "%MODE%"=="release" (echo Usage: build.cmd [qa^|release]& exit /b 2)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\vqm-launch.ps1" -Action build -Mode "%MODE%"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" pause
exit /b %RESULT%
