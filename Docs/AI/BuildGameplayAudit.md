# 构筑重构审计（2026-10-05）

基线：cleanup-branch / 493cf6b。原有未提交修改：Assets/UI/Beach/BeachSans.asset，保留且不提交。Unity MCP 确认当前项目 D:/unityProject/Beach-Tank、2022.3.62f3c1、Android 目标、BeachMainMenu、非 PlayMode，Console Error/Warning 均为 0。

## 已确认的循环与问题

- 每章三个阶段；击杀即时给金币/XP/备弹，阶段给 8/12/20 金币；阶段间两次六选三数值强化。XP 只增加伤害/生命，不能构筑。
- 钱包 v5 仍有共享 WeaponLevel；价格 100 + 已有等级 × 75，等级 0..5 的累计投入为 0/100/275/525/850/1250。历史没有购买交易记录，无法区分更早的赠送等级；迁移按全部等级退款，优先不损害已有玩家。
- Profile v2 的 unlockedCharacters 与钱包 CharacterMask 双重保存；角色绑定还读 Profile 所有权。迁移必须合并两者，钱包提交成功之后才移除 Profile 旧字段。
- 4 个稳定武器槽：0 初始 AR，1 SMG，2 现称重击枪但仍为单射线，3 与 AR 相同性能。保留槽位、已购装备和已校准枪口/握把，赋予槽 2 霰弹、槽 3 穿透精确射击身份。
- Recover/Sprint 多数是奔跑接近点；Secure/Survive/Defend 都依赖停留/清敌，Defend 和 Escort 的被保护目标、Barrage 的锁定警告已经确实改变压力。需要将教学、组合和考试围绕机制串联，而不是新增任务数量。
- 敌人已有掩体感知、稳定选位、侧翼、撤退、水陆导航、可躲避弹道和蓄力锁定；差异主要隐藏在射击节奏，外形未代表战术职责。Director 有数量上限和提前增援警告，适合扩展威胁预算。
- Boss 已有震地/半血护卫/锁区连击；机制可复用，但 Blast 被桶、热地、空袭、震地、设施和掩体共享。

## 复用边界

复用 RunController/RunModel 的阶段与暂停、AdventureModel 的 XP、版本化钱包/Profile 备份、TapADN 的 RewardVerified 与过期回调 gate、HitscanWeapon 的遮挡与非分配查询、现有导航/海水规则、BarrageSchedule、VFX 池、uGUI/TMP 与 Fade/Move。不要重新接 SDK、替换人物动画或推翻 UI。

## 资源与平台

URP 14.0.12、旧 Input Manager + 输入路由、AI Navigation 1.1.7、uGUI/TMP。代码主要使用预定义程序集，Dirichlet SDK 有独立运行程序集，验证采用 Editor 菜单检查并隔离存档。

Assets/Resources 当前约 3.40 MiB 的序列化/源内容（不含间接依赖）；CoastalOperations 22 个音频源约 5.35 MiB。ThirdParty 既有 KenneyParticles、Quaternius/Guns、PolyHaven、BlenderStudio、AnimeHarbor 和 UserCharacters，已有许可证可复用；不能把源文件大小当成构建占用。AnimeHarbor 源约 654 MiB，UserCharacters 源约 310 MiB。

见 WebGLSizeAssessment-20261004.md：现有 Android APK 454 MB；没有实测 WebGL 构建，之前确认缺 WebGLSupport。Resources 和菜单角色直接引用会进入包；新增资源需小规模、保留许可证、按依赖导入。新增特效应共享材质、限制粒子/池容量，实际 Mobile/WebGL 帧率与包体需要目标构建和设备验证。

## 实施顺序及验收

