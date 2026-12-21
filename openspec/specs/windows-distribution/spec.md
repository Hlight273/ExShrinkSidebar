# windows-distribution Specification

## Purpose
定义 Windows x64 双版本单文件发布、旧标签兼容、开发输出和清理边界。明确本地打包与持续集成共用的产物契约，避免打包失败覆盖可用版本，防止日常清理删除历史发行包和验收记录。

## Requirements

### Requirement: 双版本发布
Windows x64 发布脚本与 CI SHALL 为支持双版本的源码一起生成免安装 Full 和依赖 .NET 8 Desktop Runtime x64 的 Lite，均为单文件且不裁剪。

#### Scenario: 新版打包成功
- **WHEN** 两版均通过单文件检查
- **THEN** 更新 dist/windows-x64 下的 Full 和 Lite 目录，并提供 ExShrinkSidebar-Windows.zip 与 ExShrinkSidebar-Windows-Lite.zip

#### Scenario: 打包失败
- **WHEN** 任一版本构建或压缩失败
- **THEN** 不替换现有发布包，也不上传部分结果

#### Scenario: 重发旧标签
- **WHEN** 标签源码只支持原有单版本
- **THEN** 按该源码仅发布原名完整版 ZIP

### Requirement: 开发构建隔离
Debug SHALL 使用共享运行时，构建输出与中间文件集中在 artifacts 下。

#### Scenario: 默认清理
- **WHEN** 运行默认清理命令
- **THEN** 只清理指定构建输出和中间目录，保留验收记录及发行文件

### Requirement: 发布目录替换失败恢复
发布脚本 SHALL 在发布目录移动遇到占用或拒绝访问时有限重试，不得将未完成替换报告为成功。

#### Scenario: 替换失败
- **WHEN** 所有目标版本均已压缩但正式目录替换失败
- **THEN** 保留完整暂存包并提示位置，已移走的旧包尝试回滚，回滚失败保留备份并提示位置

#### Scenario: 失败反馈
- **WHEN** 本地交互控制台发布失败
- **THEN** 输出原因和可用的错误日志路径，等待回车后返回失败；使用 `-NoOpen` 时不等待输入，不返回暂存包作为正式发布结果
