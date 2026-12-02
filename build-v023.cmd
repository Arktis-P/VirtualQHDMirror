@echo off
setlocal
cd /d "%~dp0"
if /i "%~1"=="release" goto :release
if not "%~1"=="" if /i not "%~1"=="qa" goto :usage
echo [INFO] Building v0.23.0 Debug for local QA. No packaging.
dotnet build "%~dp0VirtualQHDMirror.sln" -c Debug -p:Version=0.23.0 --nologo
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" goto :failed
echo [READY] Run run-v023.cmd to launch the QA build.
exit /b 0

:release
echo [INFO] Building v0.23.0 release package using existing packaging script.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build-release.ps1" -Version "0.23.0"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" goto :failed
echo [READY] Run run-v023.cmd release to launch the package.
exit /b 0

:failed
echo [ERROR] Build failed with exit code %RESULT%.
pause
exit /b %RESULT%

:usage
echo Usage: build-v023.cmd [qa^|release]
exit /b 2
