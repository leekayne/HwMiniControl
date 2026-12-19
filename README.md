# HwMiniControl

轻量级、零驱动的 Windows ACPI-WMI 硬件控制工具（单文件仅约 **38 KB**），用于替代臃肿的华为 / 荣耀电脑管家。

> **已实机验证机型**：2020 款荣耀 MagicBook Pro 锐龙版（R7 4800H + 16 GB）  
> **硬件标识**：`HUAWEI HLYL-WXX9` · 主板 `HLYL-WXX9-PCB (M1030)` · BIOS `1.09 (2022-05-17)`

![主界面截图](docs/screenshot.png)

## 主要功能

- **电池充电阈值控制**：双协议同步写入（`0x03 0x10` 经典 EC + `0x03 0x15` 智能模式），提供 3 个快捷档位（`50% 护电` / `自定义` / `100% 充满`），支持 40%–100% 自定义上下限与睡眠唤醒后自动补写。
- **实时监控（仅窗口展开时刷新）**：显示实时充放电功率（W）、双风扇转速（RPM，`0x02 0x08`）以及 CPU / 电池温度（`0x02 0x02`）；缩小到托盘后彻底停表，**0 轮询、0 WMI 调用、0% CPU**。
- **主板硬件快捷控制（纯 WMI 零驱动）**：
  - 性能模式切换：`平衡模式` / `高能模式`（需插电，`0x04 0x0E / 0x0F`）
  - Fn 键模式切换：`热键优先` / `F1–F12 优先`（`0x04 0x06 / 0x07`）
  - 键盘背光自动熄灭时长：`15 秒` / `30 秒` / `1 分钟` / `5 分钟` / `常亮`（`0x06 0x11 / 0x12`）
- **开机静默自启**：通过 Windows 任务计划程序注册最高权限登录任务（`--tray` 参数），开机无 UAC 弹窗静默缩至托盘。
- **命令行静默调用**：支持 `--get`、`--set <upper>`、`--set <lower> <upper>`。

## 下载与使用

直接前往 [Releases](https://github.com/lilkayne233-sys/HwMiniControl/releases) 下载 `BatteryChargeLimit.exe`（约 38 KB），双击运行并允许管理员权限即可（写入 `root\wmi` 的 `OemWMIMethod` 接口需要提权）。

## 自行编译

只需 Windows 10/11 自带的 .NET Framework 4.x（`csc.exe`），无需安装任何 SDK 或第三方依赖：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后在项目根目录生成 `BatteryChargeLimit.exe`。

## 致谢

参考并致谢以下开源项目：[Castaman/HwCharge](https://github.com/Castaman/HwCharge)、[AceDroidX/HuaweiBatteryControl](https://github.com/AceDroidX/HuaweiBatteryControl)、[gregsuper/H-Super](https://github.com/gregsuper/H-Super)。

---

## English

Lightweight, zero-driver Windows ACPI-WMI utility (~38 KB) to replace Huawei / Honor PC Manager for core hardware controls.

- **Verified Device**: 2020 Honor MagicBook Pro (Ryzen 7 4800H / 16 GB) — `HUAWEI HLYL-WXX9`, motherboard `HLYL-WXX9-PCB (M1030)`, BIOS `1.09 (2022-05-17)`.
- **Features**: Dual-protocol battery charge limit (`0x03 0x10` + `0x03 0x15`) with 3 presets (`50%`, `Custom`, `100%`), sleep-resume re-apply, live wattage / dual-fan RPM / CPU & battery temp telemetry (window-open only; zero background polling in tray), performance mode toggle, Fn-lock toggle, keyboard backlight timeout, silent Task Scheduler autostart (`--tray`), and headless CLI (`--get`, `--set`).
- **Build**: Run `powershell -ExecutionPolicy Bypass -File .\build.ps1` using built-in .NET Framework 4.x `csc.exe`.
