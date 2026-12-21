# WPF 主题迁移盘点

2026-12-16 的 P0 快照，用于复查 P1 原值迁移，不作为第二份主题定义。当前值以 [Theme.xaml](../src/ExShrinkSidebar/UI/Styles/Theme.xaml) 的四个字典为准，使用方式见[界面指南](WpfUiGuidelines.md)。

## 迁移前基线

应用入口 [src/ExShrinkSidebar/App.xaml](../src/ExShrinkSidebar/App.xaml) 合并五个字典。下表覆盖当时 UI 目录内全部 15 个 XAML；仅统计十六进制颜色出现次数、显式字号和圆角字面量，不计继承值、命名色、资源引用或模板绑定。原 Theme 另有 5 DIP 的字段圆角和 16,9 的操作内边距资源。

| 文件 | 色值次数 | 字号（DIP） | 圆角（DIP） |
| --- | ---: | --- | --- |
| [Buttons.xaml](../src/ExShrinkSidebar/UI/Styles/Buttons.xaml) | 14 | 无 | 6、4 |
| [Icons.xaml](../src/ExShrinkSidebar/UI/Styles/Icons.xaml) | 0 | 无 | 无 |
| [Inputs.xaml](../src/ExShrinkSidebar/UI/Styles/Inputs.xaml) | 19 | 无 | 4、5、6 |
| [ScrollBars.xaml](../src/ExShrinkSidebar/UI/Styles/ScrollBars.xaml) | 1 | 无 | 6 |
| [Theme.xaml](../src/ExShrinkSidebar/UI/Styles/Theme.xaml) | 4 | 无 | 无 |
| [AddConfigPanel.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/AddConfigPanel.xaml) | 12 | 12、14 | 10、0,0,10,10 |
| [EditorClosePrompt.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/EditorClosePrompt.xaml) | 0 | 无 | 无 |
| [NodeDetailWindow.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/NodeDetailWindow.xaml) | 2 | 16 | 6 |
| [ProfileManagerWindow.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/ProfileManagerWindow.xaml) | 13 | 13、16、12 | 8、6、4 |
| [RootConfigCard.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/RootConfigCard.xaml) | 6 | 11 | 10 |
| [SubConfigView.xaml](../src/ExShrinkSidebar/UI/Views/EditConfigView/SubConfigView.xaml) | 12 | 12、11 | 4 |
| [AddConfigButton.xaml](../src/ExShrinkSidebar/UI/Views/MainWindow/AddConfigButton.xaml) | 0 | 12 | 无 |
| `DockPositionToggle.xaml`（历史控件，已移除） | 2 | 无 | 无 |
| [IconButton.xaml](../src/ExShrinkSidebar/UI/Views/MainWindow/IconButton.xaml) | 0 | 10 | 无 |
| [MainWindow.xaml](../src/ExShrinkSidebar/UI/Views/MainWindow/MainWindow.xaml) | 2 | 无 | 5 |

## 重复与差异

- 共 87 处十六进制颜色，65 种写法。子节点图形 5 处共用 `Brush.Node.Icon`，窗口四角共用 `Brush.Editor.ResizeGrip`。下拉激活、键盘焦点和拖动快照描边虽同色，分别保留语义键。
- 相同的 32 DIP 分别用于输入高度和方案图标按钮；节点、方案、管理入口和描边图标原为 14、15、16、20 DIP。P1 不将它们取整为同一尺寸。正文、方案管理和 Dock 也不强制统一字号。
- [节点选中](../src/ExShrinkSidebar/UI/Views/EditConfigView/AddConfigPanel.Profiles.cs)原有 1 处直接配色，[拖动绘制](../src/ExShrinkSidebar/UI/Views/EditConfigView/NodeDragAdorner.cs)有 4 处。改为选中背景资源引用和绘制时查找画刷，保留原有清除、裁剪、透明度和命中逻辑。
- 保留透明命中面、窗口尺寸、树缩进和拖动阈值等结构参数。局部缩放手柄、方案行和 Dock 方向模板未移动。未引入运行时换肤或更改配置格式。

## 后续视觉验收

对比编辑器、关闭提示、节点详情及方案管理的文字和按钮，检查三个下拉入口、弹层、滚动条、选中恢复、拖动快照与落点；再查 Dock 横纵布局和方向控件。覆盖中英文、最小窗口和 DPI 放大。HTML 视觉稿与 WPF 实际操作分别记录，不把静态等值核对视为运行验收。
