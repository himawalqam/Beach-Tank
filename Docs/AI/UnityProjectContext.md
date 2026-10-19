# Unity Project Context

## 2026-10-19 护送岸边查询热点与失效敌人引用

用户本轮任务顺序为2卡顿/内存→1清理→3恢复Character0/1/2，明确只做Edit Mode。已将 EnemyHabitat.TryProject 回退循环的距离筛选前置：实际护送坐标投影约77ms→0.24ms，完整寻路158ms→4.4ms，保持合法落点一致、热查询零分配。护送扫描移除死亡/禁用/已销毁攻击者引用，EnemyDirector Tick 剔除已销毁 ownedEnemies。262项落点/完整护送/反复创建销毁/引用清理检查通过，覆盖9/13/16/24章，预热后对象、材质、网格数量稳定。未做PlayMode帧率或运行堆采样，不能宣称实战问题已全部排除。详情 [EscortStall-20261019.md](EscortStall-20261019.md)，证据 `Docs/Testing/EscortStall-20261019/`。

## 2026-10-19 按 Demo 原布局与灯光修正 KingdomBattle

此节覆盖下方初版地图布局。用户不接受重拼版本，要求直接对齐 `Demo Stylized Medieval`，尽量少改。现已以源 Demo 为底本保存 KingdomBattle，所有原环境层级、坐标、比例、网格、材质、TerrainData、水面、城墙、护城河和植被保留，仅替换相机并迁入游戏组件。原示例两处 Volume（全局及相机）均保留/复制；主光方向、颜色、0.5 强度、温度、阴影、Flat 环境光 1.27、天空盒与后处理匹配。新场景 `BeachChapterMission.preserveSceneLighting=true`，防止开局天气覆盖；海岸默认 false。

可玩边界约178×174米，围墙主体约122×113米，外围原环境保留背景。35 个任务点/陆地出生口可达；三条护送航线移至原护城河东侧、玩家走外岸。22章过桥点和24章保护船从 BeachTownLayout 可选场景配置读取，海岸保持原默认坐标。两座吊桥只补不可见碰撞坡面接缝，并用玩家实际 CharacterController 配置验证通行，未动模型。独立 KingdomNavMesh、KingdomEscortRoutes 和 KingdomGateSeams 位于 Gameplay/KingdomTown。

39阶段103项任务检查、35导航点和39901项Demo一致性/引用检查通过，10115组件无丢失或跨场景引用。对照图 Kingdom-*.png 与 Demo-reference-*.png、DemoAlignment.txt 和 BridgeCollision.txt 位于 `Docs/Testing/RifleKingdom-20261019/`。CLI 操作、未PlayMode/构建/提交/推送；实际整章通关与真机性能未测。修改前地图/导航备份在 `.utmp/kingdom-before-demo-20261019-*`。用户其他未提交改动（包括本轮并行出现的 BeachPerformance.cs）保留，未替用户修其格式。详情见 [RifleKingdom-20261019.md](../Design/RifleKingdom-20261019.md)。

## 2026-10-19 新导入 Rifle 动画与旧王国小镇（初版，地图由上节替换）

用户确认 1–12 章现有海岸、13–25 章同岛旧王国围墙小镇，沿补给线登陆并救援居民。已通过 CLI 创建并绑定 `Assets/Scenes/KingdomBattle.unity`，加入 Build Settings，章节入口及跨 12→13 继续按章节选择地图；原 SampleScene、BeachMainMenu 文件未改。小镇约 98×140 米，取材新 Medieval 示例的完整建筑组合，保留港岸、桥、水路及原任务地形高差，使用独立地形/材质层/NavMesh，三地区分别为旧港、市集救护街、内城遗迹广场。

除铁卫外八角色已接入 `Assets/Gameplay/RifleAnimations/RifleGameplay.controller` 与各自配置。来源原先 Generic，选中 18 段已通过 ModelImporter 转为 Humanoid。跳跃截取为 0.65 秒，空中使用腾空保持姿势；五枪、八角色按护木与掌指位置重新校准。铁卫保留自己的动画，原用户 PlayerGameplay 控制器不覆盖。18/20 章的实际巨龙 Boss 长约 8 米，有生命/AI/攻击/任务结算；19/21/22 无 Boss。新地图为大型敌人保留广场，没有删除真正 Boss。

35 导航、103 后半段阶段配置、3993 瞄准握持、2967 动画控制权、366 即时发弹、13256 站立开火及 1919 V2 任务证据通过；八角色新绑定和场景配置核对通过，当前编译完成、Console 0 errors/0 warnings。全程 Edit Mode，未 PlayMode、打包、提交或推送；实际通关、动态避障、异步切换及真机手感未验证。保留 Arisa 层级、Owerview、URP、材质与字体等原用户修改。详情见 [RifleKingdom-20261019.md](../Design/RifleKingdom-20261019.md)，证据在 `Docs/Testing/RifleKingdom-20261019/`。历史预览脚本当前不在文件基线中，不沿用旧预览结论。

## 2026-10-17 螃蟹加载帧动画

