<#
.SYNOPSIS
    Uninstalls BlueStandby from the system.

.DESCRIPTION
    Terminates any active BlueStandby process, removes the autostart
    registry entry from HKCU\Software\Microsoft\Windows\CurrentVersion\Run,
    and removes installed application files.

.PARAMETER InstallDir
    Target directory where BlueStandby was installed. Defaults to $env:LOCALAPPDATA\BlueStandby.

.PARAMETER KeepLogs
    Preserves log files instead of deleting them.

.PARAMETER Quiet
    Suppresses confirmation messages.
#>
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'BlueStandby'),
    [switch]$KeepLogs,
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'

$RunKeyPath    = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$RunValueNames = @('BlueStandby', 'BluetoothLidWatcher', 'BluetoothWatcher')

if (-not $Quiet) {
    Write-Host ''
    Write-Host '=====================================================' -ForegroundColor Cyan
    Write-Host '            BlueStandby Uninstaller' -ForegroundColor Cyan
    Write-Host '=====================================================' -ForegroundColor Cyan
    Write-Host ''
}

# 1. Terminate running process(es)
$running = Get-Process -Name 'BlueStandby', 'BluetoothWatcher' -ErrorAction SilentlyContinue
if ($running) {
    if (-not $Quiet) {
        Write-Host "Stopping running process (PID: $($running.Id -join ', '))..." -ForegroundColor Yellow
    }
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

# 2. Remove autostart registry entries
$removedEntry = $false
foreach ($val in $RunValueNames) {
    $existing = Get-ItemProperty -Path $RunKeyPath -Name $val -ErrorAction SilentlyContinue
    if ($null -ne $existing) {
        Remove-ItemProperty -Path $RunKeyPath -Name $val -ErrorAction SilentlyContinue
        if (-not $Quiet) {
            Write-Host "Removed autostart registry entry '$val' from $RunKeyPath." -ForegroundColor Green
        }
        $removedEntry = $true
    }
}
if (-not $removedEntry -and (-not $Quiet)) {
    Write-Host "No startup entry found in $RunKeyPath." -ForegroundColor Gray
}

# 3. Clean up installation directory
if (Test-Path $InstallDir) {
    $currentScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
    $isSelfInInstallDir = ($currentScriptDir.TrimEnd('\') -eq $InstallDir.TrimEnd('\'))

    $filesToRemove = @('BlueStandby.exe', 'BlueStandby.ps1', 'uninstall.cmd')
    if (-not $KeepLogs) {
        $filesToRemove += 'bluestandby.log'
    }

    foreach ($file in $filesToRemove) {
        $filePath = Join-Path $InstallDir $file
        if (Test-Path $filePath) {
            Remove-Item -Path $filePath -Force -ErrorAction SilentlyContinue
        }
    }

    if ($isSelfInInstallDir) {
        # Script is running inside the directory being removed; schedule final self-cleanup via background cmd
        if (-not $KeepLogs) {
            Start-Process -WindowStyle Hidden -FilePath 'cmd.exe' -ArgumentList "/c timeout /t 1 /nobreak >nul & rd /s /q `"$InstallDir`""
        }
    } else {
        if (-not $KeepLogs) {
            Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    if (-not $Quiet) {
        Write-Host "Cleaned up files in $InstallDir." -ForegroundColor Green
    }
}

# Clean up legacy install dir if present
$legacyDir = Join-Path $env:LOCALAPPDATA 'BluetoothWatcher'
if (Test-Path $legacyDir) {
    Remove-Item -Path $legacyDir -Recurse -Force -ErrorAction SilentlyContinue
}

if (-not $Quiet) {
    Write-Host ''
    Write-Host 'BlueStandby has been successfully uninstalled.' -ForegroundColor Cyan
    Write-Host ''
}
