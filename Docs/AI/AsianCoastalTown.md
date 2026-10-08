# Beach-Tank：亚洲海滨小镇环境与关卡重构

基线：`cleanup-branch`，`59dd214`（添加新的场景）。Unity 2022.3.62f3c1 / URP 14。正式场景仍为 `Assets/Scenes/SampleScene.unity`。本次没有进入 PlayMode，没有新增插件或外部资源。

## 1. Demo 参考与取舍

先打开并检查 `Assets/Assets/Stylized Asia RG/Scenes/Demo Stylized Asia.unity`，从官方相机和俯视角截图分析。参考的是建筑群围合、桥连接街区、墙和楼梯形成高低层次、樱花框景、竹丛集中在边缘、塔楼远景以及水岸留白。没有复制 Demo 的对象或布局。

Demo 有约 1520 个 Renderer、399 株竹子、38 株 Sakura_3 和大量铺地/落叶对象。正式地图主动降低密度：建筑决定空间、墙和树划分路线、小道具只聚集在入口、茶摊、庭院和码头。远景用塔楼和神社，中景用建筑和围墙，近景用石灯、摊位、树干与掩体。植被不按固定间距遍布地图。

Demo Terrain 为 700×700，实际高差约 10 米；使用草、土和砖三层。Demo 光照参考：斜向太阳约 48°，蓝色云天空，明亮环境光，轻量 Bloom。没有替换项目 URP Asset、Graphics/Quality Settings；也没有照搬 Demo 的 1.68 曝光。

## 2–7. 地图结构、模型、路线与战斗空间

| 区域 | 中心 X/Z | 地面高度约值 | 用途与构图 |
| --- | --- | --- | --- |
| A 港口入口 | 27 / -77 | -12.15 | 出生/适应操作。两侧茶屋和渔屋、樱花、入口大门。第一眼可见中轴桥、庭院门和远处塔楼。 |
| B 樱港街巷 | 27 / -40 | -12.15 | 暖色建筑交错形成主街，茶摊和错位建筑打断长视线；西侧巷道和东侧海岸路线可绕行。 |
| C 樱庭神社 | 29 / 23 | -9.75 | 潮汐桥之后，通过楼梯/缓坡登上约 2.4 米高的庭院。道场、塔楼、神社及花园墙围合；适合防守、控制点和精英战。 |
| D 海望 Boss 广场 | 56 / 62 | -8.85 | 庭院东北方向再登约 0.9 米高的平台。主战斗区直径约 38 米；北面神社和海岬塔作为背景，保留绕圈空间。 |

主要行动路线：出生点 → 小镇入口 → 弯折街巷 → 主潮汐桥（X=26）→ 抬高庭院 → 神社侧路 → Boss 广场。西巷绕过市场正面；东路经海侧桥（X=77），同时接入护送岸线，再汇入庭院。不是单线或圆形空地。

主要模型：Building_1/2/3/4/6、Building 5、Small Building_1、Dojo_1、Pagoda、Shrine_1、Gate_1、GardenWall_Gate/GardenWall_3、RiverBridge_1、FootBridge_1、Stairs_1、Sakura_1/2/3、Bambo_1、Bush_1、Grass、Rock_2/4。细节使用 Stone Lamp、Cart、Table、Chair、Umbrella、Sign、Pot、Fence、Flower、Gong、Drum、Boat 和 Reed。

共四个可辨认的空间，后三个接入现有三波任务。B 有两处低墙、河石和市场车掩体，建筑转角支持侧绕；C 有低墙、花园墙和庭院岩石；D 的掩体集中在西侧岩石、东北岩石、东侧与西南低墙，避免塞满场地中心。Boss 主/备用出生点为 `(56,74)`、`(68,62)`，都位于广场内，防止玩家占住唯一出生点后遭遇无法开始。

旧 `Geometry`、`Anime Harbor`、`Harbor Arrival Lanes` 完整保留在 `Legacy Environment · preserved and disabled` 分组中。所有原场景 GameObject 保留；没有删除旧环境资产。

## 8–9. 碰撞处理

复杂建筑的原始 MeshCollider 保留但停用，场景实例使用一个覆盖实体建筑主体的 BoxCollider；没有在原包 Prefab 上修改。保留门、花园墙、桥、围栏、大岩石和市场车适用的原始静态非 Convex MeshCollider。樱花树停用树冠 MeshCollider，只加树干 CapsuleCollider。楼梯视觉保留，以一个低面数连续坡面代替台阶碰撞，兼容玩家 0.18 米 stepOffset。

Terrain 使用 TerrainCollider。水面没有作为玩家行走面；原 WaterRefugeZone/探针/边界对象继续工作，探针改为与新海面一致的平面。海面只用两个三角形，扩展到足够远，避免近处看到海平面方形边缘。西岸收窄并抬出植被背景坡，海岬塔收回干燥高地，四株较丰满的 Sakura_3 作为入口、市场、庭院和广场的树冠焦点。

