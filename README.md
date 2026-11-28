# BlueStandby

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%20Windows%2011-0078D6.svg)](https://microsoft.com/windows)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.6.1+-blue.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Dependencies-Zero%20(Built--in)-brightgreen.svg)](#requirements)

A lightweight, zero-dependency native Windows background daemon that automatically disables Bluetooth when your laptop lid closes or the system enters sleep/standby, and restores it when the system wakes—**only if Bluetooth was previously on**.

---

> [!WARNING]
> ### ⚠️ AI-Coded & Personal Project Disclaimer
> This project was **AI-coded** (developed with an AI coding assistant) tailored specifically to solve my own personal needs and hardware quirks on Windows. 
> 
> While it is thoroughly tested and running daily on my own machine, it is provided **"as-is"**, without warranty or guarantee of any kind. Different laptop manufacturers, BIOS implementations, and Bluetooth chipsets may handle Modern Standby differently. **Please review the source code ([`BlueStandby.cs`](BlueStandby.cs)) before running it on your system.** You are welcome to use, fork, or adapt it to your own setup!

---

## My Personal Use Case & Why I Built This

If you own a modern Windows laptop (featuring **Modern Standby / Connected Standby / S0ix**), you've likely experienced this infuriating scenario:

1. **The "Backpack Reconnect" Nightmare**: You close your laptop lid, put it into your backpack, and walk away. A few minutes later, your phone or ears disconnect because your Bluetooth earbuds or headphones spontaneously reconnected to your *sleeping* laptop in your bag.
2. **Mysterious Battery Drain**: You pull your laptop out of your bag hours later, only to find it warm and down 20–30% battery because Bluetooth accessories kept polling or waking the radio during standby.
3. **Why Task Scheduler Workarounds Failed**: 
   I initially tried what everyone suggests online: creating a Windows Task Scheduler task that triggers a PowerShell script on sleep events (e.g., Kernel-Power event 506 / 42). **It almost never worked reliably.** Windows Modern Standby suspends user-mode threads within milliseconds. The spawned `powershell.exe` cold-starts too slowly and gets frozen mid-execution before the WinRT radio call can finish.
4. **Desktop Docking / Clamshell Friction**: 
   When working at my desk with an external monitor, I keep the laptop lid closed while using a Bluetooth mouse, keyboard, and headset. Naive scripts that trigger blindly on lid switch would kill my peripherals while I was working.

I wanted a single, set-it-and-forget-it background utility that:
* **Never loses the sleep race**: Holds a native Win32 power execution request so Windows cannot freeze the process before the radio powers down.
* **Has zero cold-start delay**: Keeps the WinRT radio handle pre-warmed in memory.
* **Is respectful of system resources**: No bloated Electron apps, no extra runtimes—just a tiny native process consuming **< 1–3 MB of RAM**.
* **Remembers state**: If I intentionally turned Bluetooth OFF before sleep, do *not* turn it on when waking.
* **Understands Clamshell mode**: Don't kill Bluetooth on lid-close if external displays are connected.

---

## How It Works

* **Instant Win32 Event Trapping**: Creates a hidden window and listens directly to `WM_POWERBROADCAST` messages (`GUID_LIDSWITCH_STATE_CHANGE`, `PBT_APMSUSPEND`, `PBT_APMRESUMEAUTOMATIC`, `PBT_APMRESUMESUSPEND`).
* **Power Execution Lock**: Calls `PowerCreateRequest` / `PowerSetRequest` (`PowerRequestExecutionRequired`) during sleep transitions, forcing Windows to finish powering off the Bluetooth radio before suspending threads.
* **Pre-Warmed WinRT Radio**: Pre-caches `Windows.Devices.Radios.Radio` via reflection at startup, eliminating JIT delays during lid close.
* **Smart State Preservation**: Only restores Bluetooth on wake if it was **ON** prior to sleeping.
* **Clamshell Mode Aware**: Optional detection (`--clamshell`) checks for active external displays so closing the lid while docked won't disconnect your mouse or keyboard.
* **Display-Timeout Safe**: Turning off your laptop screen due to inactivity while the lid is open will **not** trigger sleep or disconnect your accessories.
* **Aggressive Memory Trimming**: Calls native working set trimming after initialization and wake cycles, keeping idle memory footprint under **1–3 MB**.
* **Bounded Logging**: Self-trims `bluestandby.log` in place to stay under 100 KB without creating rotation file clutter.

---

## Quick Start

### 1-Click Install
1. Clone or [download](https://github.com/selimsum/BlueStandby) this repository.
2. Double-click **`install.cmd`** (or run `powershell -ExecutionPolicy Bypass -File .\install.ps1`).

BlueStandby will be compiled in place, copied to `%LOCALAPPDATA%\BlueStandby`, registered in user startup (`HKCU\...\Run`), and started in the background. **No Administrator / UAC prompt required.**

---

## Installation Options

You can pass configuration flags during installation using PowerShell:

```powershell
# Default installation
.\install.ps1

# Clamshell mode: ignore lid-close if external display is connected
.\install.ps1 -Clamshell

# Sleep-only mode: only toggle on true sleep/suspend (ignore lid open/close)
.\install.ps1 -SleepOnly

# Battery saver: turn off on sleep, do NOT re-enable on wake
.\install.ps1 -NoRestore

# Wait 1000ms after wake before turning Bluetooth back on (for finicky adapters)
.\install.ps1 -WakeDelay 1000

# Custom installation directory or log path
.\install.ps1 -InstallDir "C:\Tools\BlueStandby"
.\install.ps1 -NoLog
```

### Uninstallation

To completely remove BlueStandby:
* Double-click **`uninstall.cmd`**
* Or run:
  ```powershell
  .\uninstall.ps1
  ```
This terminates the background daemon, deletes the autostart registry entry, and removes installed files.

---

## Management CLI (`BlueStandby.ps1`)

An interactive management script is included:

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

You can also run `BlueStandby.exe` directly with custom switches:

| Flag | Description |
| :--- | :--- |
| `--clamshell` | Do not turn off Bluetooth on lid close if external monitors are connected (`SM_CMONITORS > 1`). |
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
