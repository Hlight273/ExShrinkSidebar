# config-storage

## Purpose

定义配置树的持久化、默认值、兼容迁移及编辑隔离。实现参考 `src/ExShrinkSidebar/Services/ConfigManager.cs`、`src/ExShrinkSidebar/Models/ButtonConfig.cs` 与 `src/ExShrinkSidebar/Resources/ResHelper.cs`。

## Requirements

### Requirement: 用户配置位置与首次初始化
系统 SHALL 在 `%APPDATA%/ExShrinkBar/Config/config.json` 读写缩进 JSON。仅首次无文件时初始化并启用一套本地化默认方案，含 ID 为 1 的 Notepad 根节点。

#### Scenario: 首次启动
- **WHEN** 配置文件不存在且目录可写
- **THEN** 创建必要目录及版本 2 文件，并加载默认方案。

### Requirement: 配置树序列化
系统 SHALL 保存 `version: 2`、`activeProfileId` 与按自定义顺序排列的 `profiles`。每套方案含稳定 GUID `id`、`name`、独立 `buttons`。节点保留 `id`、`name`、`icon`、`dockDisplayOrder`、`configType`、`logicChain`、`arg`；`Parent`、`IsExpanded`、`useChainLogic` 和视图状态不写盘。旧展示序号仅兼容保留，不影响展示或排序。枚举保持 Combine=0、OpenFolder=1、Execute=2、Notepad=3。

#### Scenario: 保存后重新加载
- **WHEN** 重命名和重排含嵌套组合的方案，启用另一空方案后保存并重启
- **THEN** 恢复相同活动 GUID、方案顺序、节点顺序和参数；重建父引用，不从文件恢复展开状态，空方案仍为空。

### Requirement: 规范化与旧配置兼容
系统 SHALL 将空根集合、空子集合、空节点参数补齐，将空名称和图标补为空字符串，重建父引用；Combine 默认展开。Execute 的 `arg.path` 为空白且旧 `arg.script` 非空白时 SHALL 将 script 迁入 path。

#### Scenario: 旧执行目标迁移
- **WHEN** Execute 节点只有旧 script 目标而没有 path
- **THEN** 规范化后 path 等于 script；已有非空白 path 时不覆盖。

#### Scenario: 旧根节点缺少展示序号
- **WHEN** 根节点缺少旧展示序号，或旧序号为零、负数、重复值、越界值
- **THEN** 不补齐或重新赋值该字段，根列表及动作链顺序保持原样。

### Requirement: 工作副本与编辑器 ID 预留
系统 SHALL 深拷贝全部方案供编辑，使用 `ReserveNextId()` 为所有新增及复制的根和后代节点预留跨方案唯一、递增且大于正式配置全树最大值的 ID。

#### Scenario: 连续新增尚未保存的节点
- **WHEN** 在多套草稿中交替新增和复制嵌套节点
- **THEN** 每个新增节点 ID 均不同，不与任何已保存节点或未保存节点冲突。

### Requirement: 读取异常回退
系统 SHALL 对读取失败、损坏 JSON、无法识别的结构及不支持的版本提示异常并保护原件，不得将回退数据自动写回。

#### Scenario: 损坏的 JSON
- **WHEN** 文件可写但解析失败
- **THEN** 提示用户，保持原文件内容不变，不执行首次初始化。

#### Scenario: 更高版本
- **WHEN** 读取到高于 2 的版本
- **THEN** 不按旧格式迁移，不以回退配置覆盖原件。

### Requirement: 旧单树配置升级
系统 SHALL 将旧根 buttons 在内存中迁入唯一且生效的默认方案，保留原树次序与参数，对所有方案执行既有空值、父引用、展开和 script 兼容规范化。首次写新版前在同目录保留旧文件备份 `config.v1.bak`，不重复覆盖。

#### Scenario: 仅加载旧文件
- **WHEN** 旧树包含空参数和只有 arg.script 的 Execute
- **THEN** 补齐参数并迁入 arg.path，原文件保持不变。

#### Scenario: 首次写入
- **WHEN** 迁移后首次保存且尚无备份
- **THEN** 先备份原始内容再替换，备份失败则中止；以后保存不覆盖备份。

### Requirement: 方案集合修复
系统 SHALL 在内存补齐空方案列表、空名称及缺失或重复的方案 GUID，按名称规则为重名项追加数字后缀，重新分配冲突节点 ID；无法匹配活动方案时选择首项。

#### Scenario: 空列表
- **WHEN** 版本 2 的 profiles 为空
- **THEN** 创建并选中一个默认空白方案，不加入示例按钮。

#### Scenario: 可修复冲突
- **WHEN** 活动 ID 无效，多个方案存在重名、重复 GUID 或重复节点 ID
- **THEN** 保留原顺序与动作，修复后名称和标识各自唯一，首项生效。

### Requirement: 原子提交配置
系统 SHALL 先完整写入同目录临时文件，再原子替换正式文件；成功后才更新正式内存并通知 Dock。

#### Scenario: 写盘失败
- **WHEN** 编辑器保存或托盘切换时写入或替换失败
- **THEN** 提示错误，原文件、正式选择与 Dock 不变，不发成功通知，已有编辑草稿可重试。

### Requirement: 持久化全局停靠位置
系统 SHALL 独立于方案保存一条可选的全局停靠记录，包含设备、边缘、沿边 DIP 偏移与可选自动居中标记。无记录时默认居中，旧记录缺少标记时按手动偏移恢复。仅确认有效位置后提交正式配置及位置，编辑器保存保留最新位置。

#### Scenario: 拖动与草稿并存
- **WHEN** 用户编辑未保存的方案时拖动 Dock，再关闭编辑器放弃修改并重启
- **THEN** 恢复有效的手动位置，不恢复已放弃的草稿，显示器或边缘不可用时回退居中。

#### Scenario: 目标屏居中恢复
- **WHEN** 在副屏顶部确认居中并成功保存，重启时该边仍可用
- **THEN** 保留副屏和顶部，按当前布局重新居中，不把旧偏移作为固定起点。

#### Scenario: 换边或跨屏手动定位
- **WHEN** 拖动至新屏或新边并在非居中位置成功提交后重启
- **THEN** 按保存的设备名、边缘和目标屏相对 DIP 偏移恢复，仅在越界时限位。

#### Scenario: 写入失败
- **WHEN** 正式落点生效但位置保存失败
- **THEN** 保留本次运行的新位置，明确提示未保存、重启可能无法恢复及重试方法，不将失败标记为保存成功。

## Known limitations

包含 `null` 节点的列表不在规范化修复范围内。旧文件备份只保留迁移前内容。
