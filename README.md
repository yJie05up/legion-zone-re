**English** | [简体中文](./README.zh-CN.md)

# Legion Lightweight Mode Control

A fast, offline, zero-telemetry Windows desktop Control Center and CLI for Lenovo Legion laptops that reads and switches firmware thermal/performance modes directly via Lenovo's existing WMI interface—**without launching the heavy Legion Zone UI** and without modifying, uninstalling, or terminating `Legion Zone` or `LZService`.

> **Compatibility Notice**: Verified on a Lenovo Legion laptop running Windows x64, .NET Framework 4.x, and Lenovo Legion Zone `2.0.30.11033` firmware WMI (`root\wmi\LENOVO_GAMEZONE_DATA`). Firmware implementations vary across models and BIOS versions—run `LegionMode.exe status` from an elevated terminal first to verify WMI readability on your device.

---

## Visual Showcase

> **Note**: The images below are rendered by the offline preview build ([`tools/LegionModeGuiPreview.exe`](./build-preview.cmd)) to demonstrate UI states without mutating live firmware. See [Verification & Compatibility](#verification--compatibility) for what has been verified live vs. in preview.

| Control Center (Dark) | Control Center (Light) |
| :---: | :---: |
| ![Control Center Dark Preview](./docs/preview-dark.png) | ![Control Center Light Preview](./docs/preview-light.png) |

| Settings Sheet (Dark) | Non-Admin / Error State |
| :---: | :---: |
| ![Settings Sheet Dark Preview](./docs/preview-settings-dark.png) | ![Error State Dark Preview](./docs/preview-error-dark.png) |

**Click-Through Glass OSD Pill (`Fn+Q` / Mode Switch)**

![Glass OSD Pill Preview](./docs/preview-osd.png)

---

## Features

### Apple-Style .NET 4.x WPF Control Center (`LegionModeGui.exe`)

- **Compact Frosted Glass Window (`468 px` wide)**: Built on native .NET 4.x WPF (`WindowChrome`) with Windows 11 Acrylic/Mica DWM backdrop (`DWMSBT_TRANSIENTWINDOW` / `DWMSBT_MAINWINDOW` fallback), rounded window corners (`DWMWCP_ROUND`), and clean opaque fallback on Windows 10.
- **Auto / Dark / Light Themes**: Follows Windows `AppsUseLightTheme` and `UserPreferenceChanged` automatically, or switches manually between Obsidian Dark and Porcelain Light.
- **4 Whitelisted Performance Modes**:
  - **Quiet** (`1`, `Ctrl+Alt+1`) — Low power, low acoustics
  - **Balanced** (`2`, `Ctrl+Alt+2`) — Daily automatic balance
  - **Performance** (`3`, `Ctrl+Alt+3`) — Higher performance envelope
  - **Extreme** (`224`, `Ctrl+Alt+4`) — Full performance (recommended with original AC adapter)
- **On-Demand Mini Telemetry Pill**: Refreshes every 2 seconds **only while the window is visible and not minimized** (zero background polling when hidden to tray). Reads CPU/GPU temperatures and CPU/GPU fan RPM via `LENOVO_OTHER_METHOD.GetFeatureValue` with `LENOVO_GAMEZONE_DATA` fallback, plus OS `GetSystemPowerStatus` for AC/battery percentage. Invalid/unavailable sensors display `--` / `N/A` and are never fabricated.
- **Runtime-Probed Quick Hardware Toggles & Badges**: Dynamically probes supported hardware toggles and hides unsupported ones gracefully:
  - **Conservation Mode** (`conservation`) via `\\.\EnergyDrv` IOCTL (`0x831020F8` read / `0x831020FC` write) with readback verification
  - **Max Fan Cooling** (`fan_cooling`), **Panel Overdrive** (`overdrive`), **Win Key Lock** (`winkey_lock`), and **Touchpad Lock** (`touchpad_lock`) via `LENOVO_GAMEZONE_DATA`
  - **Keyboard Backlight** (`kb_backlight`) via a 3-tier backend: `LENOVO_LIGHTING_DATA` + `LENOVO_LIGHTING_METHOD` invoked via Windows CIM/MI (`Microsoft.Management.Infrastructure.CimSession`, `CimType.UInt8`, strict 1-based guard when `Default_Brightness_Level >= 1`) primary, Spectrum USB HID (`0x048D`, `UsagePage=0xFF89`, `Usage=0x0007`) secondary, and legacy `LENOVO_GAMEZONE_DATA.GetKeyboardLight` fallback
  - Read-only system badges for **G-Sync** (`IsSupportGSync` / `GetGSyncStatus`) and **GPU Mode** (`IsSupportIGPUMode` / `GetIGPUModeStatus`)
- **Zero-Polling Hardware Event Monitor & Glass OSD**: Uses WMI `ManagementEventWatcher` (`LENOVO_GAMEZONE_SMART_FAN_MODE_EVENT`, `LENOVO_GAMEZONE_THERMAL_MODE_EVENT`, `LENOVO_GAMEZONE_POWER_CHARGE_MODE_EVENT`, `LENOVO_AC_PD_EVENT`, and `LENOVO_LIGHTING_EVENT`) with 250 ms debounce to refresh performance state / `Fn+Space` backlight state and show a bottom-center click-through glass OSD pill on mode switches or `Fn+Q`.
- **Tray Popover, Hotkeys & Single-Instance Wakeup**:
  - System tray icon with mode-colored status pip, left-click taskbar-anchored popover (toggleable in Settings), right-click context menu, and optional close-to-tray.
  - Global hotkeys (`Ctrl+Alt+1~4`, toggleable in Settings).
  - `SingleInstanceGuard` (`Local\LegionModeGui_Mutex` + `Local\LegionModeGui_Wakeup`) focuses the existing instance instead of spawning duplicates.
- **Opt-In Settings**:
  - **AC/Battery Auto-Switch Rule** (default **OFF**): Only triggers on actual AC online/offline transitions, never overrides manual choices continuously, and respects the `PowerCharge=2` gate.
  - **No-UAC Desktop Launcher** (explicit manual install/remove only, never created on startup): Registers an on-demand `LegionModeControl` scheduled task (`RL HIGHEST`, no startup trigger) and a Desktop shortcut (`Legion 性能控制.lnk` or `.cmd` fallback) to avoid repeated UAC prompts.

---

## Safety & Firmware Design

This tool was built from static analysis of Lenovo Legion Zone `2.0.30.11033` (`main.38e4a58b4d0.js` → `SetSmartFanMode` and `plugin\PWMI.dll`) and verified against live firmware WMI:

1. **Strict Mode Whitelist (`{1, 2, 3, 224}`)**: Only the four standard thermal modes are ever written. Mode `255` (Custom) involves SQL profiles, custom fan curves, and OC/RGB state in Legion Zone and is **explicitly refused** on both normal switches and snapshot restores.
2. **Readback-Only Success Criteria**: On tested Lenovo firmware, `SetSmartFanMode` succeeds while .NET `InvokeMethod` returns a `null` result object (`result-object=<absent>`). The backend never treats `null` as failure or return values as proof of success; it polls `GetThermalMode` and `GetSmartFanMode` (up to `15 × 180 ms`) and only reports success when **both** readbacks match the target mode.
3. **Power Charge Gate (`PowerChargeMode == 2`)**: Matches Legion Zone's safety check by refusing writes to `3` (Performance) or `224` (Extreme) whenever `GetPowerChargeMode() == 2`, on **both** direct switches and `restore`.
4. **Automatic First-Switch Baseline Snapshot**: Before the first real firmware write, the current state is atomically written (`.tmp` + move) to `%LOCALAPPDATA%\LegionMode\snapshot.txt` (`version=1`). Existing snapshots are never overwritten automatically unless you run `LegionMode.exe backup`.
5. **Strict Non-Invasion**: Does not modify `C:\Program Files (x86)\Lenovo\LegionZone\`, `LZService`, drivers, Windows power plans, fan curves, OC, or RGB lighting. Local diagnostics (`gui-trace.log` bounded at ~128 KB, `gui-error.log` bounded at ~256 KB) and `settings.conf` stay strictly inside `%LOCALAPPDATA%\LegionMode\`.
6. **Honest Error Reporting**: Non-elevated access, readback mismatches, and power-gated rejections never masquerade as success—the UI displays distinct warning/error icons and expands diagnostic raw values (`ThermalMode`, `SmartFanMode`, `PowerCharge`).

---

## CLI Reference (`LegionMode.exe`)

Run from an **elevated (Administrator)** terminal (CLI does not auto-elevate via manifest):

```powershell
.\LegionMode.exe status
.\LegionMode.exe balanced
.\LegionMode.exe extreme --log .\switch.log
.\LegionMode.exe restore
```

| Command | Aliases | Description |
| --- | --- | --- |
| `status` | `get` | Read-only check of `ThermalMode`, `SmartFanMode`, `PowerChargeMode`, and `Effective` mode |
| `quiet` | `silent` | Switch to Quiet mode (`1`) and verify dual-channel readback |
| `balanced` | `balance` | Switch to Balanced mode (`2`) and verify dual-channel readback |
| `performance` | `beast` | Switch to Performance mode (`3`, subject to `powerCharge != 2`) and verify readback |
| `extreme` | — | Switch to Extreme mode (`224`, subject to `powerCharge != 2`) and verify readback |
| `backup` | — | Read current firmware state and overwrite `%LOCALAPPDATA%\LegionMode\snapshot.txt` |
| `restore` | — | Write back the mode saved in `snapshot.txt` (refuses `255` and gated modes) and verify readback |
| `telemetry` | — | Read-only probe of CPU/GPU temps, fan RPMs, battery %, and AC online status |
| `toggles` | — | Read-only probe of supported quick hardware toggles and G-Sync / GPU mode badges |
| `kb-diag` | — | Read-only diagnostic dump of `LENOVO_LIGHTING_DATA`, `LENOVO_LIGHTING_METHOD`, legacy WMI, and `VID_048D` HID interfaces |
| `kb <level>` | — | Set keyboard backlight (`off`/`low`/`high` or `0`/`1`/`2`) with readback verification |
| `--log <path>` | — | Optional flag to mirror CLI stdout lines to a UTF-8 log file |

### CLI Exit Codes

| Exit Code | Meaning |
| :---: | --- |
| `0` | Success (read completed, write verified by dual-channel readback, or already at target) |
| `2` | Invalid or missing CLI arguments (prints usage) |
| `3` | Not running as Administrator, WMI/snapshot error, or unexpected exception |
| `6` | Write invoked, but dual-channel readback did not converge to target (`VERIFY_FAILED`) |
| `7` | Refused due to restricted power state (`powerCharge=2` blocks `performance` / `extreme`) |

---

## Zero-Dependency Build & Preview

No Visual Studio, MSBuild, NuGet, Node.js, or Python is required. The project compiles directly with the Windows x64 .NET Framework 4.x compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, C# 5.0) and built-in WPF/WinForms/WMI framework assemblies:

| Script | Output | Notes |
| --- | --- | --- |
| `build.cmd` | `LegionMode.exe`, `LegionModeGui.exe` | Production x64 build (`/optimize+ /codepage:65001`); GUI embeds [`assets/legion-mode.ico`](./assets/legion-mode.ico) and [`LegionModeGui.manifest`](./LegionModeGui.manifest) (`requireAdministrator`, `PerMonitorV2`) |
| `build-smoke.cmd` | `LegionModeGuiSmoke.exe` | Defines `GUI_SMOKE` for automated live-hardware UI click verification (`--smoke-log <path>`) |
| `build-preview.cmd` | `tools\LegionModeGuiPreview.exe` | Defines `UI_PREVIEW` for offline state/theme rendering (`--preview-state`, `--theme`, `--screenshot`) and icon export (`--export-icon`) |

Run the non-elevated build & visual QA check script:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\verify-ui.ps1
```

---

## Verification & Compatibility

Full evidence and logs are recorded in [`VERIFICATION.md`](./VERIFICATION.md) and [`archive/v1/`](./archive/v1/).

### Verified

- **v1 & v2 Live Hardware (Elevated)**:
  - v1 verified admin WMI readback (`224/224/1`), `SetSmartFanMode` `result-object=<absent>` handling, CLI transitions (`quiet=1`, `balanced=2`, `performance=3`, `restore=224`, plus idempotent no-write checks), and WinForms `GUI_SMOKE` end-to-end (`224 -> 2 -> 3 -> 224`).
  - v2 live testing confirmed GUI mode switching, `Fn+Q` / AC event sync with glass OSD, live `telemetry` sensors, quick toggles (except initial keyboard backlight mismatch), elevated `LegionMode.exe kb-diag`, `Fn+Space` raw progression (`1 -> 2 -> 3`), and direct `Invoke-CimMethod` (`CimSession`) verification (`1->1`, `2->2`, `3->3`, `2->2`).
- **v2 Build, Isolation & Non-Elevated Safety**:
  - `build.cmd`, `build-smoke.cmd`, and `build-preview.cmd` compile with **0 errors and 0 warnings** (`LegionMode.exe` 85,504 B, `LegionModeGui.exe` 207,360 B).
  - Binary string check confirms `UI_PREVIEW`, `RunPreview`, and `ApplyPreviewScenario` are **absent** from formal `LegionModeGui.exe`, while `requireAdministrator` and `PerMonitorV2` manifest entries are embedded.
  - Non-elevated `LegionMode.exe status`, `LegionMode.exe kb-diag`, and `LegionMode.exe kb low` exit cleanly with code **`3`** and an administrator error message without touching firmware.
  - All 11 preview state/theme combinations (`extreme` dark/light, `balanced` dark/light, `settings` dark/light, `error` dark, `mismatch` dark, `busy` dark, `power-gate` dark, `osd` dark) were rendered and visually inspected.

### Pending Final Live-Hardware Confirmation by User

- Live click verification of the updated 3-tier **Keyboard Backlight** toggle (`LENOVO_LIGHTING_METHOD`) and `Fn+Space` (`LENOVO_LIGHTING_EVENT`) sync in the rebuilt `LegionModeGui.exe`.
- Physical battery-only (`PowerChargeMode == 2`) gating behavior on real hardware.

---

## Repository Structure

```text
├── LegionMode.exe              # Production CLI (x64)
├── LegionModeGui.exe           # Production WPF Control Center (x64, requireAdministrator)
├── LegionModeGui.manifest      # UAC requireAdministrator + PerMonitorV2 DPI manifest
├── build.cmd                   # Production build script (CLI + GUI)
├── build-smoke.cmd             # GUI_SMOKE test build script
├── build-preview.cmd           # UI_PREVIEW offline preview build script
├── src/
│   ├── NativeInterop.cs        # DWM Acrylic/Mica, Win32 hotkeys, monitor DPI, EnergyDrv IOCTL
│   ├── LegionCore.cs           # WMI client, mode whitelist, readback verifier, snapshot, logger, single-instance
│   ├── LegionHardware.cs       # WMI event monitor, telemetry reader, quick toggles & badges
│   ├── LegionSettings.cs       # settings.conf persistence & opt-in No-UAC task launcher
│   ├── LegionModeCli.cs        # CLI entry point & exit code contract
│   ├── ThemeEngine.cs          # Dark/Light/Auto palettes, typography & DWM backdrop helper
│   ├── VectorIcons.cs          # 1.6px stroke vector glyphs & semantic status icons
│   ├── AppIconFactory.cs       # Multi-resolution .ico & dynamic tray icon generator
│   ├── MainWindow.cs           # WPF Control Center, mode cards, toggles, diagnostics & settings
│   ├── OsdWindow.cs            # Click-through bottom-center glass OSD pill
│   ├── TrayController.cs       # Tray NotifyIcon, context menu & popover positioning
│   └── Program.cs              # Application bootstrap, single-instance wakeup & preview entry
├── assets/legion-mode.ico      # Multi-resolution (16/24/32/48/256px) app icon
├── tools/verify-ui.ps1         # Non-elevated build, isolation & preview verification script
├── docs/                       # Curated Dark/Light/Settings/Error/OSD preview screenshots
├── archive/v1/                 # v1 single-file source & initial live-hardware verification logs
├── HANDOFF.md                  # Architecture & safety contract notes
└── VERIFICATION.md             # Detailed verification log (v1 live + v2 build/preview QA)
```
