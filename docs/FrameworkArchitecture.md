# ExShrinkSidebar 框架架构

## 定位与边界

这是当前 WPF 程序的实现导航，不是另一个业务规格副本。业务契约见 [主规格索引](../openspec/README.md)，工作流程见 [AIContextAndCodingWorkflow.md](AIContextAndCodingWorkflow.md)，验证命令见 [AGENTS.md](../AGENTS.md)。视觉风格见 [ARCHITECTURE.md](ARCHITECTURE.md)。

本项目采用 WPF 视图/code-behind、核心管理器、配置模型与 Windows 平台适配；并非完整 MVVM，也没有游戏项目的服务端、客户端、Context 或实体模块框架。不要为了迁移文档强行引入这些层级。

## 启动与退出

- `src/ExShrinkSidebar/App.xaml` 使用 `OnExplicitShutdown`；主窗口关闭不等于主动退出应用。
- `src/ExShrinkSidebar/App.xaml.cs` 的 OnStartup 选择初始语言、初始化 ThemeManager、请求顶部停靠、创建主窗口和托盘并显示窗口。顶部是否可用仍由 DockState 校验。
- MainWindow Loaded 时创建 DockManager、布局并刷新按钮；显示器改变时 App 重建主窗口。
- 托盘退出先请求关闭编辑器，编辑器关闭后才调用 Shutdown。App 释放 NotifyIcon，主窗口 Cleanup 释放 DockManager 的动画、Hook 和相关窗口订阅。

排查窗口重建时同时检查旧实例清理和新实例订阅，不能仅检查新窗口是否显示。

## 模块职责

| 模块 | 当前职责与入口 |
| --- | --- |
| `src/ExShrinkSidebar/UI/Views/MainWindow/` | Dock 布局、入口显示、拖动与点击 |
| `src/ExShrinkSidebar/UI/Views/EditConfigView/` | 配置工作副本的树编辑及详情面板 |
| `src/ExShrinkSidebar/UI/Views/ContextMenu/` | 托盘菜单、语言和显示器选择 |
| `src/ExShrinkSidebar/UI/ViewModels/Common/` | 窗口基类、绑定及清理辅助 |
| `src/ExShrinkSidebar/Core/` | Dock 状态与控制、事件总线 |
| `src/ExShrinkSidebar/Services/` | 配置管理、动作执行和主题管理 |
| `src/ExShrinkSidebar/Models/` | AppConfig、ButtonConfig、动作与角落枚举、DockModel |
| `src/ExShrinkSidebar/Platform/` | 全局 Hook、屏幕和 Explorer/Windows 适配 |
| `src/ExShrinkSidebar/Localization/`、`src/ExShrinkSidebar/Resources/Strings/` | 文本 key、资源与区域设置 |

局部视图交互可保留 code-behind；跨视图规则放入适当核心模块或 ViewModel。平台细节优先放在已有适配位置，不在多个视图复制 COM/Win32 调用。

## 停靠与显示器

预览宿主在 `HwndSource.DpiChanged` 中将事件标为已处理，避免 WPF 默认定位激活提示层或镜像，导致原窗口失焦取消拖动。宿主保留初始 DPI，预览内容按指针所在屏的缩放与宿主缩放之比做布局变换，外层物理矩形仍由无激活的原生定位控制。正式 Dock 不拦截该事件。

应用在模块初始化时通过 Windows Forms 的 `Application.SetHighDpiMode` 设置进程级 `PerMonitorV2`，早于 WPF 窗口创建，清单不再重复声明 DPI 模式。拖动时以起始布局方向为准：同方向的自由镜像和吸附候选按目标物理尺寸换算同一抓取点，只在横纵互换时改用目标长度的一半。居中磁吸和边界限位在抓取点换算后生效。

`DockState` 持有一个活动屏幕、边缘及会话位置，校验目标设备和边缘连接情况，一次发布 ON_DOCK_MODEL_CHANGED。`DockManager` 订阅 HookManager 合并派发的最新鼠标位置。显隐期间按 WPF 渲染帧和实际经过时间缓动，每帧仅提交变化后的物理位置，避免重复调整尺寸和置顶层级；结束后释放帧订阅并同步 WPF 坐标。

MainWindow 管理双端手柄、菜单、鼠标捕获和取消生命周期。拖动期间暂停 DockManager 的鼠标显隐与动画，按 WPF 渲染帧采样最新物理坐标，独立轮询取消输入并低频复核屏幕拓扑，松手提交前再次完整校验。DockDragSession 在会话内缓存屏幕缩放、可用边和按需计算的布局，在目标屏幕相对 DIP 坐标中计算四角滞回、居中吸附和落点。DockDragPreview 创建鼠标穿透、无激活的临时窗口，同屏复用辅助线和居中标记，同尺寸移动只更新镜像位置；确认时释放捕获和预览后再发布位置，跨屏仅重建一次主窗。

