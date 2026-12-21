## Why

本地发布目录被占用时，脚本清理已经打好的双版本包，控制台立即关闭，用户无法看见失败原因。

## What Changes

目录移动遇到占用或拒绝访问时有限重试。替换失败保留完整暂存包，交互失败时提示并等待，自动化仍返回失败。

## Capabilities

### Modified Capabilities

- `windows-distribution`：发布替换失败恢复。

## Impact

仅影响发布脚本与使用说明，不改变正式路径、压缩包内容或 CI 的成功条件。
