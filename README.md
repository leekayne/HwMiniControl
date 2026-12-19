# HwMiniControl

Lightweight, zero-driver Windows ACPI-WMI utility (~38 KB) to replace Huawei / Honor PC Manager for core hardware controls (verified on **2020 Honor MagicBook Pro R7 4800H / HLYL-WXX9**).

## Features

- **Battery Charge Limit**: Dual-protocol sync (`0x03 0x10` classic EC + `0x03 0x15` smart mode) with 3 quick presets (`50%`, `Custom`, `100%`), custom start/stop range (40%–100%), and automatic re-apply after sleep/resume.
- **Live Telemetry (window open only)**: Real-time charge/discharge wattage, dual-fan RPM (`0x02 0x08`), and CPU/battery temperatures (`0x02 0x02`). Polling stops completely when minimized to the tray (0 WMI calls, 0% CPU).
- **Hardware Controls (pure WMI)**: Performance mode (`Balanced` / `Turbo`, AC required), Fn-lock toggle (`Hotkeys` / `F1–F12`), and keyboard backlight auto-off timeout.
- **Silent Autostart**: Optional elevated logon task via Windows Task Scheduler (`--tray`, no UAC prompt).
- **Headless CLI**: Supports `--get`, `--set <upper>`, and `--set <lower> <upper>`.

## Build

Requires Windows 10/11 built-in .NET Framework 4.x (`csc.exe`). No SDK or external dependencies needed.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs `BatteryChargeLimit.exe` in the project root. Run as Administrator (enforced via manifest).

## Acknowledgments

Inspired by [Castaman/HwCharge](https://github.com/Castaman/HwCharge), [AceDroidX/HuaweiBatteryControl](https://github.com/AceDroidX/HuaweiBatteryControl), and [gregsuper/H-Super](https://github.com/gregsuper/H-Super).
