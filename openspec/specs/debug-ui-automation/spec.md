# debug-ui-automation Specification

## Purpose
定义仅在 Debug 启用的 WPF 进程内验收、配置隔离与可复核结果，避免依赖外部窗口枚举。通过独立样例、界面截图和退出码记录运行结果，同时确保普通启动与 Release 发布不启用验收逻辑。

## Requirements

### Requirement: 独立验收入口
Debug 应用 SHALL 提供 --ui-test 全量、--case 单项及 --interactive 交互入口，初始化前隔离按钮和外观数据，禁用托盘、全局鼠标 Hook 与外部动作。普通启动不受影响，Release 不编入验收实现。

#### Scenario: 隔离交互
- **WHEN** 以 --ui-test --interactive 启动
- **THEN** 使用独立样例显示编辑器和展开的 Dock，关闭编辑器后退出，不修改个人配置。

### Requirement: 可复核的自动验收
自动模式 SHALL 在进程内操作真实 WPF 控件，覆盖主题、编辑器、同级排序、下拉、方案、参数、Dock 和布局，输出截图与机器可读报告，区分未实测的硬件行为。

#### Scenario: 执行场景
- **WHEN** 请求全部或指定场景
- **THEN** 仅在请求的断言全部通过时返回 0，生成 JSON、Markdown 及相应截图。

#### Scenario: 异常和超时
- **WHEN** 请求无效、断言失败或自动运行超时
- **THEN** 记录失败并以非零退出，不退回普通启动。
