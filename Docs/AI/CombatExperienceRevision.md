# 战斗体验、任务引导和玩家动画修正

2026-10-03。已完成静态修改、Unity 编辑器编译和隔离编辑态检查；没有进入 Play Mode，没有执行新的 APK 构建。实际运行手感、完整动作连续性、极限视角穿插、手机性能和难度尚未实测。

## 1. 脚本修改

| 脚本（Assets/Scripts 下） | 实际修改 |
| --- | --- |
| Player/PlayerAnimation.cs | 装备武器时恢复上半身持枪默认姿势；停止射击、结束换弹后回到持枪，死亡时淡出上层。 |
| Player/PlayerCombat.cs | 暴露现有装备和瞄准状态；新 Humanoid 使用手部 IK 时停止随后单独旋转枪械，避免已解算左手与枪分离。原机器人沿用旧瞄准路径。 |
| Player/PlayerWeaponPose.cs（新增） | 共用 OnAnimatorIK，两手协同瞄准；每个 Prefab 仅保存 Socket、握点、骨骼比例补偿和 IK 轴偏移。 |
| Enemy/EnemyAI.cs | 配置化角色射击节奏、章节压力、连射与 Boss 连射；限制受击打断次数，修复自动武器能一直打断敌人射击的问题。 |
| Enemy/EnemyShotSchedule.cs | 一次预警支持有限连射，每轮共用固定瞄准点，取消时整轮失效。 |
| Enemy/EnemyDirector.cs | 给生成的敌人传入当前章节压力。 |
| Enemy/BeachBossController.cs | 幼龙固定区域快速空袭；技能首发、冷却、预警、范围和伤害序列化。 |
| Gameplay/BeachBarrageSchedule.cs（新增） | 容量 12 的固定落点序列；落点、预警、生成、结算和取消独立于后续玩家位置。 |
| Gameplay/BeachChapterMission.cs | 风暴改连续攻击；当前目标显示真实完成数、守点倒计时、防守耐久、搬运/送回动作和限时。 |
| Gameplay/BeachChapterCatalog.cs | 用直接的任务类型标题表达每阶段目标；沿用原来的 75 阶段任务配置。 |
| Gameplay/BeachRunController.cs | 开始阶段时立即发布目标，不再等周期 HUD 更新。 |
| UI/BeachRunUI.cs | 持续显示目标和进度，教程/增援信息不会覆盖目标；强化面板明确下一阶段；压缩任务文字以适配既有手机 HUD。 |
| Gameplay/BeachVfx.cs | 爆炸池容量 4→12，总预算 28→36，避免连续攻击的后续爆炸因池太小被丢弃。沿用现有特效资源。 |
| Audio/BeachAudio.cs | 增加默认音乐播放开关，保留音量设置、场景淡出和音效池。 |

编辑器辅助修改：新增 BeachCombatExperienceSetup.cs、BeachCombatExperienceValidation.cs；BeachUserCharactersSetup.cs 在再次导入时保留握持配置；BeachPhoneUIValidation.cs 更新现有指示器检查，并在临时场景创建失败时恢复源 Canvas；BeachMissionFlowValidation.cs 更新任务文字断言。

## 2. Animator 和 Avatar Mask

- 修改现有 Assets/Animations/PlayerGameplay.controller；没有删除或替换旧 Controller 资产。
- Upper Body 使用原来的 Assets/UpperBodyMask.mask，同一 GUID。启用 Body、Head、双臂、手指和手部 IK；关闭 Root、腿部与脚部 IK。
- Base Layer 关闭 IK Pass；Upper Body 开启 IK Pass，默认状态为原来的 Idle_Shoot_Ar，保留 Empty 等旧状态。
- 编辑態采样验证：相同 Run 帧启用/关闭上层 Fire 后，Hips 位置/旋转和脚部位置保持一致。
- Assets/Animations/WeaponHands/ 新增四个派生 .anim：Idle_Shoot_Ar、Shoot_Autoshot_AR、Shoot_BurstShot_AR、Shoot_SingleShot_AR。复制原有项目战斗动画，仅补手指握持曲线；原始 FBX 动画保留。Reload 继续使用项目原动画。
- 旧角色、旧动画、旧 Controller 和其他旧 Mask 均未删除。

## 3. 新人物动画组合

