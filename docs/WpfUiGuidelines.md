# ExShrinkSidebar WPF 界面指南

适用于配置编辑器、方案管理、节点详情和 Dock 的 WPF 部分。构建、发布、授权与数据保护以 [AGENTS.md](../AGENTS.md) 为准。执行流程见 [wpf-ui-delivery](../.agents/skills/wpf-ui-delivery/SKILL.md)。

## 主题资源契约

改动后优先运行 [Debug 自动化验收](DebugUiAcceptance.md)，检查真实模板的渲染截图和控件断言，不能只核对绑定源或 HTML 预览。

[Theme.xaml](../src/ExShrinkSidebar/UI/Styles/Theme.xaml) 是基础资源入口，布局与设计时基线维护在下列字典。原生 WPF 与项目自有控件是默认组件范围，不套用第三方属性或引入全局隐式样式。

| 字典 | 类型与示例 | 使用边界 |
| --- | --- | --- |
| [Colors.xaml](../src/ExShrinkSidebar/UI/Styles/Colors.xaml) | SolidColorBrush：`Brush.Field.Border`；Color：`Color.Dock.Glow` | 画刷用于背景、文字和描边，效果的 Color 属性不能传画刷 |
| [Typography.xaml](../src/ExShrinkSidebar/UI/Styles/Typography.xaml) | FontFamily、FontWeight、Double：`Font.Editor`、`FontWeight.Heading`、`FontSize.Body` | 继承正文，局部只声明确有差异的层级 |
| [Spacing.xaml](../src/ExShrinkSidebar/UI/Styles/Spacing.xaml) | Thickness、CornerRadius：`Padding.Card`、`Margin.ActionGap`、`Radius.Field` | 内外边距与圆角不可混用 |
| [Sizes.xaml](../src/ExShrinkSidebar/UI/Styles/Sizes.xaml) | Double：`Size.Field`、`Size.Icon.Node` | WPF 逻辑尺寸，单位 DIP；不替代停靠和拖动算法参数 |

- 资源按“类型.用途.状态”命名，省略不需要的层级。先按控件和状态查键；同值且应同步变化才共用。保留既有公共键，改名须同步所有消费者。历史差异见[迁移盘点](WpfUiInventory.md)。
- 运行时颜色必须使用 `DynamicResource` 或 `SetResourceReference`，同步维护 `src/ExShrinkSidebar/Resources/Themes/FluentDark.json`、`FluentLight.json` 和 `Colors.xaml` 的键、类型及深色回退值。固定尺寸等非颜色资源用 `StaticResource`；共享样式跨字典取主题值沿用 `DynamicResource`，模板从控件接收属性用 `TemplateBinding`。不要在基础字典反向引用窗口或控件样式。
- C# 依赖属性可用 `SetResourceReference`，取消局部覆盖用 `ClearValue`；一次性绘制从所属元素 `FindResource` 取正确类型。共享画刷不可就地改色。保留透明命中面、零值、网格比例、单处布局偏移、路径坐标和拖拽几何。
- 公共模板放在对应控件字典。专用缩放手柄、拖拽区域等依赖局部结构的模板留在视图，视觉值仍引用主题。焦点、捕获、定位可留在视图，业务提交和持久化不由模板触发时机决定。

## 视觉预览与转译

1. 新界面或明显改版先在 `docs/ui-preview/` 交付可离线打开的 HTML，使用本地 CSS、必要的少量脚本和假数据。原值迁移、局部修正可跳过。预览页面和脚本不参与应用构建；转换使用的 Fluent 图标许可作为资源打包。
2. 从上述字典取值，键按点分段转小写并将驼峰拆成短横线，例如 `Brush.Field.BorderHover` 对应 `--brush-field-border-hover`。记录原键映射，禁止另建独立色板。WPF 的 AARRGGBB 转为 CSS RRGGBBAA，Thickness 左上右下转为上右下左；100% 缩放下用 1 CSS px 近似 1 DIP。
3. 用 Grid 和不换行的 Flex 表达 WPF 网格和线性布局。展示普通、悬停、按下、选中、焦点、禁用、错误及长文本状态；不依赖浏览器专属滤镜。视觉确认后按原键转回 XAML，新增值先进入主题。
4. 数据密集的新视图使用 `mc:Ignorable="d"` 和 `d:DataContext` 提供设计时样例，避免构造真实配置、Hook 或动作服务。最终在 WPF 中核对排版、弹层与输入，按下表验收。

## 视觉与复用

