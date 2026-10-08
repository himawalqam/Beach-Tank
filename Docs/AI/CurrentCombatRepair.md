# 当前战斗版本修正记录（2026-10-03）

基于 `cleanup-branch` 的 `62fdd4b`。开始时工作区干净，fetch 后与 `origin/cleanup-branch` 相差 0 / 0。未进入 PlayMode，未提交或推送。

**当前状态：静态修改、场景保存差异验收和补充 EditMode 检查完成，正在构建用户要求的 Android 开发者 APK。** 之前的 D3D11 RenderTexture 错误 `0x887a0005` 导致连接中断，连接现已恢复，没有重启 Editor；最后一组 AnimeValidation / AttackSchedules 已补跑通过。未运行 PlayMode 或设备游玩验收。

## 1. 命中特效不明显的原因与证据

实际链仍是 PlayerCombat → HitscanWeapon → FireHitscan → ShotFeedback.ShowShot → BeachVfx.Impact，伤害链没有改动。

- 12 个目录角色的 ShotFeedback 和 HitscanFeedback 材质引用有效。Impact Resources 路径有效，3 个 ParticleSystem Renderer 开启，URP shader 支持。不是资源丢失或空引用。
- ShotFeedback 的旧 impactFlash 在 LateUpdate 中被强制关闭，使粒子不明显时没有可见 fallback。
- 旧接触闪光仅 0.14 秒、flare_01 贴图亮核非常小。实际 EditMode 粒子模拟及预览呈现为微弱尘雾和小火花。把 HDR 值写入 ParticleSystem 顶点颜色又受 Color32 限制，不能靠高 RGB 数值获得预期亮度。
- Ricochet / dust 原球形发射会把一部分粒子发到命中表面内部；偏移仅 0.015m。
- 原池达到对应 Cue 容量后直接 return；三条 tracer 被复用时，尚未到达的命中数据也可能被覆盖。

这些是确定的代码/资源问题；玩家实际设备上哪一项占主导，尚没有 PlayMode / Profiler 数据，不能声称锁定了唯一运行时原因。

## 2. VFX / Prefab / 脚本实际调整

- ShotFeedback：恢复初始化时创建、反复复用的 impact mesh；敌人 / WorldHit 均显示，按 impactDuration 淡出，命中点随表面法线外偏 0.04m，移动武器不拖走命中闪光。复用 tracer 前补发未显示的 Impact，CancelCharge / Disable 清除待显示数据，防止旧反馈复现。没有每枪创建/销毁 mesh 或 renderer。
- Impact.prefab：接触闪光寿命 0.18–0.24 秒，大小 0.5–0.65；独立 ImpactContact.mat 使用已有 Kenney light_01 贴图及 HDR 材质颜色。火花大小 0.075–0.11；火花和尘雾改朝命中法线方向的 Cone 发射。粒子数量仍为 1 + 9 + 4。
- BeachVfx：在战斗开始前预热；总预算保持 36，Impact 12 / Muzzle 6 / Blast 12 / Water 3 / Collect 3。资源加载含负缓存；释放时间按缓存粒子寿命计算；池满时 Impact / Muzzle 复用最旧对象而非丢弃新反馈。停用到期对象，销毁后移除引用。
- BeachRunController.Start 调用 Prewarm；BeachEnemyBolt 的表面反馈也外偏 0.04m；伤害参数和判定不变。
- BeachAnimeVfxSetup 同步以上 Impact 配置，防止重跑 Setup 覆盖修复。

## 3. 技能按钮变大的原因与修复

原 BeachButtonMotion 按下缩到绝对 0.94，松开/退出缩到绝对 1，Disable 写 Vector3.one；这会把 authored Scale 0.7 等值覆盖掉。

现在缓存 baseScale；按下为 baseScale × 0.94，松开/退出/Disable/Enable/失焦/当前 Tween Kill 回到 baseScale。旧 Tween 的回调不能覆盖新的 Tween。布局编辑通过 SetBaseScale 同步新 authored 值。按压 Tween 完成时保留压住状态，释放 Tween 才恢复；始终只有一个当前 Scale Tween。

