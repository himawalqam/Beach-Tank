# TMP 中文与玩家原生动画修正（2026-10-03）

本轮仅修改字库与动画呈现配置。没有进入 Play Mode，没有改地图/场景文件、UI 排版、PlayerController、PlayerCombat、PlayerAnimation、PlayerWeaponPose、CharacterController 参数或存档。修改前文件与哈希保存在 `.utmp/font-animation-repair/before/`。之前环境改造的未提交内容保留，不算本轮修改。

## 1. 字体处理

实际游戏的主菜单、HUD、目标、设置等主要使用 `Assets/UI/Beach/BeachSans.asset`。该资产虽然名称为 BeachSans，其 face/material 是之前设计的 BeachRound 圆体；旧源 `BeachRound.ttf` 只有 978 个映射字符、863 个汉字，且 TMP 是 Static、没有中文 fallback，因此新增汉字无法渲染。

- 原位更新主 Font Asset `Assets/UI/Beach/BeachSans.asset`，保留 GUID、材质、40pt、padding 4、face scale 1、原有行高和样式参数。
- 主源改为 `Assets/UI/Beach/Fonts/ChillRoundF-v3.ttf`，来自此前项目缓存的未裁剪寒蝉全圆体 v3（14,260 个映射字符，12,093 个 CJK 统一汉字）。与旧子集共同字符的 advance / bearing 比较：差异 0。
- 主 Atlas 为 **Dynamic**，保留 2048×2048，允许多图集；不预生成全部汉字。
- 新增 `Assets/UI/Beach/Fonts/BeachChineseFallback.asset`，使用完整 `NotoSansCJKsc-Regular.otf`（44,810 个映射字符，20,976 个 CJK 统一汉字），**Dynamic** 1024×1024、40pt / padding 4。
- 主字体 fallback 指向 Noto；TMP Settings 全局 fallback 指向同一个圆体主字体，照顾还使用 LiberationSans 的旧标签。没有按界面创建独立字库，没有改每个标签的 font/RectTransform。
- 两个源字体 `includeFontData=true`，可随 Android / WebGL 构建使用，两个 Dynamic Font Asset 都启用 **Clear Dynamic Data On Build**，避免编辑器测试图集带入构建。
- 当前字符集收集 runtime C# 字符串、Gameplay 数据、第一方 Prefab 文本、主菜单和战斗场景里的真实 TMP 文本，保存到 `BeachFontCharacters.txt`。
- `BeachGameSetup.CreateFontAssets` 统一调用这条完整动态字库流程，避免旧编辑器工具把字体重置成子集静态图集；相关旧验证同步到 Dynamic/fallback 条件。
- 旧 BeachRound / BeachSansSubset 源文件、两个 LiberationSans TMP Font Asset 均保留；**没有删除旧 Font Asset**。原位升级的是 BeachSans。

许可：寒蝉全圆体原有 SIL OFL 文件继续保留；Noto 源字体版权和 [官方 SIL OFL](https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/LICENSE) 放到 `Assets/StreamingAssets/Licenses/NotoSansCJK-OFL.txt`。

## 2. Base Layer 使用的原生动画

| 角色 | 自带动画实际使用 | 原生资源缺口 |
|---|---|---|
| Arisa | NewIdle、NewWalk、NewWalkBack、NewRun、NewJump 起跳段、NewFall | 无自带 Crouch |
| Souta | NewIdle、NewWalk、NewWalkBack、NewRun、NewJump 起跳段、NewFall | 无自带 Crouch |
| Yong | NewIdle、NewWalk、NewWalkBack、NewRun、NewJump 起跳段、NewFall | 无自带 Crouch |
| Tactical | 自带 `Armature\|ArmatureAction` Idle | 无 Walk / Run / Jump / Fall / Crouch |
| Aoi（stylized） | OriginalWalk.fbx / `mixamo.com` Walk | 无 Idle / Run / Jump / Fall / Crouch |
| Baka、Elle、Futaba、Mike、Mona、Ryan | 原包没有可用的移动动画 | 无 Idle / Walk / Run / Jump / Fall / Crouch |

