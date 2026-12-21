# Debug WPF 自动化验收

`tests/DebugUi/` 仅链接进 Debug 工程。脚本从 `artifacts/bin/Debug/net8.0-windows/win-x64/` 启动依赖本机 .NET 8 Desktop Runtime x64 的程序，发布版不包含验收代码。

从仓库根目录运行，要求 Windows 桌面、完整 Visual Studio MSBuild 和 .NET 8 SDK。脚本自动定位 MSBuild、还原、构建并运行 win-x64 Debug，不依赖 Computer Use、桌面窗口枚举或真实用户配置。

```powershell
.\scripts\Test-WpfUi.ps1
.\scripts\Test-WpfUi.ps1 -Case themes
.\scripts\Test-WpfUi.ps1 -Interactive
```

也可直接运行刚构建的 Debug EXE，参数分别为 `--ui-test`、`--ui-test --case themes`、`--ui-test --interactive`。交互模式打开隔离的编辑器和展开的 Dock，Dock 在此模式有独立可选窗口入口，关闭编辑器退出，不生成自动判定。不要用 Release EXE 执行验收参数，它没有这个入口。

| 场景 | 自动核对 |
| --- | --- |
| themes | 实际主题画刷、草稿保留、偏好重载、锁文件回滚和损坏偏好回退 |
| editor | 组合展开收起、根节点增删与改名 |
| drag | 同级落点、取消、跨级拒绝、偏移与控件复用 |
| dropdown | 方案弹层、筛选、取消及切换草稿 |
| profiles | 行内新建、复制、重命名与复制标识 |
| details | 目录参数弹窗确认、取消及尺寸 |
| dock | 可用外边缘、跨屏切换、图标与横纵方向、四边显隐位置变化帧与终点、两端菜单、配置兼容、空方案与满容量计算、位置保存失败及重试、居中和自由镜像、预览尺寸以及快速跨 DPI 后关闭清理，记录实际 DPI |
| layout | 中英文、最小及常规尺寸、标题与操作区边界、可见本地化文本 |

自动运行遇首个失败即停止。脚本打印本轮路径，工作目录下 `artifacts/ui-tests/<时间-进程号-随机标识>/` 包含独立数据、`report.json`、`summary.md` 和 `screenshots/*.png`。退出码 0 为请求场景通过，1 为运行失败，2 为参数、初始化或报告错误，124 为超时。应用看门狗 90 秒，脚本上限 105 秒。不要提交运行目录。

截图由 RenderTargetBitmap 按实际 DPI 渲染，弹层单独取图。失败先检查报告中的 stage、error 及截图，再以单项重跑。视觉变更需要看图，非空像素不等于视觉正确。控件事件、排序会话和偏好重新加载分别不等于物理点击、系统拖放和新进程重启。原生文件选择器、真实 Hook、前台置顶及发布版仍按需单独验收。
