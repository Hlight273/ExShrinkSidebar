# ExShrinkSidebar 使用与维护参考

[返回首页](../README.md) · [快速上手](../README.md#快速上手)

## 入口顺序与容量

- 侧边栏按编辑器中的根配置列表顺序显示入口，旧配置中的 dockDisplayOrder 字段不再参与展示。
- Dock 会根据当前屏幕的横/竖可用长度、DPI 和图标尺寸计算容量，仅显示根列表容量内的前 N 项。
- 支持同级节点拖拽排序：有效目标立即描边，松手提交，Esc 取消；不延迟或让位，排序复用现有控件。握把右侧显示根编号（01）或子路径（1.1），排序后同步更新。支持通过托盘或编辑器标题栏切换中英文。

## 方案与停靠

从侧边栏“编辑脚本”入口或托盘打开配置编辑器。顶部下拉框可搜索并切换方案，再次点击收起。在“管理方案”中行内新建、复制、重命名、删除和拖拽排序。右键节点可把独立副本追加到另一方案。
切换方案保留本次编辑的草稿。点击“保存”一次提交全部方案并启用当前选择，编辑器保持打开。关闭编辑器后，可从托盘直接切换并记住选择。

Dock 默认沿屏幕边缘居中，预留五个用户按钮和双端手柄、编辑脚本入口的位置，最大不超过屏幕对应方向的 90%。按住任一端的点阵手柄拖动，靠近可用边缘时查看吸附预览。上下换边或左右换边时保持抓取比例，横纵布局互换时以鼠标为中心；靠近边缘中点时自动居中。松手确认位置；无候选处松手、Esc 或拖动中按右键均取消。

右键手柄或在手柄获得键盘焦点后按 Enter、空格、菜单键或 Shift+F10，可选择边缘、显示器及沿边居中。确认位置后独立保存，手动位置随方案尺寸变化仅在越界时限位，居中位置随布局重新居中。保存失败时保留本次会话位置，并可从手柄菜单重试。显示器热插拔后的恢复仍有限制。预览出现异常时会在配置目录记录 `dock-preview-error.log`，警告窗口显示具体日志位置。

## 打开文件夹

优先复用已打开的同路径资源管理器窗口。设置放置角落后，程序会在确认目标路径后尽快应用尺寸和位置。Windows 可能先显示上次的布局；若在已有窗口中新建标签页或无法确认目标，程序不会仅凭窗口出现顺序调整位置。

## Fluent Pro 外观

在配置编辑器标题栏选择深色或浅色。首次启动默认深色。主题切换独立于按钮草稿，选择保存在 `%APPDATA%/ExShrinkBar/Config/appearance.json`；放弃按钮修改不会撤销主题选择。启动偏好异常时回退深色，写入失败时保留原主题，可检查配置目录权限后重试。

根配置与子配置均从行左侧六点握把发起同级排序。根编号使用强调色，子编号使用弱化灰色；步骤数和未配置状态显示在名称框内，悬浮可看摘要；功能在名称之前，隐藏的图标按钮不占位。主题不修改用户图标，不改变停靠位置。仅提供内置配色，不跟随系统，也不更改系统文件对话框或托盘菜单的外观。

## 方案与配置文件

方案不设固定数量上限，至少保留一套，允许空方案。名称去除首尾空白后为 1 至 32 个字符，不区分英文大小写。方案共享停靠环境和语言，复制图标只保留路径。

配置位于 `%APPDATA%/ExShrinkBar/Config/config.json`。如果配置文件损坏或格式不受支持，程序会禁止写入。请修复配置文件后重启应用。

## 工程目录

`src/ExShrinkSidebar/` 是唯一应用工程，`tests/DebugUi/` 仅在 Debug 编译。开发构建使用共享桌面运行时，输出集中在 `artifacts/bin/`、`artifacts/obj/`。请关闭正在调试的实例后再清理：

```powershell
./scripts/Clean.ps1                       # 仅清理上述构建目录
./scripts/Clean.ps1 -IncludeTests -WhatIf # 预览额外清理全部验收记录
./scripts/Clean.ps1 -IncludeDist -WhatIf  # 预览额外清理整个 dist（包括历史发行包）
```

去掉 `-WhatIf` 才实际执行对应清理。脚本不处理旧构建备份、个人设置和打包回滚目录。

## 打包与发布

**本地发布**支持 Windows PowerShell 5.1 和 PowerShell 7，需要 .NET 8 SDK，以及装有 .NET 桌面开发组件的 Visual Studio 或 Build Tools。可以在资源管理器中右键点击 `scripts/Publish-Windows.ps1`，选择「使用 PowerShell 运行」。也可以在仓库根目录的 PowerShell 中执行以下命令。

```powershell
./scripts/Publish-Windows.ps1
```

成功后自动打开 `dist/windows-x64/`。两版 ZIP 均仅含一个 `ExShrinkSidebar.exe`，任选其一解压运行：

| 版本 | ZIP | 本地 EXE 目录 | 要求 |
| --- | --- | --- | --- |
| Full（默认） | ExShrinkSidebar-Windows.zip | Full/ | 自带运行时，首次解压可能稍慢 |
| Lite | ExShrinkSidebar-Windows-Lite.zip | Lite/ | 预装 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0) |

两版共用用户配置。脚本在两版均成功时才替换正式目录，重发旧布局标签时只生成原版。Visual Studio 文件夹发布默认仅生成 Full，路径为 `dist/visual-studio/windows-x64/`。

本地控制台会保留打包结果，按 Enter 后退出脚本。自动化调用可追加 `-NoOpen`，跳过打开目录和等待输入并返回本轮所有 ZIP 文件对象。如果运行失败，可在 `%TEMP%` 中按修改时间查找最新的 `ExShrinkSidebar-Publish-*.log`。

**GitHub 发布**可推送 `v` 开头的标签，或到 **Actions → Build and Release WPF App → Run workflow** 选择分支并填写标签。已有标签按其对应提交构建，新标签在打包成功后指向本次构建的提交。完成后从 **Releases** 下载 ZIP。
