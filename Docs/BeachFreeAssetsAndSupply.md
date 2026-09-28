# 免费人物、Boss、按钮与按需补给

更新：2026-09-27。只做 Edit Mode 集成和验证，不进入 Play Mode、不改变构建目标、不接真实广告 SDK。保留水体 Shader、Geometry、地形及已有 NavMesh，不重新烘焙。

## 免费资源来源

- Quaternius [Ultimate Animated Character Pack](https://quaternius.com/packs/ultimatedanimatedcharacter.html)：作者页面标明 CC0、允许商业使用。只导入 Casual_Female、BlueSoldier_Male、Pirate_Female 三个 FBX。
- Quaternius [Cute Animated Monsters Pack](https://quaternius.com/packs/cutemonsters.html)：作者页面标明 CC0、允许商业使用。只导入 Crab、Cthulhu、YellowDragon 三个 FBX 及其对应贴图。
- Kenney [UI Pack](https://kenney.nl/assets/ui-pack)：CC0，按钮矩形/圆形/方形的立体与按下版本及少量图标，共 11 张小 PNG。原下载包 License.txt 保留；不是重新生成的按钮图片。

素材保存在 `Assets/ThirdParty`，许可说明随资源保存。来源由作者网站的公开下载入口核对，不从转载包下载，不安装 SDK/付费包。新导入的六个 FBX 共约 9.7 MB；只取所用模型，不导入整个大包。导入体积不等于 WebGL 下载体积，尚未做玩家构建或设备性能测试。

## 人物

初始队员保留，新增三个收藏槽对应夏日便装（summer）、海岸巡逻（tide）、珊瑚海盗（pirate），实际 Prefab 位于 `Assets/Gameplay/FreeArt`。保留 summer/tide 旧 ID，不改现有钱包和 Profile 存档版本。

免费人物的源骨架为 Generic；项目专用 Prefab 修正足部 IK 层级和 T Pose，生成有效 Humanoid Avatar，复用现有两层 PlayerGameplay Animator（行走、瞄准、射击、换弹等）。不修改源 FBX 内容，也不直接把裸模型当可玩角色。

完整玩家 Prefab 保留 CharacterController、输入、战斗、生命、水域、动画和射线反馈组件。现有步枪做一次静态 Mesh 复用，绑定右手与 FirePoint；新角色枪械使用独立视觉对齐，不对脊椎子节点的手臂重复弯曲。开火仍是 Hitscan，不生成实体子弹。

广告面板确认完成才永久解锁角色，暂不领取不发奖；Editor 可模拟完整观看，发布环境不自动发假奖励。选择角色后出击，重新绑定准星、相机、触摸控件、水域、敌人目标与 HUD。肖像从真实可玩 Prefab 渲染，不是宣传图。

## Boss 的章节差异

| 关卡 | 模型 | 实际区别 |
| --- | --- | --- |
| 第 3 关 | 巨蟹守卫 / Crab | 单独 Boss，低位贴地，较慢射线攻击，0.8 秒攻击预备 |
| 第 6 关 | 潮汐海怪 / Cthulhu | 两名初始护卫；Boss 剩余生命不超过 50% 时，再召唤两名护卫，只触发一次 |
| 第 9 关 | 烈焰幼龙 / YellowDragon | 三名初始护卫；红圈锁定当前位置，1.6 秒预警后冲击，离开范围或跳跃可躲 |

三种 Boss 各自使用源 Generic 动画，不把虫子的 Animator 硬套到新骨架。Idle/Move 循环，Attack/Hit/Die 不循环；巨蟹使用 Walk，另外两种使用 Flying。继续使用原有 EnemyAI 和干地 NavMesh 路径校验，不追入海域；不会改变水域 Swarm08 追踪玩家的规则。浮空 Boss 高度随机区间分别为 1.1—1.8、1.4—2.1 米。

HP 为 280/380/480，幼龙红圈半径 4.5 米、12 点伤害、冷却 8 秒。这些是试玩数值，实际难度尚需用户 Play 测试。章节差异先落实在首领造型/战斗机制；普通关目前仍是现有岛屿上的有限清敌关，不宣称已经做好三套完整地图/任务。

## 按钮

大厅和战斗中 39 个 Button 使用 Kenney 的 PNG；SpriteSwap 为按下/禁用提供单独扁平图片。保留沙滩蓝、珊瑚橙配色，以及原操作布局入口和 Editor 按钮排版工具。

Unity 2022 当前 Sprite 编辑能力没有 `ISpriteFrameEditCapability`，因此采用 Image.Simple，不绕过能力限制修改 9-slice 边框，也不升级项目包。按钮文字仍是原生 TMP、可修改，不在背景图中。收藏面板改为四张实际角色卡，修正详情和下方两个按钮的间距。

## 按需补给

`BeachSupplyRules` 是 UI 和奖励处理共用的资格规则：

- 存活且生命低于上限：显示急救，最多恢复 30 点，显示实际可恢复值，满血隐藏。
- 备弹不超过当前弹匣容量的两倍：显示弹药，确认观看后增加 60 备弹。初始弹匣 30 时，备弹 60 及以下显示，61 及以上隐藏。
- 未获得本局海水疗愈：显示该能力；获得后隐藏。每局重置，不默认开启。
- 显示中的卡片自动居中；所有奖励均不需要时，仍可继续战斗，不困在面板中。

弹匣 + 备弹总数为零时自动打开补给询问并暂停战斗。暂不领取不加子弹、同一次耗尽不重复弹窗；领取到弹药或新一局后才重新允许下一次耗尽询问。弹匣空但还有备弹时，不弹耗尽提示，仍按原 R/触摸换弹。

奖励仍需确认广告完成，打开、跳过、重复回调、过期回调不发奖；确认时重新核验资格。子弹补到备弹而不是直接填满弹匣，正常换弹依然消耗备弹。局内生命、弹药、回血能力不写永久存档。

## 验证 / 测试入口

- 原六组 Edit Mode 检查 658 项：88 + 81 + 49 + 32 + 27 + 381。
- `Tools > Beach Game > Validate Free Art and Boss Mechanics (No Play Mode)`：372 项，实际求值三个新人物的多方向移动和射击、枪口与射线方向，三个 Boss 自身动画、半血有限增援和暂停预警。
- 总计 1030 项 Edit Mode 检查、25 项隔离 JS 存储/广告桥接检查通过。夹具使用临时 Scene 和内存存档，不改用户生命/钱包。当前 Shader 编译消息为 0。
- 渲染检查：`Captures/BeachLobby-Kenney-*.png`、`BeachSupply-EmptyAmmo.png`、`BeachCharacter-Shoot.png`、`BeachBoss-*.png`。修补新文案的字体缺字。

用户实测顺序：主界面角色收藏 → 暂不领取确认不解锁 → 模拟完整观看 → 使用新角色出击；受伤/消耗备弹后碰光束检查卡片；射空总弹药 → 跳过后继续游戏检查不刷屏；第 6 关 Boss 半血时只多两名护卫。重点观察新人物瞄准转弯/换弹姿势、Boss 和护卫的节奏。尚未进行 Play Mode、真机/WebGL 构建或真实广告测试。