EditMode 中 DOTween 未 runtime 初始化，公共 Kill 会跳过处理。验证使用其真实核心 Despawn/OnKill 路径，未启动 PlayMode 或 Editor 自动 preview loop；不能把这个验证当作运行时 Tween Manager 的性能测量。

## 4. BGM 消失原因及恢复资源

两场景和 BeachCombatExperienceSetup 写了 musicEnabled=false。资源和 AudioSource.clip 没有丢失。

- 主菜单恢复 `Assets/Audio/CoastalOperations/Lobby.wav`。
- 战斗恢复 `Assets/Audio/CoastalOperations/Combat.ogg`。
- 两场景 musicEnabled=true；CombatExperienceSetup、IdentityAudioSetup 和本次 RepairSetup 均写 true。
- 保留原 source、loop、streaming、音量存档、fade、duck、场景切换及 Pause / UnPause 逻辑。没有下载或替换音乐文件。

实际听感、运行中的场景切换和系统暂停恢复仍须授权后在 PlayMode / 设备验收。

## 5–6. 各角色基础动画

11 个新角色都有独立 PlayerAnimationProfile；不是 11 套玩家逻辑。只有 5 个提供可用原生 locomotion，缺失部分明确 fallback。`F` = 项目既有动作；Fall fallback 是从原 Jump 提取的保持腾空姿态。没有删除任何旧动画。

| 角色/slug | Idle | Walk | Run | Jump | Fall | Crouch |
| --- | --- | --- | --- | --- | --- | --- |
| Arisa / arisa | NewIdle | NewWalk | NewRun | NewJump | NewFall | Idle_Ducking_AR (F) |
| Souta / souta | NewIdle | NewWalk | NewRun | NewJump | NewFall | Idle_Ducking_AR (F) |
| Yong / yong | NewIdle | NewWalk | NewRun | NewJump | NewFall | Idle_Ducking_AR (F) |
| stylized | Idle_Guard_AR (F) | OriginalWalk.fbx → mixamo.com | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| tactical | tactical.fbx → Armature\|ArmatureAction | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Elle / elle | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Futaba / futaba | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Baka / baka | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Mike / mike | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Mona / mona | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |
| Ryan / ryan | Idle_Guard_AR (F) | WalkFront_Shoot_AR (F) | Run_guard_AR (F) | Jump (F) | PlayerFallFallback (F) | Idle_Ducking_AR (F) |

Arisa / Souta / Yong 的后退也使用各自 NewWalkBack；方向 Blend Tree 的侧向 Walk 使用自己的 NewWalk。其他角色复用原方向树和项目对应方向 clip。

Mike 的 FBX0_T-Pose、Mona 的 TempMotion 都只有约 0.0167 秒，不作为 locomotion。Elle / Futaba / Baka / Ryan 没有附带可用 AnimationClip。没有新角色提供可用的原生 Crouch。检查了历史 CoastalCharacters 及其 FBX importer（当前 importAnimation=0），这些旧角色不在当前 12 人目录中，未重绑或删除。原机器人 polyart 的 Prefab 完全不变。

需要更多原生动作时，请提供上述缺失的 Humanoid Idle / Walk / Run / Jump / Fall / Crouch；本次不找新人物。

## 7. PlayerGameplay.controller 变化

- 在现有 Base Layer 增加 Idle、Walk、Run、Crouch 别名，复用原 motions / 方向 Blend Tree。
- 保留既有 Jump；增加 Fall 和单独的 PlayerFallFallback key，使 NewFall 能独立覆盖，不影响 Jump。
- 复用已有 5 个 AnimatorOverrideController，配置 native locomotion；其余角色继续共享现有 controller。
- PlayerController 只发送动作类型，PlayerAnimation 从 Profile 读状态名。空中优先 Jump / Fall，落地回地面 locomotion，退出 Crouch 回 Idle / Walk / Run。空中过渡用已有 quickTransitionDuration 0.1 秒，地面默认 0.2 秒。
- 物理速度、重力、跳高、Ground Check、转向、Dash 不变；所有 11 个新 Prefab 的 applyRootMotion=false。Prefab authored walkSpeed=2、runSpeed=6、jumpHeight=1.5，未为掩盖动画而调整。
- 旧状态、旧控制器、旧 Blend Tree 和原 Avatar Mask 均保留。