| 角色 | Base Layer | Upper Body |
| --- | --- | --- |
| Arisa / Souta / Yong | 保留已有效 Retarget 的自带 Idle、前后 Walk、Run、Jump | 项目持枪、Fire、Reload |
| Stylized | 保留有效的自带前进 Walk，其余使用项目移动动画 | 项目持枪、Fire、Reload |
| Tactical | 保留有效的自带 Idle，其余使用项目移动动画 | 项目持枪、Fire、Reload |
| Elle / Futaba / Baka / Mike / Mona / Ryan | 项目原 locomotion | 项目持枪、Fire、Reload |
| 原机器人 Polyart | 原模型及其现有移动结构保留 | 仍使用共用项目 Controller；不额外装新人物握持组件 |

Aim 使用现有持枪姿势结合原瞄准目标和双手 IK；没有使用新角色自带攻击/射击动画，没有增加另一套 Player Controller。现有 Override Controller 保留，核心玩家脚本继续共用。

## 4. 左手和枪械

- 11 个新人物 Prefab 在 RightHand 下建立 RightHandWeaponSocket，枪下建立 LeftHandGrip。
- 保存每个 Avatar 的 Socket 位置/旋转、胸部相对右手持枪锚点、手腕 IK 目标轴偏移。没有假设不同 FBX 的手腕坐标轴相同；编辑态用实际 Animator 解算器校准后保存。
- 根据实际手臂长度调整枪械比例（0.65–1）与可达距离，使短手臂也能握住前握位置。可达距离不够时移动整把枪及右手目标，左手目标始终属于枪。
- 上半身最终 IK Pass 解算左右手，一起朝原射击系统的瞄准点转动。
- 握持权重在 0.18 秒内平滑过渡，瞄准在 0.16 秒内过渡；换弹释放握持，结束后回到握点；死亡/未装备时释放。
- 新人物跑动、射击、混合和瞄准采样中，左手腕最大握点误差 0.000002 米；这是编辑态采样证据，不等同于真机完整动作验收。

## 5. 敌人火力与难度递进

fireRate 在本项目表示两轮攻击的间隔秒数，数值越小越快。

| 敌人 | 配置基础间隔 | 基础预警 | 常规连射 |
| --- | --- | --- | --- |
| Bee | 1.70 秒 | 0.50 秒 | 1 发 |
| Mushroom | 1.55 秒 | 0.50 秒 | 1 发 |
| Cactus | 1.40 秒 | 0.50 秒 | 1 发 |
| Bat | 1.25 秒 | 0.40 秒 | 第 4 章起 2 发 |
| Ghost | 1.05 秒 | 0.40 秒 | 第 4 章起 2 发 |
| Demon | 0.95 秒 | 0.40 秒 | 第 4 章起 2 发 |
| 原 Swarm08 / Swarm09PA | 1.50 秒 | 0.50 秒 | 1 发 |

实际间隔还乘现有战术角色系数：Skirmisher 1、Flanker 0.82、Sentinel 1.12，以及实例错峰 0–10%。第 1 章间隔乘 1.6、预警乘 1.35，线性渐进到第 10 章的完整压力。开局的引导门控、分批入口、人数上限保留，前 3 章普通敌人不连射。

Boss 三档为 1.8 / 1.55 / 1.35 秒、每轮 3 / 3 / 4 发；连射内间隔 0.22 秒。狂怒再缩短间隔。普通敌人受击停顿 0.16 秒、受击反应间隔 0.9 秒；Boss 为 0.1 / 1.4 秒。没有增加普通敌人 HP，也没有修改原 Boss 血量公式。

每轮开始锁定一次瞄准点，后续子弹不会自动改为玩家新位置；原有可见性、掩体、移动与弹道判定保留。是否形成合适的站桩压力仍需实际游玩。

## 6. 空中技能

- 风暴每轮 6–10 次：第 5 章首次 6 次，中段 8 次，后段 10 次；间隔 0.22 秒，每个落点预警 1.1 秒，散布半径 6 米，命中半径 1.6 米，单次伤害 10。
- 幼龙每轮 8 次，间隔 0.18 秒，预警 1.05 秒，散布半径 6 米，命中半径 1.5 米，单次伤害 12。
- 技能开始只读取一次玩家区域，预先生成固定散布落点；释放期间只对这些点结算，玩家移动不会拖动落点。
- 保留可见危险圈和已有爆炸反馈。暂停、结束、死亡会取消整轮未落下的攻击和标记。
- 实际风暴/幼龙组件在编辑态手动推进：分别完成 6 / 8 次结算，移动到区域外后不受伤，取消后不会继续伤害。没有运行游戏 Update 主循环。

## 7. 任务引导