用户认可螃蟹搬补给概念图，选择简单帧动画，已通过内置图片生成工具生成透明分件，再在 Unity Edit Mode 烘焙出同一角色的 24 帧。`Assets/UI/Beach/Loading/CrabCrewLoop.anim` + `CrabCrew.controller` 原生 Image Sprite 动画，12 fps / 2 秒循环、Animator UnscaledTime；两侧蹬腿推拉、箱顶挥钳、箱子轻摆和尘土/汗滴都有动作。两个场景加载 UI 已替换旧进度条，原场景激活和声音流程保留。58 帧检查、70 场景 UI、64 文案检查与原生 AnimatorControllerPlayable 循环采样通过，编译成功、当前 Console 0 errors、Edit Mode stopped。GIF 在 `Docs/Design/CrabLoading-20261017/CrabCrewPreview.gif`；来源、再生成、图集模式和验证限制见 [CrabLoading-20261017.md](CrabLoading-20261017.md)。继续官方 CLI、直接改源码、禁止 Play Mode；未做实际异步跳转或真机/打包验证。

## 2026-10-17 电击、设置层级与分散

电击枪命中时传导至目标周围 6 米内的水陆敌人，二次伤害 45%，墙体阻挡，按敌人去重且每发最多叠电一次；Boss 保留护甲与免控。电流使用青白闪动折线，64 条电弧上限。玩家弹道槽普通按需 6 个、霰弹 16 个，敌人原有 3 个不变。设置在激活后独占上层 Canvas，隐藏/禁用下层 UI，关闭恢复；局内与试用共用 Esc 返回优先级。敌人导航入口增加落点预订、分散和待机让位，保留冲撞/技能锁定。详见 [ElectricModalCrowd-20261017.md](ElectricModalCrowd-20261017.md)，证据在 `Docs/Testing/ElectricModalCrowd-20261017/`。继续 CLI、直接改源码、禁止 Play Mode；实际群体走位与真机手感未做运行验证。

## 2026-10-17 Boss 反馈与海岸商店

当前用户要求：使用官方 Unity CLI 控制 Editor，C# 直接改源码，禁止进入 Play Mode。此机 CLI 已安装为 `C:/Users/himawari/AppData/Local/Unity/bin/unity.exe`（1.0.0-beta.13），项目仍为 Unity 2022.3.62f3c1。

第四章第三阶段仅在 Boss 半血时补给一次，取消入场箱；四龙按本地移动方向选择倒退动画。所有龙型技能及旧版 Boss 技能接入八种专用 VFX、火球外观和七种音效；使用新下载的 Kenney CC0 预设/音效与现有外部网格资源，特效池硬上限 73。商店保留原海岸美术，横向分类、三列商品、分离图片/文字/购买操作；修正工具包与浮灯的图集切片。详情、素材来源、验证边界见 [BossShop-20261017.md](BossShop-20261017.md)，证据在 `Docs/Testing/BossShop-20261017/` 与 `Docs/Testing/BossAmmo-20261017/`。禁止用这些 Edit Mode 结果宣称已经进行实战或真机验收。

## 2026-10-14 海晶消费、整章结算与四龙 BOSS

最新规则覆盖下方历史续章/技能广告记录：章节内不存档，退出重新从第一阶段开始；击杀/阶段金币整章成功才入账，失败或未完成退出不发币。护航维修 30 金币/60 船体生命；弹药与医疗箱每阶段各最多 1 个、候选概率 35%/25%。技能消耗 1 海晶恢复 50 能量和 50% 次数向上取整（Dash 3、专属 2）；弹药 1 海晶/60 备用，关闭空弹提示后左下角可重开；所有海晶入口确认，支持作者每日 5 次。精确枪单发、霰弹三连发、其余自动；用户确认 Styloo 三枪已海岸配色接入，原海风枪保留。

FourEvilDragonsHP 四种实际 Generic rig/动画已接入派生 BOSS Prefab，4～6 种贴合龙型的预警技能；9 个 BOSS 章节为 4/10/12/15/18/20/23/24/25，新增 12/18/23，生命 1290～4800。CLI ready，全程 Edit Mode，编译成功/当前错误 0、两个既有 CS0414；四龙 123、章节及维修 55、经济 81、资源 111、商店确认 35、武器物理 15、四枪握点瞄准 3201 检查通过，18 Prefab/2013 组件无丢失脚本或失效引用。未测 PlayMode 实战导航、真机性能和最终平衡；未构建/提交/推送。保留用户原字体修改。详见 [SeaCrystalAndDragons-20261014.md](SeaCrystalAndDragons-20261014.md) 及 `Docs/Testing/SeaCrystalRevision-20261014/`。

## 2026-10-13 战术章节策划与首批改造

用户确定“战术为主，结合动作”，允许增加敌人类型和模型；当前继续 CLI、禁止 PlayMode，不打包/提交。完整 25×3 目标策划为 `Docs/Design/CampaignFunPlan-20261013.md`，修改前实际配置另有 CSV。首批 1/3/6/8 章已接入：通路准备/短自动出口、盾墙换线/可暂放货物、正式港口准备及跨段救护伤损、单份主网干扰与本地终端分离。普通补兵持续，但有限支援不再被普通配方无限复制。前三章分阶段射击倍率1.6/1.45/1.3；普通蟹保持20m/s、13m、.42前摇，起手最少8.5m并重新选位、3m走廊预警/.7收招；盾兵射击时固定朝向窗口。结果页整章免费重开与精确续章/复活分离，次数保持5/3，技能按钮不显示次数。Unity编译无错误、两项已有CS0414；隔离编辑模式任务/资源/UI/经济/GetHit/射击/旧样板/Boss回归通过，实机趣味/手感/运行时导航未测。其余21章和两个新怪种/模型仍为策划目标。实施、验证和发现见 `Docs/Design/CampaignFunImplementation-20261013.md`，新证据 `Docs/Testing/CampaignFun-20261013/`。保留此前变更和用户字体资产，不用历史报告代替当前实现。

