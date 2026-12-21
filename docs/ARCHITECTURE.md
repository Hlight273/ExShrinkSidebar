# 项目风格与架构

完整实现导航、状态所有权和生命周期统一维护在 [FrameworkArchitecture.md](FrameworkArchitecture.md)；AI 上下文选择流程见 [AIContextAndCodingWorkflow.md](AIContextAndCodingWorkflow.md)。本文保留产品风格与模块概览，不另行定义业务契约。

## 项目定位

已实现行为的权威规格见 [OpenSpec 主规格](../openspec/README.md)。本文说明架构与风格；修改行为时需同步维护对应主规格。

ExShrinkSidebar 是一个基于 `.NET 8` 与 `WPF` 的 Windows 桌面侧边栏 Dock 工具。

目标是提供一个靠屏幕边缘唤出的统一入口面板，用户通过配置定义入口按钮和动作链，并通过图形化编辑器维护这些配置。

## 当前产品风格

- 平台：Windows 桌面应用
- 技术栈：WPF
- 视觉方向：
  - 深灰背景
  - 蓝色主强调色
  - 图标按钮尽量保持简洁、弱边框、浅灰图标
- 交互方向：
  - 靠边自动滑入滑出
  - 单入口点击触发动作链
  - 树形编辑器维护组合动作

## 目录结构

- `src/ExShrinkSidebar/Resources/`
  - 图标、图片、资源文件、本地化资源。
- `src/ExShrinkSidebar/Core/`
  - 停靠控制和事件系统。同级 `Services/` 管理配置、动作和主题，`Models/` 保存模型，`Platform/` 提供 Windows 适配。
- `src/ExShrinkSidebar/UI/`
  - 主窗口、编辑器窗口、各类 WPF 视图与 ViewModel。

## 核心模块

### 1. 侧边栏与停靠

- `src/ExShrinkSidebar/Core/Dock/DockManager.cs`
  - 负责屏幕边缘停靠、滑入滑出、窗口位置控制。
- `src/ExShrinkSidebar/Core/Dock/DockState.cs`
  - 维护当前 Dock 状态。
- `src/ExShrinkSidebar/Platform/ScreenHelper.cs`
  - 提供屏幕边界与方向辅助能力。

### 2. 配置管理

- `src/ExShrinkSidebar/Services/ConfigManager.cs`
  - 负责配置读取、保存、克隆、规范化。
  - 负责新节点 ID 分配与兼容迁移。
- `src/ExShrinkSidebar/Models/ButtonConfig.cs`
  - 定义入口配置、动作节点、动作参数结构。

### 3. 动作执行

- `src/ExShrinkSidebar/Services/BtnCfgLogicRunner.cs`
  - 先把配置树展开成顺序动作列表。
  - 再按顺序执行叶子动作。
  - 当前支持：
    - `OpenFolder`
    - `Execute`
    - `Notepad`
    - `Combine`

### 4. 图形化配置编辑器

- `src/ExShrinkSidebar/UI/Views/EditConfigView/AddConfigPanel.xaml`
  - 编辑器主窗口。
- `src/ExShrinkSidebar/UI/Views/EditConfigView/SubConfigView.xaml`
  - 树节点组件。
- `src/ExShrinkSidebar/UI/Views/EditConfigView/NodeDetailWindow.xaml`
  - 额外参数面板。

当前编辑器原则：

- 树节点只负责结构编辑：
  - 类型
  - 名称
  - 功能摘要
  - 展开/删除/新增子节点
- 复杂参数统一在详情面板中维护。
- 打开编辑器后先编辑工作副本，保存时再写回正式配置。

## 本地化策略

- 资源文件位于：
  - `src/ExShrinkSidebar/Resources/Strings/StringResources.resx`
  - `src/ExShrinkSidebar/Resources/Strings/StringResources.en-US.resx`
- 枚举文本通过 `Description + ResourceManager` 获取。
- UI 代码文本统一通过：
  - `src/ExShrinkSidebar/Localization/UiTextCatalog.cs`
- 该类负责：
  - 定义资源 key
  - 提供回退文案
  - 尽量避免继续在逻辑代码中硬编码中文

## 当前代码风格约定

- 优先保持模块职责单一。
- 配置模型尽量集中在 `Models`。
- 纯 UI 交互逻辑尽量放在对应视图代码后置中。
- 复杂字符串优先走本地化 key，不直接写死在逻辑代码里。
- 资源图标统一放在 `src/ExShrinkSidebar/Resources/Icons/`。

## 后续建议

- 给编辑器补 ViewModel 分层，逐步减少 CodeBehind 体积。
- 给配置读写、动作展开、节点操作增加测试。
- 为动作失败和参数非法情况补用户可见的错误提示。
- 当前支持通过托盘将单个 Dock 切换到不同显示器；后续若支持每屏独立 Dock，应进一步拆分窗口定位与资源管理器窗口重排策略。