Mike 的一帧 T-Pose、Mona 的一帧 TempMotion 不当作可播放的移动动画。原始 ZIP、解包文件、FBX 内嵌 take、Ryan.unitypackage 都已核对。

**缺资源限制：除 Arisa、Souta、Yong 外的 8 个角色没有原生 Jump。尚未得到临时策略选择，未擅自禁用角色或用伪造动画冒充原生动画，也未改动它们现有回退配置。这 8 个角色当前仍使用旧机器人 Jump，严格的“所有人物 Jump 必须原生”验收尚未完成，需要这些人物自己的 Jump / 移动动画资源。**

## 3. Jump 的具体调整

三个角色的各自原文件 `Assets/ThirdParty/UserCharacters/{arisa,souta,yong}/Animations/NewJump.anim` 全部保留不变。原文件是 2.433 秒循环片段，包含地面蓄力、起跳、落地；物理跳跃开始立即上升，原片段却仍在地面蓄力。

- 从各自 NewJump 的第 20–37 帧（0.6667–1.2333 秒）提取起跳段。
- 生成 `Assets/Gameplay/UserCharacters/AnimationProfiles/{角色}_NativeJump.anim`，没有采用其他角色 Jump。
- 播放时间按现有 Prefab `sqrt(-2 * jumpHeight / gravity)` 对齐；当前跳高 1.5、重力 -20，对应上升约 **0.3873 秒**。
- 关闭起跳片段循环，取消把源动画的垂直位移 Bake Into Pose，角色高度仍由 CharacterController 决定。
- 三个 AnimationProfile 与三个 AnimatorOverrideController 的 Jump 指向各自派生片段。原生 Idle / Walk / Run / Fall 继续使用原文件。
- 各人物 Animator.applyRootMotion 仍为 false；没有更改跳高、重力、移动速度或控制器。

## 4. Upper Body、遮罩与持枪

继续复用 `Assets/Animations/UpperBodyWeaponNoHead.mask`，原 `Assets/UpperBodyMask.mask` 保留不动，没有新增一堆遮罩。

- Base Layer 默认 Weight 明确为 1。
- UpperBody 默认 Weight 1、Override、**IK Pass 开启**。
- 遮罩启用 Body（Spine / Chest / UpperChest）、左右肩/手臂/手与手指、左右 Hand IK；Root、Head/Neck、双腿、Feet IK 关闭。
- 真实骨骼对比确认：上半身 Fire 打开前后，Hips、双侧 UpperLeg / LowerLeg / Foot 的位置和旋转差异为 0。
- 上半身继续使用项目现有 `Idle_Shoot_Ar`（Aim / Weapon Hold）、`Shoot_Autoshot_AR` / `Shoot_SingleShot_AR` / `Shoot_BurstShot_AR`、`Reload`，没有使用人物自带攻击动画。
- `PlayerWeaponPose`、RightHand 武器 Socket、LeftHandGrip、Animator IK、原有每角色 offset 和握把平滑权重均保留。
- Reload 仍平滑释放握把，结束后恢复；没有在 Update / LateUpdate 强制改骨骼或 Head Rotation。
- 头部继续由 Base Layer 原生动画拥有，防止原战斗动画 Head/Neck 倾斜再次混入；编辑模式未发现上半身重新造成头歪。

## 5. 验证与限制

