# BlueStandby Management Script
param(
    [string]$Action
)

$ErrorActionPreference = 'Stop'

$ScriptDir    = Split-Path -Parent $MyInvocation.MyCommand.Definition
$SourcePath   = Join-Path $ScriptDir 'BlueStandby.cs'
$ExePath      = Join-Path $ScriptDir 'BlueStandby.exe'
$DefaultInst  = Join-Path $env:LOCALAPPDATA 'BlueStandby'
$RunKeyPath   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$RunValueName = 'BlueStandby'

function Get-LogFilePath {
    # Check autostart path and --log-path argument first
    $runEntry = Get-ItemProperty -Path $RunKeyPath -Name $RunValueName -ErrorAction SilentlyContinue
    if ($runEntry -and $runEntry.$RunValueName) {
        $cmdLine = $runEntry.$RunValueName.Trim()
        if ($cmdLine -match '--log-path\s+(?:"([^"]+)"|(\S+))') {
            $customLog = if ($matches[1]) { $matches[1] } else { $matches[2] }
            if ($customLog) { return $customLog }
        }

        $exeFromReg = $null
        if ($cmdLine -match '^"([^"]+)"') {
            $exeFromReg = $matches[1]
        } elseif ($cmdLine -match '^(\S+)') {
            $exeFromReg = $matches[1]
        }
        if ($exeFromReg) {
            $candidateDir = Split-Path -Parent $exeFromReg
            if ($candidateDir) {
                $candidateLog = Join-Path $candidateDir 'bluestandby.log'
                if (Test-Path $candidateLog) { return $candidateLog }
            }
        }
    }

    # Check local directory
    $localLog = Join-Path $ScriptDir 'bluestandby.log'
    if (Test-Path $localLog) { return $localLog }

    # Check default install directory
    $appDataLog = Join-Path $DefaultInst 'bluestandby.log'
    if (Test-Path $appDataLog) { return $appDataLog }

    return $localLog
}