DockLayout 为正式 Dock 与镜像提供统一的横纵布局、容量、目标 DPI、尺寸以及物理矩形。沿边长度按至少五个用户位、两端各 24 DIP 手柄、编辑入口和实际内距计算，受屏幕方向长度 90% 约束。DockChrome 共用图文、手柄和主题资源；跨 DPI 预览采用 HwndSource 承载 WPF 视觉内容，创建 HWND 时直接指定无激活、鼠标穿透样式和目标物理矩形，避免 WPF Window 显示及尺寸同步时触发失焦、失捕。缩放变更时合并异步校正，拖动期间的取消及松手在本轮渲染结束后处理，避免定位时关闭窗口。按下和松手使用各自输入事件中的物理坐标，快速拖动也可按实际位移计算候选。移除镜像后忽略晚到的 DPI 通知。异常堆栈保存在配置目录的 dock-preview-error.log。

松手或菜单确认时保存一条全局 dockPlacement，包含显示器设备名、边缘、相对屏幕起点的 DIP 偏移和可选 autoCenter。手动位置限位，居中位置按最新布局重新计算。位置提交只使用正式树，方案提交读取最新会话位置；写入失败保留本次会话位置并提供菜单重试。首次启动仅恢复可用的屏幕和边缘，显示器热插拔的常规恢复仍有限制。

排查入口：DockState → MainWindow.updateView → DockManager；入口缺失先检查根列表位置、容量与缩放，不应首先怀疑配置丢失。

## 配置所有权与保存

`ConfigManager.Instance.Config` 是正式内存配置，JSON 由 ResHelper 定位到 `%APPDATA%/ExShrinkBar/Config/config.json`。ConfigManager 负责加载、规范化、克隆和保存；序列化字段在 ButtonConfig 定义。

编辑器持有 CloneConfig 的工作副本，正式配置仅在 UpdateAndSave 时更新。规范化重建父引用、补集合与参数、兼容旧 script 目标；Parent/IsExpanded 不持久化。新增编辑器节点使用 ReserveNextId，不能用根列表最大 ID 替代全树预留。

版本 2 按 profiles 数组顺序保存方案，activeProfileId 引用活动 GUID。所有方案共用节点 ID 空间；复制方案或子树时递归重新编号。旧 buttons 树在内存迁移，首次写入前保留 config.v1.bak。不可读或未知结构进入写保护。UpdateAndSave 将独立快照写入同目录临时文件并刷新，原子替换成功后才发布正式对象和 ON_CONFIG_SAVED。文件系统不支持替换时不降级为覆盖。旧动作持有触发时的树。

## 编辑器与配置链路

```text
AddConfigButton 或托盘通过 App.OpenEditor 打开或激活唯一编辑器
→ AddConfigPanel.Init / CloneConfig
→ SubConfigView 修改树、名称、类型；NodeReorderSession 处理即时同级落点与排序提交
→ NodeDetailWindow 确认参数写回工作副本
→ 保存：UpdateAndSave → ON_CONFIG_SAVED → MainWindow 刷新
```

方案、节点类型和目录角落共享 src/ExShrinkSidebar/UI/Styles/Inputs.xaml 的 EditorDropdown 模板，展开状态由 ComboBox 管理。ProfileManagerWindow 负责列表内命名、复制、删除、搜索与排序。

src/ExShrinkSidebar/App.xaml 先加载 [Theme.xaml](../src/ExShrinkSidebar/UI/Styles/Theme.xaml) 聚合的颜色、排版、间距和尺寸，再合并图标、按钮、输入和滚动条字典。视图、节点选中背景和拖拽绘制共用这组资源；依赖方向与预览映射见 [WPF 界面指南](WpfUiGuidelines.md)。树和方案列表在各自作用域启用滚动条模板。

RootConfigCard 的根 Border 是拖拽容器，其 Tag 指向同一张卡片里的节点视图。详情窗口从独立参数草稿提交，EditorClosePrompt 只返回保存选择。

AddConfigPanel 处理节点删除和拖拽会话；按方案保留选中节点、滚动和展开状态。保存全部草稿后继续编辑；有修改时关闭或托盘退出须先选择保存、放弃或取消。编辑会话存在时托盘只能查看正式方案，关闭后允许立即提交选择。Dock 根据活动方案按钮数调整沿边长度并限位，按根列表顺序截取容量，旧 dockDisplayOrder 仅兼容保存，不补齐、不排序、不筛选或去重。节点详情的确认仍只写工作副本，不独立持久化。

