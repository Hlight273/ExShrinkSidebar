## Why

四向按钮常驻占用 Dock 空间，沿边拖动、换边和换屏又分属不同入口。用户已确认双端手柄原型，希望一次拖动就能看清并确定最终落点。

## What Changes

- 用两端对称点阵手柄替代四向按钮和原拖动条。保留编辑脚本入口，按实际控件占用重新计算容量。
- 在指针所在屏提示可用边，显示随目标 DPI、方向和容量变化的镜像，支持沿边移动、四角防抖、居中磁吸、跨屏及取消。
- 两端均可通过右键或键盘换边、换屏和居中。保留托盘换屏及单 Dock 限制。
- 保存一次确认的位置，区分手动偏移与自动居中；兼容旧记录，保存失败保留会话落点并提示。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `dock-sidebar`：双端手柄、布局容量、预览、菜单、显隐互斥与跨屏落点。
- `config-storage`：单条全局位置记录的居中语义、恢复及写入失败处理。

## Impact

涉及 MainWindow、DockPositionToggle、DockManager、DockState、ScreenHelper、配置模型与 ConfigManager、主题资源及中英文本。使用现有 WPF 与 Windows 适配，不引入第三方依赖。视觉基线为仓库根目录下的 `docs/ui-preview/dock.html`。

不提供自由浮窗、多 Dock、每屏位置历史或拖拽参数设置，不重做图标和编辑器，不改变动作执行逻辑。