function Show-Usage {
    $scriptPath = if ($PSCommandPath) { $PSCommandPath } else { $MyInvocation.MyCommand.Path }
    Write-Host ''
    Write-Host "Usage: `"$scriptPath`" [Action]"
    Write-Host ''
    Write-Host 'Actions:'
    Write-Host ''

    $Actions = Get-Actions
    $MaxLength = ($Actions.Values | ForEach-Object { $_ | Where-Object { $_.Type -eq 'Action' } | ForEach-Object { $_.Action.Length } } | Measure-Object -Maximum).Maximum

    foreach ($Menu in $Actions.Values) {
        foreach ($Item in $Menu) {
            if ($Item.Type -eq 'Action') {
                Write-Host "  $($Item.Action.PadRight($MaxLength)) : $($Item.Description)"
            }
        }
    }

    Write-Host ''
}

function Show-Description {
    Write-Host 'BlueStandby - Native C# Background Service' -ForegroundColor Cyan
    Write-Host 'Automatically disables Bluetooth on lid close / sleep and restores it on wake.'
    Write-Host ''
}

function Get-Actions {
    return [ordered]@{
        'Main' = @(
            @{
                'Type' = 'Action'
                'Action' = 'Install'
                'Name' = 'Install / Update'
                'Description' = 'Install to %LOCALAPPDATA%, register autostart, and start daemon'
            },
            @{
                'Type' = 'Action'
                'Action' = 'Uninstall'
                'Name' = 'Uninstall'
                'Description' = 'Stop BlueStandby daemon and remove startup registration'
            },
            @{
                'Type' = 'Action'
                'Action' = 'Status'
                'Name' = 'Status'
                'Description' = 'Show service status, autostart state, and recent logs'
            },
            @{
                'Type' = 'Action'
                'Action' = 'Logs'
                'Name' = 'View Logs'
                'Description' = 'Display recent entries from the activity log'
            },
            @{
                'Type' = 'Action'
                'Action' = 'Build'
                'Name' = 'Build Local Binary'
                'Description' = 'Compile BlueStandby.exe locally in current directory'
            },
            @{
                'Type' = 'Action'
                'Action' = 'On'
                'Name' = 'Enable Bluetooth'
                'Description' = 'Turn Bluetooth on immediately via WinRT API'
            },
            @{
                'Type' = 'Action'
                'Action' = 'Off'
                'Name' = 'Disable Bluetooth'
                'Description' = 'Turn Bluetooth off immediately via WinRT API'
            }
        )
    }
}

function Stop-WatcherProcess {
    $procs = Get-Process -Name 'BlueStandby', 'BluetoothWatcher' -ErrorAction SilentlyContinue
    if ($procs) {
        $procs | Stop-Process -Force
        Start-Sleep -Milliseconds 300
        Write-Host "Stopped running process (PID: $($procs.Id -join ', '))."
    }
}

function Build-WatcherExe {
    if (-not (Test-Path $SourcePath)) {
        throw "Source file not found: $SourcePath. Run Build from the repository folder containing BlueStandby.cs."
    }

    $cscCandidates = @(
        (Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'),
        'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
        'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    )

    $csc = $null
    foreach ($cand in $cscCandidates) {
        if (Test-Path $cand) { $csc = $cand; break }
    }

    if (-not $csc) {
        throw "Could not find csc.exe to compile BlueStandby.cs."
    }

    Stop-WatcherProcess

    Write-Host "Compiling BlueStandby.cs with $csc..."
    & $csc /nologo /target:winexe /optimize+ "/out:$ExePath" "$SourcePath"
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE."
    }
    Write-Host "Compiled successfully: $ExePath" -ForegroundColor Green
}

function Install-Watcher {
    $installerScript = Join-Path $ScriptDir 'install.ps1'
    if (Test-Path $installerScript) {
        & $installerScript
        return
    }

    if (Test-Path $SourcePath) {
        Build-WatcherExe
    } elseif (Test-Path $ExePath) {
        Stop-WatcherProcess
    } else {
        throw "Neither install.ps1, BlueStandby.cs, nor BlueStandby.exe was found in $ScriptDir."
    }

    if (-not (Test-Path $RunKeyPath)) {
        New-Item -Path $RunKeyPath -Force | Out-Null
    }
    Set-ItemProperty -Path $RunKeyPath -Name $RunValueName -Value "`"$ExePath`""
    Write-Host "Registered startup entry '$RunValueName' in $RunKeyPath."
    Start-Process -FilePath $ExePath -WorkingDirectory $ScriptDir
    Write-Host 'Started BlueStandby background process.'
}

function Uninstall-Watcher {
    $uninstallerScript = Join-Path $ScriptDir 'uninstall.ps1'
    if (Test-Path $uninstallerScript) {
        & $uninstallerScript
    } else {
        Stop-WatcherProcess
        $existing = Get-ItemProperty -Path $RunKeyPath -Name $RunValueName -ErrorAction SilentlyContinue
        if ($null -ne $existing) {
            Remove-ItemProperty -Path $RunKeyPath -Name $RunValueName -ErrorAction SilentlyContinue
            Write-Host "Removed startup entry '$RunValueName' from $RunKeyPath."
        } else {
            Write-Host 'No startup entry found to remove.'
        }
    }
}

