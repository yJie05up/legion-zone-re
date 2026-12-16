# 开工须知｜Legion 轻量模式控制 · 外观打磨交接

> 给接手 AI：你拿到的不是 UI 原型，而是一套已经在本机实测通过、能真实切换联想固件性能模式的桌面工具。**你的任务是让它更好看、更好用，同时保住已验证的行为与安全边界。** 先读完本文和 `VERIFICATION.md`，再动界面。

## 1. 项目在哪、现在是什么状态

- 项目根目录：`F:\vibe-coding\legion-zone-re`。这是本机的工作副本，没有 `.git`；改之前先备份或留 diff。
- 宿主机：当前这台 Lenovo Legion，Windows x64，.NET Framework 4.x（C# 编译器 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。项目完全在本机运行，无包管理器、前端构建链、网络服务或遥测。
- 交付形态：一个约 21 KB 的原生 WinForms GUI + 一个约 13 KB 的命令行工具。不是 Electron/WebView，不要为了外观把它换成长驻重型框架。
- 当前进度：功能、读回、回滚均已实测完成；**外观尚未做专门的视觉打磨**。现有界面是深海军蓝 + 四张圆角模式卡片的功能可用版本。

| 路径（相对项目根） | 说明 |
| --- | --- |
| `LegionModeGui.exe` | 正式 GUI，21,504 bytes，winexe x64，内嵌 requireAdministrator 清单。日常入口。 |
| `LegionMode.exe` | 正式 CLI，12,800 bytes，exe x64。用于只读状态、自动化与最终核验。 |
| `LegionModeGui.cs` | **外观工作的主战场**，单文件 WinForms 源码，约 21 KB。 |
| `LegionMode.cs` | CLI 源码。只做外观时不需要改；它包含同类 WMI 后端逻辑。 |
| `LegionModeGui.manifest` | 管理员权限、PerMonitorV2、Windows 10 兼容清单。除非理解后果，不改。 |
| `build.cmd` / `build-smoke.cmd` | 正式构建 / 编译带条件自检的测试变体。 |
| `README.md` / `VERIFICATION.md` | 用户说明 / 实测证据与边界；本文档侧重如何安全接手改外观。 |
| `docs/gui-error-state.png` | 现有的真实预览截图。**这是无管理员权限时的错误态**，不是成功态；用于看布局、文字基线和卡片质感。 |
| `run-*.txt`, `launch-*.txt`, `gui-smoke-*.txt`, `elev_probe.txt` | 原始实测证据，留作回归对照，不要当样式文件修改。 |

其余大量 `probe_*`、`wmi_*`、`read_once*`、`start-gui*.ps1` 等是探索期探针或测试启动器，**不是产品入口**。不需要清理或运行它们来打磨外观。

出品时的二进制指纹（重新编译后会变化，仅供识别原始产物）：`LegionModeGui.exe` SHA-256 `d0cdcc33d244dadf2432999685607ede440976c072e169efd6471adde336fdac`；`LegionMode.exe` SHA-256 `2f3cef87ccfaab56676cbd09940c3da1447079e0cff76856e33583593cc4a108`。

## 2. 用户的问题与产品承诺

用户觉得联想自带 Legion Zone 每次打开都慢、卡、耗资源。用户确认要的是：**保留原后台，做一个独立轻量入口，只快速切性能模式**；不是给原 App 加速，也不是重写整个 Legion Zone。

这个工具只直接调用固件 WMI 的热模式，提供四个动作：安静、均衡、野兽、超能，以及刷新、恢复原始模式。灯效、风扇曲线、超频（OC）、充电阈值、驱动更新、游戏库等全部不在范围内。

外观打磨的方向应是「小而精、打开即懂、可靠、有性能控制器的精致感」。不要把页面扩成游戏加速器仪表盘，也不要为了炫技加入常驻后台、传感器轮询或高占用动画。

## 3. 已跑通的链路与实测状态

