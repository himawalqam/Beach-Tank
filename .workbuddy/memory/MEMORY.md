# Beach Tank · 长期项目记忆

## 项目性质
Unity 项目「Beach Tank」（工作站 `E:\PrivateFile\UnityProject\Beach Tank`）。25 章 × 3 阶段的线性战役射击游戏，每章分三个阶段，每阶段一个任务目标。

## 核心配置位置（查玩法数据先看这里）
| 关注点 | 权威文件 |
| --- | --- |
| 敌人组合生成（唯一入口） | `Assets/Scripts/Enemy/BeachThreatPlan.cs` |
| 同屏/威胁上限、批次节奏、补员 | `Assets/Scripts/Enemy/EnemyDirector.cs` |
| 按章节的火力缩放 | `Assets/Scripts/Enemy/EnemyAI.cs`（`ConfigureChapterPressure`） |
| 6 个敌人原型行为与固定伤害 | `Assets/Scripts/Enemy/BeachEnemyArchetype.cs` |
| 敌人数值/解锁/数量上限 | `Assets/Gameplay/TacticalEnemies/*.prefab` |
| 25×3 阶段的mission/规则/时长/补员间隔/区域 | `Assets/Scripts/Gameplay/BeachStageCatalog.cs` |
| 章节级参数（水压/Boss阶/轰击间隔） | `Assets/Scripts/Gameplay/BeachChapterCatalog.cs` |
| 压力分档、地面危险数值 | `Assets/Scripts/Gameplay/BeachMissionPacing.cs` |
| 特殊关卡编排小队 | `Assets/Scripts/Gameplay/BeachOperationPlan.cs` |
| 区域与增援门（3 个区域） | `Assets/Scripts/Environment/BeachTownLayout.cs` + `SampleScene.unity`（fileID 853160615） |

## 已确认的关键数值事实（2026-10-10 审计）
- 6 个敌人原型血量固定、从不随章节成长：射手 55 / 冲锋蟹 80 / 治疗 55 / 装甲守卫 100 / 炮兵蜂 65 / 火药蝠 40。
- 火力与抬枪缩放 `fullPressureChapter = 10` → **第 10 章封顶**，之后敌人强度冻结。
- `ThreatLimit`：`c1:6 / c≤5:9 / 其它:12`；`EncounterLimit = min(maxEnemiesAlive=10, c==1?4:6)` → 第 2 章起恒为 6。
- `BeachThreatPlan.Create` 有 8 元素上限 → 第 16 章第 2 波起队伍恒定 16 点，**预算溢出被丢弃**（c21/3–c24/3 各浪费 4 点）。
- 全 75 个小关只产生 **16 种不同敌人序列**；第 21–25 章 15 关共用同一条序列。
- 3 个区域：1 樱港街埠 / 2 樱庭神社 / 3 海望 Boss 广场，每区 8 个目标点 + 3 个增援门；`region` 默认等于 wave，几乎未被手动指定。
- 只用 6 章有 Boss：c4/c10/c15/c20/c24/c25。

## 改纪律（改之前必须核对）
以下既有断言会拦改动，见 `Assets/Scripts/Editor/`：
- `BeachCampaignPacingValidation`：Budget 公式逐字保留、队伍 ≤8、Survive/Defend 时长全 25 章单调不减且 ≤210、`Get(1,3)=60`/`Get(9,3)=125`/`Get(24,2)=200`、`Get(1,1).Count=2` 等 Count 硬值、`Create(2,3)` 无 Shield 且 `Create(3,1)` 有 Shield、`TargetsDepot` 三段计数 2/3/4。
- `BeachThreatValidation`：**只抽查 `{1,4,5,7,11,16,25}` 七章** → 其余章节改动无回归保护。
- `BeachMissionPressureValidation` / `BeachTacticalPrototypeValidation`：运行时恒需 `LivingCount ≤ 6` 且 `LivingThreat ≤ ThreatLimit`。

## 待办 / 未确认（下次接手先验这两条）
1. 第 3–6 章是否真的出现装甲守卫？`BeachThreatPlan.Unlock(Shield)=3`，但 `Shield.prefab` 的 `unlockChapter=7`，且 tactical 分支会用 threatPlan 覆盖 ChoosePrefab 的结果。需实跑确认。
2. tactical 分支是否同样绕过了 prefab 的 `populationLimit`。

## MCP
Unity 工程侧装了 MCP 桥接（`MCPForUnity.*.csproj` 存在），但 **WorkBuddy 侧没有对应 MCP Server 配置**（`~/.workbuddy/mcp.json` 不存在，且无 Unity 桥接端口监听）。需要时先补配置再试。

## 用户协作偏好
- 要求先复述/确认理解再推进；期望直接读工程文件做全局分析，而不是只看片段。
- 明确要求：改建议要标注"无法从项目确认的信息"，避免脱离现有玩法泛泛而谈。
- 倾向"小改动 + 可验证标准"，不接受引入大型系统或重做关卡。
