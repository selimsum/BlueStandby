@echo off
setlocal
title BlueStandby Uninstaller
echo =====================================================
echo              BlueStandby Uninstaller
echo =====================================================
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
set EXIT_CODE=%ERRORLEVEL%
echo.
if %EXIT_CODE% EQU 0 (
    echo [OK] Uninstallation finished successfully.
) else (
    echo [ERROR] Uninstallation exited with error code %EXIT_CODE%.
)
echo.
pause
