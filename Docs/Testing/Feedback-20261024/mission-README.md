# 任务提示改善 · 2026-10-24

任务板现在常驻显示“现在做什么”和实际进度，指路标记显示具体目的地名称及距离。阶段变化、拾取后转交付、转向下一安装点等结构变化显示 3.5 秒金色“新目标”；倒计时、交互百分比、普通拦截计数不会反复重开提醒。普通战斗说明仍按原有 6 秒规则收起，当前动作和进度保留。

## 代码与接线

- `Assets/Scripts/Gameplay/BeachMissionPresentation.cs`：新增 `BeachMissionPrompt` 只读值和 `BeachChapterMission.Prompt`，由现有任务字段推导动作、目标名、进度、稳定步骤编号；没有任务规则或存档格式变更。覆盖通用任务、13 种任务模块和现有行动模块。自动撤离文案明确要求留在蓝色撤离区内等待启动。
- `Assets/Scripts/UI/BeachRunUI.cs`：通过原有 `controller.InteractionMission` 读取提示；常驻两行显示动作与进度/方向距离。清怪没有世界目标时仍显示动作、剩余敌人及待登陆数量。暂停、菜单、结算等非战斗阶段隐藏指引。
- `Assets/Scripts/UI/BeachHUDLayout.cs`：现有任务板常态高度从 92 改为 116 参考单位，为两行任务信息留空间；普通提示加 34、章节短句加 26。Boss 和护送信息继续沿任务板下沿排布。
- `Assets/Scripts/UI/BeachObjectiveGuide.cs`：`Track` 增加兼容旧调用的可选第四参数 `objectiveName`；目标名或向上取整米数变化时才改写 TMP，距离统一采用水平距离。

原有序列化字段保持，SampleScene、KingdomBattle 的任务文本、指引、上方避让面板引用都已核对。没有新增 Inspector 接线或场景 setup。`BeachHUDLayout` 原本就是 ExecuteAlways，布局在运行和加载场景时沿用原有更新机制。本分工未保存场景。

## 已执行验证

`mission-results.txt`：**306/306 通过**。包括 75 个章节/阶段的提示映射、拾取/安装/交付、占领阻塞、撤离计时、通信官情报切换、普通拦截进度不重复提醒、无世界目标清怪、相同内容保留 TMP 文本、四尺寸独立 Canvas 文字容纳与场景序列化引用。

四尺寸为 1920×1080、2400×1080、1440×1080、960×540。字体测试从现有 CJK 源字体建立独立临时字体、材质和图集，未将动态字形写回源资源。任务逻辑采用隔离对象的真实只读属性验证，未运行 75 阶段实战通关。

`mission-capture-results.txt`：真实 SampleScene 的完整 HUD 和静态世界在独立 PreviewScene 中渲染为：

- `mission-HUD-1600x900.png`
- `mission-HUD-960x540.png`

图片使用第二章电池安装状态，展示动作、供电数量、方向距离、具名供电站和原有互动按钮。截图脚本另验证实际暂停/菜单界面隐藏任务标记；active scene、dirty 标记、Game view 尺寸保持不变。没有进入 Play Mode、保存源场景或写真实存档。未做 Android 构建或真机手感验收。

编译和两份 ephemeral 验证源码均无诊断错误；最后 Console 仅有原有 `BeachRewardedAds.nativeLoadTimeout`、`PlayerCombat.aimDamageBonus` 两条 CS0414。未盲跑带旧单行任务契约的 PhoneUIValidation 整套断言，也未修改旧测试使其变绿。

## 重跑入口

在项目根目录运行，命令只在 Editor 的 Edit Mode 执行：

```powershell
unity command run_script --caller plugin --skill unity-feature-implementation --project-path 'D:/unityProject/Beach-Tank' --file 'Docs/Testing/Feedback-20261024/mission-validation.cs' --entry 'MissionFeedbackValidation.Run' --format json
unity command run_script --caller plugin --skill unity-feature-implementation --project-path 'D:/unityProject/Beach-Tank' --file 'Docs/Testing/Feedback-20261024/mission-capture.cs' --entry 'MissionFeedbackCapture.Run' --format json
```

两份脚本保留在 Docs，不加入项目运行时或 Editor 程序集。截图通过 OpenPreviewScene 读取源场景到临时预览，不切换 active scene；临时对象、相机、RenderTexture 和字体在结束时清理。
