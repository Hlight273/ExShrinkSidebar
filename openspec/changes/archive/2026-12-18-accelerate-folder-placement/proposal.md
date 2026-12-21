## Why

目录启动前存在不必要的窗口查询，新窗口至少等待 250 毫秒才开始重排，容易看见默认尺寸。

## What Changes

减少启动前查询，按窗口事件尽早定位，并限定补偿次数。不修改配置、动作顺序或显示器选择，不承诺控制 Explorer 首帧。

## Capabilities

### Modified Capabilities

- action-execution：优化目录窗口复用与放置。

## Impact

仅涉及 Windows 适配及动作等待方式，保留 COM 依赖。
