## Context

本变更从 P1 主题字典和 P2.1 最终原型继续。先确认当前工作树含 [资源入口](../../../../UI/Styles/Theme.xaml)、[界面指南](../../../../docs/WpfUiGuidelines.md)、[盘点](../../../../docs/WpfUiInventory.md)、[定稿](../../../../docs/ui-preview/fluent.html)、[样式](../../../../docs/ui-preview/styles/fluent.css) 和 [交互](../../../../docs/ui-preview/scripts/fluent.js)。这些基线可能尚未提交；缺失时先恢复正确工作树，不根据旧四方案 index.html 猜测实现。业务契约以主规格及本次增量为准，HTML 只决定视觉，不复制其模拟行为。

## Goals / Non-Goals

- 一套布局，两套配色，切换时保持视图和草稿。所有正式窗口均为原生 WPF。
- 不改配置模型、全树 ID、保存事件、动作执行、定位与 Hook。只预留配色扩展契约，不加载用户 XAML、脚本或任意外部主题。

## Decisions

1. 在 Asset/Themes/FluentDark.json 和 FluentLight.json 保存版本、稳定 ID 和语义色表。以定稿 palettes 为起点，将 menu、menuHover、menuSelected 等映射到现有 Brush.* 和 Color.* 键，覆盖弹层、文本、边框、禁用及拖拽状态。颜色区分 WPF 的 AARRGGBB 与 CSS 表示。两套键和类型一致，禁止以自由 JSON 键覆盖非颜色资源。字体、尺寸、间距、模板仍由 UI/Styles 管理。优先使用 WPF Resource 打包 JSON，避免依赖启动目录。
2. Script/Model/ThemeConfig.cs 描述有类型的主题数据，Script/Core/ThemeManager.cs 负责启动、校验、切换和偏好。App.xaml.cs 在创建首个窗口前加载；完整构建候选字典后在 Dispatcher 上替换专属合并字典，不清空应用资源或本地化字典。保留 Colors.xaml 作为设计时和异常兜底，正常运行以 JSON 为准。颜色消费者使用 DynamicResource 或 SetResourceReference，查漏静态画刷、Popup、NodeDragAdorner 缓存及重建窗口。无需重建配置会话。
3. 建议单独使用 %APPDATA%/ExShrinkBar/Config/appearance.json 存主题 ID。同目录原子写入，失败回滚并提示，不经 ConfigManager、ON_CONFIG_SAVED 或按钮配置迁移。启动异常与用户主动切换失败按增量规格分别处理。
4. 标题栏提供深浅色分段选择。正文 14、辅助 12、标题 20、常规输入高 36、卡片半径 8 DIP 为参考，优先保证最小窗口、英文、缩放可访问。操作图标参考 [Fluent 子集](../../../../docs/ui-preview/assets/fluent-icons.js)，转为 WPF 本地矢量并随附[许可](../../../../docs/ui-preview/assets/Fluent-LICENSE)。用户图标不换色；Dock 保留 72 DIP 图块、32 DIP 图标及名称。
5. Buttons、Inputs、Icons、ScrollBars 复用有键样式；保留 PART_ContentHost、PART_Popup、原生选择与失焦语义。三类下拉统一低饱和度底色与对勾，深浅选中色参考 #233747 和 #E8F3FC。保留方案搜索和草稿提交边界。去掉可见小标题后用本地化 AutomationProperties.Name 替代失效的 LabeledBy。
6. RootConfigCard 和 SubConfigView 联动调整握把及命中区域，核对 NodeReorderSession 的抓取偏移、整卡占位和滚动坐标，不保留左下角三角映射。保留拖拽取消、排序阈值、同级序号及鼠标释放逻辑。正式参数浏览继续使用系统对话框，不能接入模拟路径。

## Risks / Trade-offs

- 静态引用、绘制缓存和单文件资源可能只在切换或发布时失效，必须从实际产物逐项操作。既有发布实例不得终止，操作可能覆盖真实数据时等待隔离授权。
- 双语文案修改两个 resx 源文件并按工程流程生成访问器，不手改生成文件。每阶段保留可构建状态；回退只撤销本变更，旧版忽略独立外观偏好。
- 任务清单记录进度而非授权。尚未执行的检查保持未勾选，记录受阻条件；完成适用验证后才合并主规格并归档。
