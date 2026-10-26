# 暖纸角色档案与无枪立绘 Implementation Plan

后续修正：用户否定近似实现，要求严格复刻Figma。原方案的BeachRound字体、纸纹贴图及原模型Mona立绘已被原稿字体/纯色底/原稿Mona素材替代，最终实现与308项检查见Docs/Testing/FigmaProfile-20261026/README.md。

> **For agentic workers:** Use superpowers:executing-plans in the current Unity project. Track completion below.

**Goal:** 将用户确认的暖纸档案设计落地到现有 uGUI，并让大厅、收藏、档案使用原模型的无武器自然站姿。

**Architecture:** 保留 BeachCharacterProfileUI 的序列化引用与 Open/Close 接口，新增的视觉节点只创建一次并复用。立绘通过现有 Unity Pipeline 在临时编辑场景中拍摄原 Prefab 的副本，禁用副本武器并采样无武器待机，保留原 PNG 路径和 GUID；实战模型与动画不变。

**Tech Stack:** Unity 2022.3.62f3c1、uGUI、TextMeshPro、现有 Pipeline run_script。

**Spec:** 用户已确认的 Figma 暖纸方案 https://www.figma.com/design/lYXVpmDHmteKFmLcJ8CIqM?node-id=5-13 ，及本轮设计 Review.md。

## Global Constraints

- 不进入 PlayMode，不更改战斗数值、经济、存档、战斗 Prefab 或 AnimatorController。
- 保留 BeachRound 字体和现有面板、关闭事件、可用角色规则。
- 不安装工具或第三方依赖，不手改 Scene/Prefab YAML。
- 在当前已打开的干净 cleanup-branch 工程中修改，方便 Unity 实际编译与预览；不创建第二个 Unity 工程。
- 用户已批准开始实现，计划作为执行记录，不额外增加批准环节。

## Review Focus

- 所有 9 个有效角色的长姓名、长技能和故事在四种横屏画幅中完整可读。
- 重复打开、关闭和切换角色时不重复创建节点，返回按钮可点击。
- 不只移除枪械，还应改变握枪手势；拍摄副本后原 Prefab 不变。
- 大厅独立武器展示和收藏解锁/选择逻辑不受立绘替换影响。
- 临时场景、RenderTexture、Texture2D、预览相机和克隆对象全部释放，编辑器场景/真实存档保持原状。

## Task 1: 档案页布局

- [x] 通过编辑器探针记录编译、场景与原档案显示基线；写行为检查并确认旧版缺少新布局。
- [x] 修改 Assets/Scripts/UI/BeachCharacterProfileUI.cs：大立绘、独立页头、姓名/定位、技能效果/能量/冷却、冲刺、故事及底部建议；新增图形不拦截触控。
- [x] 调整 Assets/Scripts/UI/BeachMobilePanelLayout.cs 的档案面板尺寸到批准方案的宽版比例，保留安全区域约束。
- [x] 四画幅、九角色、重复开关与按钮命中检查；编辑模式截图对照设计。

## Task 2: 立绘拍摄与整体验证

- [x] 在 Docs/Testing/CharacterProfile-20261026/ 保存可复用拍摄/验证脚本；先检查可用原生待机动画和武器节点。
- [x] 用 Unity Editor API 拍摄每个有效角色的无枪自然待机立绘，保留现有 PNG 路径与 GUID，不保存临时场景和实战副本。
- [x] 检查大厅/收藏/档案的图片引用、全身取景、透明背景和专属武器独立展示。
- [x] 等待 Unity 编译并检查 Console；审查最终 diff 与原 Prefab/场景状态，记录截图和验证结果。

## Progress

- 2026-10-26：开始实施，Git 工作区干净；Unity 当前工程路径已核对。
- 2026-10-26：全部实现完成，档案1260项/大厅收藏10项/九角色拍摄检查通过，独立源码审查无确认的重要运行时问题；未PlayMode/构建。