- Unity 脚本编译成功，最新 Console 无 error / warning / Missing Character。
- 当前文本 **809 个不同字符**；实际 TMP mesh 检查 **870 个字符**（当前字符集 + 新增字/fallback 样例）全部保持原 Unicode，没有被替换成方框。`丂` 确认由 Noto fallback 提供。
- 源字体组合覆盖 GB2312 **6,763 个汉字，缺字 0**。
- 11 人物 **4,905 项** native/profile/实际移动状态切换/持枪 IK/Reload 检查通过。
- 11 人物 × 6 Base 状态 × Aim/Fire/Reload × 3 时间样本，共 **992 项**头部遮罩回归检查通过；Head/Neck muscle 最大差异约 1.55e-6，左手到握把误差约 0.000002 米。
- 11 人物 × 6 Base 状态 × 7 下半身骨骼对比：上半身射击层引入的位置/旋转差异均为 0。
- 原生三人物实际有效 ClipInfo：Idle=NewIdle、Walk=NewWalk、Run=NewRun、Jump=各自 NativeJump、Fall=NewFall；Crouch 没有原生资源，仍使用现有蹲姿。
- 本轮前后哈希确认：SampleScene / BeachMainMenu 文件、人物原 FBX 和原动画、所有玩家核心脚本、人物 Prefab/Socket/IK offset 未变。旧机器人继续保留。
- 全程 **未进入 Play Mode**。编辑模式真实 Animator.Update / OnAnimatorIK 与静态截图可验证绑定、姿势、握把和骨骼隔离；最终游戏操作观感仍需允许 Play Mode 或运行构建后确认。
- 性能取舍：完整源字体新增未压缩约 **22.6 MB**；主图集目前一张 2048，fallback 一张 1024，后续按实际新增字符增长。字体数据随包嵌入是跨 Android/WebGL 动态中文显示的必要取舍，本轮没有重新做字体子集或更改目标平台。

## 6. 本轮实际修改文件

字体：
- `Assets/UI/Beach/BeachSans.asset`
- `Assets/UI/Beach/BeachFontCharacters.txt`
- `Assets/UI/Beach/Fonts/README.md`
- `Assets/UI/Beach/Fonts/ChillRoundF-v3.ttf`（新增完整源）
- `Assets/UI/Beach/Fonts/NotoSansCJKsc-Regular.otf`（新增完整源）
- `Assets/UI/Beach/Fonts/BeachChineseFallback.asset`（新增）
- `Assets/TextMesh Pro/Resources/TMP Settings.asset`
- `Assets/StreamingAssets/Licenses/NotoSansCJK-OFL.txt`（新增）
- `Assets/Scripts/Editor/BeachChineseFontRepair.cs`（新增检查/原位生成工具）
- `Assets/Scripts/Editor/BeachGameSetup.cs`（仅原有字体创建入口）
- `Assets/Scripts/Editor/BeachLoopValidation.cs`、`BeachPhoneUIValidation.cs`（仅字体断言）
- `Assets/Scripts/Editor/BeachOverhaulSetup.cs`（仅字体检查支持动态 fallback）

动画：
- `Assets/Animations/PlayerGameplay.controller`（仅 Base 默认 Weight=1；本轮前已使用 no-head mask / Upper IK）
- `Assets/Gameplay/UserCharacters/{arisa,souta,yong}.overrideController`
- `Assets/Gameplay/UserCharacters/AnimationProfiles/{arisa,souta,yong}.asset`
- `Assets/Gameplay/UserCharacters/AnimationProfiles/{arisa,souta,yong}_NativeJump.anim`（新增）
- `Assets/Scripts/Editor/BeachNativeAnimationRepair.cs`（新增原生 Jump 截取/时间对齐工具）
- `Assets/Scripts/Editor/BeachCurrentCombatRepairSetup.cs`（重建人物配置时保留本轮原生 Jump）
- `Assets/Scripts/Editor/BeachCurrentCombatRepairValidation.cs`（确认来自同人物、非循环、对齐既有物理上升时间）

新增资产对应 `.meta` 由 Unity 生成。Avatar Mask、人物 Prefab、核心 runtime 脚本均未改。编辑模式截图与源覆盖数据位于 `.utmp/font-animation-repair/`。
