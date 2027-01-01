@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0src\build.ps1" -Release %*
exit /b %errorlevel%