1. 原 Legion Zone 2.0.30.11033 是 CEF/localhtml 前端 + 多个原后台组件。界面 `thermalModeChange(e)` 最终调用模块 21 的 `SetSmartFanMode(Data)`。
2. REA 对 `plugin\PWMI.dll` 的静态分析与实机结果相符：原链路经 WMI `root\wmi` 的 `LENOVO_GAMEZONE_DATA` 实例调用固件。
3. 本工具以管理员 .NET `System.Management` 直接调用同一 WMI 契约，不启动原界面，也不需要复制或修改原安装目录。普通权限会被 WMI 拒绝。
4. **成功只认真实读回**：写入后轮询 `GetThermalMode` 与 `GetSmartFanMode`，两路都等于目标才显示生效。该机 `SetSmartFanMode` 已生效时 .NET 结果对象仍可能为 `null`，后端已专门处理；不要把它改回按返回值判成功。
5. 最终实测后设备已回到初始超能模式：`ThermalMode=224`、`SmartFanMode=224`、`PowerChargeMode=1`，独立 CLI 只读退出码 0。当前交付时机器应仍是这个状态。

| 界面档位 | 固件值 | 原界面关系 | 现用强调色 |
| --- | ---: | --- | --- |
| 安静模式 | `1` | 相当于静音/安静档 | `#38BDF8` 冰蓝 |
| 均衡模式 | `2` | 日常自动平衡 | `#34D399` 青绿 |
| 野兽模式 | `3` | 更高性能释放 | `#FBBF24` 琥珀金 |
| 超能模式 | `224` | 满血性能，建议原装电源 | `#FB7185` 珊瑚红 |

原前端另有 `255` 自定义模式，但带 SQL 自定义配置、OC 等联动，**明确不支持**。不要为了 UI 完整感增加自定义入口、滑块、灯效等假按钮或未实现控件。

原始快照在 `%LOCALAPPDATA%\LegionMode\snapshot.txt`，内容为 `version=1`、`savedAt=2026-12-16T10:11:06.5328944+08:00`、`thermal=224`、`smartFan=224`、`powerCharge=1`。首次真正切换前自动保存，不覆盖已有快照；恢复会真实把快照里的模式写回并读回。

## 4. 安全契约：外观可以变，这些不要动

### 可以直接做

- 改 `LegionModeGui.cs` 的布局、配色、字体层级、留白、卡片/按钮/状态区视觉、图标、焦点态、悬停态、禁用态、过渡与文案可读性。
- 增加本地嵌入的矢量/位图资源或 `.ico`（注意总大小与构建方式仍轻量）；把重复绘制封装成小类，但保持单文件小工程易构建。
- 为截图添加**仅开发用**的模拟状态/view-model 预览，前提是它不会进入正式可执行文件，也不会把模拟读数伪装成固件成功。
- 改善 DPI、键盘导航、高对比度、可访问名称和用户状态提示；更新使用文档与视觉说明。

### 不要做

- 不修改、卸载、停用、注入或重打包 `C:\Program Files (x86)\Lenovo\LegionZone\...`、LZService、驱动、ACPI、WMI 类或注册表/电源计划。
- 不改模式值白名单 `{1,2,3,224}`、设备方法名、`Charge==2` 时对 `target==3||target==224` 的拒绝逻辑、快照格式/路径、双通道读回验收、退出码或 CLI 参数。
- 不把 WMI `null` 返回对象直接判失败或直接判成功；成功依据只能是实际状态读回。不新增写灯效、风扇 RPM、功耗、Windows 电源计划、超频等调用。
- 不加网络请求、遥测、自动更新、登录启动、服务、计划任务或外部运行时依赖。保持离线、原生、小而快。
- 不把错误态、无权限态或模拟态悄悄美化成一个看起来已成功的界面。正式版必须继续如实显示拒绝访问、读回不一致与未确认。
- 未受要求不要修改 CLI 行为或原 App；`build.cmd` 会同时重编 CLI 和 GUI，只为验证可执行文件一致。

### 真机写入的额外注意

- **只看外观优先零写入**：管理员 GUI 的只读启动、刷新会读取三值但不会切换；使用纯预览模拟态更安全。
- 若确实需要真机回归，保持原装电源连接，且只在用户未依赖当前会话性能时短暂切换。已知正常流程是均衡→野兽→恢复超能。
- `build-smoke.cmd` 会生成带 `GUI_SMOKE` 条件的 `LegionModeGuiSmoke.exe`，在真实显示的窗体中调用按钮 `PerformClick()`，会**真实写入固件**并最终恢复原快照。跑完必须读 `gui-smoke-*.txt`、`launch` 回执和独立 `LegionMode.exe status`，确认最终仍是 `224/224`、`PowerCharge=1`。无管理员或无法验证恢复时不要运行真机写入测试。
- 非管理员只能验证布局与错误降级，不能验证绿色/强调色成功态或固件写入。不要用“看起来能点”推断硬件成功。

