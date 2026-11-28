<#
.SYNOPSIS
    Installs BlueStandby as a background user daemon on Windows.

.DESCRIPTION
    Compiles BlueStandby.cs into a native Win32 executable, copies all
    required components to %LOCALAPPDATA%\BlueStandby, and registers
    autostart under HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
    No administrative privileges required.

.PARAMETER InstallDir
    Target directory for the installation. Defaults to $env:LOCALAPPDATA\BlueStandby.

.PARAMETER Clamshell
    Enable clamshell mode: skips disabling Bluetooth on lid close when external monitors are connected.

.PARAMETER SleepOnly
    Only triggers on true system sleep/suspend, ignoring lid close and open events.

.PARAMETER NoRestore
    Do not restore Bluetooth on wake (only turns it off on sleep).

.PARAMETER WakeDelay
    Milliseconds to wait before restoring Bluetooth after wake (default: 0).

.PARAMETER LogPath
    Custom file path for bluestandby.log.

.PARAMETER NoLog
    Disables writing to bluestandby.log.

.PARAMETER NoStart
    Do not start the background daemon immediately after installation.
#>
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'BlueStandby'),
    [switch]$Clamshell,
    [switch]$SleepOnly,
    [switch]$NoRestore,
    [ValidateRange(0, 600000)]
    [int]$WakeDelay = 0,
    [string]$LogPath = '',
    [switch]$NoLog,
    [switch]$NoStart
)

