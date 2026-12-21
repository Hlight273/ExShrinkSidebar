## Why
现有自包含发行文件约 155 MiB，开发构建重复携带运行时。需要兼顾免安装和小体积分发。

## What Changes
- 默认同时生成 Full、Lite，保留历史标签的单包流程。
- 分离源码、验收代码和中间产物，增加显式清理入口。

## Capabilities
### New Capabilities
- `windows-distribution`: Windows x64 双版本发布及产物管理。

### Modified Capabilities
无。

## Impact
影响解决方案、工程路径、打包脚本、CI、验收入口和文档，不改变配置及动作行为。