## 5. 当前 UI 源码地图

整个界面在 `LegionModeGui.cs`，值得先读的四个位置：

1. `ModeButton : Button`：四张模式卡片。完全自绘、双缓冲、圆角矩形，支持鼠标悬停/按下、键盘 Enter/Space 触发；有 `AccessibleName` 和 `AccessibleDescription`。
2. `Bar : Control`：状态卡左侧 4 px 色条。
3. `MainForm`：构造全部控件、配色、模式表、WMI 读取/写入、状态机与文案。
4. `Main`：DPI/视觉样式初始化、异常日志、启动跟踪；`#if GUI_SMOKE` 里的 `RunGuiSmoke` 只用于测试构建。

### 当前布局（96 DPI 逻辑像素）

| 元素 | 位置 / 尺寸 | 备注 |
| --- | --- | --- |
| 窗体 `ClientSize` | `544 × 526` | `FixedSingle`、不可最大化、`CenterScreen`、深色 `#0B1220` |
| 品牌小字 `LEGION / MODE CONTROL` | `(28,22)` | Segoe UI 9 Bold，冰蓝 |
| 主标题「性能模式」 | `(24,44)` | 微软雅黑 UI 23 Bold，近白 |
| 副标题「直接调用固件接口 · 写入后自动读回验证」 | `(28,98)` | 微软雅黑 UI 9.5，灰蓝 |
| 右上当前模式 `currentBig` | `(304,58)`，`212×40` | 右对齐，16 Bold，颜色跟随当前模式 |
| 四张 `ModeButton` | `240×98`，起点 `(28,138)`、`(276,138)`、`(28,250)`、`(276,250)` | 2×2 网格，列间距 8、行间距 14 |
| 状态卡 `statusCard` | `(28,366)`，`488×90` | 深蓝 `#111C2E` + 左侧 4 px Bar |
| 状态小标题 / 动态标题 / 原始读数 | 状态卡内 `(20,11)` / `(19,32)` / `(20,61)` | 原始读数为 Consolas 9 |
| 恢复按钮 `restoreBtn` | `(28,472)`，`212×36` | 原生 Button 扁平样式，初始无快照时禁用 |
| 刷新按钮 `refreshBtn` | `(252,472)`，`104×36` | 原生 Button 扁平样式 |
| 备份提示 `restoreHint` | `(366,476)`，`150×28` | 右对齐灰蓝小字 |

窗体字体为 `Microsoft YaHei UI`，`AutoScaleMode.Dpi`，基础 96 DPI。正式清单开启 PerMonitorV2；不要假设截图或当前定宽在 125%/150%/200% 缩放下都完美，需要实际验证。

### 当前视觉令牌

| 语义 | 色值 |
| --- | --- |
| 窗口背景 Ink | `#0B1220` |
| 卡片/状态底色 Surface | `#111C2E` |
| 主文字 / 次文字 | `#F1F5F9` / `#94A3B8` |
| 默认卡片描边 | `rgb(38,52,76)` 约 `#26344C` |
| 全局强调 Accent | `#38BDF8` |
| 警告 Amber | `#FBBF24` |
| 错误 Red | `#FB7185` |
| Green | `#34D399`（模式色也在用；源码里有独立 Green 常量） |

`ModeButton.OnPaint` 当前状态：未选中为 Surface 底 + 细描边 + 近白标题/灰蓝副标题；悬停时向 Accent 混色 19%；按下混色 34%；选中时整卡填 Accent，标题用深墨蓝 `rgb(8,15,28)`，副标题用更深的半调色。圆角直径 18，标题距左 22、上 18，副标题在其下 33。按钮有 1.35 px 描边。

### 状态机与文案（外观改版必须全部有位置且清晰）

状态由 `SetStatus(head, raw, color)` 驱动；`UpdateFromState` 更新右上当前模式、选中卡与恢复按钮文案。`ApplyMode` 为同步阻塞调用，忙时 `SetBusy(true)` 禁用所有模式、刷新、恢复按钮并切等待光标，轮询最多 15×180 ms。

