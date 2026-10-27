# Coastal UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 整理战斗任务提示、海岸商店及装备图标，使其与现有海岸游戏美术一致。
**Architecture:** 仅调整BeachShopPresentation、BeachShopUI的排版和BeachHUDLayout、BeachRunUI的显示层。复用原购买/任务数据及现有验证夹具，平面图标保留SVG源文件并导出PNG。
**Tech Stack:** Unity 2022.3 / uGUI / TMP / SVG / sharp。
**Spec:** Docs/Design/CoastalUI-20261027.md

## Global Constraints

- 不进入PlayMode，不覆盖现有用户修改，不改定价、存档格式、任务规则。
- C# Allman风格，独立语句单行，短调用正常保留。
- 无新增依赖；Inspector绑定通过Editor自动完成。

## Review Focus

- 最小横屏的10件商品仍全部可选，价格和完整名称可读。
- 常态/指导/阶段切换的任务提示均在边界内，首领和护送提示不重叠。
- 新图集16格无邻格串图，金币/海晶及委托图标索引正确。
- 反复开关商店，选中/禁用状态和实际交易保持正常。
- 克隆预览不保存场景、不修改真实存档，主场景资源绑定仅保存预期改变。

### Task 1: 平面装备图标与货架

- [x] 编写SVG图集和哑光九宫格底，导出正式PNG。
- [x] 调整商店排版、颜色、字重和图集UV，Editor绑定正式资源。
- [x] 复用既有四画幅商店交互验证，查看截图并一次修正；2703项通过。

### Task 2: 战斗提示

- [x] 收敛标题、动作、进度三层文字和附加指导行。
- [x] 更新HUD自适应尺寸和无亮框底板，保留原计时及指引避让。
- [x] EditMode克隆检查四画幅，1528项通过；两战斗场景引用通过。

### Task 3: 交付

- [x] Unity重新编译、Console、引用和局部差异检查。
- [x] 保存截图、审计及实际验证边界，更新相关项目上下文。

执行记录：沿用当前已连接的工作区，不创建新的工作树；只读审查发现无目标指针时尾敌方向丢失，已修复并加入有/无标记两个分支的验证。无提交或推送。