## 2026-10-13 冲锋蟹命中反馈与玩家 GetHit

复用项目 UnityChan `DAMAGED00` Humanoid 受击片段，通过 CLI Editor API 给共享玩家控制器增加 GetHit，速度 1.8、约 0.63 秒，九个可玩角色继承。冲锋蟹实际命中新增短推力、池化接触特效和 0.18 秒镜头反馈；受击期间上半身/IK 让权，短暂中断动作，结束恢复。无敌不触发，护盾保留接触反应，致死让死亡优先，重复扫掠不重复命中，重开/禁用清理。

186 项九角色受击验证，原全身射击 13,256、IK 2,967、即时发弹 366，以及 AI、次数/续章/复活和低血量恢复回归通过。全程 CLI、Edit Mode；原生碰撞运动和真机手感未测，未构建或提交/推送。资源、改动与证据见 [CrabImpact-20261013.md](CrabImpact-20261013.md)。长 CLI eval 的命令毫秒预算放在 `--` 后（`-- --timeout 60000`），全局秒数另用 `--timeout 60`。

## 2026-10-13 章节次数、广告恢复与 AI 敏捷度

每章三阶段共用冲刺 5 次、角色专属技能 3 次；次数独立存档，阶段/复活/继续章节不重置。失败后的重新挑战恢复次数、能量和技能冷却，原任务章节阶段检查点仍保留；显式死亡续章保留次数。技能按钮保留名称/冷却，剩余次数只在左下角面板显示。每阶段 HP 低于绝对值 20 自动提示一次，完整观看现有广告且核验成功才满血恢复，可关闭继续，已提示/恢复阶段保留于存档。

敌人修复旧零速配置，加快决策、移动、转向与受击恢复；前期开始共享有限视线记忆、侧翼、错峰攻击、通道让路，后期盾兵护卫与治疗接近伤员。冲锋蟹 20 米/秒、13 米、0.42 秒前摇；合法路径、减速及中断参数恢复共用真实 NavMesh 查询验证。

Unity CLI 编译完成、无错误，两个既有 CS0414 警告保留。1,283 项规则/组件/控制器/四尺寸 UI 检查和 1,945 项 HUD 文字边界检查通过；实际广告 SDK、原生 Agent 运动与实战平衡未测。全程 Edit Mode、未构建或提交/推送。详情及证据见 [ChapterAgility-20261013.md](ChapterAgility-20261013.md)。

## 2026-10-13 Unity Pipeline 嵌入源码适配

用户后续要求通过 Unity CLI 操作本工程，编辑器控制优先走 CLI。已安装 `C:/Users/Test/AppData/Local/Unity/bin/unity.exe`（1.0.0-beta.6）；显式指定 `--project-path "E:/PrivateFile/UnityProject/Beach Tank"`，避免操作其他打开的 Unity 工程。当前版本不支持新版技能文档的 `--caller` / `--skill` 调用标记参数，使用该版本实际支持的命令语法。

从 Unity Registry 下载 `com.unity.pipeline@0.8.0-exp.1` 并校验 SHA-1，嵌入 `Packages/com.unity.pipeline`，适配 Unity `2022.3.62f3c1`。处理 PluginImporter v3/v2 格式、旧输入系统下缺失的固定引用、物理材质类型名称、材质原始渲染队列、控制台统计与不可用的新版遥测 API。UPM 自动新增 Mono.Cecil 1.11.6，原 manifest 未改。

五个包程序集实际编译及加载通过；主工程 Pipeline HTTP 服务 `ready`，控制台 0 errors / 0 warnings，代码求值与材质队列往返通过。隔离验证还检查 160 个命令和四种物理材质名称的 dry-run。临时 Editor 诊断已移除；不进入 Play Mode、不构建，保留用户字体修改，未提交/推送。来源、补丁及验证边界见 [UnityPipeline-2022Compatibility.md](UnityPipeline-2022Compatibility.md)。

## 2026-10-12 25 章玩法重构

基线 `cleanup-branch / eb6a8e0`，开始时干净；实际实现章节卡片单击选择、可达地面技能与采样寒潮、第 22 章抢修/追逐/撤离、统一停战、小队情报与协作、侦察/跃袭兼容原型、九技能平衡、六场首领机制与最终首领准确生命值存档。75 阶段接入 Region、入口、敌人组合和目标点位；新增供电、警报返程、联动、诱敌、战术选择、光束节点与两桥任选。原普通防守/生存上限改为 60/65 秒；旧广告、经济、输入、角色权限与存档兼容规则保留。完整实施、每批证据与未完成美术/真机内容见 [Reconstruction-20261012.md](Reconstruction-20261012.md)。