节点拖拽由 AddConfigPanel 管理自动滚动生命周期：定时读取系统指针位置并转换为内容视口坐标，在上下边缘按距离调整滚动速度；离开视口停止位移，结束、取消拖拽或关闭窗口停止定时器。滚动条轨道使用独立透明模板与横纵翻页命令，避免系统按钮悬浮样式干扰编辑器外观。

拖拽视觉采用 WPF 原生拖放与 NodeDragAdorner：开始时生成节点自身行的内存快照，原节点完整隐藏并保留占位（根节点包含整张卡片），通过渲染帧更新预览位移。Adorner 不参与鼠标命中，目标描边独立绘制并包围完整节点，展开组合包含子树，不再显示插入横线。NodeReorderSession 按同级节点当前完整边界立即确定落点，坐标随滚动转换，不包含延迟、让位动画或目标副本。松手后同步移动列表项和同一个现有控件，并更新握把右侧的层级编号（根徽章按两位补零，子项沿父路径递归刷新），不清空重建整树；根列表与各子列表独立从 1 编号，序号不写入配置。取消时不修改顺序。结束时移除悬浮层与渲染订阅。排序只能从专用手柄启动：根配置与子配置共用 SubConfigView 行左侧六点握把、鼠标捕获及阈值逻辑，抓取点以节点自身行坐标为准。正文和其他控件不触发排序，手柄提供中英文提示。

编辑器采用 Fluent Pro 深浅双主题：窗口与卡片通过底色区分层级，输入框和类型选择器（含弹出选项）使用共享主题模板，子配置通过缩进与细竖线建立层级。蓝色用于焦点、悬浮、拖拽和保存主操作，新增按钮使用次要样式；行内按钮默认透明，删除悬浮使用警示色，状态标签使用名称框内的独立内容槽。模板保留 WPF 内容宿主、弹出层及原有事件处理，布局变化不改变配置工作副本与同级排序规则。

标题栏与托盘共用 App.ChangeLanguage，切换时刷新菜单并通知编辑器。主编辑器使用编辑图标和本地化短标题，四角透明热区保留拉伸能力。参数窗口复用编辑器圆角与边框，关闭按取消处理。节点类型选项和选中框共享图文模板，使用内置类型图标，不读取节点自定义图标。

新增字段需同时检查模型默认值、兼容规范化、编辑器绑定、摘要、保存刷新和相关规格，不能只加一个输入框。

## 动作执行与平台适配

`IconButton` 点击调用 `BtnCfgLogicRunner.Run`，后台任务先递归展开 Combine，再调用叶子动作。Execute/Notepad 使用 Shell 启动，OpenFolder 委托 ExplorerWindowHelper 打开目录并尽力重排窗口。

桌面布局是独立根动作。BtnCfgLogicRunner 在普通动作展开前仅对 DesktopLayout 分发到应用级 DesktopLayoutManager。窗口存于 desktopLayout.Windows，以独立 GUID 标识，不使用 logicChain、动作节点 ID 或普通目录参数。LayoutDraft 持有窗口记录、几何和操作历史，确认后仅更新父草稿。WindowLayoutEngine 在画布、捕获和实际放置之间共用工作区物理坐标换算。

DesktopLayoutManager 按方案 GUID 和根 ID 维护会话，在 UI 调度线程协调显式共享、互斥、目标归属和提交版本，在后台发现及启动目标。成功保存后才解除失效绑定；Dock 重建不释放会话。DesktopWindow 复核进程和窗口标记；HiddenWindows 独立保存本机恢复记录，不持久化启动参数。管理能力不包含关闭窗口或结束进程。

布局按列表顺序发起请求，不同路径独立等待窗口登记与放置，同路径串行认领以防重复接管。普通窗口等待还原后定位，短时回读实际矩形，最多额外纠正两次，仍有偏差时提示。被收起打断或未完成的放置在恢复时重试；成功放置后默认保留用户临时位置。布局编辑器、布局设置、窗口参数和桌面拾取共用 LayoutCaption，使用 WindowChrome 保留系统拖动和缩放。

ConfigManager 在新建编辑会话和执行布局命令前按文件内容检查外部更新。启动与重载共用 ParseConfig 校验，成功后协调会话并通知 Dock；旧草稿通过外部版本和保存前文件比对防止覆盖。布局命令以方案 GUID 和根 ID 重新定位目标，几何变化标记 PendingPlacement，收起时保留，成功应用后清除。设置类窗口保留 Owner 并采用 CenterScreen，避免偏移父窗影响初始位置。