花、草、灌木、竹丛、小盆、标牌、茶桌/椅/遮阳伞、鼓/锣和停泊装饰船刻意没有活动 Collider。场景结构性物体阻挡移动和射线，小装饰不制造无意义卡点。新环境当前有 76 个启用 Collider，没有静态 Convex MeshCollider。

## 10–11. 导航与生成点

保留现有 NavMeshSurface，改用真实 PhysicsColliders 重烘焙；烘焙数据保存到 `Assets/Gameplay/AsianCoast/TownNavMesh.asset`。Voxel 0.15、Tile 128；没有修改全项目 Agent 设置。

项目 Agent 的 climb 只有 0.10 米，原桥端的小台阶对玩家 0.18 米 stepOffset 可通行，却将 NavMesh 分开。两座桥各设置南/北两个短双向 NavMeshLink，接通经过物理检查的实际桥面。所有现有敌人 Agent 支持自动经过这些连接。

浅水高度带设置 NavMeshModifierVolume 的 Not Walkable 排除区域：陆地路径不能抄近路走入浅水，深海底 NavMesh 继续供原水生敌人使用。这个区域只影响寻路，不添加物理挡墙，不改变玩家水中移动/回复系统。

每个任务区域有三条普通增援通道：B 西口/东口/桥南口；C 道场侧路/神社海侧/高地北路；D 西坡/海侧/神社北口。额外保留南海湾、北航道两条水生通道。EnemyDirector 继续使用原生成/预警/池化/距离检查，只按当前任务区域选择通道；Boss 使用场内两个指定点。没有改敌人射速、HP 或战斗 AI。

现有四组护送任务使用新的海岸航线：船在 X=95，玩家岸线在 X=77，从 Z=-40 到 64，途中通过海侧桥。停靠点/船员距离/水陆分离均检查，保留原护送逻辑。

## 任务推进接入

现有 75 个任务定义和三波结构保留。任务物件使用各区域的手工目标点，交互物资以区域为中心布置。清敌阶段同时要求到达当前区域；生存/防守计时在任务区域内推进。已有蓝色 Beacon 和 HUD 显示目标位置、区域名和当前动作；UI 布局/尺寸没有重做。

不再在这张地图上每波额外生成旧大型地标和随机货箱/棕榈掩体，避免与永久建筑、已烘焙路线相撞。其他没有 TownLayout 的场景保留原行为。保存格式、解锁、金币与开发者模式不变。

## 12. 光照、地表与后处理

单个 Directional Light：约 `(48,-35,0)`，暖白，强度 1.05，柔和阴影强度 0.72。Trilight 环境光结合蓝天、绿色环境和较暗地面。复制官方 Sky Material，曝光保留 0.5。轻蓝色指数平方雾，基础密度 0.0018；地图内普通任务保留该基础雾，风暴任务降到 0.006，避免远景地标被旧浓雾吞掉。

复制草/土/砖 Terrain Layer，绘制主路、绕路、庭院和 Boss 地面；没有修改原始层。已修复 Terrain/Lit 将贴图 Alpha 用作 Smoothness 造成的“水下/湿地”观感：DiffuseRemapMax 的 Alpha 归零，取消新层的法线与金属/光滑效果。海岸有圆角和轻微起伏，而非矩形直角岛。

复制现有 Volume 和所有组件，保存 SummerVolume，曝光 0.2、对比 5、饱和 7、Bloom 0.18 / threshold 1.05，保留 Neutral Tonemapping，关闭新增高成本效果，没有加入额外实时灯。樱花仅复制叶贴图/材质，以 Mip alpha coverage 和 0.3 cutoff 改善远处树叶消失，原素材不改。

## 13–14. 头部问题的原因与修复

在编辑模式中对 11 个角色进行真实 Animator/Humanoid 采样。原共享持枪层的 Avatar Mask 开启了 Head，旧 `Idle_Shoot_Ar` 经 Retarget 后在所有新角色上写入相同的头颈曲线：Head Turn 约 -0.966，Head Tilt 约 0.141，Neck Tilt 约 0.180；部分原生 Idle 的 Head Turn 只有约 0.076。问题来自共用上半身战斗层覆盖头颈，并非不同角色骨骼都同时损坏，也不是 PlayerWeaponPose 的手部 IK 在掰头。

保留 `Assets/UpperBodyMask.mask`，复制为 `Assets/Animations/UpperBodyWeaponNoHead.mask`，仅关闭 Humanoid Head（含 Neck），继续覆盖躯干、肩臂、手/手指以及手部 IK。现有 `PlayerGameplay.controller` Upper Body Layer 改用该派生遮罩；Base Layer 和所有原/自带移动动画保持，Aim/Fire/Reload/武器姿态继续共享，左手 IK 不动。没有在 Update/LateUpdate 强行写 Head.localRotation，也没有新增人物级头部偏移。

旧修复工具改为优先使用该派生遮罩，避免下次点击工具又把 Head 开回去；对应验证更新为检查头颈隔离。旧角色、旧 Clip、旧 Controller、原 Mask 和机器人都保留。