全程 Edit Mode，不进入 PlayMode；用户最新要求不再打包，由用户自行打包。当前无后台构建，未提交/推送。编译无错误；475 任务/导航/窄屏文字/一次支援续章、20 敌人/首领/存档、34 技能、834 V2 证据和旧经济/资源/续章回归通过；实际通关、平衡与 Android 性能未验证。历史构建报告提示当前 SDK Build Tools 32.0.0 低于目标所需 34.0.0，最终源码没有打包。

## 2026-10-10 站立全身射击与角色 Idle

按用户反馈撤回上一轮的未开火 Idle 持枪关闭和 Base IK 改动，恢复原持枪层与上层 IK 执行方式，仅保留站立开火完整 `Shoot_Autoshot_AR`。Base/UpperBody 的 `StandingFire_AR` 同步使用原始只读 FBX；未开火、停止射击、换弹完成、重新开始恢复原 `Idle_Shoot_Ar` 持枪层。Base IK Pass=false、UpperBody=true，移动/蹲下/空中保持原处理。九角色/三模式 13,256 全身输出/状态/待机持枪/左右行走与侧向奔跑检查、366 即时发弹及 2,967 原 IK 回归通过，编译无错误；不进入 PlayMode、不构建。详见 `StandingFullBodyFire-20261010.md`。本轮基线 58aa97b5，未提交/推送；保留开始前菜单/字体修改。

## 2026-10-09 角色续章、档案和技能表现

修改前备份 `42329cb`，用户要求本轮完成后提交并推送 `origin/cleanup-branch`，冲突以本机版本为准。续章不再用旧存档角色覆盖当前选择，换人保留生命和能量等章节资源，但不继承旧角色临时技能效果；武器恢复经过权限检查。已解锁收藏卡点击即选用保存，未解锁仅预览。新增共享九角色档案面板与简短背景/技能/行动建议，扩大技能按钮并检查四种屏幕比例。Elle 诱饵替换成实际角色/可见武器的半透明网格投影；全部九技能补充对应世界特效，临时网格和材质由技能清理，持续效果暂停冻结、同角色续章恢复。未新增 Editor 脚本，复用既有验证入口。15 续章、34 技能、145 档案/卡片、588 HUD、47 权限、22 流程检查通过，288 档案/1607 HUD/1224 收藏商店文字无溢出；九技能编辑器渲染已检查，原菜单对象未丢失，地形/导航加载正常，新 Shader 无编译信息。仍不进入 PlayMode、不打包。详见 `Docs/Design/CharacterPresentation-20261009.md`。

## 2026-10-09 前期节奏与开发版权限

当前路径 `E:/PrivateFile/UnityProject/Beach Tank`，修改前本地备份 `d699b94`。第一章改为双夺点、双交付、60 秒生存；第二/三章增加任务动作，第三章引入原有盾兵，生存/守点由 60 秒逐步增长至 200 秒。没有增加刷怪上限、预算或每批数量；长任务通过环境危险分段和既有敌人目标重新分配加压。开发版免费开放四武器/九角色/全部章节，测试武器选择跨场景保留但不写永久库存；正式版非赠送武器与角色海晶解锁，金币仍用于熟练度与补给。角色价格继续 2～15，武器 2/4/3；老库存保留。详见 `Docs/Design/CampaignPacing-20261009.md`。编译与编辑模式任务、实际菜单、资源继续、旧特殊章节、经济回归通过；不进入 PlayMode、不打包，本轮调整尚未提交，未推送。

## 2026-10-07 首批章节机制重构

当前 0.4.0 / code 8 开发者 APK 已生成。用户要求不进入 PlayMode、不提交 Git，改动留在工作区供用户检查。按外部设计提示词默认范围，只完整改造 5/6/8/25 共 12 阶段；其余 21 章保持原实现并提供后续蓝图。新增 Operation 状态接入原 Mission/Director/Health/Run/UI：第五章单束诱导与指挥官窗口，第六章药箱和标记破坏者，第八章两种设施后果与核心，第二十五章设施选择、顺序锚点、幼龙窗口与手动信号。保留即时射击/全上半身动作、广告、触控布局和资产。141 项真实场景机制/导航、20 项原机制、128 项流程/存档、172 项手机布局及既有射击/Animator/hitscan/构筑回归通过。构建 0 errors / 4 已有警告；APK CRC、双 ABI、0.4.0 元数据和同前版 v1/v2 签名通过。真机手感、基础枪实战通关和帧率未测。见 `Docs/Design/ChapterOperations-Implementation-20261007.md`、`Docs/Testing/ChapterOperations-PhoneChecklist-20261007.md`；交付目录 `Builds/Android/ChapterOperations-0.4.0/`。

## 2026-10-06 Imported sky beam effects

