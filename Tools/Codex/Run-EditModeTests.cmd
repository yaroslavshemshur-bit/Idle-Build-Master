@echo off
setlocal
if not "%~1"=="" goto filtered
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Run-EditModeTests.ps1"
set "result=%ERRORLEVEL%"
pause
exit /b %result%

:filtered
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Run-EditModeTests.ps1" -Filter "%~1"
exit /b %ERRORLEVEL%
