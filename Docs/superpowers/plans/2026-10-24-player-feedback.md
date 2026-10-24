# 玩家反馈修订 Implementation Plan

> **For agentic workers:** Use the assigned independent subsystem tasks; primary agent integrates and validates shared Editor state.

**Goal:** 修复射击朝向、让任务动作可理解、重做海岸商店的视觉层级。

**Architecture:** 延续 PlayerController/PlayerCombat、BeachRunUI/BeachObjectiveGuide、BeachShopUI/BeachShopPresentation 的边界。商店数据与交易规则不迁移，场景经 Unity Editor API 定向更新。

**Tech Stack:** Unity 2022.3.62f3c1，C#，uGUI/TMP，现有 MCP/CLI 与隔离 Editor 验证。

**Spec:** Docs/Design/Feedback-20261024.md

## Global Constraints

- 不添加包、不改存档格式、不改实际钱包。
- 共享 Editor 的场景切换和保存由主代理统一协调。
- 保持全部商品与购买确认、装备、试用、强化功能。

## Review Focus

- 镜头位于角色正后方，持续与单次射击都应正确转身。
- 任务距离/进度逐帧变化不能重启阶段强调。
- 战斗 HUD 提示不覆盖触控区域，暂停/结算不残留。
- 最窄支持画幅与长商品文案不溢出或遮挡操作。
- 余额不足、已持有、角色专武和海晶确认沿用现有规则。

### Task 1: 射击转向

- [x] 调查并记录根因；增加先失败的精确 Editor 回归。
- [x] 修改玩家朝向所有者；验证原复现与相邻射击路径。

### Task 2: 任务指导

- [x] 追踪当前任务/HUD 数据与场景引用。
- [x] 实施持续动作、目标命名、一次性阶段提示；补充状态与布局回归。

### Task 3: 商店

- [x] BeachShopUI 布局改为双列清单、独立详情和底部配装。
- [x] BeachShopPresentation 负责统一色彩、选择状态与图片区域；Editor setup 定向更新既有节点。
- [x] 用隔离 fixture 检查全部类别、商品与四种画幅，保存截图与 UIAudit 证据。

### Task 4: 集成

- [x] 统一刷新编译、执行 setup 与针对回归、检查 Console 和 diff。
- [x] 审查相邻行为与真实存档，保存验证报告和最终预览。

### Task 5: 用户补充的手机城镇性能

- [x] 确认 13 起切换 KingdomBattle，读取 Android Balanced 配置并记录场景基线。
- [x] 保持画面和玩法，用相同相机/移动预算做静态合批单因素 A/B；弃用陈旧统计和不稳定时长结论。
- [x] 应用受限小网格合批，重新读盘核对 693 个标记；验证碰撞/导航与引用，报告约 9.32 MiB 新增网格缓冲和真机边界。