- 标题明确表达海滩清理、夺取信标、回收补给、物资转运、防守、护送、撤离或 Boss 战。
- HUD 持续显示“当前目标”和进度；消灭任务显示真实击败数，守点显示剩余守点时间，防守显示时间/耐久，搬运区分“走近搬运”和“送回仓库”。
- 目标进入阶段时立即发布；移动教程与入口增援只补充标题提示，不覆盖任务。
- 完成后沿用现有阶段推进：强化面板显示“目标完成”和下一任务；选完强化进入下一阶段，通章后现有“下一章”按钮保留。
- 恢复现有 BeachObjectiveGuide 与世界 Beacon；指示器 Graphics 不接收 raycast，不拦截战斗按钮。
- 使用原有 75 阶段组合，没有新增大型任务系统，也没有改动操作按钮、Toolbar 或 Handle 尺寸。

## 8. BGM

现有可用 BGM 只有旧 Lobby / Combat 循环，尚无符合现代夏日二次元动作风格的新资源。本次保留旧 AudioClip 与来源说明，在营地和战斗场景将 BeachAudio.musicEnabled 设为 false。音效、点击反馈、音量存档和音效池保留。

目前游戏将没有循环 BGM；这不是“已经换成新音乐”。没有下载版权不明资源。后续拿到合适音轨后，替换现有 music AudioSource.clip 并启用开关即可，不需重写音频系统。

## 9. 需要的新资源

需要两条有明确使用许可的可循环音乐：营地用轻快夏日/热带冒险曲，战斗用有推动感的 Anime Action / Pop Rock / Guitar / Modern Synth / Drums 曲。避免 8-bit、Chiptune、NES / GameBoy 音色。请保留作者、来源和许可文件；这次无需重新提供角色模型或另装 Animation Rigging。

## 检查证据与限制

| 检查入口 | 通过项数 | 覆盖 |
| --- | --- | --- |
| BeachCombatExperienceValidation.Players | 3181 | 11 新人物 Humanoid、真实 IK 解算、下层隔离、Run/Fire 混合、Aim、换弹释放/恢复 |
| BeachCombatExperienceValidation.AttackSchedules | 26 | 连射固定瞄准、快速落点、取消与逃出范围 |
| BeachCombatExperienceValidation.GameplayAndGoals | 418 | 实际风暴/幼龙逻辑、11 敌人 Prefab、75 目标、三种横屏宽度、BGM 开关 |
| BeachUserCharactersValidation.Run | 260 | 角色、原机器人、动画、存档迁移、开发版/普通版解锁 |
| BeachPhoneUIValidation.Run | 172 | 原控件比例、全屏、射线、双指触摸；四个真实存档快照不变 |
| BeachMissionFlowValidation.Run | 127 | 任务推进、可达目标、继续/重开、开发版章节 |
| BeachAdventureValidation.Run | 42 | 成长、购买和存档迁移 |
| BeachOverhaulValidation.Run | 549 | 75 任务可达、搬运、防守、期限和 HUD |
| BeachAnimeValidation.Run | 225 | 安全开局、入口增援、躲避/掩体、弹道与特效预算 |
| BeachSupplyValidation.Run | 83 | 补给与水面规则 |
| BeachMobileComfortValidation.Run | 382 | 按住反馈、按钮可见性、横屏反向及手机布局 |
| BeachIdentityAudioValidation.Run | 323 | 音效资源、音量设置、旧存档及按钮反馈 |
| HitscanValidation.Run / CombatRevisionValidation.Run | 27 / 30 | 射击、取消、移动/水陆与反馈回归 |
| BeachPolishValidation.Run / BeachMobileReleaseValidation.Run | 155 / 23 | 角色属性、普通版支付/解锁和入口输入回归 |

编辑态预览位于 .utmp/combat-experience/*-run.png 与 *-reload.png。已检查全部跑动预览和代表角色换弹预览。Unity 最终不在 Play Mode，编译结束、Console 无错误；开发版开关恢复为 true。真实 ControlDefaults 与 BeachCharacters 目录配置 SHA256 和修改前一致，两场景 Toolbar/Handle 实测尺寸一致。

追加的全界面 TypographyReport / DynamicTypographyReport 调用没有返回完整结果，不计为通过。本次新增目标的 75 阶段 × 3 比例宽度检查已单独通过。

仍需用户允许的后续运行验证：Idle→Aim→Run→Fire→Reload 全流程和急转/跳跃/相机极限角度；所有人物枪身穿插；不同章节站桩与移动受到的压力；空袭真实可见性/躲避窗口；新玩家是否在 3–5 秒内理解目标；手机帧率、触摸手感与音乐听感。没有宣称完整运行验收或 Android 构建已通过。