function Show-WatcherStatus {
    $proc = Get-Process -Name 'BlueStandby', 'BluetoothWatcher' -ErrorAction SilentlyContinue
    $runEntry = Get-ItemProperty -Path $RunKeyPath -Name $RunValueName -ErrorAction SilentlyContinue
    $activeLogPath = Get-LogFilePath

    Write-Host ''
    if ($proc) {
        Write-Host "Process Status : RUNNING (PID: $($proc.Id -join ', '), RAM: $([math]::Round(($proc | Measure-Object -Property WorkingSet64 -Sum).Sum / 1MB, 2)) MB)" -ForegroundColor Green
    } else {
        Write-Host 'Process Status : STOPPED' -ForegroundColor Yellow
    }

    if ($null -ne $runEntry) {
        Write-Host "Autostart      : ENABLED ($($runEntry.$RunValueName))" -ForegroundColor Green
    } else {
        Write-Host 'Autostart      : DISABLED' -ForegroundColor Yellow
    }

    Write-Host "Log File       : $activeLogPath" -ForegroundColor Gray

    if (Test-Path $activeLogPath) {
        Write-Host ''
        Write-Host 'Recent logs (last 10 lines):' -ForegroundColor Cyan
        Get-Content -Path $activeLogPath -Tail 10 | ForEach-Object { Write-Host "  $_" }
    } else {
        Write-Host 'No log file found yet.' -ForegroundColor Gray
    }
    Write-Host ''
}

function Show-WatcherLogs {
    $activeLogPath = Get-LogFilePath
    Write-Host ''
    Write-Host "Log location: $activeLogPath" -ForegroundColor Cyan
    if (Test-Path $activeLogPath) {
        Write-Host 'Showing last 30 log lines:' -ForegroundColor Cyan
        Write-Host '---------------------------------------------------------' -ForegroundColor Gray
        Get-Content -Path $activeLogPath -Tail 30 | ForEach-Object { Write-Host $_ }
        Write-Host '---------------------------------------------------------' -ForegroundColor Gray
    } else {
        Write-Host 'Log file does not exist yet.' -ForegroundColor Yellow
    }
    Write-Host ''
}

function Invoke-BluetoothSetState {
    param(
        [Parameter(Mandatory = $true)] [ValidateSet('On', 'Off')] [string]$State
    )

    if ($PSVersionTable.PSEdition -ne 'Desktop') {
        throw "The '$State' command relies on built-in WinRT projection and requires Windows PowerShell 5.1 (powershell.exe), not PowerShell $($PSVersionTable.PSVersion)."
    }

    Add-Type -AssemblyName System.Runtime.WindowsRuntime
    [Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime] | Out-Null
    [Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime] | Out-Null
    [Windows.Devices.Radios.RadioState,Windows.System.Devices,ContentType=WindowsRuntime] | Out-Null

    $asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
    })[0]

    function Await($WinRtTask, $ResultType) {
        $asTask = $asTaskGeneric.MakeGenericMethod($ResultType)
        $netTask = $asTask.Invoke($null, @($WinRtTask))
        if (-not $netTask.Wait(3000)) {
            throw 'WinRT Bluetooth operation timed out.'
        }
        $netTask.Result
    }

    $accessStatus = Await ([Windows.Devices.Radios.Radio]::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus])
    if ("$accessStatus" -ne 'Allowed') {
        throw "Bluetooth radio access denied (Status: $accessStatus)."
    }

    $radios = Await ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]])
    $bluetoothRadios = @($radios | Where-Object { $_.Kind -eq 'Bluetooth' })
    if ($bluetoothRadios.Count -eq 0) {
        throw 'Bluetooth radio not found.'
    }

    foreach ($bt in $bluetoothRadios) {
        $setStatus = Await ($bt.SetStateAsync($State)) ([Windows.Devices.Radios.RadioAccessStatus])
        if ("$setStatus" -ne 'Allowed') {
            throw "Failed to set Bluetooth radio '$($bt.Name)' to $State (Status: $setStatus)."
        }
    }
}