## 15–16. 资源与性能边界

没有引入外部资源或新插件。新环境约 144 个 Renderer、23 个材质、275857 个源 Mesh 三角形（不含 Terrain 和运行中的人物/敌人）、16 株樱花、24 株竹子；没有环境 ParticleSystem。复用原资源材质，场景实例标记 Static Batching；边缘草/灌木/竹子/岩石装饰关闭投影，小装饰没有碰撞。NavMesh 约 177 KB，Terrain 数据约 0.5 MB。

这些只是静态预算，不代表移动端/WebGL 已达到特定 FPS。真实设备的树叶 Alpha overdraw、水 Shader、实时阴影、动态敌人、桥上多 Agent 交通与镜头平滑仍需要后续运行验证。此次遵守不进入 PlayMode 的要求；没有据静态检查宣称完整运行 QA 或新 APK 构建通过。

## 17. 修改文件

- `Assets/Scenes/SampleScene.unity`：地图、旧环境保留、碰撞、导航连接、任务/出生点引用、场景光照。
- `Assets/Gameplay/AsianCoast/`：TownTerrain、三份 GroundLayer、TownNavMesh、TownEscortRoutes、SummerSky/Water/Volume、SeaPlane/StairRamp、SakuraCoverage 贴图和材质及各自 meta。
- `Assets/Animations/UpperBodyWeaponNoHead.mask` / `.meta`：派生遮罩。
- `Assets/Animations/PlayerGameplay.controller`：只替换 Upper Body Mask 引用。
- `Assets/Scripts/Environment/BeachTownLayout.cs` / `.meta`：小型场景区域/目标点/通道配置，共享原游戏系统。
- `Assets/Scripts/Gameplay/BeachChapterMission.cs`：区域目标点、到达引导、区域计时，跳过重复旧环境物件，保留基础地图雾。
- `Assets/Scripts/Gameplay/BeachRunController.cs`：清敌已结束但尚未到区域时，到达后可正常进入下一阶段。
- `Assets/Scripts/Enemy/EnemyDirector.cs`：按区域筛选已有通道。
- `Assets/Scripts/Editor/BeachAsianTownSetup.cs` / `.meta`：编辑器搭建/微调/烘焙工具，手工布局坐标，不在运行时生成地图。
- `Assets/Scripts/Editor/BeachAsianTownValidation.cs` / `.meta`：场景导航、通行、出生/镜头、75 个任务、11 个角色头颈/手部采样和 UI/旧对象保留检查。
- `Assets/Scripts/Editor/BeachCombatExperienceSetup.cs`、`BeachCurrentCombatRepairSetup.cs`、对应两份 Validation：保持派生遮罩，不重置为覆盖头部。
- 本报告与 `Docs/AI/UnityProjectContext.md`。

原始 Stylized Asia 包、Demo、原 Mask、玩家核心脚本、CameraFollow、Health、角色 Prefab/动画配置、存档/解锁、UI 资源、ProjectSettings 和 Packages 保持原文件。

## 检查证据

编辑器 C# 编译与 Console 错误检查通过。验证以 `BeachAsianTownValidation.Map/Traversal/Heads/Missions/SpawnsAndCamera/Preservation` 为入口，使用临时编辑场景与真正的 Animator、Physics、NavMesh 和既有方法；不是用文字推断。

| 检查 | 结果 |
| --- | --- |
| 地图、Collider、NavMesh、全路径水陆检查 | 757 项通过；普通道路、两个桥、庭院、Boss 环线和所有护送岸线可达 |
| 玩家尺寸真实 CharacterController.Move | 4 项通过；两座桥及楼梯全程实际移动，不只检查路径状态 |
| 11 人物 Head/Neck 与前手 | 992 项通过；头颈肌肉差最大约 0.00000155，前手误差约 0.00000165 米 |
| 现有玩家完整动画/IK/Reload 验证 | 4905 项通过；另有 11 个运行姿态静态截图 |
| 25×3 个任务真实生成 | 460 项通过；物件、Beacon、碰撞净空与区域计时/到达状态 |
| 增援选择、占点 Boss 备用生成、镜头净空 | 208 项通过；40 个 Boss 镜头检测最小约 6.466 米 |
| 保存前后保留检查 | 2430 项通过；332 个 UI RectTransform、317 个点击区域参数及全部原对象 ID 保留 |

已重新打开保存后的 SampleScene，确认 NavMesh 数据和桥端连接在载入后仍有效，Editor.isPlaying 为 false。原始素材包加载时 Unity 曾自动产生微小浮点重写，最终按基线恢复原文件；这不是素材改造的一部分。

静态截图存于 `.utmp/asian-town/`：Demo 参考、入口、街巷、庭院、Boss 和俯视地图。原始场景文件备份位于 `.utmp/asian-town/59dd214-before/`，保存的旧环境同时存在正式场景的停用分组中。
