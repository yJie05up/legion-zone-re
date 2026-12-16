# 验证记录 · Legion 轻量模式控制

验证日期：2026-12-16（Asia/Shanghai）。目标设备：本机 Lenovo Legion，管理员会话实际调用 ACPI 固件 WMI 实例 `ACPI\PNP0C14\GMZN_0` 的 `LENOVO_GAMEZONE_DATA`。

## 1. 逆向结论与核心安全边界（v1 实机确认并由 v2 继承）

- 前端 `C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033\localhtml\js\main.38e4a58b4d0.js`：`thermalModeChange(e)` 最终调用 `Object($e.B)(t)`；模块 21 导出 `B → SetSmartFanMode(Data uint32)`，值表 `安静=1，均衡=2，野兽=3，超能=224`，`255` 自定义另带配置/OC 路径，不纳入。
- REA 打开 `plugin\PWMI.dll`，SHA-256 `b0827d8fbfa71a21f848ebd1a37f10aebdf4f0f925c6bf1194fd6b2a66ad3be8`；定位 WMI 连接及 `ExecMethod` 链路，与实机管理员只读一致。
- 原前端在 `PowerChargeMode==2` 时拒绝 `thermal > 2`；`PowerChargeMode==1` 时以 `GetSmartFanMode` 为当前模式。工具仅支持四个白名单模式，不写电源计划、灯效、OC、充电阈值或自定义配置。
- **成功标准不是方法返回 true，而是随后独立读到的 `ThermalMode` 与 `SmartFanMode` 都等于实际写入目标。** 实测该机 `SetSmartFanMode` 已生效时 .NET 的 `InvokeMethod` 返回对象为 `null`；`InvokeSetUInt` 记录 `result-object=<absent>`，不把 `null` 返回误判为失败，也不直接当作成功。

## 2. v1 管理员基线与实机回归证据（历史归档：`archive/v1/`）

### 2.1 管理员只读基线与原快照

`elev_probe.txt`：管理员真实实例 `GetThermalMode=224`、`GetSmartFanMode=224`、`GetPowerChargeMode=1`、`GetSmartFanSetting=1`、`GetIntelligentSubMode=0`。

`backup1` 保存到 `%LOCALAPPDATA%\LegionMode\snapshot.txt`：

```text
version=1
savedAt=2026-12-16T10:11:06.5328944+08:00
thermal=224
smartFan=224
powerCharge=1
```

### 2.2 v1 CLI 实测（真实写入与读回）

| 测试 | 写入动作 | 实际读回 Thermal / SmartFan / Charge | 结果 | 原始证据 |
| --- | --- | --- | --- | --- |
| 首次安静切换 | `SetSmartFanMode(1)` | `1 / 1 / 1` | 固件写入成功；初版暴露空返回判错缺陷后修正 | `run-quiet1.txt`, `run-status-after-quiet1.txt` |
| 安静幂等 | 目标仍为 1，不重复写 | `1 / 1 / 1` | `VERIFIED (no write needed)` exit 0 | `run-quiet3.txt` |
| 均衡 | `SetSmartFanMode(2)`，`result-object=<absent>` | `2 / 2 / 1` | `VERIFIED mode=2` exit 0 | `run-balanced1.txt` |
| 野兽 | `SetSmartFanMode(3)`，`result-object=<absent>` | `3 / 3 / 1` | `VERIFIED mode=3` exit 0 | `run-performance1.txt` |
| 回滚原始超能 | `SetSmartFanMode(224)` | `224 / 224 / 1` | `RESTORING original smartFan=224`，`VERIFIED mode=224` exit 0 | `run-restore1.txt` |

### 2.3 v1 WinForms GUI 自检记录

`gui-smoke-launch-smoke1.txt`：`pid=40052 started=2026-12-16T10:32:52.6533498+08:00 exited=True exitCode=0`。  
`gui-smoke-smoke1.txt` 依次记录：初始 `224/224/1` → 点击均衡后 `2/2/1` → 点击野兽后 `3/3/1` → 点击恢复后 `224/224/1`。  
`run-status-final.txt`：`STATUS thermal=224 (extreme), smartFan=224 (extreme), powerCharge=1, effective=224 (extreme)`，exit 0。

---

## 3. v2（.NET 4.x WPF 控制中心与共享核心）已验证项

以下均在**非管理员会话**下完成实测与代码审查，未触发 UAC 弹窗、未写入固件、未修改系统设置或原 Legion Zone 安装目录：

### 3.1 编译、清单与预览代码隔离

使用本机 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5.0）执行全部三个构建脚本，均 **0 错误、0 警告**：

| 脚本 | 产物 | 说明与验证结果 |
| --- | --- | --- |
| `build.cmd` | `LegionMode.exe`、`LegionModeGui.exe`（186,880 bytes） | x64 `/optimize+ /codepage:65001`，正式 GUI 内嵌 `assets/legion-mode.ico`（27.5 KB）与 `LegionModeGui.manifest`（`requireAdministrator` + `PerMonitorV2`） |
| `build-smoke.cmd` | `LegionModeGuiSmoke.exe` | 复用同一份源码，启用 `/define:GUI_SMOKE`，保留 `--smoke-log <path>` 自动点击均衡/野兽/恢复验证路径 |
| `build-preview.cmd` | `tools/LegionModeGuiPreview.exe` | 启用 `/define:UI_PREVIEW`，仅供无管理员界面状态渲染与图标导出 |

已检查正式 `LegionModeGui.exe` 二进制字符串：确认 `UI_PREVIEW`、`RunPreview`、`ApplyPreviewScenario` 等预览符号**完全不存在**于正式发行产物中。

### 3.2 非管理员 CLI 安全降级