User-imported Free3DVFXSamplerVol2 has been selectively integrated after inspecting its MeshFxPlayer, geometry and shaders on Unity 2022.3 / URP 14. Artillery and dragon barrage warnings use ground glyphs matching their original damage radii; impact explosions use a short 6m downward LaserBeam derivative. Damage, warning time and barrage schedule remain unchanged. Originals preserved. 78 new Edit Mode checks, semantic VFX validation, 51 threat checks and 20 chapter checks passed; static rendering inspected. No PlayMode. Android 0.3.2 / code 6 built successfully, ~407.7 MB, 0 errors / 4 existing warnings; APK integrity, two IL2CPP ABIs, version and matching v1/v2 signer verified. Local b03986a, no push; generated TMP atlas cache excluded. Waiting for user phone test. See SkyBeamVfx-20261006.md for artifact/hash and phone checks.

## 2026-10-05 构筑循环重构

最新手机反馈修复：0.3.1 / code 5 已生成，约 407 MB，0 errors / 4 warnings，签名/版本/完整性核验通过。结算四按钮分区；XP 不再弹构筑卡，前两阶段各一次付费三选一（10/15/20 金币），最终阶段直接结算；复活只用 2 海晶或视频。Arisa/Souta/Yong 退役，保留历史库存位，免费起始/回退角色为 Futaba（casual，slot 5）。冲锋蟹根朝向始终对齐锁定方向，模型本身 +Z 正面正确。详见 FeedbackFixes-20261005.md；本轮始终未进入 PlayMode，等待用户实机复验。

最新指示：不再进入 PlayMode。完成全部修改、确认编译并打包，等待用户实机测试。第 1/4/5 章机制改动已完成；没有建立完整 PlayMode 通关或手感验收结论。后续不得把 Edit Mode 检查当成真人游玩验证。

- 当前根目录 D:/unityProject/Beach-Tank，基线 cleanup-branch / 493cf6b；Unity 2022.3.62f3c1 / URP 14 / Android，现有 CoplayDev MCP 已连接。保留用户字体资产修改。
- 最初允许短时 PlayMode，最新指示已改为禁止；后续仅 Edit Mode、编译与构建，等待用户测试。
- 审计与阶段记录见 BuildGameplayAudit.md。钱包 v6 只有 Coins/Crystals/稳定库存槽/每枪 Mastery/营地每日奖励配额；旧统一等级按历史价格退款并立即迁移存档。Profile v3 不存角色所有权；旧角色列表先合并到钱包并保存后才移除。
- BeachRewardService 统一 CampCrystal / Revive / BuildReroll / ResultBonus 核验后的奖励。保留现有 TapADN SDK 和核验流程。营地每日 3 海晶（UTC 日界），广告复活/重抽每章一次，结算追加基础收益 50%。金币救援与广告救援独立可选。
- BeachEconomyValidation.Run 已在 Unity Edit Mode 通过 71 项行为检查，全部使用内存存储；Unity 编译通过。重新编译暴露既有 SDK 条件编译 CS0414 警告，未改广告 SDK；没有编译 Error。
- 七个阶段已分别本地提交。最终 Android 开发者 APK 为 0.3.0 / code 4，IL2CPP ARM64 + ARMv7，构建成功（0 errors / 2 warnings），约 500 MB。完整性、版本及与上一版一致的 v1/v2 签名已核验。文件、哈希与用户测试步骤见 BuildReworkUserTest.md。未推送，等待用户测试。

## 2026-10-03 Asian coastal town update

- Baseline `cleanup-branch` HEAD `59dd214`, clean before this task. Official Stylized Asia Demo analyzed read-only before rebuilding the environment in SampleScene. See [AsianCoastalTown.md](AsianCoastalTown.md) for layout, assets, evidence, preserved systems and limitations.
- SampleScene now has arrival / winding streets / raised shrine courtyard / open Boss terrace, two tidal bridges, authored cover and region-specific objective/spawn points. Legacy environment objects remain in a disabled group. Existing UI dimensions and core player/enemy/save systems are retained.
- Shared PlayerGameplay weapon layer uses the new UpperBodyWeaponNoHead derivative; original mask and all character/animation assets are preserved. Edit Mode sampling isolates Head/Neck while retaining foregrip IK across all 11 supplied Humanoids.
- Collider-based NavMesh has short bridge-lip links and a shallow-water navigation exclusion band; deep sea remains navigable for water enemies. No PlayMode, external resource or new plugin. No Graphics/Quality/URP replacement. Device/runtime performance remains unverified.
- The earlier developer APK/WeChat handoff was interrupted and is not evidence of a successful handoff. Current task prioritizes this user's subsequent environment reconstruction and static validation.

## 2026-10-02 current workspace update

