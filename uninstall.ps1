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

if (-not $PSBoundParameters.ContainsKey('InstallDir')) {
    $runEntry = Get-ItemProperty -Path $RunKeyPath -Name 'BlueStandby' -ErrorAction SilentlyContinue
    if ($runEntry -and $runEntry.BlueStandby) {
        $cmdLine = $runEntry.BlueStandby.Trim()
        $exePath = $null
        if ($cmdLine -match '^"([^"]+)"') {
            $exePath = $matches[1]
        } elseif ($cmdLine -match '^(\S+)') {
            $exePath = $matches[1]
        }
        if ($exePath) {
            $detectedDir = Split-Path -Parent $exePath
            if ($detectedDir -and (Test-Path $detectedDir)) {
                $InstallDir = $detectedDir
            }
        }
    }
}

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

# 3. Clean up installation directory (only known BlueStandby files; never wipe unrelated files)
if (Test-Path $InstallDir) {
    $currentScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
    $normScriptDir    = [System.IO.Path]::GetFullPath($currentScriptDir).TrimEnd('\')
    $normInstallDir   = [System.IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
    $isSelfInInstallDir = ($normScriptDir -ieq $normInstallDir)

    $filesToRemove = @('BlueStandby.exe', 'BlueStandby.ps1', 'uninstall.cmd')
    if (-not $KeepLogs) {
        $filesToRemove += 'bluestandby.log'
    }
    if (-not $isSelfInInstallDir) {
        $filesToRemove += 'uninstall.ps1'
    }

    foreach ($file in $filesToRemove) {
        $filePath = Join-Path $normInstallDir $file
        if (Test-Path -LiteralPath $filePath) {
            Remove-Item -LiteralPath $filePath -Force -ErrorAction SilentlyContinue
        }
    }

    if ($isSelfInInstallDir) {
        # Script is running inside the install directory; remove uninstall.ps1 and empty folder after exit
        $escapedDir  = $normInstallDir -replace "'", "''"
        $escapedSelf = (Join-Path $normInstallDir 'uninstall.ps1') -replace "'", "''"
        $cleanupCode = @"
Start-Sleep -Seconds 1
Remove-Item -LiteralPath '$escapedSelf' -Force -ErrorAction SilentlyContinue
if ((Test-Path -LiteralPath '$escapedDir') -and ((Get-ChildItem -LiteralPath '$escapedDir' -Force | Measure-Object).Count -eq 0)) {
    Remove-Item -LiteralPath '$escapedDir' -Force -ErrorAction SilentlyContinue
}
"@
        $encodedCmd = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($cleanupCode))
        Start-Process -WindowStyle Hidden -FilePath 'powershell.exe' -ArgumentList "-NoProfile -EncodedCommand $encodedCmd"
    } else {
        $remaining = @(Get-ChildItem -LiteralPath $normInstallDir -Force -ErrorAction SilentlyContinue)
        if ($remaining.Count -eq 0) {
            Remove-Item -LiteralPath $normInstallDir -Force -ErrorAction SilentlyContinue
        } elseif (-not $Quiet) {
            Write-Host "Note: $normInstallDir contains other files and was left intact." -ForegroundColor Gray
        }
    }

    if (-not $Quiet) {
        Write-Host "Cleaned up BlueStandby files in $normInstallDir." -ForegroundColor Green
    }
}

# Clean up legacy install dir if present (only known files, remove directory only if empty)
$legacyDir = Join-Path $env:LOCALAPPDATA 'BluetoothWatcher'
if (Test-Path -LiteralPath $legacyDir) {
    foreach ($legacyFile in @('BluetoothWatcher.exe', 'BluetoothWatcher.ps1', 'BluetoothWatcher.log', 'uninstall.ps1', 'uninstall.cmd')) {
        $lp = Join-Path $legacyDir $legacyFile
        if (Test-Path -LiteralPath $lp) {
            Remove-Item -LiteralPath $lp -Force -ErrorAction SilentlyContinue
        }
    }
    if ((Get-ChildItem -LiteralPath $legacyDir -Force -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0) {
        Remove-Item -LiteralPath $legacyDir -Force -ErrorAction SilentlyContinue
    }
}

if (-not $Quiet) {
    Write-Host ''
    Write-Host 'BlueStandby has been successfully uninstalled.' -ForegroundColor Cyan
    Write-Host ''
}