## 8–9. IK Pass 与 PlayerWeaponPose

Base Layer IK Pass=false；Upper Body layer 1 IK Pass=true，使用原 `Assets/UpperBodyMask.mask`。原最新版本已经是这个组合，**没有证据证明 layer 1 被关闭**；Base IK off 不会关闭 layer 1 回调。

继续使用已有 PlayerWeaponPose.OnAnimatorIK(layerIndex==1)、每角色武器/手部 offsets 和 LeftHandGrip。没有引入 Animation Rigging，没有直接每帧写左右手骨骼 Transform。Upper Body 保持项目原 Aim / Fire / Reload / WeaponHands；基础移动优先 native。

实际 Animator.Update 在 EditMode 触发 IK：Idle / Walk / Run / Jump / Fall / Crouch、Fire 和过渡、Reload 释放/恢复均采样。11 人新验收 4905 项，左腕最大误差约 0.000002m。已有更广的 Aim / 三种 Fire / lower-body 隔离 / Reload 验收 3181 项通过。静态跑步图已查看 11 人；这些不能取代设备上的整段动画和手感验收。

## 10. 性能审计的真实发现及有限修正

已修复可从代码证明的问题：

1. EnemyDirector 每次生成尝试创建 NavMeshPath（最多 40 次尝试）；改为该 Director 复用一条 path，路线判定不变。
2. BeachVfx 原首次使用会加载/创建粒子对象；改到战斗前预热，重复命中复用缓存。原饱和丢反馈也已修正。对象数量有硬上限。
3. BeachAdventure 每 0.1 秒重复拼接完全相同的经验文本；改为经验/等级变化时写入。冷却文字按显示的十分秒值变化时写入。
4. BeachRunUI 原目标字符串每次执行一串 Replace，且每帧重复拼接船体血量；缓存目标输入、章节/阶段、方向/米数和船体整数血量，变化才生成文本，导航仍持续更新。
5. BeachButtonMotion 的 Scale Tween 现在明确拥有、替换、结束和中断恢复，不累积缩放。

检查并保留：HitscanWeapon.RaycastNonAlloc；EnemyHabitat.GetCornersNonAlloc；EnemyAI 的缓存 path、约 0.3 秒错峰 Think；PlayerCombat 每个 burst 缓存 WaitForSeconds、停止旧射击/强化 Coroutine；VFX / EnemyBolt / EnemyBars 的 36 / 32 / 24 容量限制；EnemyAI 注册表 OnDisable 移除；阶段 ownedEnemies 在 ClearEncounter 清空。

## 11. 有代码证据的剩余开销与没有证据的猜测

- EnemyAI 死亡仍 Destroy，实际没有调用 ObjectPoolManager.Despawn，所以敌人生成仍可能 Instantiate；这是实际实现，不是已解决的完整敌人复用。重做敌人生命周期不属于本轮有限修正。
- BeachAbilityRing 每次技能创建 GO / renderer / 49 点数组、加载材质，0.65 秒后销毁；技能低频触发，有分配，尚未测量是否造成掉帧。
- Boss 空中 warning renderer 首次使用会创建，随后缓存复用；EnemyBolt 首次扩池创建 Sphere / TrailRenderer，随后复用。
- EnemyBars 每 0.06 秒遍历活敌并 GetComponent；EnemyAI 分离逻辑遍历其他敌人，NavMesh / 多角色 skinned mesh / 粒子 overdraw 也可能贡献开销。
- 上述贡献比例、真实每帧 GC bytes、Android CPU/GPU 帧时间、长期内存曲线均未测量。不能声称实现“零 GC”或保证消除掉帧。
- **没有发现确定的内存泄漏证据。** 未进行 Profiler / Memory Profiler / PlayMode。
- 本次 Editor D3D11 设备错误也是实际日志，但不等同于游戏的内存泄漏证据。