| 场景 | 当前 `currentBig` | 当前状态标题 `statusHead` | 颜色 / 其他 |
| --- | --- | --- | --- |
| 初始 / 刷新中 | `读取中…` | `正在读取固件状态…` | 全局 Accent；原始行初始为 `LENOVO_GAMEZONE_DATA` |
| 健康运行，两路相同 | 模式名 | `运行正常 · X生效中` | 跟随当前模式色；例如原始行 `ThermalMode 224   SmartFanMode 224   PowerCharge 1` |
| 两路不一致 | 实际 effective 模式名 | `读取正常 · 两通道读数不同，请注意` | Amber，不能表现成正常成功 |
| 读取失败（如普通权限） | `不可用` | `读取失败 · 请确认 Legion 固件 WMI 可用` | Red；原始行显示最内层异常，如 `拒绝访问`，见现有截图 |
| 切换中 | 保持旧值 | `正在切换到 X…` 或 `正在恢复 X…` | Amber，全部按钮禁用 |
| 正在恢复到基线 | — | 按钮文案动态 `恢复原始模式 · 超能模式` | 有快照后启用，执行时同样禁用 |
| 已是目标 | 模式名 | `已处于X · 无需重复写入` | 目标模式色，不改固件 |
| 供电门控拒绝 | 保持旧值 | `请连接原装电源适配器后再切换到 X` | Amber，针对超能/野兽；不能藏掉此限制 |
| 写入并读回一致 | 模式名 | `已生效 · X（双通道读回一致）` / 恢复为 `已恢复 · X（双通道读回一致）` | **当前实现用 `AccentFor(target)`，不是固定绿色**；原始行显示两路新值 |
| 写入后不收敛 | 最后一次读数 | `写入后读回不一致 · 请点刷新或恢复原始模式` | Red，必须保留为明显失败态 |
| 异常未确认 | 保持旧值或上次值 | `操作未确认 · <最内层异常消息>` | Red；不弹模态打断，不伪报成功 |

恢复按钮旁提示初始为「首次切换前自动备份」，有快照后变「已备份原始状态」，按钮变「恢复原始模式 · 模式名」。无快照点击恢复本来会弹说明框，但正常初始态按钮是禁用的。成功状态后 `currentBig` 和按钮文案即时更新，原始读数行保留三通道信息作为可核对证据。

## 6. 适合打磨的视觉与体验机会

以下是事实驱动的方向，不是强制样式稿；请先看截图与源码再定设计语言：

1. **焦点与禁用态不够可辨**：`ModeButton.OnGotFocus` 只重绘，绘制里没有 Focused 圆环；禁用时只略改描边，忙时四卡仍像可点。补明显但不刺眼的键盘焦点、busy/disabled、悬停反馈。
2. **原生控件与自绘卡片质感有落差**：底部恢复/刷新仍是普通扁平 WinForms Button，系统标题栏/默认程序图标也偏工具样。可统一控件皮肤、定制细小图标或应用图标，但保留标准窗口行为、可拖动关闭与可访问性，别为无边框效果破坏可用性。
3. **状态语义可更精细**：超能选中色是珊瑚红，而错误也用红；健康/警告/错误/成功除了颜色还应有清晰标签、形状或小图标，色弱下也可区分。当前成功色取目标模式色，改之前先决定一致的设计语义并同步文档。
4. **信息层级**：主标题已经较醒目，右上模式状态与卡片选中重复但有用；原始读数 `ThermalMode … SmartFanMode … PowerCharge …` 是技术证据且对用户略密。可以把它做成更精致的状态/诊断层，但不要删除可读的三值证据，也不要隐藏不一致。
5. **留白、对齐、字体与质感**：现有固定坐标和硬编码配色可升级为统一间距/圆角/描边/阴影或柔和渐变层级。保持克制，避免堆满发光、彩虹、巨大标语或无关装饰。可给各模式少量专属图形语汇，但四张卡必须同一家族。
6. **窗口紧凑但不局促**：544×526 是当前最小骨架，可以微调；仍应启动快、一屏看完、不滚动，不扩成多页导航。
7. **动效不是必需**：若加选中过渡或状态脉冲，只能用轻量本地 WinForms 定时器和双缓冲，不能常驻刷高 CPU，不能在错误/未确认时做庆祝动画。
8. **真实多 DPI 验证**：原预览图由一个无管理员清单的测试变体截取，不能替代正式 PerMonitorV2 在 125/150/175/200% 下的测量。外观改版至少要检查常见缩放的裁切、模糊、按钮热区与最小尺寸。

## 7. 构建、预览与回归方法