1. 钱包 v6、Profile v3 合并迁移、两种货币、每枪三层 Mastery、统一四种 Reward Placement；验证退款幂等、写入失败、未来/损坏存档、旧角色保留、回调重复/取消与配额。
2. 四种武器实际距离/移动/散布/穿透差异；保持墙体遮挡。
3. 约 12 张行为 Build，复用 XP，等级与阶段奖励共计约 5–7 次选择，存档恢复构筑。
4. 五种可读特殊敌人及威胁预算，保留普通射手和现有 AI。
5. 区分爆炸/冲击/炮击/治疗/护盾提示，许可证审计后才导入外部素材。
6. 先做第 1、4、5 章机制链并短时 PlayMode 检查，再决定是否扩展。
7. 在现有组件与布局上区分 Build、奖励、商店、危险操作；奖励入口显示奖励和限额。

每阶段编译、Console 和针对性行为验证后单独提交，不 push。所有真实玩家存档应在运行 QA 前备份，结束后还原；测试广告不得伪装为真实奖励核验。

## Phase 1 记录

钱包 v6/Profile v3 迁移、Mastery 数据、Coins/Crystals、统一奖励服务及营地/复活/结算入口已接通。旧广告 SDK 不变；BuildReroll 配额与 placement 已有，卡片入口在 Phase 3 接入。币种仅将既有 shorter-Nova/scavenging 角色作为海晶横向解锁，既有所有权保留。

Unity Edit Mode：BeachEconomyValidation.Run 71 项通过，覆盖钱包 v2–v5 六种等级退款与反复读取、库存、Mastery 独立、校验和、未来存档、未观看/取消/重复/跨局回调、限额、失败写入、Profile 所有权合并及重试。编译无 Error；既有 BeachRewardedAds.nativeLoadTimeout 在 Editor 条件编译下产生 CS0414，未新增 SDK 修改。未使用真实 PlayerPrefs 发奖，未进入 PlayMode。

## Phase 2 — distinct weapon archetypes

- AR precision/aim streak, mobile SMG, seven independent shotgun pellets with range falloff/knockback, DMR penetration/weakpoint chain. Each uses its own three-level Mastery.
- Existing weapon rig bindings, muzzle, tracer and impact assets retained. Magazine resets after the selected definition is applied.
- `BeachWeaponGameplayValidation.Run()` passed 15 checks using real Unity physics in a disposable additive scene; penetration stops at walls and never damages the same multi-collider target twice. Compilation and Console error check passed.
- This is physics verification, not a claim about human play feel or device performance; short PlayMode evaluation follows with the new chapter loop.

## Phase 3 — chapter Build inventory

- Twelve unique behavior cards, capped at seven picks. Direct-shot procs support wet/eel chain, powder/barrels, Dash reload/close combat, and sustained/focus output. Secondary damage cannot recursively re-trigger cards. Ammo drops cap at six and Dash reload transfers existing reserve.
- Reuses Adventure XP. Short chapters use Lv2–6 choices (rather than Lv2/4/6/8/10, which rarely reached enough choices under the existing XP curve), plus two major objective choices. Representative 12-enemy chapter reaches five choices before the result. Objective completion grants 80 XP; interactions grant 10 XP.
- Upgrade HP/damage growth removed. Mid-wave offers pause and resume the same encounter. Build mask, offer and queued levels persist in checkpoints. Active ad reroll is limited to one per chapter and preserves quota on resume.
- `BeachBuildValidation.Run()` passed 28 checks covering checkpoint round trip, pacing, finite ammo, range/focus and real Health-based wet-chain behavior in a disposable scene. `BeachEconomyValidation.Run()` rerun after integration. Console errors: zero.

## Phase 4 — readable threats and budgets

- Added charge windup/locked sweep, healing link with sight checks, directional frontal shield, locked artillery ground strike, and suicide/death explosion with friendly damage. These compose on existing EnemyAI, habitat navigation and death/reward lifecycle.
- Authored five visibly different CC0 rigs already present: crab, ghost, cactus, bee and bat. Healer/Shield/Artillery/Explosive retain functional names appropriate to those rigs; external jellyfish/fugu replacement is optional pending login/GLB conversion, not required to play.
- Director uses deterministic threat plans. Act unlocks: charge 1, healing 6, shield 7, artillery 11, explosive 16. At most eight scheduled land threats, six living enemies, and 6/9/12 living threat caps. Sea populations cap at two. Sea-monster guards prioritize healer threats.
- `BeachThreatValidation.Run()` passed 51 budget/unlock/flank/rig checks. Console errors: zero. Runtime attack timing is evaluated in the later PlayMode pass.

