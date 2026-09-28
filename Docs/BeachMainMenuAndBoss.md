# 独立大厅、广告占位、操作布局与 Boss

更新：2026-09-27。已接入免费角色、独立 Boss 和 Kenney 按钮资源；真实广告 SDK 和平台转换仍未接入。资源来源与按需补给见 `BeachFreeAssetsAndSupply.md`。

## 从哪里开始

- 主界面：`Assets/Scenes/BeachMainMenu.unity`。Build Settings 第一项是大厅，第二项保留 `SampleScene`；目标仍为 StandaloneWindows64。
- 大厅 → 选择章节 → 出击 → 两个普通关卡 → Boss → 结算 → 返回独立大厅。
- 在 Editor 直接运行 SampleScene 会直接开启第一章战斗，方便测试，不显示旧的场景开始浮层。
- 现阶段 3 个章节、9 关。第 3/6/9 关分别为：单独巨蟹；潮汐海怪 + 2 名初始护卫，半血再限次召唤 2 名护卫；烈焰幼龙 + 3 名护卫 + 红圈预警冲击。普通关仍使用现有敌人与场景。
- Boss 使用自己的模型、贴图和 Generic Animator，复用原 EnemyAI 的移动、陆地分区与射线攻击。巨蟹低位贴地，海怪/幼龙随机悬浮高度。HP 分别 280/380/480；第三档技能预警 1.6 秒，半径 4.5 米，12 点伤害，冷却 8 秒。离开圆圈或跳高可躲避，墙体/水中隐蔽仍有效。数值为可测试的初版，不代表最终平衡。

## 广告与奖励

- `BeachRewardedAds.placeholderOnly = true`。不会调用抖音广告 API，也没有安装新的广告包/真实 SDK。
- 波间强化、弹药 +60、生命 +30、水下慢速回血、永久武器等级都需确认广告完成；打开面板、关闭、失败、重复回调不发奖。
- Editor 显示“模拟完整观看”。非 Editor 只有占位和“暂不领取”，不自动发假奖励。
- 波间“暂不领取”推进下一关；补给“暂不领取”继续当前战斗；广告内“暂不领取”取消当前观看并回到选择页。
- 开始、暂停、重开、返回、操作布局和正常通关不设广告门槛。
- 基础装备仍为生命 100、弹匣 30、备弹 150；换弹从备弹转入弹匣，不凭空补子弹。局内能力/弹药不写永久档。
- 血量不足才显示急救；备弹不超过两弹匣才显示弹药；已获得海水疗愈则隐藏该能力。弹匣与备弹总和为零时自动询问补给，“暂不领取”不会反复弹出。补充弹药或重开后重新允许下一次耗尽询问。
- 金币仍累计保留，目前永久武器强化改走广告，金币的其他消费用途待后续策划。

## 操作布局：两个入口

1. 大厅“操作布局”：拖动移动摇杆、开火、瞄准、跳跃、蹲下、换弹、奔跑；选中后用滑条调整 65%—160% 大小。支持保存、取消、恢复默认。调整页是纯预览，不会控制角色或开枪。保存后下次出击使用；摇杆实际触摸区域也跟着移动。位置以安全区归一化保存，屏幕变化时重新应用。
2. `Tools > Beach Game > Button Layout Editor`：Editor 按钮排版窗口。可选当前场景的 uGUI Button/触摸控件，修改位置、尺寸、锚点，支持 Undo；“保存所选按钮所在 Scene”保存场景。适合修改大厅本身的按钮排版，与玩家个人操作存档分开。

## 存档

- 现有金币/武器 `BeachTank.Progress.v2` 及其备份不改变格式，旧档迁移逻辑保留。
- 新增独立 `BeachTank.Profile.v1`：已开放章节、角色稳定 ID/选中角色、个人操作布局；包含版本、完整性校验和上一次有效备份。
- Editor/原生使用现有 PlayerPrefs 后端；WebGL 复用项目既有 `tt` 存储或浏览器 localStorage 桥接，不用文件系统。
- 新版本存档、读失败、无法恢复的损坏档不覆盖。写失败给出提示，布局保存失败恢复原内存布局。
- 本地校验用于损坏检测，不是防作弊。清理浏览器/抖音本地数据会清除本地进度；跨设备云存档未实现。

## 已接入角色与后续素材

配置 `Assets/Gameplay/BeachCharacters.asset`，使用稳定 id，填 portrait 和兼容的完整 playerPrefab。初始队员保留，新增夏日便装（summer）、海岸巡逻（tide）、珊瑚海盗（pirate），均有实际角色肖像与可玩完整 Prefab。新角色仍须确认广告完成后永久解锁。

