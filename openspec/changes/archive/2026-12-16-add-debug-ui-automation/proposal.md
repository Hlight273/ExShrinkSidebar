## Why

无任务栏且自动隐藏的 Dock 无法稳定由外部窗口枚举定位。需要可重复、隔离、无需 Computer Use 的进程内 WPF 验收。

## What Changes

- 增加仅 Debug 生效的命令行验收、独立数据和报告。
- 支持按场景、全部或交互运行，区分程序内断言与硬件实测。

## Capabilities

### New Capabilities

- `debug-ui-automation`：隔离运行、控件操作、截图和结果判定。

### Modified Capabilities

无。普通启动及 Release 行为不变。

## Impact

涉及启动、配置路径、动作入口、停靠 Hook、Debug 验收代码、脚本和工程指南。
