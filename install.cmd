@echo off
setlocal
title BlueStandby Installer
echo =====================================================
echo              BlueStandby Installer
echo =====================================================
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
set EXIT_CODE=%ERRORLEVEL%
echo.
if %EXIT_CODE% EQU 0 (
    echo [OK] Installation finished successfully.
) else (
    echo [ERROR] Installation exited with error code %EXIT_CODE%.
)
echo.
pause