- Current root: `D:/unityProject/Beach-Tank`; Unity `2022.3.62f3c1`, URP 14, active Android target.
- 2026-10-03 current repair supersedes the earlier locomotion/BGM policy: native locomotion where supplied, explicit per-avatar profiles/fallbacks, shared existing upper-body IK, cached impact fallback plus improved bounded/prewarmed particles, authored button-scale restoration and existing Lobby/Combat BGM enabled. See [CurrentCombatRepair.md](CurrentCombatRepair.md) for actual clip bindings, evidence and files. No Play Mode; authored controls and the robot are preserved. User authorized a developer Android APK and delivery to their WeChat File Transfer Assistant.
- Current repair baseline: `cleanup-branch`, HEAD `62fdd4b`; clean at start and fetch confirmed 0/0 versus `origin/cleanup-branch`. Current edits belong to this repair. Connection recovered after earlier D3D11 device errors without restarting Editor. Final scene-geometry save audit (1385 checks), AnimeValidation (225) and AttackSchedules (26) passed. Preview callbacks are isolated when preserving scene UI; final PhoneUI repeat passed 172 checks. APK build is in progress; do not enter PlayMode.
- Latest revision restores cartoon sand, enlarges mobile controls and cards, adds optional button visibility / held feedback, fixes victory-to-next-chapter flow, strengthens bosses and allows both landscape directions. See [MobileComfortRevision.md](MobileComfortRevision.md). User explicitly prohibits Play Mode; use isolated Edit Mode validation and static previews.
- Follow-up UI sizing is user-authored: joystick 215, most combat buttons keep their original dimensions with 0.7 scale (left fire 0.8). `BeachControlDefaults.dimensions/scales` are authoritative for gameplay and preview. Preserve the authored Toolbar/Handle in both scenes; do not rerun old styling installers to enlarge them.
- October overhaul: `BeachStageCatalog` defines 25 × 3 distinct stage contracts. Mission rules, new medium-detail characters, prop assets, sand materials, particle pool and bottom-centre HUD are documented in [OctoberGameplayOverhaul.md](OctoberGameplayOverhaul.md).
- `BeachOverhaulSetup.Install()` authors the revision in Edit Mode. Real PlayerPrefs must be backed up before Play Mode QA and restored afterwards with `BeachOverhaulValidation`.
- The older generated section below describes the previous checkout and remains historical context.

<!-- unity-onboarding:generated:start -->

## Project Summary

- Project root: `E:/PrivateFile/UnityProject/Beach Tank` (`Beach Tank`)
- Last analyzed: 2026-09-29
- Last analyzed commit: `f8b50718a863ea1657df39975ceae0baf98a8e1c` (`feat: add paged chapter selection to main menu`)
- Locally known branch: `cleanup-branch`; `origin/cleanup-branch` points to the same commit. It is 9 commits ahead of `origin/main` (`4daa027`). The remote could not be queried because GitHub credentials are unavailable, so remote freshness is unverified.
- Existing uncommitted user changes at analysis time: modified `Assets/Gameplay/FreeArt/Crab_Boss.prefab` and untracked `Assets/PolygonNatureBiomes/`. Preserve these.

## Confirmed Environment

- Unity: `2022.3.62f3c1` (`ProjectVersion.txt` revision `1623fc0bbb97`).
- Render pipeline: URP 14 (`com.unity.render-pipelines.universal` 14.0.12; `ProjectSettings/GraphicsSettings.asset` references a custom render pipeline asset).
- Input: legacy Input Manager plus project `PlayerInputRouter` and touch controls. `activeInputHandler: 0`; no Input System package dependency.
- Editor's current active build target: `StandaloneWindows64`. This is not proof that other platforms are unsupported.

## Important Packages And Frameworks

| Area | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Rendering | URP 14.0.12 | Confirmed | `Packages/manifest.json`, `ProjectSettings/GraphicsSettings.asset` |
| UI | uGUI 1.0.0, TextMeshPro 3.0.7 | Confirmed | `Packages/manifest.json` |
| Navigation | AI Navigation 1.1.7 / NavMesh | Confirmed | `Packages/manifest.json`, `Assets/Scripts/Enemy/EnemyDirector.cs` |
| Editor bridge | CoplayDev MCP for Unity v10.0.0, connected | Confirmed | `Packages/manifest.json`, active MCP instance `Beach Tank@6f5d2dec706e1f15` |
| Tests | Unity Test Framework 1.1.33 | Confirmed | `Packages/manifest.json` |
| Other | Timeline 1.7.7, Visual Scripting 1.9.4 | Confirmed dependency; first-party usage unclear | `Packages/manifest.json` |

## Directory Structure

| Path | Purpose | Confidence | Evidence |
| --- | --- | --- | --- |
| `Assets/Scripts/Gameplay` | Run/session orchestration, run model, progression/profile and persistence, scene flow, supplies | Confirmed | Representative source files |
| `Assets/Scripts/Player`, `Camera`, `Weapon`, `Enemy`, `Environment` | Player movement/combat/input, camera, hitscan/ammo, enemy AI/spawning, arena and water systems | Confirmed | Folder contents and representative scripts |
| `Assets/Scripts/UI`, `Managers`, `Platform` | HUD/menu/touch controls, object pool/UI manager, platform storage and rewarded-ad bridge | Confirmed | Folder contents and representative scripts |
| `Assets/Scripts/Editor` | Editor setup utilities and menu-invoked structural/behavior validation | Confirmed | Seven `*Validation.cs` files plus setup scripts |
| `Assets/Scenes` | `BeachMainMenu.unity`, gameplay `SampleScene.unity`, and NavMesh assets | Confirmed | Files and MCP Build Settings |
| `Assets/Gameplay`, `Prefabs`, `Materials`, `Animations`, `Settings`, `Shaders`, `UI` | Game content and rendering/UI assets | Likely | First-party asset folders |
| `Assets/ThirdParty`, `Plugins`, named art packs | Imported/vendor assets and integrations | Likely | Folder names and imported content |
| `Docs` | Feature notes, release-overhaul baseline and next-session plan | Confirmed | Existing Markdown files |

