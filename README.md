![ExShrinkSidebar](docs/images/banner.png)

<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a>
</p>

<p align="center">
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-0078D4">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512BD4">
  <a href="https://github.com/Hlight273/ExShrinkSidebar/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/Hlight273/ExShrinkSidebar?label=Release"></a>
  <a href="docs/AIContextAndCodingWorkflow.md"><img alt="AI-Assisted" src="https://img.shields.io/badge/AI--Assisted-526375"></a>
</p>

把鼠标移到屏幕边缘，呼出 **ExShrinkSidebar**。你可以打开常用文件夹、启动应用，也可以把两步合成一次点击。鼠标移开后，侧边栏自动收起。

<p align="center">
  <a href="https://github.com/Hlight273/ExShrinkSidebar/releases/latest">下载最新版</a> ·
  <a href="#快速上手">使用指南</a> ·
  <a href="https://github.com/Hlight273/ExShrinkSidebar/issues">问题反馈</a>
</p>

## 功能预览

<p align="center">
  <img width="596" src="docs/images/sidebar.png" alt="横向停靠的侧边栏">
</p>

| 动作编辑器 · 深色 | 动作编辑器 · 浅色 |
| :---: | :---: |
| ![组合动作](docs/images/editor.png) | ![浅色主题](docs/images/appearance.png) |

演示图基于实际界面截图，已调整示例名称和状态标记。

## 主要功能

- **四边停靠**：拖动任一端的手柄，吸附到屏幕四边。右键手柄可切换显示器或沿边居中。
- **组合动作**：例如把“打开项目目录”和“启动编辑器”放进同一个入口。各步骤按顺序发起，不等待上一个程序退出。
- **桌面布局（开发版）**：按显示器可用区域排布应用与文件夹窗口。在「高级设置」选择恢复时保留手动调整，或还原预设的位置和大小。收起仅最小化或隐藏，不关闭外部窗口。详见[桌面布局与限制](docs/UsageAndRelease.md#桌面布局)。
- **多套方案**：为工作和日常使用分别配置入口，在托盘切换方案。编辑器支持同级拖拽排序和跨方案复制。
- **外观与语言**：在编辑器标题栏切换深色或浅色主题，以及简体中文或英文。

## 下载与安装

适用于 Windows x64。任选一个 ZIP，解压后运行 `ExShrinkSidebar.exe`。

| 版本 | 下载 | 运行要求 |
| --- | --- | --- |
| **Full（推荐）** | [ExShrinkSidebar-Windows.zip](https://github.com/Hlight273/ExShrinkSidebar/releases/latest/download/ExShrinkSidebar-Windows.zip) | 自带运行时，解压即可运行。 |
| Lite | [ExShrinkSidebar-Windows-Lite.zip](https://github.com/Hlight273/ExShrinkSidebar/releases/latest/download/ExShrinkSidebar-Windows-Lite.zip) | 需安装 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0) |

两版共用配置。

## 快速上手

点击侧边栏的「编辑脚本」，在编辑器底部点「添加动作」。新的一行里，左边选动作类型，右边填侧边栏上要显示的名字。

- **打开文件夹**：点右侧的滑杆图标，在「目录路径」里选一个常用文件夹，比如 `D:\照片`。
- **直接执行**：打开程序或文件。比如想加个计算器，点右侧的滑杆图标，在「执行目标」里填 `calc.exe`，「参数」留空。
- **记事本**：只启动 Windows 记事本，不用填路径。如果每次都想打开同一个文件，改选「直接执行」，「执行目标」填 `notepad.exe`，「参数」填文件路径，比如 `"D:\随手记.txt"`。
- **组合动作**：把几个动作放在同一个按钮里。比如经常要同时打开两个文件夹，就点两次组合右侧的加号，两个子项都选「打开文件夹」，分别选好目录。拖动子项左侧的握把可以调整执行顺序。

填完参数点「确定」，回到编辑器再点「保存」。侧边栏上只显示组合的名字，子项不会单独占位置。

[停靠操作、方案管理与常见限制](docs/UsageAndRelease.md)

## 开发与构建

<details>
<summary>从源码构建 Windows 版</summary>

安装 .NET 8 SDK、Windows SDK 和 Visual Studio 或 Build Tools 的「.NET 桌面开发」工作负载。在仓库根目录打开 Visual Studio Developer PowerShell：

```powershell
msbuild ExShrinkSidebar.sln /restore /p:Configuration=Debug
```

项目使用 COM 引用，请使用完整 MSBuild，避免使用 `dotnet build` 或 `dotnet run`。运行 `artifacts/bin/` 下本次构建生成的 EXE。

[工程目录与清理](docs/UsageAndRelease.md#工程目录) · [打包与发布](docs/UsageAndRelease.md#打包与发布) · [Debug 自动化验收](docs/DebugUiAcceptance.md)

</details>

本项目的[开发工作流](docs/AIContextAndCodingWorkflow.md)使用 AI 辅助。

### 开发时替换图标

工作区类型图标为 [workspace.ico](src/ExShrinkSidebar/Resources/ButtonIcons/workspace.ico)，建议保留多尺寸。静态工具图标位于 [Icons](src/ExShrinkSidebar/Resources/Icons/) 的 `Common`、`Editor`、`Workspace` 子目录，使用透明 PNG 遮罩，颜色跟随主题。替换同名文件后重新构建；分发时重新发布 Full 和 Lite，无需随 EXE 附带图片目录。

## 相关文档

[修改记录](docs/CHANGELOG.md) · [框架架构](docs/FrameworkArchitecture.md) · [项目风格](docs/ARCHITECTURE.md) · [功能规格](openspec/README.md) · [协作规范](AGENTS.md)
