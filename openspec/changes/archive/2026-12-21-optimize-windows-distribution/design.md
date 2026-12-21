## Context
WPF、WinForms 和 SHDocVw 要求使用完整 MSBuild，不裁剪运行库。

## Goals / Non-Goals
降低体积并保留单工程、单文件和原有配置路径。不引入新 UI 或运行时。

## Decisions
Full 压缩自包含程序集，Lite 使用桌面共享运行时。分开编译输出，锁内暂存并整体替换。保留旧图标逻辑路径和资源基名。旧标签按源码能力选择单包。

## Risks / Trade-offs
压缩可能增加解压耗时，比较首次和缓存启动。双包任一失败不替换旧输出。迁移后用 Debug 报告和发布冒烟检查资源。