## Assembly Boundaries

- No `.asmdef` or `.asmref` files were found under `Assets`; scripts use Unity's predefined `Assembly-CSharp` and `Assembly-CSharp-Editor` assemblies (the generated project files also reflect these names).
- Editor-only scripts are separated under `Assets/Scripts/Editor` and `Assets/Editor`.
- Runtime code is a fairly broad predefined assembly; no explicit module-level assembly boundaries are configured.

## Scenes And Startup Flow

- Enabled build scenes, confirmed with Unity MCP: index 0 `Assets/Scenes/BeachMainMenu.unity`; index 1 `Assets/Scenes/SampleScene.unity`.
- Likely player startup: `BeachMainMenu` (build index 0), with menu UI and `BeachMainMenu` / `BeachRewardedAds`; `BeachSceneFlow` loads the battle scene and returns to the menu.
- Current Editor scene: `BeachMainMenu` (loaded, 4 roots, reported dirty). The scene was only inspected; do not save it without an explicit task.
- Menu scene root objects include Main Camera, Lobby Sun, BeachLobbyUI (Canvas/menu/ad components), and EventSystem. Gameplay scene hierarchy was not opened.

## Architecture

| Pattern | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Runtime composition | Scene-wired MonoBehaviours with serialized references; `BeachRunController` coordinates player, combat, enemy director, UI and services | Confirmed | `Assets/Scripts/Gameplay/BeachRunController.cs` |
| Domain state | Plain C# `BeachRunModel` owns run phase/waves/upgrades; progress/profile and save repository separate persistence logic | Confirmed | `BeachRunModel.cs`, `BeachProgressStore.cs`, `BeachProfileStore.cs`, `BeachSaveRepository.cs` |
| Input | `PlayerInputRouter` samples keyboard/mouse and touch into one input snapshot consumed by player/camera/combat | Confirmed | `Assets/Scripts/Player/PlayerInputRouter.cs` |
| Combat/world | Component-based MonoBehaviours; `EnemyDirector` manages encounter spawning and uses NavMesh / object pooling | Confirmed | `PlayerCombat.cs`, `EnemyDirector.cs`, `ObjectPoolManager.cs` |
| Scene routing | Static `BeachSceneFlow` loads menu/gameplay scenes; not a persistent service locator | Confirmed | `Assets/Scripts/Gameplay/BeachSceneFlow.cs` |

## Coding Conventions

- No first-party namespaces found in `Assets/Scripts`; types live in the global namespace.
- C# uses Allman braces and compact method/guard formatting; private serialized fields commonly use `[SerializeField] private camelCase`.
- Unity lifecycle methods are used for component setup and updates; no async framework detected in the first-party code reviewed.
- Follow repository `AGENTS.md` guidance: keep related fields together, preserve neighboring formatting, avoid unrelated reformatting.

## Testing And Validation

- Unity Test Framework 1.1.33 is installed. MCP enumerated two generic entries named “Beach Tank” (EditMode and PlayMode); concrete test names/coverage were not established.
- No test `.asmdef`, test-specific C# files, or NUnit/UnityTest attributes were found in project `Assets` source during this pass.
- Seven editor validation scripts exist under `Assets/Scripts/Editor` (free art, loop, hub, supply, combat, hitscan, island gameplay); these are project-specific editor checks, not confirmed Unity Test Framework fixtures.
- No tests were run. No CI workflow/test command was identified in this pass.

## Available Unity Tooling

| Capability | Status | Evidence |
| --- | --- | --- |
| Unity connection and version | available | MCP instance `Beach Tank@6f5d2dec706e1f15`, Unity 2022.3.62f3c1 |
| Editor/play state | available | Editor idle, not compiling, not in Play Mode |
| Console read | available | MCP read returned 0 error/warning entries at inspection time |
| Build settings / scene listing | available | MCP confirmed both enabled build scenes |
| Active scene / hierarchy inspection | available | MCP read `BeachMainMenu`; scene reports dirty |
| Asset, script, test and build tools | available | MCP exposes CoplayDev tools; only read-only inspection was used |

## Important Constraints

- Preserve the pre-existing dirty Editor scene state and the user’s uncommitted prefab/new-assets changes.
- `Docs/ReleaseOverhaulBaseline.md` and feature docs are important project intent and validation context; consult before implementation.
- Do not infer production mobile readiness from Android/WebGL bridges or project settings; this inspection confirmed the active target is Windows and did not run a build.

## Unknowns And Confidence

- Actual current remote branch tips: unverified because `git ls-remote` failed for missing GitHub credentials; local remote-tracking refs show `cleanup-branch` is ahead of `main` by 9 commits.
- Detailed gameplay scene object wiring and serialized dependencies: not inspected in this read-only overview.
- Test fixture coverage and CI: unknown.
- Android/iOS/WebGL build and runtime support: not validated.

## Source Files Inspected