function Get-NormalizedPath {
    param([string]$Path)
    return [System.IO.Path]::GetFullPath($Path).TrimEnd('\')
}

$ErrorActionPreference = 'Stop'

$ScriptDir    = Split-Path -Parent $MyInvocation.MyCommand.Definition
$SourceFile   = Join-Path $ScriptDir 'BlueStandby.cs'
$RunKeyPath   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$RunValueName = 'BlueStandby'
$LegacyNames  = @('BluetoothLidWatcher', 'BluetoothWatcher')

Write-Host ''
Write-Host '=====================================================' -ForegroundColor Cyan
Write-Host '            BlueStandby Installer' -ForegroundColor Cyan
Write-Host '=====================================================' -ForegroundColor Cyan
Write-Host ''

# 1. Locate C# Compiler (csc.exe)
function Get-CscCompiler {
    $candidates = @(
        (Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'),
        'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
        'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    )

    foreach ($path in $candidates) {
        if (Test-Path $path) {
            return $path
        }
    }

    $cmd = Get-Command 'csc.exe' -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    return $null
}

# 2. Stop running instances if any (including legacy process names)
$running = Get-Process -Name 'BlueStandby', 'BluetoothWatcher' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping running process (PID: $($running.Id -join ', '))..." -ForegroundColor Yellow
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

# Clean up any legacy registry autostart keys
foreach ($leg in $LegacyNames) {
    $legItem = Get-ItemProperty -Path $RunKeyPath -Name $leg -ErrorAction SilentlyContinue
    if ($null -ne $legItem) {
        Remove-ItemProperty -Path $RunKeyPath -Name $leg -ErrorAction SilentlyContinue
        Write-Host "Cleaned up legacy autostart entry '$leg'." -ForegroundColor Gray
    }
}

# 3. Prepare target installation directory
if (-not (Test-Path $InstallDir)) {
    Write-Host "Creating installation directory: $InstallDir" -ForegroundColor Gray
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

$TargetExe = Join-Path $InstallDir 'BlueStandby.exe'

# 4. Compile or copy executable
if (Test-Path $SourceFile) {
    $csc = Get-CscCompiler
    if (-not $csc) {
        $prebuilt = Join-Path $ScriptDir 'BlueStandby.exe'
        if (Test-Path $prebuilt) {
            if ((Get-NormalizedPath $prebuilt) -ne (Get-NormalizedPath $TargetExe)) {
                Write-Host "csc.exe not found. Copying pre-built executable..." -ForegroundColor Yellow
                Copy-Item -Path $prebuilt -Destination $TargetExe -Force
            }
        } else {
            throw "Neither csc.exe nor a pre-built BlueStandby.exe could be found."
        }
    } else {
        Write-Host "Compiling BlueStandby.cs with .NET C# compiler ($csc)..." -ForegroundColor Gray
        & $csc /nologo /target:winexe /optimize+ "/out:$TargetExe" "$SourceFile"
        if ($LASTEXITCODE -ne 0) {
            throw "Compilation failed with exit code $LASTEXITCODE."
        }
    }
} else {
    $prebuilt = Join-Path $ScriptDir 'BlueStandby.exe'
    if (Test-Path $prebuilt) {
        if ((Get-NormalizedPath $prebuilt) -ne (Get-NormalizedPath $TargetExe)) {
            Copy-Item -Path $prebuilt -Destination $TargetExe -Force
        }
    } else {
        throw "Could not locate BlueStandby.cs or BlueStandby.exe to install."
    }
}

Write-Host "Installed executable: $TargetExe" -ForegroundColor Green

# 5. Copy helper scripts for standalone management & uninstallation
$helpers = @('BlueStandby.ps1', 'uninstall.ps1', 'uninstall.cmd')
foreach ($helper in $helpers) {
    $src = Join-Path $ScriptDir $helper
    $dst = Join-Path $InstallDir $helper
    if ((Test-Path $src) -and ((Get-NormalizedPath $src) -ne (Get-NormalizedPath $dst))) {
        Copy-Item -Path $src -Destination $dst -Force
    }
}

# 6. Build command-line arguments for autostart
$argList = @()
if ($Clamshell)  { $argList += '--clamshell' }
if ($SleepOnly)  { $argList += '--sleep-only' }
if ($NoRestore)  { $argList += '--no-restore' }
if ($WakeDelay -gt 0) { $argList += "--wake-delay $WakeDelay" }
if (-not [string]::IsNullOrWhiteSpace($LogPath)) { $argList += "--log-path `"$LogPath`"" }
if ($NoLog)      { $argList += '--no-log' }

$runCmd = "`"$TargetExe`""
if ($argList.Count -gt 0) {
    $runCmd += ' ' + ($argList -join ' ')
}

# 7. Register in HKCU Run (starts silently with user logon, no UAC prompt)
if (-not (Test-Path $RunKeyPath)) {
    New-Item -Path $RunKeyPath -Force | Out-Null
}
Set-ItemProperty -Path $RunKeyPath -Name $RunValueName -Value $runCmd
Write-Host "Autostart registered in HKCU Run: $runCmd" -ForegroundColor Green

# 8. Start background daemon
if (-not $NoStart) {
    Write-Host "Starting BlueStandby background daemon..." -ForegroundColor Gray
    
    $fullCommandLine = "`"$TargetExe`""
    if ($argList.Count -gt 0) {
        $fullCommandLine += ' ' + ($argList -join ' ')
    }

    $wmiResult = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
        CommandLine      = $fullCommandLine
        CurrentDirectory = $InstallDir
    } -ErrorAction SilentlyContinue

    if ($null -eq $wmiResult -or $wmiResult.ReturnValue -ne 0) {
        $procArgs = @{
            FilePath         = $TargetExe
            WorkingDirectory = $InstallDir
        }
        if ($argList.Count -gt 0) {
            $procArgs.ArgumentList = ($argList -join ' ')
        }
        Start-Process @procArgs
    }

    Start-Sleep -Milliseconds 400

    $startedProc = Get-Process -Name 'BlueStandby' -ErrorAction SilentlyContinue
    if ($startedProc) {
        $totalRamMb = [math]::Round((($startedProc | Measure-Object -Property WorkingSet64 -Sum).Sum / 1MB), 2)
        Write-Host "BlueStandby is running! (PID: $($startedProc.Id -join ', '), Memory: $totalRamMb MB)" -ForegroundColor Green
    } else {
        Write-Host "Warning: Process did not stay active. Check logs in $InstallDir." -ForegroundColor Yellow
    }
}

Write-Host ''
Write-Host 'Installation completed successfully!' -ForegroundColor Cyan
Write-Host "  Install Directory : $InstallDir"
Write-Host "  Autostart Entry   : $RunKeyPath\$RunValueName"
if (-not $NoLog) {
    $effectiveLog = if (-not [string]::IsNullOrWhiteSpace($LogPath)) { $LogPath } else { Join-Path $InstallDir 'bluestandby.log' }
    Write-Host "  Log File          : $effectiveLog"
}
Write-Host "  To Uninstall      : Run uninstall.cmd or .\uninstall.ps1"
Write-Host ''
