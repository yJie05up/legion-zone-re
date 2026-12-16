# Legion 轻量模式控制

一个本地、轻量、开源的替代入口，只做一件事：通过联想固件已有的 WMI 接口读取和切换性能模式。**不需要启动 Legion Zone 的大型界面**，也不修改、卸载或加速原应用。

> 适用环境：本机实测为 Lenovo Legion Zone 2.0.30.11033、Windows x64、.NET Framework 4.x。不同机型的 WMI 实现可能不同，先运行 `LegionMode.exe status` 确认可读。

## 直接使用

双击 [`LegionModeGui.exe`](./LegionModeGui.exe)，在 Windows UAC 中允许管理员权限。窗口约 544×526，提供四张模式卡片、「刷新状态」与「恢复原始模式 · 超能模式」。

![图形界面预览（无管理员权限时正确显示不可用；正式版请以管理员身份运行）](./docs/gui-error-state.png)

- **安静模式**：`1`（即原界面的静音/安静档）
- **均衡模式**：`2`
- **野兽模式**：`3`
- **超能模式**：`224`

点击后程序直接调用固件 WMI 写入，然后轮询回读 `ThermalMode` 与 `SmartFanMode`；两路都等于目标值才以该模式的强调色显示「已生效」。失败、拒绝访问或记录不一致会留在状态栏，不会静默成功。

首次真正切换前自动保存原始快照到 `%LOCALAPPDATA%\LegionMode\snapshot.txt`，已有快照不会被覆盖。「恢复原始模式」实际写入快照保存的模式并读回验证。原 Legion Zone 可以继续保留，本工具不终止任何联想服务。

## 命令行（可选）

在**管理员**终端中运行；CLI 没有自动提权清单。

```powershell
cd F:\vibe-coding\legion-zone-re
.\LegionMode.exe status                  # 只读：热模式 / 智慧风扇模式 / 供电状态 / 生效模式
.\LegionMode.exe quiet                   # 安静 1
.\LegionMode.exe balanced                # 均衡 2
.\LegionMode.exe performance             # 野兽 3
.\LegionMode.exe extreme                 # 超能 224
.\LegionMode.exe restore                 # 实际写回原始快照并验证
.\LegionMode.exe backup                  # 用当前状态更新原始快照（会覆盖）
.\LegionMode.exe balanced --log .\switch.txt  # 可指定日志，默认只在屏幕输出
```

退出码：`0` 已读回验证或已处于目标；`3` 权限/接口或未预期异常；`6` 写入后读回不一致；`7` 供电门控拒绝。程序**不把 WMI 方法返回值当作成功证据**：在这台机器上 `SetSmartFanMode` 已生效时 .NET 返回的结果对象仍可能为 `null`，所以成功只由设备读数决定。

## 链路结论

1. Legion Zone 2.0.30.11033 是 CEF 前端 + `LZService` 等原生组件的大型应用；界面热模式入口在 `main.38e4a58b4d0.js` 的 `thermalModeChange(e)`，最终调用模块 21 的 `SetSmartFanMode(Data)`。
2. REA 对 `plugin\PWMI.dll` 的静态分析定位了 WMI 初始化、`LENOVO_GAMEZONE_DATA` 方法查找以及 `ExecMethod` 调用链；前端/后端枚举与实机读数一致。原 PWMI 通过 COM/WMI 调固件，本工具用同一契约的 .NET `System.Management` 管理员调用，不需要加载庞大 Electron/CEF 界面。
3. 实机管理员只读方法得到：`GetThermalMode=224`、`GetSmartFanMode=224`、`GetPowerChargeMode=1`。普通权限 WMI 被拒绝，所以 GUI 清单要求管理员权限，这是固件接口约束，不是遥测或安装器。
4. 仅实现四种常规界面模式，不支持 `255` 自定义：前端写自定义会联动 SQL 配置、自定义曲线甚至 OC/灯效，超出轻量替代范围。本工具不触碰风扇曲线、充电阈值、灯效、显卡超频或 Windows 电源计划。

## 安全与回滚

- 原快照：`thermal=224, smartFan=224, powerCharge=1`，保存时间 `2026-12-16T10:11:06.5328944+08:00`。
- 首次调用前先快照；`restore` 只恢复原始模式值，不尝试恢复无关设置。
- 高性能模式写入前检查供电读数：原前端在 `powerChargeMode==2` 时拒绝切换到 `>2` 的档位，本工具同样拒绝。仅实测了原装电源在位 `powerCharge=1` 的路径。
- `powerCharge` 数值是联想固件接口的原始读数；请保持原装电源连接使用超能/野兽档。快照是首次备份的基线；若之后主动在原 App 更改模式并希望以新状态为基线，可用管理员 CLI `backup` 更新。
- 回滚不需要删除程序：点击界面恢复按钮，或管理员终端运行 `.\LegionMode.exe restore`。程序没有注册自启动、服务、计划任务或驱动。

## 文件

| 文件 | 用途 |
| --- | --- |
| `LegionModeGui.exe` | 正式 GUI，约 21 KB，winexe x64，管理员清单 |
| `LegionMode.exe` | 正式 CLI，约 13 KB，exe x64 |
| `LegionMode.cs` / `LegionModeGui.cs` / `LegionModeGui.manifest` | 可重建源码和清单 |
| `build.cmd` / `build-smoke.cmd` | 编译正式版 / 仅测试用 GUI 冒烟变体 |
| `VERIFICATION.md` | 实测读回、GUI 点击自检、回滚结果与未覆盖范围 |
| `run-*.txt`, `launch-*.txt`, `gui-smoke-*.txt`, `elev_probe.txt` | 原始验证证据；诊断探针脚本不是使用入口 |

## 已知边界

- 它替代的是**模式切换入口**，不是整个 Legion Zone 生态：灯效、OC、驱动更新、游戏库等未实现。
- 没有修改或精简原 Legion Zone 本体，也未删除它的后台组件。如果原 App 启动卡顿，是因为其 UI/服务仍在运行；本工具让日常切模式不必再打开它。
- 只在当前这一台实机上验证了 AC 在位和四个模式值；未断电池测试门控，未测不同 BIOS、机型、重负载下的风扇/功耗/温控效果。不同机型请先执行只读 `status`。
- GUI 是普通 WinForms 桌面程序，不常驻托盘、不注册热键；每次打开都会按管理员清单触发 UAC。
