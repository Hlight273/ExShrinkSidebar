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