- 非管理员运行 `LegionMode.exe status`：返回退出码 **`3`**，输出明确提示：`ERROR This tool must run elevated (Administrator) to access Lenovo firmware WMI.`，未触及固件。

### 3.3 视觉与交互状态预览 QA（`tools/LegionModeGuiPreview.exe`）

已通过 `tools/LegionModeGuiPreview.exe --preview-state <state> --theme <theme> --screenshot <path>` 渲染全部 11 个状态/主题组合，并逐张人工核查图片像素与布局：

| 状态 / 主题 | 预览产物 | 核查要点 |
| --- | --- | --- |
| `extreme` / `dark` | [`docs/preview-dark.png`](./docs/preview-dark.png) | 黑曜石玻璃质感、2×2 控制中心卡片、超能涡轮图标与 Error 八角形图标区分清晰、字体与留白克制无裁切 |
| `extreme` / `light` | [`docs/preview-light.png`](./docs/preview-light.png) | Porcelain 浅色卡片层级、描边对比度与文字可读性清晰 |
| `settings` / `dark` & `light` | [`docs/preview-settings-dark.png`](./docs/preview-settings-dark.png), `tools/captures/settings-light.png` | 主题分段器、托盘/悬浮窗、OSD、全局快捷键、插拔电源规则、免 UAC 启动器与退出按钮一屏完整无滚动 |
| `error` / `dark` | [`docs/preview-error-dark.png`](./docs/preview-error-dark.png) | 顶部 `● 不可用` 胶囊、红色八角形 `×` 图标、自动展开的 `拒绝访问` 详情抽屉，绝不伪装为成功态 |
| `osd` / `dark` | [`docs/preview-osd.png`](./docs/preview-osd.png) | 底部胶囊玻璃浮窗、无矩形裁切外框伪影、文字对齐清晰 |
| `balanced` / `dark` & `light` | `tools/captures/balanced-dark.png`, `balanced-light.png` | 绿色均衡选中态与双通道读回一致文案 |
| `mismatch` / `dark` | `tools/captures/mismatch-dark.png` | 琥珀色三角警告、`ThermalMode 2 SmartFanMode 3` 自动展开诊断证据 |
| `busy` / `dark` | `tools/captures/busy-dark.png` | 非目标卡片置灰降噪、目标卡片旋转指示器、底部按钮禁用 |
| `power-gate` / `dark` | `tools/captures/power-gate-dark.png` | `电池受限` 徽章与 `PowerCharge=2` 拦截提示自动展开 |

QA 复核期间发现并修复的缺陷：
1. `src/NativeInterop.cs`（`GetWorkAreaFromCursor`）与 `src/TrayController.cs`（`PositionWindowAsPopover`）：补充 `shcore.dll` `GetDpiForMonitor` 与窗口 DPI 查询，修复高 DPI 屏幕（>100%）下 OSD 及托盘悬浮窗按 `1.0` 缩放计算坐标导致偏移的问题。
2. `src/Program.cs` 与 `src/MainWindow.cs`（`RenderPreviewElementToPng`）：预览截图前清除 `OsdWindow.PreviewRoot.Effect` 并统一由 `DrawingContext` 绘制平滑 8 层阴影与圆角裁剪，消除 `preview-osd.png` 四周矩形阴影边框伪影。
3. 提供非管理员自动化验证脚本 [`tools/verify-ui.ps1`](./tools/verify-ui.ps1)（构建三目标、校验 `UI_PREVIEW` 隔离与清单、检测非管理员 CLI 退出码 3、以 `Start-Process -Wait -PassThru` 渲染全部 11 张预览图并同步至 `docs/`）。

---

## 4. 待用户在管理员实机环境下确认的项目（未在非管理员沙盒中宣称已测）

以下 v2 新增能力已完成源码静态核查与编译通过，但因当前自动化流程严格保持非管理员且不改动实机固件状态，**尚未在真实管理员实机上运行时实测**，需用户按需在管理员会话下确认：

1. **v2 正式 GUI 实机模式切换与冒烟**：以管理员运行 `LegionModeGui.exe` 或 `LegionModeGuiSmoke.exe --smoke-log <path>`，确认实机 WMI 读取、`balanced`/`performance`/`restore` 写入后双通道读回、`WindowChrome` + Win11 Acrylic/Mica 真实窗体表现及多 DPI（125%/150%/200%）下的实时布局。
2. **零轮询 WMI 硬件事件与 OSD**：实机按 `Fn+Q` 或插拔电源后，`HardwareEventMonitor`（`LENOVO_GAMEZONE_SMART_FAN_MODE_EVENT` 等 4 个 WMI 事件类）是否正常触发刷新与 `OsdWindow` 浮窗。
3. **实时传感器与快捷开关探测**：`LegionMode.exe telemetry`、`LegionMode.exe toggles` 及 GUI 内 `LENOVO_OTHER_METHOD` / `LENOVO_GAMEZONE_DATA` 温度转速读数、`EnergyDrv` IOCTL 电池养护开关、风扇强冷/屏幕超频/Win键锁/触控板锁/键盘背光及 `G-Sync`/显卡模式徽章在实机上的真实响应。
4. **全局快捷键、托盘悬浮窗与电源自动化**：`Ctrl+Alt+1~4` 全局热键、系统托盘左键任务栏上方弹出/失焦隐藏、`AutoPowerRuleEnabled`（默认关闭）开启后插拔电源切换行为，以及「设置 → 免 UAC 桌面启动器」手动安装/移除 `LegionModeControl` 计划任务。
5. **物理断开交流电源门控**：`PowerChargeMode == 2` 时拒绝写入 `3`/`224` 仍延续逻辑验证（含恢复路径），尚未在物理断电低功耗状态下实测。