## Phase 5 — semantic combat VFX

- Powder, ground slam, artillery and explosive-enemy bursts use separate authored prefabs. Existing Bullet/Impact/Muzzle kept. Green healing links and cyan chain links use a shared-material pool; shockwaves now reuse eight objects instead of allocating a GameObject/material per proc.
- Reused existing Kenney CC0 masks. Requested external candidates checked with TinyFish against author/vendor pages; licensing/version decisions recorded in `FreeAssetAudit.md`. No external download/import or SDK added.
- `BeachSemanticVfxSetup.Validate()` confirms four effects, 95 particles across one instance of each, bounded lifetimes, real texture dependencies, no particle lights/collision. Bursts cap 40, links 12, shockwaves 8. Console errors zero. Mobile/WebGL frame rate remains unmeasured.

## Phase 6 — chapters 1, 4, 5

- Chapter 1 introduces shooting, charge/Dash and mixed threats. Chapter 4 connects barrel demolition, two cargo deliveries with Dash disabled only while carrying, and a shell-breaking crab Boss. Chapter 5 teaches locked artillery, combines it with charge enemies, then examines shell-breaking under artillery.
- Crab shell reduces direct bullets to 30%; nearby explosions or the freely available Nova open a six-second firing window. A cyan shell arc and HUD instruction show the state. No Build or advertisement is required to open it. Barrels now actually damage objective facilities; Editor validation caught and fixed a destroyed-collider null check.
- Close shotgun pellets raised from 4 to 8 damage; full origin-to-target distance drives falloff even through penetration. Actual player balance awaits testing.
- `BeachMechanicChapterValidation.Run()` passed 20 checks against real mission props/Health: barrel alternative, facility destruction, cargo/delivery restriction, stage rules and shell window. Regression: economy 71, weapons 15, Builds 28, threats 51 passed. Editor compilation has no errors; existing ad timeout and obsolete aim field warnings were identified separately.
- Earlier attempted isolated PlayMode checks did not establish a completed chapter or play-feel verdict. Temporary QA harness initialization problems were fixed, then the harness removed. Real wallet/profile keys were verified unchanged. User's latest instruction: no further PlayMode; finish, compile and build for user testing. Runtime readability, difficulty, weapon dominance and device performance are explicitly pending user testing. Do not expand the other 22 chapters based on unverified play feel.

## Phase 7 — gameplay and reward UI

- Applied small variants to 36 existing controls: paper Build cards with semantic accents/icons, weapon/character ownership and selection states, gold video rewards with a font-independent television icon, and subdued secondary/danger actions. Preserved existing rounded CJK fonts and control geometry. Modal and feedback animation uses fade and short movement instead of scaling/overshoot.
- Runtime-created Build reroll and video revive controls inherit reward styling. Labels show the reward and quota; the reroll label was corrected after static rendering. Main menu summaries for chapters 1/4/5 use the implemented stage rules.
- Inspected static Edit Mode renders of camp, shop, Build and revive at 2400×1080. `BeachPhoneUIValidation.Run()` passed 172 geometry/fullscreen/multi-pointer checks and verified four real save snapshots unchanged. `DynamicTypographyReport()` checked 108 dynamic labels at desktop, 1.5K and 2K resolutions. The settings fixture now performs the same profile-to-wallet ownership migration as runtime initialization before testing Save.
- Compared all 378 original menu and 332 original battle RectTransforms against the phase 6 commit: no position, rotation, scale, anchor, size or pivot changes. New scene objects are only IdentityAccent, IdentityIcon and VideoRewardIcon. Added cleanup for the disposable chapter-validation mission root.
- Editor Console errors: zero. Real device interaction, animations, enemy telegraphs, balance and performance remain for the user's APK test; no further PlayMode was entered.