### 构建环境与依赖（2026-12-16 逐项核对并实编译）

- **平台**：Windows x64。正式脚本固定调用 64 位 .NET Framework 编译器并指定 `/platform:x64`，不适用于仅装 .NET Core/.NET 5+ SDK 的环境直接照搬。
- **编译器**：Windows 自带的 .NET Framework 4.x C# 命令行编译器，本机实际路径 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，已确认存在。无需 Visual Studio、MSBuild 工程、NuGet 包、Node/npm、Python、Git 或联网下载。项目没有 `.csproj`/`.sln`。
- **框架程序集**：CLI 使用 `System.Management`；GUI 使用 WinForms、GDI+（`System.Drawing`）、`System.Management`。脚本仅给 GUI 显式列出 `/r:System.Windows.Forms.dll`、`/r:System.Drawing.dll`、`/r:System.Management.dll`；其余基础命名空间由 csc 默认引用，CLI 命令未显式写 `/r`。它们都是本机 .NET Framework 自带程序集，不是第三方库。
- **构建输入**：`LegionMode.cs` → `LegionMode.exe`；`LegionModeGui.cs` + `LegionModeGui.manifest` → `LegionModeGui.exe`。`build-smoke.cmd` 复用 GUI 源码和清单，额外定义 `GUI_SMOKE` → `LegionModeGuiSmoke.exe`。当前没有 `.resx`、`.ico` 或需单独嵌入的资源；现有 exe、探针脚本和日志都不是编译输入。
- **权限边界**：编译只需要可读源码、可写输出目录与可执行 csc；**不需要管理员权限、不需要启动 GUI/CLI、不会调用 WMI 或写模式**。正式 GUI 内嵌 `requireAdministrator`，只有启动它时由 Windows 提权；CLI 的读取/写入实际调用需要管理员令牌。
- **运行依赖**：本机 Windows 组件 .NET Framework 4.x、WinForms/GDI+ 和 `root\wmi` 中联想固件提供的 `LENOVO_GAMEZONE_DATA` 类。工具不引用 Legion Zone 的 DLL，不启动它的界面，不需要网络或额外运行时。若重编时新增字体、图标或资源，必须区分“系统已有”与“需随程序打包/嵌入”，并同步脚本。

### 构建命令（在 `cmd.exe` 中执行）

```bat
cd /d F:\vibe-coding\legion-zone-re
call build.cmd
if errorlevel 1 (echo BUILD_FAILED & exit /b 1)
echo BUILD_OK
```

成功时 csc 使用 `/nologo`，通常没有编译输出；看到 `BUILD_OK` 才算命令链通过。脚本先编 CLI，失败就以 1 退出；再编 GUI 并以其退出码结束。预期覆盖项目根下 `LegionMode.exe` 和 `LegionModeGui.exe`，所以重编前先关闭正在运行的实例并备份需要保留的产物。若 PATH 中没有 csc，脚本不自动搜索或回退到其他 SDK。

`build.cmd` 实际执行（`CSC` 即上面的绝对路径）：

```bat
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /out:LegionMode.exe LegionMode.cs || exit /b 1
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32manifest:LegionModeGui.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /out:LegionModeGui.exe LegionModeGui.cs || exit /b 1
```

可选测试变体（也可在项目根 `call build-smoke.cmd`；`if errorlevel 1` 判失败）：

```bat
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /define:GUI_SMOKE /win32manifest:LegionModeGui.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /out:LegionModeGuiSmoke.exe LegionModeGui.cs
```

**只执行 `build-smoke.cmd` 只是编译，不写固件。**只有随后真正启动生成的 `LegionModeGuiSmoke.exe` 才进入会写模式的自动点击自检；是否执行须遵守上一节的供电、快照与读回核验条件。正式 `build.cmd` 不定义 `GUI_SMOKE`。

**路径可移植性限制**：两个脚本都硬编码了 `cd /d F:\vibe-coding\legion-zone-re`、编译器和相对输出名。拿到别的目录时，直接运行旧脚本会仍去原目录编译，而不是编译你复制的那份；本机 csc 不存在时也不会自动适配。迁移副本须先改为相对于脚本目录的路径（如 `%~dp0`）和可用的 4.x csc，或按上面的环境核对后由维护者调整脚本；不要把“在原目录可编”误当作换机/换路径也可编。

