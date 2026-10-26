# 暖纸角色档案与无枪立绘

此记录属于首版实现。用户随后要求严格复刻 Figma，档案布局、字体及 Mona 展示素材已由 Docs/Testing/FigmaProfile-20261026/README.md 所述方案取代；本页截图和检查数不代表最终版本。

2026-10-26。按用户确认的暖纸设计落地，使用当前项目原模型和原有 BeachRound 字体，没有把 AI 姿态示意图作为正式游戏素材。

## 已完成

- BeachCharacterProfileUI 保留原序列化引用和 Open/Close 接口，改为页头、立绘、姓名与定位、技能效果/消耗/冷却、基础冲刺、人物故事、底部行动建议的清晰布局。
- 新增 BeachDossierDecoration，用少量 uGUI 顶点绘制圆角暖纸底、海岸线及救护员标记，不创建纹理或拦截触控。
- 档案面板上限改为 1540 × 820，并继续遵循现有安全区及横屏适配。
- 9 张正式展示图片在 Assets/UI/Beach/Portraits/ 原路径替换，GUID 不变。以临时 Prefab 副本采样 HumanF/HumanM 的无武器 Idle01，关闭上半身战斗层并隐藏武器副本。不是仅隐藏枪械后保留握枪手势。
- 铁卫使用其原生 AssaultRifle 节点；其 Renderer 包围盒较宽，拍摄脚本通过实际透明轮廓二次对准取景，不修改原骨架或实战资源。
- 大厅、收藏和档案通过原 catalog 直接引用新图。大厅独立武器图片继续显示。

## 验证结果

- Unity 实际完成编译：compilationFailed=false，0 Console errors；2 条编译警告仍存在。
- 档案：1260 项检查通过、0 失败，覆盖 1600×900、1440×1080、2400×1080、960×640 和全部 9 个有效角色。
- 检查包含 TMP 溢出标记及实际字形边界、重复开关不增加节点、装饰不拦截输入、返回按钮射线命中和 Unity pointerClick 事件关闭。
- 大厅/收藏：10 项引用及独立武器图检查通过。
- 立绘：9 个角色全部通过无武器节点、手部高度、透明背景、非空内容、无贴边裁切及 GUID 保持检查。详见 portrait-capture.txt。
- 源码独立审查未发现确认的运行时重要问题；审查指出的字形/指针测试覆盖不足已补齐。
- 最终编辑器仍为 stopped / ready；主场景 BeachMainMenu.isDirty=false，无额外临时场景。

未进入 PlayMode，未构建 APK，未做真机验证。UI 通过隔离编辑模式副本检查；本轮不声称已验证实机动画或完整战役。

## 证据

- Profile-1600x900.png、Profile-1440x1080.png、Profile-2400x1080.png、Profile-960x640.png：实际 Unity 渲染。
- Lobby-1600x900.png、Collection-1600x900.png：实际大厅和收藏渲染。
- profile-baseline.txt：旧布局基线，468 项中 78 项不满足新方案或当时的无帧循环命中检查。
- profile-validation.txt：最终 1260 项通过。
- surface-validation.txt：最终 10 项通过。
- profile-validation.cs：可由已有 Pipeline run_script 调用 WarmProfileValidation.Run / Surfaces。
- portrait-capture.cs：可由已有 Pipeline run_script 调用 UnarmedPortraitCapture.Run；只替换正式立绘 PNG，不保存场景、Prefab 或动画控制器。
- character-probe.cs：编辑器与角色引用探针。

初版命中基线在首次相机渲染前测试射线，缺少正常帧里的 Canvas 更新；最终检查先渲染，再执行射线与 pointerClick。拍摄和 UI 检查全程使用临时副本，不需要用户手动绑定 Inspector。