function Select-Action {
    $Actions = Get-Actions
    $Menu = 'Main'
    $CurrentIndex = 0

    try {
        :menu while ($true) {
            $MenuActions = @($Actions[$Menu])
            $MenuActions += @{
                'Type' = 'Exit'
                'Action' = 'Exit'
                'Name' = 'Exit'
                'Description' = 'Exit the menu.'
            }

            Clear-Host
            Show-Description
            Write-Host "  Main Menu"
            Write-Host ''

            [Console]::CursorVisible = $false
            $menuTop = [Console]::CursorTop
            Show-Menu -Actions $MenuActions -NavigationBreak $Actions[$Menu].Count -Selected $CurrentIndex

            $Key = $null
            :selection while ($Key -ne 'Enter') {
                $Key = [Console]::ReadKey($true).Key
                switch ($Key) {
                    'UpArrow'   { if ($CurrentIndex -gt 0) { $CurrentIndex-- } }
                    'DownArrow' { if ($CurrentIndex -lt ($MenuActions.Count - 1)) { $CurrentIndex++ } }
                    default     { continue selection }
                }
                Show-Menu -Actions $MenuActions -NavigationBreak $Actions[$Menu].Count -Selected $CurrentIndex -Top $menuTop
            }

            switch ($MenuActions[$CurrentIndex].Type) {
                'Action' {
                    [Console]::CursorVisible = $true
                    Write-Host ''
                    try {
                        Handle-Action -Action $MenuActions[$CurrentIndex].Action
                    } catch {
                        Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
                    }
                    [Console]::CursorVisible = $false
                    Write-Host ''
                    Write-Host -NoNewline 'Press any key to continue ...'
                    [Console]::ReadKey($true) | Out-Null
                }
                'Exit' {
                    [Console]::CursorVisible = $true
                    Write-Host ''
                    break menu
                }
            }
        }
    } finally {
        [Console]::CursorVisible = $true
    }
}

function Show-Menu {
    param(
        [Parameter(Mandatory = $true)] [hashtable[]]$Actions,
        [Parameter(Mandatory = $true)] [int]$NavigationBreak,
        [int]$Selected = 0,
        [int]$Top = -1
    )

    if ($Top -ge 0) {
        try {
            $safeTop = [Math]::Max(0, [Math]::Min($Top, [Console]::BufferHeight - 1))
            [Console]::SetCursorPosition(0, $safeTop)
        } catch { }
    }

    $defaultFg = if ([Enum]::IsDefined([ConsoleColor], [Console]::ForegroundColor)) { [Console]::ForegroundColor } else { [ConsoleColor]::White }
    $defaultBg = if ([Enum]::IsDefined([ConsoleColor], [Console]::BackgroundColor)) { [Console]::BackgroundColor } else { [ConsoleColor]::Black }
    $MaxLength = (($Actions | ForEach-Object { $_.Name.Length }) | Measure-Object -Maximum).Maximum

    for ($i = 0; $i -lt $Actions.Count; $i++) {
        if ($i -eq $Selected) {
            $fgColor = $defaultBg
            $bgColor = $defaultFg
        } else {
            $fgColor = $defaultFg
            $bgColor = $defaultBg
        }

        if ($i -eq $NavigationBreak) {
            Write-Host ''
        }

        Write-Host -NoNewline '  '
        Write-Host -NoNewline -ForegroundColor $fgColor -BackgroundColor $bgColor $Actions[$i].Name
        Write-Host "$(''.PadLeft($MaxLength - $Actions[$i].Name.Length)) : $($Actions[$i].Description)"
    }
}

function Handle-Action {
    param(
        [Parameter(Mandatory = $true)] [string]$Action
    )

    switch ($Action) {
        { $_ -in 'On', 'Off' } {
            Invoke-BluetoothSetState -State $Action
            Write-Host ''
            Write-Host "Bluetooth is now set to: $Action" -ForegroundColor Green
            Write-Host ''
        }
        'Install' {
            Install-Watcher
        }
        'Uninstall' {
            Uninstall-Watcher
        }
        'Status' {
            Show-WatcherStatus
        }
        'Logs' {
            Show-WatcherLogs
        }
        'Build' {
            Build-WatcherExe
        }
        default {
            Show-Usage
            exit 1
        }
    }
}

if ([string]::IsNullOrEmpty($Action)) {
    Select-Action
} else {
    Handle-Action -Action $Action
}