**本次复核证据**：在上述编译器存在的前提下，把 CLI、正式 GUI、GUI_SMOKE 三个目标分别编译到 `%TEMP%` 的独立输出文件，三条命令全部成功（`BUILD_CHECK_OK`，退出码 0）。只做了编译验证，未覆盖根目录正式产物，未启动测试变体，未写入模式。正式 GUI/CLI 的哈希仍与第 1 节原始产物一致。构建到不同输出路径/源代码路径可能改变 PE 调试路径或产物哈希，哈希只用于识别原交付二进制，不是可重复构建保证。

### 外观验收时的建议顺序

1. 阅读源码 → 备份 `LegionModeGui.cs` / 正式 exe / 截图（工程无 git）→ 只改界面代码 → `build.cmd` 零错误。
2. 优先静态/设计时验证配色、层级、间距、布局。随后用非管理员预览检查安全错误态、按钮热区和普通字体。预览变体可临时输出到 `tests` 或临时目录，别把它误当正式入口留在根目录。
3. 需要看真实健康/成功态时，尽量用仅测试构建的假数据 view-model；若采用模拟数据，明确标注 preview，正式 exe 不可含模拟成功路径。若只有真机才能验证事件/状态更新，先确保已备份快照和原装电源在位，再按第 4 节注意执行 GUI 冒烟；也可另开只读管理员窗口观察 `224` 当前态。
4. 检查所有状态：正常超能、另一模式选中、两路不一致、无权限/读取失败、Busy/禁用、目标已当前、写入不收敛、异常未确认、有快照可恢复/无快照不可恢复。时间有限时至少验证正常态、错误态、busy/disabled 和恢复按钮启用态。
5. 结束后报告改了哪些文件、构建结果、看过哪些状态/缩放、是否执行过真实写入测试、最终设备状态。若只做了静态/截图检查，要直说没有做真机功能回归。

### 已有回归基线（改版前的证据，不是让你重写或伪造）

- CLI：安静写1后两路1；均衡写2后两路2；野兽写3后两路3；restore 实写224后两路224；最终独立只读 `run-status-final.txt` 原始结果：`STATUS thermal=224 (extreme), smartFan=224 (extreme), powerCharge=1, effective=224 (extreme)`，exit0。
- GUI：`gui-smoke-launch-smoke1.txt` 显示 `exited=True exitCode=0`；`gui-smoke-smoke1.txt` 依次记录初始 `运行正常 · 超能模式生效中`、点击均衡后 `已生效 · 均衡模式（双通道读回一致）` 且原始行 `2/2/1`、点击野兽后 `3/3/1`、点击恢复后 `已恢复 · 超能模式（双通道读回一致）` 且 `224/224/1`。无 `gui-error.log`。
- GUI 默认记录轻量本地轨迹 `%LOCALAPPDATA%\LegionMode\gui-trace.log`（Main enter / styles ready / form constructed / form shown / message loop exit 等），异常到 `gui-error.log`。这些是诊断，不是遥测；可保留或随重构调整 trace 点，但不要上传。
- 未验证的真实边界：只实测原装电源在位 `PowerCharge=1`；没有断电池实体测试 `Charge==2` 拒绝；没有测风扇 RPM/功耗/帧率；UI 未逐一点击安静按钮，超能按钮经由实际 restore 事件验证；不同机型/BIOS 未覆盖。外观改动后若没有重测这些，不要新增“已实测”的表述。

## 8. 交给你的完成定义

- [ ] 四张模式卡、当前模式、刷新、恢复、备份提示、技术读数与全部关键状态都保留并比原版更清晰、更有设计一致性。
- [ ] 管理员失败/拒绝访问仍明确；成功态只在两路读回一致时出现文案（或由实际已有状态驱动），没有假按钮、假数值或默认成功。
- [ ] `build.cmd` 成功；正式 `LegionModeGui.exe` 保持 x64、轻量、离线、自动清单管理员，仍不修改原 Legion Zone 或系统其他设置。
- [ ] 高 DPI、键盘焦点、Tab 顺序、可访问名称、颜色对比与禁用态经过检查；修改后留下可复现的构建与（真实或明确标注模拟的）截图证据。
- [ ] 最终用户机器仍回到其原始超能224；若因时间或权限没做某项运行测试，在交接里如实写明。

—— 这是一次“给可靠的小工具穿一件更得体的外衣”的任务，不是重做后端。先保住红线，再谈好看。