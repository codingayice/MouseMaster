# MouseMaster for Windows

基于开源键盘控鼠引擎 [petoncle/mousemaster](https://github.com/petoncle/mousemaster)（v96）封装的 **Windows 11 原生客户端与图形安装向导**。

让「纯键盘控鼠」告别黑框命令行和手写 `.properties` 配置，开箱即用。

---

## 核心特性

- **像 Flow Launcher 一样的托盘工具体验**：启动即静默常驻右下角托盘并启用键盘控鼠，无控制台黑框；关闭设置窗口不影响后台运行。
- **原生 Windows 11 Fluent UI**：
  - 自绘圆角悬浮托盘右键菜单 + `Segoe Fluent Icons` 矢量图标。
  - 原生 Win11 浅/深色自适应设置界面（常规 / 按键映射 / 手感与速度 / 快捷键速查），保存配置后顶部/底部 Fluent 轻提示条即时反馈。
- **优化后的单手操控方案**：
  - **5 个入口模式**：`Ctrl + Shift + S`（隐形操盘）、`Ctrl + Shift + Space`（UI 控件打标）、`Ctrl + Shift + G`（全屏两级网格）、`Ctrl + Shift + C`（3 层递归九宫格）、`Ctrl + Shift + M`（跨多屏瞬移）。
  - **激活态单键操作**：`W / A / S / D` 移动光标，`Q / E / Z / V` 左键/右键/中键/拖拽开关，`F / G / C / M` 单键切模式。
  - **独立滚动模式**：按 `Space`（可自定义）进入琥珀色滚动模式，直接用移动键滚屏；也支持切换为独立滚动键 `K / J / H / L`。
  - **直觉确认与逐级回退**：任意打标模式按 **`Enter`** 提前确认落位，按 **`Esc` / `BackSpace`** 逐级回退上一步。
- **完整图形安装向导**：一键生成 `MouseMaster-Setup.exe`，支持自选安装目录、桌面/开始菜单快捷方式、开机自启与 Windows 系统标准卸载。

---

## 快速安装

直接前往本仓库 [Releases](https://github.com/codingayice/MouseMaster/releases) 下载 **`MouseMaster-Setup.exe`** 双击安装即可（需 Windows 10/11 与 [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)）。

---

## 目录结构

```text
├── App/                      # .NET 9 WPF 客户端源码 (MouseMaster.exe)
│   ├── Models/               # 配置数据模型
│   ├── Services/             # .properties 生成器与内核进程托管
│   ├── SettingsWindow.xaml   # Windows 11 Fluent 设置窗口
│   └── TrayMenuWindow.xaml   # 自绘 Fluent 托盘右键菜单
└── Installer/                # .NET 9 WPF 图形安装/卸载向导 (MouseMaster-Setup.exe)
```

---

## 从源码构建

前置依赖：[.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) 以及上游 [petoncle/mousemaster](https://github.com/petoncle/mousemaster/releases) 的 `mousemaster.exe`。

```powershell
# 1. 发布主客户端
dotnet publish App/MouseMasterStudio.csproj -c Release -r win-x64 --self-contained false -o dist/App

# 2. 放入上游 mousemaster 内核
New-Item -ItemType Directory -Path dist/App/engine -Force | Out-Null
Copy-Item path\to\mousemaster.exe dist/App/engine/mousemaster-core.exe -Force

# 3. 压缩为安装包内嵌载荷并构建 Setup.exe
Compress-Archive -Path dist/App/* -DestinationPath Installer/payload.zip -Force
dotnet publish Installer/Setup.csproj -c Release -r win-x64 --self-contained false -o dist/InstallerOut
Copy-Item dist/InstallerOut/MouseMaster-Setup.exe dist/MouseMaster-Setup.exe -Force
```

---

## 致谢与许可声明

- 本项目内置调度的底层核心引擎来自开源项目 [petoncle/mousemaster](https://github.com/petoncle/mousemaster)。
- 上游二进制程序内嵌使用了基于 **LGPL** 协议分发的 Qt 与 QtJambi 组件（可在原生引擎参数 `--licenses` 中查看完整第三方许可文本）。