- `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/EditorBuildSettings.asset`, `ProjectSettings/ProjectSettings.asset`, `ProjectSettings/GraphicsSettings.asset`
- `Packages/manifest.json`, `Packages/packages-lock.json`
- `Assets/Scripts/Gameplay/BeachRunController.cs`, `BeachRunModel.cs`, `BeachSceneFlow.cs`, `BeachSaveRepository.cs`, `BeachProfileStore.cs`, `BeachProgressStore.cs`
- `Assets/Scripts/Player/PlayerInputRouter.cs`, `PlayerController.cs`, `PlayerCombat.cs`; `Assets/Scripts/Enemy/EnemyDirector.cs`
- `Docs/ReleaseOverhaulBaseline.md`, `Docs/BeachGameLoop.md`, `Docs/IslandGameplay.md`
- Unity MCP: instances, editor state, project info, custom tools, tests, build settings, active scene, menu hierarchy, console

<!-- unity-onboarding:generated:end -->

## 2026-10-16 海岸商店、玩法装备与新枪外观

继续10月15日中断实现：海岸商店已是武器工坊/探险装备/工坊委托三页，四个枪械模组、三鞋、三工具、免费隔离试用、固定挑战及1200金币电击枪已实际接入。钱包v8兼容v7四枪熟练度，交易采用副本保存成功后提交。商店按用户新参考图改为左分类/双列商品/右侧大图说明，生成的纸质外框与装备图集在Assets/UI/Beach/Shop；价格文字和按钮仍为原生uGUI。

Low Poly Stylized Gun Demo的Assult Rifel 1/3/2、Sniper Rifel、Assult Rifel 4分别对应步枪/冲锋枪/霰弹枪/精确枪/电击枪，五个游戏派生模型位于Assets/Gameplay/Weapons/CoastalDemo，绑定12个玩家预制体及场景占位玩家。挂点缩放补偿保持右手接触点；机甲独立枪口轴校准。原包保留。默认casual/Futaba收藏卡首位；战斗和两处设置预览的蹲下按钮已物理删除，其余按钮保持用户手摆位置。当前本地Profile旧坐标覆盖已清除，仅布局字段变化，钱包与其余设置等值核对。

70域规则、142原生UI/布局、33实际控制器/战斗、3993 Animator握枪/瞄准、81经济和15弹道回归、43 Ryan回归及4步行通行检查通过。无PlayMode，未打包；真机手感和25章实玩未验收。详见Docs/Testing/CoastShop-20261016/README.md。

## 2026-10-16 安装交互与进度圆环

第二章电池安装、第七章联动、第二十二章抢修改为按住推进、松手或离开时平滑回退。章节1–3/4–15/16–25分别1/1.5/2秒，配置在BeachMissionPacing。BeachInteractionHold处理原交互按钮的指针归属与点击抑制，桌面保持按住E；BeachRunUI显示任务实际进度的非阻挡圆环。暂停立即释放手势，补弹按钮克隆禁用安装输入。战斗场景引用已绑定，操作位置保留。49项编辑模式交互与四分辨率检查通过，未PlayMode/未打包，详见Docs/Testing/InstallationHold-20261016/README.md。

## 2026-10-16 海风轻量战斗界面

用户选择五版中的海风轻量，并要求任务条移回顶部中央，做长且薄。战斗场景已采用深海蓝轻量面板、圆形动作键、底部生命/武器状态和左下三恢复入口，所有战斗弹窗及运行时克隆按钮同步风格。任务横条高112参考单位，长标题自动缩放；4:3默认换弹键会避开弹药卡。Boss和护航血条同时显示时分行，安装环保留真实交互。默认键位与两处操作设置预览同步；自定义坐标仍优先，真实存档未改写。四尺寸真实Canvas编辑模式检查与安装49项回归通过，未PlayMode/未打包。详见Docs/Testing/BreezeHUD-20261016/README.md。

## 2026-10-16 第四关 Boss 弹药与三秒破甲眩晕（最新规则）

全局补弹是100金币购买120发；能量与复活仍用原有海晶规则。用户撤回永久减甲：第四关血量75%/50%/25%各触发一次固定3秒眩晕，期间停攻击、移动和转向，伤害倍率100%；结束恢复原30%受伤倍率与完整同尺寸护甲弧。伤害不刷新眩晕，窗口内跨越下一阈值留待恢复后再次受伤触发，最多三次。实际梦魇龙没有眩晕动画，复用Die原1.9秒动画后定格末帧，3秒结束恢复Idle；不触发死亡奖励、销毁或禁用碰撞，真正致死时先解除动画冻结。暂停冻结计时，新战斗重置，关闭组件恢复Animator。

角撞仍以18m/s冲向最长24m的锁定可达点，继承减速，扫掠判伤；到点后保留1.5秒固定朝向收招，不立刻回头。挥爪、角撞、扑击出手及收招期间，第四关背后120度扇区的枪伤额外乘1.5（有甲30%→45%，眩晕始终100%）；背鳞暖色弧表现机会，无新增提示弹窗。EnemyAI与Agent不能覆盖动作朝向，正常追踪在动作结束后恢复。开场和半血固定两箱，按新临时窗口、射速、换弹与现有弹药预算重算，按60%命中率留10%预算余量；100金币补弹作后备。

详细验证见Docs/Testing/BossStun-20261016/README.md。编辑模式原生Agent不能注册临时网格，冲刺连续移动仍采用真实路径查询加30/60/120帧共用位移规则模拟；不得称已实战通关。未PlayMode/未打包，真实存档未变。
