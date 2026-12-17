## Why

P2.1 Fluent Pro 已确认，但目前只有 HTML 预览能切换外观。正式 WPF 的固定颜色、三角手柄和节点字段排列仍与定稿不同，需要在保留动作、配置和停靠行为的前提下统一。

## What Changes

- 以 [Fluent Pro 定稿](../../../../docs/ui-preview/fluent.html) 为视觉基准，仅提供 Dark（默认）和 Light。编辑器标题栏即时切换，独立记忆选择。JSON 定义配色，WPF 保留布局和模板。
- 取消卡片标题，握把后展示根编号徽章或层级路径，摘要改为行内状态和悬浮提示，功能在名称之前，压缩字号并统一方形图标按钮，保留摘要与无障碍名称；根子节点统一六点握把。三类下拉共享细边框、主题选中底色和对勾。
- 将同一视觉体系应用于方案管理、参数窗口、关闭提示及 Dock；保留项目真实图标与文本。
- 不引入浏览器、第三方控件框架、用户主题编辑器、主题导入、跟随系统或多布局切换。原型导航、模拟数据和重置按钮不迁入产品。

## Capabilities

### New Capabilities

- `appearance-themes`：内置主题、运行时切换、独立偏好、失败回退及跨窗口一致性。

### Modified Capabilities

- `config-editor`：修改主题、拖拽手柄与快照、下拉反馈，新增配置行排布要求。
- `dock-sidebar`：明确主题切换时图标、标题和停靠行为的保留要求。

## Impact

影响 App 启动、UI/Styles、UI/Views、主题模型与资源、双语文案、工程打包及文档。不改变 config.json、旧字段迁移、动作执行顺序、Dock 算法或 WinForms 托盘行为。

## 跨会话续接

从仓库根目录执行 `openspec instructions apply --change adopt-fluent-pro-themes --json`，读取返回的全部 contextFiles 和仓库规则。按 [任务清单](tasks.md) 首个未完成项续接，实施前核对工作树与授权。每次交接记录实际完成项、验证证据与阻碍。提案就绪不代表已批准编码或已交付。
