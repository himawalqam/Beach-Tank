# 螃蟹补给加载动画

用户选定 `Docs/Design/CrabLoading-20261017/ApprovedConcept.png`，要求三只螃蟹都有明显动作的简单帧动画，使用 Unity Animation。保留官方 Unity CLI、直接修改 C#、禁止 Play Mode 的约束。

## 实现

- 内置图片生成工具以用户认可的图为参考，生成一套透明分层角色素材。提示词及工具记录：`Docs/Design/CrabLoading-20261017/GenerationPrompt.md`；源图：`Assets/UI/Beach/Loading/Source/CrabCrewParts.png`。实际源图为 1254×1254，分件窗口经过检查，不能按理想 4×4 格子直接裁切。
- `BeachCrabLoadingSetup.Bake()` 在隔离 Edit Mode 场景摆出同一套身体、腿、钳子的连续姿势，输出 24 张固定画布 768×288 透明 PNG。没有逐帧独立生成角色，造型保持一致。
- 左蟹交替蹬腿、前倾推箱和挥钳；右蟹错拍蹬腿、后仰拉绳；箱顶小蟹晃身体、挥左钳。箱子轻摆，绳端随钳子连动，汗滴和尘土循环。
- `Assets/UI/Beach/Loading/CrabCrewLoop.anim`：原生 UI Image `m_Sprite` 动画曲线，24 个不同 Sprite，12 fps，2 秒循环。Unity 会给最终 PPtr 关键帧增加一帧持有时间，因此最后关键帧位于 23/12 秒，不能在 2 秒再加一张首帧，否则循环会多停一帧。
- `CrabCrew.controller` 默认状态 `CrabCrew`，通过 Animator 播放；UnscaledTime、AlwaysAnimate、无根运动。没有自写 Update 切帧播放器。
- `BeachSceneLoader` 在打开时重置动画，使用非缩放时间显示加载状态，不再显示进度条或百分比。章节、返回营地和战术试玩的实际 AsyncOperation / 场景激活流程保留。最短显示约 0.65 秒，准备完成再显示约 0.18 秒提示，不强制等完完整两秒循环。
- 进入关卡和返回营地两套原场景加载界面均已绑定。背景、标题和提示独立于动画，旧 Chart / ProgressTrack 已移除。保留原声音淡出与到场淡入。
- 逐帧 PNG 自带 Android ASTC 4×4 / 高质量压缩配置；桌面源图不压缩。附带可选 SpriteAtlas。项目原有 Sprite Packer 模式为 Disabled，未更改项目设置；当前帧动画直接引用 24 个 Sprite，正常播放不依赖启用图集打包。

## 预览与再生成

- 动图：`Docs/Design/CrabLoading-20261017/CrabCrewPreview.gif`，24 帧、2 秒、无限循环，由实际 Unity UI 逐帧渲染后转成 GIF。
- 完整界面：`Docs/Testing/CrabLoading-20261017/Hub-1600x900.png`，以及双方场景四种比例截图。
- 修改姿势可调整 `BeachCrabLoadingSetup.Rig.Pose`，CLI 调用 Bake；修改布局后调用 Install。不要运行旧的全项目安装器。
- 未新增 UPM 包。机器上没有 2D Sprite Editor 数据提供器；未绕过能力检查去写 importer 的多 Sprite 元数据，而是临时 Sprite.Create 分件、输出独立 PNG，交给 Single Sprite importer 自动生成元数据。

## 验证

- 58 项帧/Clip/透明边界/三只螃蟹可见变化/循环接缝检查通过。
- 原生 AnimatorControllerPlayable 手动 Edit Mode 求值：0.51 秒显示第 6 帧，前进两秒后再次显示第 6 帧；再前进 0.5 秒且 timeScale 为 0 时显示第 12 帧。证明真实 Controller、Clip、Image 绑定和循环，不代表运行过 Play Mode。
- 70 项真实场景加载 UI 几何、字体、遮挡、关闭恢复检查通过，分辨率 960×540、1600×900、2400×1080、1440×1080。
- 64 项首章/末章/返回/战术试玩文案排版检查通过。
- Unity 编译 completed，compilationFailed=false，当前 Console 0 错误，Editor ready / playMode stopped；JSON 与详细报告在 `Docs/Testing/CrabLoading-20261017/`。
- 未进行 Play Mode 的实际异步场景跳转、Android 真机或打包验证；未构建、提交、推送。保留此前 Boss、商店、电击、设置、敌人分散及原有字体/材质变更。
