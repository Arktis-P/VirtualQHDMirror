@echo off
setlocal
cd /d "%~dp0"
if /i "%~1"=="release" goto :release
if not "%~1"=="" if /i not "%~1"=="qa" goto :usage
set "VQM_REPO_ROOT=%~dp0"
set "VQM_BUILD_CONFIGURATION=Debug"
set "APP=%~dp0src\VirtualQHDMirror.App\bin\Debug\net8.0-windows\VirtualQHDMirror.exe"
set "SESSION=%~dp0src\VirtualQHDMirror.Session\bin\Debug\net8.0-windows\VirtualQHDMirror.Session.exe"
set "HELPER=%~dp0src\VirtualQHDMirror.ElevatedHelper\bin\Debug\net8.0-windows\VirtualQHDMirror.ElevatedHelper.exe"
goto :launch

:release
set "VQM_REPO_ROOT="
set "VQM_BUILD_CONFIGURATION="
set "APP=%~dp0artifacts\release\v0.23.0\win-x64\VirtualQHDMirror.exe"
set "SESSION=%~dp0artifacts\release\v0.23.0\win-x64\VirtualQHDMirror.Session.exe"
set "HELPER=%~dp0artifacts\release\v0.23.0\win-x64\VirtualQHDMirror.ElevatedHelper.exe"

:launch
if not exist "%APP%" goto :missing
if not exist "%SESSION%" goto :missing
if not exist "%HELPER%" goto :missing
start "" "%APP%"
exit /b 0

:missing
echo [ERROR] Matching v0.23.0 build not found. Run build-v023.cmd with the same mode.
echo [INFO] No automatic build was started.
pause
exit /b 1

:usage
echo Usage: run-v023.cmd [qa^|release]
exit /b 2