后台动作不是外部进程完成队列；步骤返回 false 不终止后续调用，未被单步捕获的异常由外层处理。新增动作需同步类型、执行分支、参数 UI、摘要、本地化、图标映射和规格。

目录动作按序异步等待。ExplorerWindowHelper 先按窗口类筛选，再通过 ShellWindows 匹配目录。未命中时，本地固定盘目录优先调用 Shell 的 explore 动词，其他路径或动词启动失败时使用 explorer.exe。仅启用放置的新窗口请求在 WPF 消息线程注册和释放 WinEvent 监听，回调只唤醒后台查询。后台以退避重试补偿漏报和路径登记延迟，确认新增窗口路径后立即定位，短时复核一次。约五秒的查找预算不限制单次 COM 调用耗时。

COM 依赖决定了完整 MSBuild 的构建要求。不要为使 dotnet build 通过而删掉 SHDocVw 引用，也不要把 Explorer 重排写成必然成功。

## 事件与线程生命周期

`src/ExShrinkSidebar/Core/Events/EventMgr.cs` 的 EVENT 使用事件名和参数类型进行进程内通知。emit 获取监听副本并在调用线程依次执行，没有自动切换到 WPF Dispatcher。后台通知更新 UI 时必须明确线程切换。

监听者负责释放订阅；窗口基类使用 Cleanup/targetOff，编辑器显式 off。新增 lambda 或长期订阅时核对真实委托 Target 与释放方式，不假设全部捕获闭包都会被窗口清理。事件处理异常当前写入 Debug，不代表上层获得可靠的失败反馈。

## 本地化与资源

[ThemeManager](../src/ExShrinkSidebar/Services/ThemeManager.cs) 在首窗创建前按独立的 `appearance.json` 选择内置 [Dark](../src/ExShrinkSidebar/Resources/Themes/FluentDark.json) 或 [Light](../src/ExShrinkSidebar/Resources/Themes/FluentLight.json)。[ThemeConfig](../src/ExShrinkSidebar/Models/ThemeConfig.cs) 只描述版本、标识和语义颜色。Colors.xaml 既是设计时与异常深色基线，也是键及类型白名单。候选资源完整校验后在应用 Dispatcher 上替换专属合并字典，不清空本地化资源或重建编辑器。切换时同目录准备偏好文件，替换失败恢复上一字典并提示；不调用 ConfigManager 保存或发送配置事件。

LocalizationHelper 应用区域设置；UiTextCatalog 和中英文 resx 提供文本。托盘切换语言发出 ON_LANGUAGE_CHANGED，订阅者刷新文本。显示器菜单仍有中文硬编码，参数详情窗口不保证即时语言刷新。

WPF 打包图标与运行时文件用途不同：`src/ExShrinkSidebar/Resources/Icons/`、`src/ExShrinkSidebar/Resources/Textures/` 按 Resource 使用，`src/ExShrinkSidebar/Resources/ButtonIcons/` 通过 TargetPath 保持 `Asset/Resource/ButtonIcons/` 运行时路径，资源生成器保留 `ExShrinkSidebar.Asset.Properties` 基名。新增资源核对 Build Action、路径、发布输出；Designer 文件从 resx 重新生成。

## 构建发布与验证入口

[Debug 验收入口](DebugUiAcceptance.md) 在 App 初始化主题和配置之前分流。UiAcceptance 持有真实窗口，在 Dispatcher 上操作控件并渲染截图。ResHelper 重定向到每轮独占目录，BtnCfgLogicRunner 拒绝外部动作，DockManager 跳过 Hook 并展开。正常启动不启用隔离，Release 不编译验收分支。

构建、发布命令和验证矩阵统一维护在 AGENTS.md。`scripts/Publish-Windows.ps1` 供本地和 GitHub Actions 共用，在 `artifacts/packaging/` 持锁暂存。Full 压缩自包含程序集，Lite 依赖共享桌面运行时；两者使用独立输出，均不裁剪。两版通过单文件检查并压缩成功后整体更新 `dist/windows-x64/`。工作流核对发布标签与构建提交，再上传两份 ZIP；旧工程布局仅重发原版。Visual Studio 和直接调用 MSBuild 的发布路径为 `dist/visual-studio/windows-x64/`。编译验证、规格校验和 Windows 运行验收是三类不同证据。

尚未落实为保证的能力包括完整自动化回归、配置事务保存、每屏独立 Dock 和统一动作错误反馈。不要把架构建议当作已实现功能。
