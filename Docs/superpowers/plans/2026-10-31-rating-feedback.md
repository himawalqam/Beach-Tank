# 三星评价与战斗反馈 Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans. Independent combat tasks use superpowers:dispatching-parallel-agents.

**Goal:** 完成既有三星系统的可读反馈，并加入镜头/枪械后坐与实际扣血数字。
**Architecture:** 扩展现有 BeachRunUI / BeachChapterMenu / BeachAudio；由 Health 发布实际扣血，复用 uGUI 字体与有界对象池；CameraFollow 和 PlayerWeaponPose 保有控制权。
**Tech Stack:** Unity 2022.3.62f3c1, uGUI, TMP, DOTween, existing MCP/CLI.
**Spec:** 用户 2026-10-31 直接实施请求；已通过代理同步 origin/cleanup-branch abfe9c34，无冲突。用户离开用餐并授权自主完成。

## Global Constraints
- 沿用远程代码风格与既有深海蓝、海绿、奶白、金色 UI。
- 不加包、不手工改场景/Prefab、不改真实存档；验证使用隔离存储。
- 既有项目约定不主动进入 Play Mode；使用 Edit Mode 渲染/采样/实际逻辑验证并披露边界。
- 在当前已打开 Unity 工程实施；不另建工作树，以保留 MCP/CLI 活动工程一致。
- 初始 BeachSans 本地缓存已备份到 .utmp/rating-feedback-20261031/BeachSans.local.asset；同步采用远程版本。

## Review Focus
- 重复打开结算、保存重试不得重播奖励或重复发钱。
- 暂停后的星动画要完成；失败/训练不显示获星。
- 数字显示真正扣除的生命，护盾、无敌、过量伤害不能虚报。
- 后坐保留双手持枪与瞄准控制权，取消/重开清理，碰撞仍有效。
- 四画幅结果页/章节卡不遮挡按钮、不拦截触控。

## Tasks
- [x] 备份本地缓存、代理拉取远程、确认活动场景与基础错误。
- [x] 按既有验证方式先观察缺失功能的失败，审计评分/计时/奖励链。
- [x] 加入三星图形/结算分项/阈值说明、逐星动画和现有音频音量控制下的递进音效；章节卡显示历史记录。
- [x] 独立任务：镜头有界弹簧后坐、每枪差异、持枪 IK 同步回弹。
- [x] 独立任务：实际扣血事件与有界掉落数字，现有字体/配色、遮挡与回收。
- [x] Unity 编译、专项逻辑与既有经济/存档回归、四画幅截图/动画采样、独立审查。
- [x] 写评分合理性评估、实现与验证记录，并复核最终 diff。

## Decisions / Ledger
- 保留当前 60/85 阈值和 26/39/60 奖励，先以实际任务数据评估，不擅自重做经济。
- 旧截图中的 +40/首通海晶已被远程星级系统取代；仅使用其视觉样式作为参照。
- CLI beta.13 可用，beta.14 更新需用户许可，本轮不更新。

- 验证结果与限制集中于 Docs/Testing/RatingFeedback-20261031/README.md；旧动画初始化验证另有诊断，不等同于所有历史验证通过。
