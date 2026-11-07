@echo off
setlocal
title BlueStandby Uninstaller
echo =====================================================
echo              BlueStandby Uninstaller
echo =====================================================
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
echo.
pause
