# 验证记录 · Legion 轻量模式控制

验证日期：2026-12-16（Asia/Shanghai）。目标设备：本机 Lenovo Legion，管理员会话实际调用 ACPI 固件 WMI 实例 `ACPI\PNP0C14\GMZN_0` 的 `LENOVO_GAMEZONE_DATA`。

## 1. 逆向结论与验收口径

- 前端 `C:\Program Files (x86)\Lenovo\LegionZone\2.0.30.11033\localhtml\js\main.38e4a58b4d0.js`：`thermalModeChange(e)` 最终调用 `Object($e.B)(t)`；模块 21 导出 `B → SetSmartFanMode(Data uint32)`，值表 `安静=1，均衡=2，野兽=3，超能=224`，`255` 自定义另带配置/OC 路径，不纳入。
- REA 打开 `plugin\PWMI.dll`，SHA-256 `b0827d8fbfa71a21f848ebd1a37f10aebdf4f0f925c6bf1194fd6b2a66ad3be8`；定位 WMI 连接及 `ExecMethod` 链路，与实机管理员只读一致。
- 原前端在 `PowerChargeMode==2` 时拒绝 `thermal > 2`；`PowerChargeMode==1` 时以 `GetSmartFanMode` 为当前模式。工具仅支持四个白名单模式，不写电源计划、灯效、OC、充电或自定义配置。
- **成功标准不是方法返回 true，而是随后独立读到的 `ThermalMode` 与 `SmartFanMode` 都等于实际写入目标。** 实测该机 `SetSmartFanMode` 已生效时 .NET 的 `InvokeMethod` 返回对象为 `null`；`WriteMode` 记录 `result-object=<absent>`，不再误报失败。

## 2. 管理员只读基线与原快照

`elev_probe.txt`：管理员真实实例 `GetThermalMode=224`、`GetSmartFanMode=224`、`GetPowerChargeMode=1`、`GetSmartFanSetting=1`、`GetIntelligentSubMode=0`。

`backup1` 保存到 `%LOCALAPPDATA%\LegionMode\snapshot.txt`：

```text
version=1
savedAt=2026-12-16T10:11:06.5328944+08:00
thermal=224
smartFan=224
powerCharge=1
```

## 3. CLI 实测（真实写入与读回）

| 测试 | 写入动作 | 实际读回 Thermal / SmartFan / Charge | 结果 | 原始证据 |
| --- | --- | --- | --- | --- |
| 首次安静切换 | `SetSmartFanMode(1)`，旧版把空返回当失败打印 exit5 | `1 / 1 / 1` | 固件写入成功；暴露返回对象为空的验收缺陷，随后修正 | `run-quiet1.txt`, `run-status-after-quiet1.txt` |
| 安静幂等 | 目标仍为1，不重复写 | `1 / 1 / 1` | `VERIFIED (no write needed)` exit0 | `run-quiet3.txt` |
| 均衡 | `SetSmartFanMode(2)`，`result-object=<absent>` | `2 / 2 / 1` | `VERIFIED mode=2` exit0 | `run-balanced1.txt` |
| 野兽 | `SetSmartFanMode(3)`，`result-object=<absent>` | `3 / 3 / 1` | `VERIFIED mode=3` exit0 | `run-performance1.txt` |
| 回滚原始超能 | `SetSmartFanMode(224)` | `224 / 224 / 1` | `RESTORING original smartFan=224`，`VERIFIED mode=224` exit0 | `run-restore1.txt` |

平衡、野兽、超能均由最终修正版实际写入并以两路读回确认；安静数值1的写入由初版真实触发并由随后只读核实，最终版沿用同一写路径且经过另外三档写入验证。

## 4. 正式 GUI 的可执行验证

`build.cmd` 编译正式 `LegionModeGui.exe`（winexe x64，requireAdministrator，PerMonitorV2），无编译错误。GUI 写入不读取 Promise/布尔返回作为成功证据，而是最多 15×180 ms 轮询 `ReadState`，两路都等于目标才显示「已生效 · X（双通道读回一致）」。

为验证真实 WinForms 消息循环与按钮事件而不依赖人工点击，`build-smoke.cmd` 用 `GUI_SMOKE` 条件从**同一份源码**编译诊断用 `LegionModeGuiSmoke.exe`；正式产物不包含自检处理器。自检在真实窗体首次显示后，对实际 `ModeButton` 发 `PerformClick()`，再点击真实恢复按钮，文件记录每个控件状态。

`gui-smoke-launch-smoke1.txt`：

```text
pid=40052 started=2026-12-16T10:32:52.6533498+08:00
exited=True exitCode=0
```

`gui-smoke-smoke1.txt`（按实际窗体状态原样摘录）：

```text
STARTUP status=运行正常 · 超能模式生效中 | current=超能模式 | raw=ThermalMode 224   SmartFanMode 224   PowerCharge 1 | restore=恢复原始模式 · 超能模式 enabled=True
SNAPSHOT_ORIGINAL=224
ACTION click balanced
AFTER_BALANCED status=已生效 · 均衡模式（双通道读回一致） | current=均衡模式 | raw=ThermalMode 2   SmartFanMode 2   PowerCharge 1 | restore=恢复原始模式 · 超能模式 enabled=True
ACTION click performance
AFTER_PERFORMANCE status=已生效 · 野兽模式（双通道读回一致） | current=野兽模式 | raw=ThermalMode 3   SmartFanMode 3   PowerCharge 1 | restore=恢复原始模式 · 超能模式 enabled=True
ACTION click restore
AFTER_RESTORE status=已恢复 · 超能模式（双通道读回一致） | current=超能模式 | raw=ThermalMode 224   SmartFanMode 224   PowerCharge 1 | restore=恢复原始模式 · 超能模式 enabled=True
```

启动轨迹 `%LOCALAPPDATA%\LegionMode\gui-trace.log` 对应该 PID：`Main enter → styles ready → form constructed → form shown → smoke begin → smoke end → message loop exit`。`gui-error.log` 不存在，即无已记录 UI 异常。

另以无管理员清单的预览变体实际启动窗口并读取 UI Automation 控件树：文案、四模式按钮、刷新、恢复均存在，Shown 后只读失败正确显示红色「不可用 / 读取失败 · 拒绝访问」，无崩溃。截图见 [`docs/gui-error-state.png`](./docs/gui-error-state.png)。该图用于核对布局与权限不足的降级状态，**不是**管理员成功状态的截图。

## 5. 最终状态与未覆盖范围

GUI 自检退出后再次独立运行最终 CLI 只读状态（`launch-status-final.txt`: `exited=True exitCode=0`；`run-status-final.txt`）：

```text
BOOT args=status
STATUS thermal=224 (extreme), smartFan=224 (extreme), powerCharge=1, effective=224 (extreme)
```

因此最终设备已回到初始超能模式224，两路一致，原快照仍是224。恢复动作是实际写入并验证的，不只是界面文字。

明确未声称完成：

- 未在断开的电池状态实测 `PowerChargeMode==2` 的拒绝分支；只按前端证据实现，实测全在 `Charge=1`。
- 未逐个执行 UI 的安静按钮或非恢复的超能按钮点击；安静由 CLI 实测写入，超能由 CLI 与 GUI 的实际 restore 写入并读回，四个 ModeButton 共用同一创建和事件绑定路径。
- 未测量各档的风扇 RPM、功耗、温度、帧率或 Windows 电源计划副作用；本工具只写热模式，不承诺游戏性能数值。
- 仅本机 Legion 固件和已安装版本实测；其他型号/BIOS 需先只读 `status`。未修改或精简原 Legion Zone。
