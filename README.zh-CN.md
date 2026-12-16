[English](./README.md) | **简体中文**

# Legion 轻量模式控制

一个本地、轻量、零遥测的 Lenovo Legion 性能控制中心与命令行工具。直接通过联想固件已有的 WMI 接口读取和切换性能模式——**不需要启动体积庞大的 Legion Zone 界面**，也不修改、卸载、注入或终止原 `Legion Zone` 与 `LZService` 后台组件。

> **适用环境**：本机基线为 Lenovo Legion、Windows x64、.NET Framework 4.x 与 Legion Zone `2.0.30.11033` 固件 WMI（`root\wmi\LENOVO_GAMEZONE_DATA`）。不同机型与 BIOS 的 WMI 实现可能存在差异，建议先在管理员终端运行 `LegionMode.exe status` 确认本机可读。

---

## 界面预览

> **说明**：以下截图由离线预览构建（[`tools/LegionModeGuiPreview.exe`](./build-preview.cmd)）在不修改实机固件的前提下渲染生成。实机已验证项与预览项的完整边界见[验证状态与兼容性](#验证状态与兼容性)。

| 控制中心（深色模式） | 控制中心（浅色模式） |
| :---: | :---: |
| ![控制中心深色预览](./docs/preview-dark.png) | ![控制中心浅色预览](./docs/preview-light.png) |

| 设置面板（深色模式） | 非管理员 / 异常诊断态 |
| :---: | :---: |
| ![设置面板深色预览](./docs/preview-settings-dark.png) | ![错误态深色预览](./docs/preview-error-dark.png) |

**点击穿透玻璃 OSD 提示浮窗（`Fn+Q` / 模式切换）**

![玻璃 OSD 浮窗预览](./docs/preview-osd.png)

---

## 功能特性

### 原生 .NET 4.x WPF 控制中心（`LegionModeGui.exe`）

- **紧凑磨砂玻璃窗体（468 px 宽）**：基于原生 .NET 4.x WPF（`WindowChrome`），Windows 11 下启用 Acrylic / Mica 系统背景材质（`DWMSBT_TRANSIENTWINDOW` 优先，回退 `DWMSBT_MAINWINDOW`）与圆角窗体（`DWMWCP_ROUND`），Windows 10 下自动优雅降级为不透明质感。
- **深浅主题引擎**：支持「跟随系统 / 深色 / 浅色」，实时监听 Windows `AppsUseLightTheme` 与 `UserPreferenceChanged`。
- **四档白名单性能模式**：
  - **安静模式**（`1`，`Ctrl+Alt+1`）— 低功耗 · 低噪声
  - **均衡模式**（`2`，`Ctrl+Alt+2`）— 日常使用 · 自动平衡
  - **野兽模式**（`3`，`Ctrl+Alt+3`）— 更高性能释放
  - **超能模式**（`224`，`Ctrl+Alt+4`）— 满血性能 · 建议连接原装电源
- **按需轻量遥测胶囊**：**仅在窗口可见且未最小化时**每 2 秒刷新一次（隐藏到托盘后零轮询）。通过 `LENOVO_OTHER_METHOD.GetFeatureValue`（回退 `LENOVO_GAMEZONE_DATA`）读取 CPU/GPU 温度与风扇转速，结合系统 `GetSystemPowerStatus` 读取电量与交流电源状态；无效或不可用传感器显示 `--` / `N/A`，绝不伪造数值。
- **动态探测硬件快捷开关与系统徽章**：运行时自动探测本机支持的开关，不支持项自动隐藏：
  - **电池养护**（`conservation`）：通过 `\\.\EnergyDrv` IOCTL（`0x831020F8` 读取 / `0x831020FC` 写入）切换并读回校验
  - **风扇强冷**（`fan_cooling`）、**屏幕超频**（`overdrive`）、**Win 键锁**（`winkey_lock`）与**触控板锁**（`touchpad_lock`）
  - **键盘背光**（`kb_backlight`）三级探测后端：优先通过 Windows 内置 CIM/MI 接口（`Microsoft.Management.Infrastructure.CimSession`，`CimType.UInt8`，当 `Default_Brightness_Level >= 1` 时严格锁定 1 起始范围避免误写 `0`）调用 `LENOVO_LIGHTING_DATA` + `LENOVO_LIGHTING_METHOD`，Spectrum USB HID（`0x048D`, `0xFF89:0x0007`）次之，旧版 `LENOVO_GAMEZONE_DATA.GetKeyboardLight` 兜底
  - 只读状态徽章：**G-Sync**（`IsSupportGSync` / `GetGSyncStatus`）与 **显卡模式**（`IsSupportIGPUMode` / `GetIGPUModeStatus`）
- **零轮询 WMI 硬件事件与玻璃 OSD**：通过 `ManagementEventWatcher` 订阅 `LENOVO_GAMEZONE_SMART_FAN_MODE_EVENT`、`LENOVO_GAMEZONE_THERMAL_MODE_EVENT`、`LENOVO_GAMEZONE_POWER_CHARGE_MODE_EVENT`、`LENOVO_AC_PD_EVENT` 与 `LENOVO_LIGHTING_EVENT`（250 ms 防抖），支持 `Fn+Space` 背光状态同步，并在按下 `Fn+Q` 或切换性能模式时于屏幕底部弹出点击穿透玻璃 OSD 浮窗。
- **托盘悬浮窗、全局热键与单实例唤醒**：
  - 系统托盘图标带模式语义色点；支持左键在任务栏上方弹出悬浮窗（可在设置中切换为常规窗口）、右键快捷菜单及关闭最小化到托盘。
  - 全局快捷键 `Ctrl+Alt+1~4`（可在设置中关闭）。
  - `SingleInstanceGuard`（`Local\LegionModeGui_Mutex` + `Local\LegionModeGui_Wakeup`）确保重复打开时唤醒已有窗口而非多开实例。
- **严格显式授权的可选设置**：
  - **插拔电源自动切换模式**（默认**关闭**）：仅在交流电源接入/断开状态变化时触发，不持续覆盖用户手动切换的档位，并同样遵守 `PowerCharge=2` 安全门控。
  - **免 UAC 桌面启动器**（仅在用户手动点击「创建桌面启动器」时安装，绝不自动安装或加入开机自启）：创建按需触发的 `LegionModeControl` 最高权限计划任务与桌面快捷方式（`Legion 性能控制.lnk` / `.cmd` 回退）。

---

## 安全契约与固件逆向边界

本项目基于对 Lenovo Legion Zone `2.0.30.11033`（`main.38e4a58b4d0.js` → `SetSmartFanMode` 及 `plugin\PWMI.dll`）的逆向分析与实机管理员验证构建：

1. **严格模式白名单 `{1, 2, 3, 224}`**：仅写入四个标准预设档位。`255`（自定义模式）涉及 Legion Zone 内部 SQL 配置、自定义风扇曲线与 OC/灯效联动，本工具**明确拒绝写入**（包括直接切换与快照恢复）。
2. **只认双通道读回的成功标准**：在实测联想固件上，`SetSmartFanMode` 实际生效时 .NET `InvokeMethod` 返回的结果对象可能为 `null`（`result-object=<absent>`）。后端绝不把 `null` 误判为失败，也不将返回值当作成功证据；写入后轮询 `GetThermalMode` 与 `GetSmartFanMode`（最多 `15 × 180 ms`），**仅当两路读数都等于目标值时**才认定生效。
3. **供电门控（`PowerChargeMode == 2`）**：与原厂前端逻辑一致，当检测到 `GetPowerChargeMode() == 2` 时，**正常切换与 `restore` 恢复均拒绝写入** `3`（野兽）或 `224`（超能）。
4. **首次切换前自动快照**：首次实际写入固件前，自动通过临时文件原子替换写入基线快照 `%LOCALAPPDATA%\LegionMode\snapshot.txt`（`version=1`）。已有快照不会被自动覆盖，除非显式执行 `LegionMode.exe backup`。
5. **零侵入与本地诊断边界**：绝不修改 `C:\Program Files (x86)\Lenovo\LegionZone\`、`LZService`、系统驱动、Windows 电源计划、风扇曲线或超频/灯效设置。本地日志（`gui-trace.log` 上限 ~128 KB、`gui-error.log` 上限 ~256 KB）与 `settings.conf` 仅保存在 `%LOCALAPPDATA%\LegionMode\`。
6. **如实呈现异常态**：普通权限拒绝访问、双通道读回不一致或供电受限都不会被美化成成功态；界面使用明确区分于超能红的语义图标并自动展开 `ThermalMode` / `SmartFanMode` / `PowerCharge` 原始证据。

---

## 命令行参考（`LegionMode.exe`）

请在**管理员终端**中运行（CLI 本身不包含自动提权清单）：

```powershell
.\LegionMode.exe status
.\LegionMode.exe balanced
.\LegionMode.exe extreme --log .\switch.log
.\LegionMode.exe restore
```

| 子命令 | 别名 | 说明 |
| --- | --- | --- |
| `status` | `get` | 只读查询 `ThermalMode`、`SmartFanMode`、`PowerChargeMode` 与当前生效模式 |
| `quiet` | `silent` | 切换到安静模式（`1`）并执行双通道读回验证 |
| `balanced` | `balance` | 切换到均衡模式（`2`）并执行双通道读回验证 |
| `performance` | `beast` | 切换到野兽模式（`3`，受 `powerCharge != 2` 门控约束）并读回验证 |
| `extreme` | — | 切换到超能模式（`224`，受 `powerCharge != 2` 门控约束）并读回验证 |
| `backup` | — | 读取当前固件状态并覆盖写入 `%LOCALAPPDATA%\LegionMode\snapshot.txt` |
| `restore` | — | 写回 `snapshot.txt` 中记录的原始模式（拒绝 `255` 及供电受限档位）并读回验证 |
| `telemetry` | — | 只读探测 CPU/GPU 温度、风扇转速、电池电量与交流电源状态 |
| `toggles` | — | 只读探测支持的硬件快捷开关及 G-Sync / 显卡模式徽章 |
| `kb-diag` | — | 只读输出 `LENOVO_LIGHTING_DATA`、`LENOVO_LIGHTING_METHOD`、旧版 WMI 与 `VID_048D` HID 键盘背光诊断信息 |
| `kb <level>` | — | 切换键盘背光档位（`off`/`low`/`high` 或 `0`/`1`/`2`）并执行读回校验 |
| `--log <path>` | — | 可选参数，将控制台输出同步写入指定 UTF-8 日志文件 |

### CLI 退出码

| 退出码 | 含义 |
| :---: | --- |
| `0` | 成功（只读完成、写入后双通道读回一致，或当前已处于目标模式） |
| `2` | 命令行参数无效或缺失（输出用法说明） |
| `3` | 未以管理员身份运行、WMI/快照错误或未预期异常 |
| `6` | 已调用写入，但轮询读回未收敛到目标值（`VERIFY_FAILED`） |
| `7` | 供电状态受限（`powerCharge=2` 时拒绝切换 `performance` / `extreme`） |

---

## 零依赖编译与预览验证

无需安装 Visual Studio、MSBuild、NuGet、Node.js 或 Python。直接使用 Windows x64 系统自带的 .NET Framework 4.x 编译器（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，C# 5.0）与系统内置 WPF/WinForms/WMI 程序集即可编译：

| 脚本 | 构建产物 | 说明 |
| --- | --- | --- |
| `build.cmd` | `LegionMode.exe`、`LegionModeGui.exe` | 正式 x64 编译（`/optimize+ /codepage:65001`）；GUI 嵌入 [`assets/legion-mode.ico`](./assets/legion-mode.ico) 与 [`LegionModeGui.manifest`](./LegionModeGui.manifest)（`requireAdministrator`、`PerMonitorV2`） |
| `build-smoke.cmd` | `LegionModeGuiSmoke.exe` | 启用 `/define:GUI_SMOKE`，用于真机冒烟点击验证（`--smoke-log <path>`） |
| `build-preview.cmd` | `tools\LegionModeGuiPreview.exe` | 启用 `/define:UI_PREVIEW`，用于无管理员离线状态/主题截图（`--preview-state`、`--theme`、`--screenshot`）与图标导出（`--export-icon`） |

运行非管理员自动化构建与视觉 QA 校验脚本：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\verify-ui.ps1
```

---

## 验证状态与兼容性

完整验证记录与原始证据见 [`VERIFICATION.md`](./VERIFICATION.md) 与 [`archive/v1/`](./archive/v1/)。

### 已验证项

- **v1 与 v2 管理员实机验证**：
  - v1 已实测管理员 WMI 只读（`224/224/1`）、`SetSmartFanMode` 空返回对象处理、CLI 切换（`quiet=1`、`balanced=2`、`performance=3`、`restore=224` 及幂等免写入）与 WinForms `GUI_SMOKE` 全流程（`224 -> 2 -> 3 -> 224`）。
  - v2 实机已验证模式切换、`Fn+Q`/电源事件实时同步与 OSD 浮窗、遥测读数与快捷开关（除初版键盘背光外），并通过管理员 `LegionMode.exe kb-diag`、`Fn+Space` 档位实测（`1 -> 2 -> 3`）及 `Invoke-CimMethod`（`CimSession`）实证写 `1/2/3/2` 读回 100% 一致。
- **v2 构建、代码隔离与非管理员安全核验**：
  - `build.cmd`、`build-smoke.cmd`、`build-preview.cmd` 全部 **0 错误、0 警告** 编译通过（`LegionMode.exe` 85,504 B，`LegionModeGui.exe` 207,360 B）。
  - 二进制字符串核验确认正式 `LegionModeGui.exe` **完全不包含** `UI_PREVIEW`、`RunPreview`、`ApplyPreviewScenario` 等预览符号，且内嵌 `requireAdministrator` 与 `PerMonitorV2` 清单。
  - 非管理员运行 `LegionMode.exe status`、`LegionMode.exe kb-diag` 与 `LegionMode.exe kb low` 稳定返回退出码 **`3`** 并输出明确管理员提示，未触及固件。
  - 全部 11 个预览状态/主题组合（`extreme` 深/浅、`balanced` 深/浅、`settings` 深/浅、`error` 深、`mismatch` 深、`busy` 深、`power-gate` 深、`osd` 深）均已渲染并逐张检查像素与布局。

### 待用户在实机环境下最终确认的项目

- 使用新编译的 `LegionModeGui.exe` 实机点击验证「键盘背光」（`LENOVO_LIGHTING_METHOD`）切换与 `Fn+Space`（`LENOVO_LIGHTING_EVENT`）事件同步。
- 物理断开交流电源（`PowerChargeMode == 2`）时的实机门控拦截表现。

---

## 目录结构

```text
├── LegionMode.exe              # 正式 CLI（x64）
├── LegionModeGui.exe           # 正式 WPF 控制中心（x64，requireAdministrator）
├── LegionModeGui.manifest      # UAC 管理员权限与 PerMonitorV2 DPI 清单
├── build.cmd                   # 正式构建脚本（CLI + GUI）
├── build-smoke.cmd             # GUI_SMOKE 冒烟测试构建脚本
├── build-preview.cmd           # UI_PREVIEW 离线预览构建脚本
├── src/
│   ├── NativeInterop.cs        # DWM Acrylic/Mica、Win32 热键、显示器 DPI、EnergyDrv IOCTL
│   ├── LegionCore.cs           # WMI 客户端、模式白名单、双通道读回校验、快照、日志与单实例守卫
│   ├── LegionHardware.cs       # WMI 事件监听、传感器遥测、快捷开关与系统徽章探测
│   ├── LegionSettings.cs       # settings.conf 持久化与手动免 UAC 计划任务助手
│   ├── LegionModeCli.cs        # CLI 入口与退出码契约
│   ├── ThemeEngine.cs          # 深色/浅色/跟随系统调色板、字体栈与 DWM 材质应用
│   ├── VectorIcons.cs          # 1.6px 矢量图标与形状区分语义状态图标
│   ├── AppIconFactory.cs       # 多分辨率 .ico 与动态托盘图标生成器
│   ├── MainWindow.cs           # WPF 控制中心主窗体、模式卡片、快捷开关、诊断抽屉与设置页
│   ├── OsdWindow.cs            # 底部点击穿透玻璃 OSD 浮窗
│   ├── TrayController.cs       # 系统托盘图标、右键菜单与悬浮窗定位
│   └── Program.cs              # 程序入口、单实例唤醒与预览模式入口
├── assets/legion-mode.ico      # 多分辨率（16/24/32/48/256px）应用图标
├── tools/verify-ui.ps1         # 非管理员自动化编译、隔离校验与 11 态预览截图脚本
├── docs/                       # 精选深色/浅色/设置/错误态/OSD 预览截图
├── archive/v1/                 # v1 单文件源码与初版管理员实机验证证据
├── HANDOFF.md                  # 架构与安全边界交接文档
└── VERIFICATION.md             # 详细验证报告（v1 实机 + v2 编译与视觉 QA）
```
