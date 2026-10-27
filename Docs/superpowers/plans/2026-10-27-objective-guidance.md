# Objective Guidance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为商店增加精简选中边框，并以中上方两行任务条与暂停说明解决下一步不明确的问题。
**Architecture:** 保留uGUI和现有任务权威；BeachChapterMission只读推导ObjectiveHelp，BeachRunUI呈现简短动作和进度，BeachCampaignPresentation承载暂停详细说明，BeachHUDLayout负责尺寸与避让。
**Tech Stack:** Unity 2022.3 / C# / uGUI / TMP。
**Spec:** Docs/Design/ObjectiveGuidance-20261027.md

## Global Constraints

- 改动前提交推送已完成，2dfd1953。
- 不进入PlayMode，不改任务机制/存档/价格，不增加依赖。
- 采用项目C#风格，局部可审查改动。

## Review Focus

- 携带状态、拾取与按住安装的说明必须不同且正确。
- 教学仍可见；普通机制长文不会再次撑大HUD。
- 尾敌方位、计时、任务进度与目标指针不能因简化丢失。
- 低矮/4:3/超宽横屏不溢出，暂停按钮仍可点。
- 首次进入暂停、重开、阶段切换及暂停恢复不保留旧任务说明。

### Task 1: 商店与任务条

- [x] 商品选中项恢复细砂金描边，验证四画幅选择与按钮。
- [x] 任务条移中上、压缩两行并放大当前动作，保留必要教学和进度。

### Task 2: 状态化任务说明

- [x] 写只读任务说明失败探针并确认失败原因。
- [x] 实现ObjectiveHelp及暂停页当前一步/完成方法。
- [x] 检查不同任务与携带状态的说明、暂停和恢复；50项说明通过。

### Task 3: 验证交付

- [x] 四画幅实际Canvas、真实商店交互、任务与暂停文字边界；3052+2703项通过。
- [x] Unity编译、Console、序列化引用、最终只读源码审查；审查发现首领机制需保留，已修复并验证。
- [x] 保存截图、UIAudit与测试边界，避免提交动态字体缓存。

执行判断：用户授权自主设计实施，采用当前一步与暂停说明两个层次；不另外建立Figma资产、教程弹窗或停滞计时系统。当前工作区继续编辑，不复制场景到新工作树，不进入PlayMode。