- 编辑器使用 Fluent Pro 深浅主题：底色区分层级，蓝色强调焦点和主操作。对齐同一行的输入、文字和图标；悬停、按下、禁用、选中和校验失败不应挤动布局。重要状态不能只靠颜色区分。
- 为长名称保留伸缩空间和全文提示，操作区宽度稳定。检查最小窗口、滚动条出现、中英文切换及 DPI 放大后的遮挡、裁切和命中区。
- 先查 [应用资源入口](../src/ExShrinkSidebar/App.xaml) 和 [主题](../src/ExShrinkSidebar/UI/Styles/Theme.xaml)、[按钮](../src/ExShrinkSidebar/UI/Styles/Buttons.xaml)、[输入和下拉](../src/ExShrinkSidebar/UI/Styles/Inputs.xaml)、[图标](../src/ExShrinkSidebar/UI/Styles/Icons.xaml)与[滚动条](../src/ExShrinkSidebar/UI/Styles/ScrollBars.xaml)。仅外观相同优先使用有键样式；结构相同再考虑模板；确有重复状态与交互才提取控件。不要把单个业务窗口的规则放进共享控件。
- 共享资源使用明确的键和依赖顺序，避免无意覆盖其他窗口。模板保留原生内容宿主、弹层、键盘焦点及无障碍语义，例如 TextBox 的 PART_ContentHost 和 ComboBox 的 PART_Popup。

## 图标与发布

- 动作类型使用 `Resources/ButtonIcons/*.ico`，在 `ButtonConfigDefine.TypeIconMap` 注册文件名，统一经 `ResHelper.GetExConfigTypeIconPath` 解析。Dock 传节点以保留自定义图标，类型选择器和布局标题传类型。
- 静态工具图标优先使用 `Resources/Icons/{Common,Editor,Workspace}/` 下的独立透明 PNG。单色图标用 [Icons.xaml](../src/ExShrinkSidebar/UI/Styles/Icons.xaml) 的 ImageBrush 作为 OpacityMask，透明度定义形状，主题画刷决定颜色。替换时建议使用 64×64 透明底图片，避免不透明背景显示成色块。简单控件几何和动态画布可保留矢量绘制。
- 纯图标按钮提供本地化 ToolTip 和 AutomationProperties.Name；确认、取消、删除需有不同的可辨识图形。
- 在 DataTemplate、ControlTemplate 和弹层内显式引用图标样式。检查 Path 的尺寸、Stroke 或 Fill、绑定来源及对比度；遮罩检查图片 URI、前景和透明度。确认禁用与正常状态都能辨识。
- 对照 [工程文件](../src/ExShrinkSidebar/ExShrinkSidebar.csproj) 区分 WPF Resource、编译的 XAML 字典和运行时 Content。单文件内嵌资源不能只靠目录清单判断，必须进入发布版目标窗口查看。资源存在、图形实际被绘制、按钮响应是三个不同结论。

## 数据与交互

- 区分正式配置、会话草稿、行内临时输入和焦点等视觉状态。输入应绑定到可写草稿属性；要求立即确认时显式指定更新时机，例如 TwoWay 和 UpdateSourceTrigger=PropertyChanged。取消不应把输入写回源对象。
- Loaded、IsVisibleChanged 可用于聚焦、全选和布局。业务提交从草稿读取，不依赖输入框实例是否存在。按稳定标识定位编辑目标，过滤后的行号不能直接用作原列表索引。
- 鼠标确认与 Enter 共用校验和提交，取消与 Esc 共用放弃逻辑。明确弹层、行和窗口的按键优先级；一次输入只处理一次。重名、空白或写入失败保留草稿并说明修正办法。
- 下拉框只维护一个展开状态。搜索不改变已选项，点击同一入口再次收起。保留原生选择与失焦行为，避免弹层刚关闭又被点击事件强制打开。
- 模板重建、语言切换和窗口关闭时检查事件订阅、鼠标捕获、计时器及旧视图引用。UI 更新遵循 Dispatcher 线程边界。

## 按改动选择验收场景

| 改动 | 实际操作与通过条件 |
| --- | --- |
| 图标与按钮 | 检查普通、悬停、禁用和编辑状态；逐个点击可用入口，核对图标、命中区与实际结果。 |
| 行内编辑 | 分别新建、复制、重命名；输入后不失焦直接点击确认，再用 Enter 验证。重名和空白有提示，修正后可重试；取消和 Esc 不改变源数据。 |
| 方案列表 | 搜索、滚动、切换后核对目标，重开窗口检查是否重复响应；排序和删除仅在安全且获授权的条件下验证。 |
| 下拉框 | 方案、功能类型、目录角落分别验证重复点击、外部点击、Esc 和选择。只有方案需要搜索，过滤不切换方案。 |
| 配置会话 | 检查行内确认只改草稿；放弃不改正式数据。经授权在隔离环境验证保存、失败重试、Dock 刷新与重启。 |
| 共享资源与发布 | 核对所有引用窗口的中英文、最小尺寸和适用 DPI；从实际发布目录启动并重复原问题操作。 |

记录示例：发布版管理窗口中点击复制行的确认按钮，预期新增一份独立草稿且退出编辑态。若只核对了资源清单，记录“资源检查通过；点击及显示未执行”，不要写“发布版已修复”。
