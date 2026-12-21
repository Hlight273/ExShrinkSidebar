## MODIFIED Requirements

### Requirement: 配置树序列化
系统 SHALL 保存 version: 2、activeProfileId 和有序 profiles，各方案含稳定 GUID id、name 和独立 buttons。节点保留 id、name、icon、dockDisplayOrder、configType、logicChain、arg。保持 Combine=0、OpenFolder=1、Execute=2、Notepad=3，新增独立 DesktopLayout，仅该根类型保存 desktopLayout。Parent、IsExpanded、useChainLogic、运行句柄及视图状态不持久化。旧展示序号不参与排序。

#### Scenario: 保存后重新加载
- **WHEN** 重排含嵌套组合及布局的方案，启用空方案并保存重启
- **THEN** 保留活动 GUID、空方案、节点和窗口顺序及参数，重建父引用，不恢复展开状态。

#### Scenario: 旧配置
- **WHEN** 读取旧单树或版本 2 普通动作
- **THEN** 保留原备份、空值修复、script 迁移与目录角落行为，不自动生成布局或写盘。

## ADDED Requirements

### Requirement: 布局数据隔离
系统 SHALL 为布局单独保存运行策略及有序窗口集合，每窗拥有稳定标识、种类、目标、适用参数、匹配和复用规则、可选显式共享关系及必填几何。窗口不占用动作 ID，不提供排布开关、关闭授权或布局引用。

#### Scenario: 复制与保存
- **WHEN** 复制方案、布局或单一窗口
- **THEN** 深拷贝并分配新身份，不继承会话或自动共享；最终原子保存保留最新停靠位置，成功后才通知 Dock。

#### Scenario: 非法输入
- **WHEN** 发现子布局、无效窗口几何或无法识别的实验配置
- **THEN** 提示并阻止误执行或无提示覆盖，不把实验 AppWindow 当成桌面布局。
