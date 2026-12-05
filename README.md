# 桌面防卡 / Desktop Window Manager Auto Reloader

监控 Windows 桌面窗口管理器（DWM）的 CPU 占用，确认劣化后先保存 ETW 现场证据，
再按设定执行恢复。

[![License: AGPL-3.0](https://img.shields.io/badge/License-AGPL--3.0-blue.svg)](LICENSE)

## 许可证

本项目采用 **GNU Affero General Public License v3.0**（AGPL-3.0）。

AGPL 在 GPL 的基础上加了一条关键义务：如果你修改本软件并**通过网络提供服务**，
必须向这些使用者提供你的修改版源码。对一个装在用户自己电脑上的桌面工具来说，
这条主要是提醒——如果将来你基于它做网络服务，源码义务会延伸过去。

分发本软件的二进制版本时，必须同时提供对应源码。本仓库即对应源码，
每个版本都有对应的 Git 标签（tag），可直接按版本取用：

```powershell
git clone https://github.com/zamelee/DesktopWindowManagerAutoReloader.git
git checkout v1.0.0
```

许可证全文见 [LICENSE](LICENSE)。

## 它解决什么问题

Windows 桌面的交互卡顿（打字延迟、鼠标迟滞）有一个隐蔽的成因：
`dwm.exe` 在长时间运行后进入劣化状态，持续占用一个逻辑处理器。
它负责所有窗口的合成、指针重绘与文字抗锯齿，一旦卡住，整个桌面就跟着卡，
而任务管理器里的总 CPU 占用往往看起来并不高。

本机在 2026-12-05 的实测确认了这条链路：卡顿期间 `dwm.exe` 占用 115%–123%，
单个线程累计烧掉 36 小时 CPU；重启该进程后占用立即降到 22.8%，交互随之恢复。
内存、磁盘延迟、CPU 频率、温度、DPC/中断、GPU 硬件加速均已排除。

## 运行

免安装，直接运行 `publish/DesktopWindowManagerAutoReloader.exe`。
启动后程序驻留在系统托盘，图标颜色表示当前状态：

| 图标颜色 | 含义 |
|---|---|
| 灰色 | DWM 占用健康 |
| 黄色 | 有采样达到阈值，正在确认 |
| 红色 | 已确认劣化，正在取证或恢复 |
| 橙色 | 监控本身出错 |

双击托盘图标打开主窗口。关闭窗口只是隐藏到托盘，真正退出请用托盘菜单的「退出」。

重复运行 exe 不会启动第二个实例，而是把已有实例的主窗口唤到前台。

也可以用命令行开关管理开机自启，不打开界面：

```powershell
DesktopWindowManagerAutoReloader.exe --autostart-on    # 开启开机自启
DesktopWindowManagerAutoReloader.exe --autostart-off   # 关闭开机自启
```

执行结果会写入 `%LOCALAPPDATA%\DesktopWindowManagerAutoReloader\logs\app.log`。

## 处理流程

```
正常监控 →（单次采样超阈值）→ 待确认 →（连续 N 次都超阈值）
→ 取证中 →（仍然劣化）→ 恢复执行 → 回到正常监控
```

两个关键设计约束：

一是确认环节的存在。全屏视频、动画窗口会瞬间拉高 DWM 占用，那是正常负载，
任一次采样低于阈值就放弃处理，避免误杀。

二是取证必须发生在恢复之前。DWM 一旦被杀，热点线程的调用栈随之消失，
先存 ETW 是唯一能定位根因的顺序。

## 设置

从托盘菜单或主窗口打开设置对话框。

| 设置项 | 默认 | 说明 |
|---|---|---|
| 触发阈值 | 90% | 性能计数器口径，约等于 1 个逻辑处理器满负荷 |
| 采样间隔 | 15 秒 | 多久读取一次 DWM 占用 |
| 单次采样时长 | 5 秒 | 一次读数覆盖的时间窗口，检测在后台线程执行，窗口越长读数越稳 |
| 确认次数 | 6 | 连续超阈值多少次才认定为劣化 |
| 确认采样时长 | 10 秒 | 每次确认的采样窗口 |
| 冷却期 | 6 小时 | 两次处置动作之间的最小间隔 |
| 保留证据份数 | 5 | 超出的旧 ETL 自动删除 |
| 单个证据体积上限 | 200 MB | 超出的 ETL 直接删除 |
| 自动恢复 | 关闭 | 关闭时只保存证据并记录事件，由你手动处理 |
| 抓取 ETW 证据 | 开启 | 关闭后无法定位根因，建议保持开启 |
| 随系统启动运行 | 关闭 | 写入 `HKCU\...\Run`，不需要管理员权限 |

## 文件位置

| 内容 | 路径 |
|---|---|
| 配置文件 | `%APPDATA%\DesktopWindowManagerAutoReloader\config.json` |
| 日志 | `%LOCALAPPDATA%\DesktopWindowManagerAutoReloader\logs\app.log` |
| ETW 证据 | `%LOCALAPPDATA%\DesktopWindowManagerAutoReloader\traces\` |
| 冷却期标记 | `%LOCALAPPDATA%\DesktopWindowManagerAutoReloader\last-recovery.txt` |

单次 ETW 约 60–160 MB，证据份数与体积上限同时生效，不会把磁盘占满。

## 分析 ETW 证据

ETL 需要 Windows Performance Toolkit 打开，它不在系统自带的 WPR 里，
要单独安装 Windows ADK 的 Windows Performance Toolkit 组件。

打开 ETL 后按这个路径看：

```
Computation → CPU Usage (Sampled) → Process: dwm.exe → Thread ID → Stack
```

重点找热点线程的调用栈最终落在哪个模块：

| 热点模块 | 意味着什么 |
|---|---|
| `dwmcore.dll` | DWM 自身的桌面合成逻辑 |
| `win32kfull.sys` | Windows 图形/窗口系统路径 |
| `dxgi.dll` / `dxgkrnl.sys` | 图形交换链与图形内核调度 |
| `nvwgf2umx.dll` | NVIDIA 用户态驱动路径 |
| 第三方 DLL | 某个桌面程序、注入组件或图形扩展参与了热点路径 |

模块出现在调用栈里不代表一定是它的 bug，但能显著缩小排查范围。

## 开发

```powershell
# 构建
dotnet build

# 运行测试
dotnet test

# 发布免安装版本
dotnet publish src/DesktopWindowManagerAutoReloader/DesktopWindowManagerAutoReloader.csproj `
    -c Release -o publish
```

解决方案分三个工程：

- `DesktopWindowManagerAutoReloader.Core`：核心逻辑，独立于界面，可完整单元测试。
- `DesktopWindowManagerAutoReloader`：WinForms 界面与程序入口。
- `DesktopWindowManagerAutoReloader.Tests`：单元测试。

界面与核心严格分离：所有判定规则都在 `WatchdogEngine` 里，
界面只负责展示与收集交互。

## 语言

界面支持简体中文、English、繁體中文，可在设置里即时切换。
语言资源在 `src/DesktopWindowManagerAutoReloader/Resources/i18n/`，
键集合在三种语言中保持一致，缺失的键会回退到英文。

## 技术选型

C# / WinForms / .NET 8。这个工具长期常驻，它自己占的资源就是负产品，
所以刻意避开了 Electron（常驻 150–300 MB）。

发布使用 `PublishSingleFile` + `SelfContained=false`，产物只有一个 220 KB 的 exe
加三个语言文件，运行时复用系统已有的 .NET 8。

不使用任何必需的第三方 NuGet 包。