## 12. 文件范围与验收记录

Runtime 脚本（均在 Assets/Scripts）：

- Weapon/ShotFeedback.cs
- Gameplay/BeachVfx.cs、BeachRunController.cs、BeachAdventure.cs
- Enemy/BeachEnemyBolt.cs、EnemyDirector.cs
- Player/PlayerAnimation.cs、PlayerController.cs；新增 PlayerAnimationProfile.cs
- UI/BeachButtonMotion.cs、BeachControlLayout.cs、BeachRunUI.cs、BeachTouchHitArea.cs（仅 Editor 预览读取保护，Player 中不编译此分支）
- Audio/BeachAudio.cs（只更新开关说明）

Editor：BeachAnimeVfxSetup.cs、BeachCombatExperienceSetup.cs、BeachIdentityAudioSetup.cs、BeachUserCharactersSetup.cs；新增 BeachCurrentCombatRepairSetup.cs、BeachCurrentCombatRepairValidation.cs；更新 BeachCombatExperienceValidation.cs / CombatRevisionValidation.cs 的旧“音乐静音/禁止 fallback”验收契约。

资源：PlayerGameplay.controller；新增 PlayerFallFallback.anim；11 个 UserCharacters/User_*_Player.prefab、5 个既有 overrideController、新增 AnimationProfiles 下 11 个配置；Impact.prefab 与新增 ImpactContact.mat；两场景 BGM flag。新资源附 Unity 生成的 meta。

原机器人、BeachCharacters.asset、ControlDefaults.asset 的 SHA256 与开始时一致。未改角色模型/贴图、存档/解锁核心脚本、武器伤害、原 Avatar Mask、旧动画、场景地形或项目 packages。

已返回通过结果的 EditMode 验收：

| 验收 | 结果 |
| --- | --- |
| CurrentCombatRepair.Players | 4905 |
| CombatExperience.Players | 3181 |
| CurrentCombatRepair.FeedbackAndButtons | 120 |
| CurrentCombatRepair.Effects | 1009（1000 次 Impact，36 个对象） |
| UserCharacters | 260 |
| Hitscan | 27 |
| CombatRevision | 30 |
| IdentityAudio | 323 |
| PhoneUI | 172 |
| MobileComfort | 382 |
| CombatExperience.GameplayAndGoals | 418 |
| MissionFlow | 127 |
| AnimeValidation | 225 |
| CombatExperience.AttackSchedules | 26 |
| 两场景 authored UI geometry / raycastPadding | 1385 |

本轮补充编译完成后 Console 读取：0 error / 0 warning。PhoneUI 172 项已在最后 UI 预览保护调整后重跑通过，四份实际存档快照不变。

场景收尾已完成：RepairSetup.SaveMusicScene 从原始备份恢复仅因 ExecuteAlways 预览造成的卡片 sizeDelta / Graphic.raycastPadding。BeachTouchHitArea 在加载只读预览时暂缓刷新，并跳过未渲染 Canvas 的 PreviewScene；原实际触摸逻辑不变。BeachMainMenu 保存 diff 仅 musicEnabled=true；两场景 1385 项尺寸、Scale、anchors、pivot、padding 检查一致，SampleScene 的 MoveArea 存在 0.00006103516 参考像素的序列化浮点位置舍入（容差 0.001）。两场景无 Missing Script，原 BGM clip 引用及 loop 保持。没有额外诊断 GO，已关闭 additive SampleScene，Editor 停留 BeachMainMenu。

之后仍需用户授权 PlayMode / Android 设备验收：实际连续开火观感、整段动画/脚步匹配、BGM 的场景切换/暂停，以及 Profiler 的 CPU/GPU/GC/内存数据。未请求或执行 PlayMode。