兼容 Prefab 必须包含 PlayerController、PlayerCombat、Health、PlayerInputRouter、PlayerWaterRefuge、PlayerAnimation、Animator；保持现有动画状态/两层 Animator、枪口与反馈引用，并使用 CharacterController。不要直接把纯 FBX 填成完整玩家 Prefab。

广告确认后永久记录角色 ID。出击时控制器按选择实例化兼容 Prefab，重新绑定相机、敌人目标、触摸输入、准星、补给、生命/弹药 HUD 和水域引用。原角色只在该次运行的场景实例中停用，不修改其源素材。新角色的 Humanoid 映射在项目专用 Prefab 中适配，复用原游戏动作；原 FBX 不修改。

## 美术与场景

- 新生成一张大厅背景 `Assets/UI/Beach/BeachLobbyBackground.png`，原生文字和按钮不烘焙进图片。使用内置 imagegen，透明背景 false；提示为沙滩、柔和 anime/cartoon、椰树、浅海、空白文案空间、无人物/文字/按钮。只生成了这一张新图。
- 字体使用已带 OFL 的 NotoSansSC 子集，固定 wght=600、静态单张 TMP 字体图集，补齐新文案。
- 按钮使用 Kenney UI Pack 的 CC0 PNG，保留可编辑文字与布局，按下时切换扁平版本；不用将按钮烘焙进背景。
- 新 `Beach/Cartoon Water` URP Shader：小幅波动、轻量波纹、浅深水色、深度岸线泡沫；水面幅度 0.065 米，不改水体碰撞和水域判定网格。
- 沙滩使用原 TerrainLayer 的私人副本，保留原纹理与高度/树实例/混合图，只调整颜色、法线强度、光滑度；暖色阳光、柔和环境光与远景雾。
- 保留当前 Terrain、Geometry、边界与已烘焙 NavMesh，未重新烘焙。Geometry 保留 215 个 Transform，节点变换指纹与改前一致；树实例数量保留 37。

## 验证与限制

背景生成原始提示（内置 imagegen，一次生成，不使用 API/CLI 付费调用）：

> Create one polished landscape 16:9 background illustration for an original casual mobile beach action game's main-menu lobby. Premium clean anime-inspired chibi/cartoon environment, soft rounded forms, pastel turquoise shallow ocean with gently curving white shoreline, warm cream sand, palm fronds framing the upper corners, distant little lush island, puffy clouds, a few tasteful seashells in lower corners. Inviting breezy summer vacation mood, warm sunlight, beautiful coherent hand-painted mobile-game art, restrained detail, no photorealism. Composition is for a real interactive UI overlaid afterwards: broad quiet pale-blue sky in upper-left for a title, spacious quiet sandy lower-left and lower-right for native menu cards/buttons, main island scenery across the middle. Full-bleed background, no rectangular panels, no text, no letters, no logo, no watermarks, no buttons, no people, no characters, no weapons. Output one finished game-ready background.


所有验证均为 Edit Mode，没有进入 Play Mode，也未切换 Android/WebGL 或做玩家构建。新增 Hub/Boss/layout 验证覆盖实际拖动/缩放/保存/取消/恢复默认、战斗控件应用、兼容角色引用重绑、三档 Boss 实例配置、存档损坏/读写失败和广告回调去重。

原有验证在新资源接入后重新运行：BeachLoop 88、Supply 81、IslandGameplay 49、CombatRevision 32、Hitscan 27、Hub/Boss/layout 381，共 658 项通过。新增 Free art/Boss 372 项，合计 1030 项 Edit Mode 检查；另有存储/广告桥接 25 项隔离 JS 检查通过。Shader 编译消息为 0。新增检查实际求值人物/Boss 动画、持枪射线对齐、Boss 半血限次增援与预警暂停，所有夹具在临时 Scene 中运行，不写玩家真实存档。

大厅、布局、收藏页、补给页与角色/Boss 已实际渲染检查；新截图在 `Captures/BeachLobby-Kenney-*.png`、`Captures/BeachSupply-EmptyAmmo.png`、`Captures/BeachCharacter-Shoot.png`、`Captures/BeachBoss-*.png`。

仍需用户实测：场景切换时序、真实手机触摸、多分辨率刘海安全区、Boss 走位与技能节奏、新角色瞄准/走动/换弹的动态衔接、WebGL/抖音构建和真实广告回调。普通关卡尚未扩展为新地图或新任务类型。树木 Soft Occlusion 提示为既有警告，未用改植被/删除树的方式处理；MCP 重新编译时出现的 WebSocket 重连提示是连接层，不是游戏代码错误。
