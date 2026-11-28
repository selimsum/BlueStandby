# BlueStandby

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%20Windows%2011-0078D6.svg)](https://microsoft.com/windows)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.6.1+-blue.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Dependencies-Zero%20(Built--in)-brightgreen.svg)](#requirements)

A lightweight, zero-dependency native Windows background daemon that automatically disables Bluetooth when your laptop lid closes or the system enters sleep/standby, and restores it when the system wakes—**only if Bluetooth was previously on**.

---

## The Problem

On Windows laptops (especially with **Modern Standby / Connected Standby / S0ix**):
1. **Rogue Peripheral Connections**: When you close your laptop lid and put it in a backpack, Bluetooth headphones, earbuds, and keyboards frequently stay connected or spontaneously reconnect from across the room.
2. **Battery Drain**: Sleep transitions often leave Bluetooth radios actively polling, contributing to unexpected battery drain during sleep.
3. **Why Task Scheduler Fails**: Conventional Task Scheduler scripts spawn `powershell.exe` upon sleep events. Windows Modern Standby freezes user-mode processes in mere milliseconds, causing PowerShell scripts to lose the race and get suspended mid-execution before the radio turns off.

---

## How It Works

* **Instant Event Detection**: Creates a hidden Win32 top-level window and listens directly to `WM_POWERBROADCAST` notifications (`GUID_LIDSWITCH_STATE_CHANGE`, `GUID_CONSOLE_DISPLAY_STATE`, `PBT_APMSUSPEND`, `PBT_APMRESUMEAUTOMATIC`, `PBT_APMRESUMESUSPEND`).
* **Power Execution Lock**: Uses the native Windows Power Request API (`PowerCreateRequest` / `PowerSetRequest` with `PowerRequestExecutionRequired`) during the sleep transition so Windows will not suspend user-mode threads until the Bluetooth radio is fully powered off.
* **Zero Cold-Start Penalty**: Pre-caches the WinRT `Windows.Devices.Radios.Radio` instance and reflection metadata in memory at startup. When the lid closes, the radio is turned off in milliseconds.
* **Smart State Preservation**: Remembers whether Bluetooth was **ON** before sleeping. If Bluetooth was already off, it stays off when you wake the laptop.
* **Clamshell Mode Aware**: Optional detection so closing your laptop lid while docked to an external monitor won't disconnect your Bluetooth mouse, keyboard, or headset.
* **Display-Timeout Safe**: Turning off your laptop screen due to inactivity while the lid is open will **not** trigger sleep or disconnect your accessories.
* **Zero Dependencies & Low Footprint**: Compiles directly with the built-in Windows C# compiler (`csc.exe`). Consumes **< 1–3 MB of RAM** while idling in the background.
* **Bounded Logging**: Keeps `bluestandby.log` under 100 KB by automatically trimming older entries in place without disk clutter.

---

## Quick Start

### 1-Click Install
1. [Download the latest release](https://github.com/selimsum/BlueStandby/releases) or clone this repository.
2. Double-click **`install.cmd`** (or run `powershell -ExecutionPolicy Bypass -File .\install.ps1`).

That's it! BlueStandby is compiled, installed to `%LOCALAPPDATA%\BlueStandby`, registered in your user startup (`HKCU\...\Run`), and started in the background. No Administrator / UAC prompt required.

---

## Installation Options

You can customize the daemon during installation using PowerShell:

```powershell
# Default installation
.\install.ps1

# Clamshell mode: ignore lid close if external monitor is connected
.\install.ps1 -Clamshell

# Sleep-only mode: only toggle on true sleep/suspend (ignore lid close/open)
.\install.ps1 -SleepOnly

# Battery saver: turn off on sleep, do NOT restore on wake
.\install.ps1 -NoRestore

# Add a 1-second delay before turning Bluetooth back on after wake
.\install.ps1 -WakeDelay 1000

# Custom installation directory
.\install.ps1 -InstallDir "C:\Tools\BlueStandby"

# Custom log file path, disable logging, or install without starting immediately
.\install.ps1 -LogPath "C:\Logs\bluestandby.log"
.\install.ps1 -NoLog
.\install.ps1 -NoStart
```

### Uninstallation

To completely remove BlueStandby from your system:
* Double-click **`uninstall.cmd`**
* Or run:
  ```powershell
  .\uninstall.ps1
  ```
This stops the background daemon, removes the autostart entry from your Windows Registry, and deletes the installed files.

---

## Management CLI (`BlueStandby.ps1`)

An interactive management script is included for everyday control (note: the `On` and `Off` commands require Windows PowerShell 5.1 / `powershell.exe`):

```powershell
# Open interactive menu
.\BlueStandby.ps1

# Direct commands:
.\BlueStandby.ps1 Status      # View daemon status, autostart state, and recent logs
.\BlueStandby.ps1 Logs        # View the last 30 log entries
.\BlueStandby.ps1 On          # Turn Bluetooth ON immediately via WinRT
.\BlueStandby.ps1 Off         # Turn Bluetooth OFF immediately via WinRT
.\BlueStandby.ps1 Build       # Recompile BlueStandby.exe locally
```

---

## Command-Line Arguments (`BlueStandby.exe`)

`BlueStandby.exe` can also be run directly with custom parameters:

| Flag | Description |
| :--- | :--- |
| `--clamshell` | Do not turn off Bluetooth on lid close if active external monitors are detected (`QueryDisplayConfig`). |
| `--sleep-only` | Only trigger on system sleep/suspend events; ignore lid switch events completely. |
| `--no-restore` | Turn Bluetooth off on sleep, but do not restore it on wake. |
| `--wake-delay <ms>` | Wait specified milliseconds after wake before turning Bluetooth back on (default: `0`). |
| `--no-log` | Disable writing to `bluestandby.log`. |
| `--log-path <path>` | Specify a custom path for the log file. |
| `--status` | Check if a background instance of BlueStandby is currently running. |
| `--help`, `-h` | Display help and argument reference. |

---

## Building From Source Manually

No Visual Studio installation required! Any Windows 10 or 11 installation already includes the .NET C# compiler:

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /out:BlueStandby.exe BlueStandby.cs
```

---

## Requirements

* **Operating System**: Windows 10 (version 1803+) or Windows 11 (64-bit or 32-bit).
* **Hardware**: Built-in or USB Bluetooth adapter supporting the standard Windows Radio management API (`Windows.Devices.Radios`).
* **Runtime**: .NET Framework 4.6.1+ (included out of the box on Windows 10 & 11).

---

## Log Output Example

`bluestandby.log`:
```text
[2026-11-07 20:41:25.894] [LID_CLOSED] Detected. Current Bluetooth state: ON
[2026-11-07 20:41:26.455] Bluetooth radio state set to OFF (Result: Allowed)
[2026-11-07 20:41:26.456] [LID_CLOSED] Bluetooth turned OFF. (Will be restored on wake)
[2026-11-07 20:42:04.805] [LID_OPENED] Detected. Bluetooth state before sleep: ON
[2026-11-07 20:42:06.114] Bluetooth radio state set to ON (Result: Allowed)
[2026-11-07 20:42:06.114] [LID_OPENED] Bluetooth restored to ON.
```

---

## License

This project is licensed under the [MIT License](LICENSE).
