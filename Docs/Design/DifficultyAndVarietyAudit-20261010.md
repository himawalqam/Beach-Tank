# Beach Tank · 难度曲线与关卡差异化诊断（只读分析，不改代码）

日期：2026-10-10　｜　分析者：关卡/系统策划视角
范围：25 章 × 3 阶段 = 75 个小关的难度 progression、敌人出场、关卡目标与场景元素
原则：核心玩法不变；只用项目里已有的机制、已有的 6 个敌人原型、已有的 3 个区域；不引入新系统、新资源、不重做关卡

---

## 0. MCP 连接状态（先说结论）

**本次会话无法连上 Unity MCP。** 已做的核验：

| 检查项 | 结果 |
| --- | --- |
| 本会话可用的 MCP 工具清单 | 只有 `agent-mail`、`sheetagent`、`weixinpay` 三族；**没有任何 `mcp__unity__*` 工具** |
| `~/.workbuddy/mcp.json` | 不存在（只有 2 字节的 `mcp-approvals.json`，内容为空白） |
| Unity 侧桥接端点 | 无 Unity-MCP 桥接端口在监听（netstat 全量核对：135/445/5040/7680/8080/8084/8440/34999/38000-38004/39000/14013-14019 等均非 Unity 桥接） |
| 项目内的桥接痕迹 | `MCPForUnity.Editor.csproj` / `MCPForUnity.Runtime.csproj` 存在，说明 **Unity 工程侧装了桥接包**，但客户端侧没有对应的 MCP Server 配置 |

也就是说：**Unity 里的开关开了，但我这边没有入口。** 若要把 MCP 打通，需要确认 MCP Server 的配置文件在哪里（可能是另一个客户端的私有配置目录），或在 `~/.workbuddy/mcp.json` 里补一条指向 Unity 桥接端口的 server，并在连接器管理页点信任。

**因此本报告的证据全部来自磁盘上的真实配置**，而不是运行时的 UI/日志。这点有利有弊：数据是可查可复现的硬证据，但**没有一次实跑**，所有"手感"结论都只能作为待验证假设。凡是无法从项目确认的，我在 §5 逐条标注。

### 已读的权威数据源

| 文件 | 说明 |
| --- | --- |
| `Assets/Scripts/Enemy/BeachThreatPlan.cs` | 敌人组合的唯一生成器（Cost / Budget / Unlock / Create） |
| `Assets/Scripts/Enemy/EnemyDirector.cs` | 同屏上限、威胁上限、批次节奏、补员逻辑 |
| `Assets/Scripts/Enemy/EnemyAI.cs` | 按章节的火力缩放 `ConfigureChapterPressure` |
| `Assets/Scripts/Enemy/BeachEnemyArchetype.cs` | 6 个原型的具体行为与固定伤害 |
| `Assets/Gameplay/TacticalEnemies/*.prefab` | 6 个原型血量、`fullPressureChapter`、`populationLimit`、`unlockChapter` |
| `Assets/Scripts/Gameplay/BeachStageCatalog.cs` | 25×3 阶段的mission/规则/时长/补员间隔/区域 |
| `Assets/Scripts/Gameplay/BeachChapterCatalog.cs` | 章节增删 Disabled mods（ water 压力、 Boss 阶、hazard 间隔） |
| `Assets/Scripts/Gameplay/BeachMissionPacing.cs` | 压力分档、hazard 间隔/预警/伤害 |
| `Assets/Scripts/Gameplay/BeachOperationPlan.cs` | 特殊关卡的编排小队 |
| `Assets/Scripts/Environment/BeachTownLayout.cs` + `Assets/Scenes/SampleScene.unity` | 3 个区域：樱港街埠 / 樱庭神社 / 海望 Boss 广场，每区 8 个目标点 + 3 个增援门 |
| `Assets/Scripts/Editor/*Validation.cs` | 既有的自动化断言（决定哪些改动会被拦） |
| `Docs/Design/CampaignPacing-20261009.md` | 上一轮节奏改动的设计意图 |

附录数据：`Docs/Design/DifficultyAudit-appendix-20261010.csv`（75 行全量导出）。
复算脚本：`Tools/difficulty_audit.py`（只读，离线复刻上述表），`Tools/threat_plan_sim.py`（逐阶段打印序列）。

---

## 1. 难度曲线与关卡差异化的主要问题（含判断依据）

### 1.1 结论一：敌人强度在第 10 章就已经封顶，第 16 章起连"数量"都不再变

这是全局最关键的一条。把三条独立的成长曲线摆在一起看：

| 成长维度 | 来源 | 实际生效范围 | **停止成长的位置** |
| --- | --- | --- | --- |
| 射击间隔倍率 | `EnemyAI.EffectiveFireInterval` = `fireRate × cadence × Lerp(1.6, 1.0, (chapter-1)/(fullPressureChapter-1))`，预制体里 `fullPressureChapter: 10` | 1 → 10 | **第 10 章** |
| 起手抬枪时长倍率 | `EffectiveWindup` = `attackWindup × Lerp(1.35, 1.0, 同上)` | 1 → 10 | **第 10 章** |
| 敌人血量 | 预制体固定值：射手 55 / 冲锋蟹 80 / 治疗幽灵 55 / 装甲守卫 100 / 炮兵蜂 65 / 火药蝠 40 | 从不成长 | **全程不变** |
| 敌人技能伤害 | 代码常量：冲锋 16 / 炮击 18 / 自爆 20（+35 范围） | 从不成长 | **全程不变** |
| 连发 | `burstFromChapter: 4`，但 Shooter 与 Shield 的 `burstCount` 都是 **1** | 形同虚设 | **第 4 章后无变化** |
| 威胁预算 `Budget(c,w)` | `8 + (c-1)/5×2 + (w-1)×2`，第 25 章第 3 波名义值 **20** | 名义 1→25 | 名义上一直在涨 |
| **实际队伍内容** | `Create()` 受 `result.Count < 8` 硬上限约束 | 1 → 16 | **第 16 章第 2 波起恒定 16** |
| 同屏上限 `EncounterLimit` | `min(maxEnemiesAlive=10, chapter==1?4:6)` | 1 → 2 | **第 2 章起恒为 6** |
| 威胁上限 `ThreatLimit` | `c1:6 / c≤5:9 / 其他:12` | 1 → 6 | **第 6 章起恒为 12** |
| 玩家强度 | 每章最多 7 张 build 卡（`BeachBuildState.MaxPicks=7`，每次 3 选 1）+ 章节等级经验 | 1 → 25 | **持续增长** |

**判读：** 玩家的输出与生存能力从第 1 章一路涨到第 25 章；敌人的血量、伤害、执行 forbid 从不动，射速在第 10 章冻住，问世的编制在第 16 章冻住。**从第 16 章开始，唯一还在上升的量是"按时长"（Survive/Defend 从 60 秒拉到 200 秒）和环境规则叠加。** 这不是"难度上升"，这是"同一场战斗放更久"。

更具体的是：**多出来的威胁预算被静默丢弃了。** 因为 `Create()` 有 8 个元素上限，而 `Budget` 还在按公式涨，两者的差额永远不会被兑现：

| 阶段 | 名义预算 | 实际队伍开销 | 浪费 |
| --- | --- | --- | --- |
| c16/3、c17/3、c18/3、c19/3、c20/3 | 18 | 16 | 2 |
| c21/2、c22/2、c23/2、c24/2 | 18 | 16 | 2 |
| c21/3、c22/3、c23/3、c24/3 | **20** | 16 | **4** |

也就是说第 21–25 章的第三波，**策划表上写着"再加 4 点威胁"，游戏里一点都没落地。**

### 1.2 结论二：不是"堆怪"，是"同一套循环重复转"——比堆怪更需要处理

你的描述是"后期仅靠堆加怪物数量"。按数据看，**数量其实堆不上去**（同屏卡死 6、威胁卡死 12、队伍卡死 8）。真正发生的是另一件事：

`BeachThreatPlan.Create` 是一个纯算法生成器，输入只有 `(chapter, wave)` 两个变量。而决定"用哪些敌人"的变量本质上只有 **6 个原型的解锁章**这一个自由度。结果就是——

**全战役 75 个小关，只产生 16 种不同的敌人序列。** 分段看更刺眼：

| 区段 | 小关数 | 不同序列数 | 序列里出现的原型数 |
| --- | --- | --- | --- |
| 第 1–5 章 | 15 | 8 | 1 / 2 / 3 |
| 第 6–10 章 | 15 | **3** | 4 |
| 第 11–15 章 | 15 | **3** | 5 |
| 第 16–20 章 | 15 | **2** | 6 |
| **第 21–25 章** | 15 | **1** | 6 |

具体的重复情况：

- 第 21 章到第 25 章的 **全部 15 个小关**，敌人序列一字不差：`火药蝠, 鱼人射手, 冲锋蟹, 治疗幽灵, 装甲守卫, 炮兵蜂, 火药蝠, 鱼人射手`
- 第 16–20 章的第二、三波（10 个小关）也是这同一条
- 第 6–10 章内部：三个波次各自 100% 相同（`装甲守卫,射手,冲锋蟹,治疗幽灵,装甲守卫` / ＋`射手,射手` / ＋`冲锋蟹,射手`）
- 第 3、4、5 章的三波也彼此完全相同——**也就是说第 4 章（爆破教学）和第 5 章（黑雨光束）这两个机制章，普通波次的敌人组合与第 3 章毫无区别**，新机制完全靠 Exclusive 目标撑着

而这 8 个槽位的列表是**无限循环播的**：`EnemyDirector.QueueObjectiveReinforcements` 每次都用 `composition[(batchIndex + i) % composition.Length]` 从同一条列表取，叠加 `PressureInterval`（8/11/12/13/15 秒）。按 c24/2「守护登船点」200 秒、`Guard` 的补员间隔 8 秒估算，一个 200 秒的小关大约要过 **6–7 遍完全相同的 8 只循环**。玩家感受到的"重复感"就是这么来的——不是敌人变多了，是同一段旋律放了七遍。

### 1.3 结论三：环境规则 moyen hver同样在第 3 章后冻结，且第二章 18 之后开始单调使用

`BeachMissionPacing.HeatInterval/Warning/HeatDamage` 只有两条分支：

```csharp
return chapter <= 3 ? band==0?14f : band==1?10f : 7f   // 前三章：14/10/7 秒，预警 2.4/2.1/1.8 秒，伤害 8/10/12
                    : band==0?10f : band==1?8f  : 6f   // 第 4 章起：永远是 10/8/6 秒，预警恒 1.9 秒，伤害恒 14
```

地面危险（HotGround）从第 4 章到第 25 章是**完全相同的三档数值**。它不再是一个能表达"后期更狠"的通道。

规则组合层面也有两处空档：

- **第 19 章「失散船团」全章三条规则都是 `None`**——没有任何 `Contested / Barrage / HotGround / ChainReaction`，且 Pd Fair mounts with no Boss（它是后期唯一一个"无环境规则 + 无 Boss + Tier=0"的章节）。而它的敌人序列又和邻章完全一样。**这是目前全战役最"空"的一章，可以当作后期问题的最小样本。**
- 第 21 章三波全是 `Barrage`（`Rain|Contested` / `Rain|Chain` / `Rain`），一道菜吃三口。

### 1.4 结论四：前期偏易，但根因不是"敌人少"，而是"失败条件太软"

第 1–5 章的敌人强度确实很低，这在数值上是有意为之：第 1 章火力倍率 ×1.6、抬枪 ×1.35，同屏最多 4 只、威胁上限 6、第一波只有 3 个射手。这是合理的教学曲线。

真正让前期"没有适度挑战"的是三件事：

1. **目标本身没有失败压力。** 第 1 章第一阶段是「夺取两处信标，各守 6 秒」，第二阶段是「回收并交付 2 箱，限时 **120 秒**」。120 秒送 2 箱，在这个地图尺度上基本不可能超时。第一阶段虽有"圈内有敌人则进度暂停"，但同屏最多 4 只纯射手，清掉非常快。整章几乎没有"我可能失败"的时刻。
2. **唯一的失败条件是死亡。** `Secure / Recover / Deliver / Demolish` 这几类目标，除死亡外没有独立的失败判定；而 `Defend`（设施被摧毁）和 `Survive`（倒计时）才有。前 5 章里只有 c2/2（守护回波中继 75 秒）是真正会输的目标。
3. **教学期给的安全边际反而偏厚。** `openingIntervalMultiplier: 1.6` 让第 1 章敌人射速慢到几乎没有威胁感；可以理解为"让你学会看轨迹"，但玩家学到的是"站着不动也没事"。

另外**一个与直觉相反的发现**：第 3–5 章的算法生成序列里包含装甲守卫（`Shield`），但 `Shield.prefab` 的 `unlockChapter` 是 **7**，而 `BeachThreatPlan.Unlock(Shield)` 是 **3**。两条解锁口径不一致，我无法从静态代码判断第 3–6 章实际是否会出现盾兵（详见 §5 待确认第 1 条）。如果实际是"算法排了、但 Prefab 门没放行"，那第三章的"绕侧教学"可能整个失效——而这条是前期最关键的认知台阶。

### 1.5 结论五：空间差异化通道已经存在，但几乎没人用

`BeachStageDefinition` 的第 9 个参数 `region` 可以直接改写"这一关在哪个区域打"；`BeachTownLayout.Route(chapter, wave)` 也早就支持按章节取区域。场景里配了三个风格差异明显的区域：

| Region | 名称 | 中心 | 可用素材 |
| --- | --- | --- | --- |
| 1 | 樱港街埠 | (27, -40) | 目标点 8 个、增援门 3 个 |
| 2 | 樱庭神社 | (29, 23) | 目标点 8 个、增援门 3 个 |
| 3 | 海望 Boss 广场 | (56, 62) | 目标点 8 个、增援门 3 个 |

但**目前除第 5/6/8/25 章的操作型关卡外，所有阶段都走 `region = wave` 的默认值**：第一波永远在街埠、第二波永远在神社、第三波永远在广场。**25 章走的是同一条路线。** 这是一条现成的、零成本的差异化败笔（fn hyphen) 通道，完全没被启用。

### 1.6 小结：问题优先级

| 序 | 问题 | 严重度 | 判断依据 |
| --- | --- | --- | --- |
| A | 敌人组合生成器只有 1 个自由度，21–25 章 15 关共用一个序列 | **最高** | 75 关仅 16 种序列；21–25 章仅 1 种 |
| B | 强度 studios 第 10/16 章双冻结，预算溢出被丢弃，难度只剩"拉长时间" | **最高** | 表格 §1.1；13 个阶段浪费 2–4 点预算 |
| C | 环境规则数值第 4 章后恒定；c19 全空、c21 全 Rain | 高 | `BeachMissionPacing` 两分支；规则表 |
| D | 前期没有独立失败条件，目标压力形同虚设 | 中高 | c1/2 的 120 秒限时；前 5 章仅 1 个 Defend |
| E | Region 路由未被使用，25 章同一条空间路线 | 中 | `region` 默认等于 wave |

---

## 2. 修改建议（按优先级，均为小改）

> 约定：所有改动都不碰 `Budget()` 公式、不碰 8 个元素的队伍上限、不碰同屏 6 / 威胁 12 的硬约束——这些会被既有的自动化断言拦下（见 §2.6 风险表）。**改的是"同样的预算怎么花"，不是"预算变多大"。**

### 建议 P1｜给 `Create()` 加一张按章节的配比表（解决 A + B）

**具体改动（单文件，`Assets/Scripts/Enemy/BeachThreatPlan.cs`）**
保留 `Cost / Budget / Unlock / Create` 的签名、保留 `while (remaining > 0 && result.Count < 8)` 的循环与兜底逻辑，只把"怎么在 allowed 列表里挑下一个"从单一算法换成"先查一张按章节的排序表，查不到再退回现有算法"。参考形态（示意，非最终代码）：

```csharp
// 新增：每章一个"本章主威胁排序"，决定 allowed 的遍历顺序；缺省则走现有 std::rotate 逻辑
private static BeachEnemyKind[] Order(int chapter) => chapter switch
{
    21 => new[]{ Explosive, Artillery, Healer, Shield, Charge, Shooter },   // 远程压制为主：先掐掉后排输出与治疗
    22 => new[]{ Charge, Shield, Explosive, Healer, Artillery, Shooter },   // 贴脸压迫为主
    23 => new[]{ Artillery, Explosive, Shield, Healer, Charge, Shooter },
    24 => new[]{ Healer, Shield, Artillery, Explosive, Charge, Shooter },
    25 => new[]{ Explosive, Healer, Charge, Artillery, Shield, Shooter },
    _  => null
};
```

**涉及关卡**：先只覆盖 **第 21–25 章**（问题最集中的 15 关），验证有效后再下沉到 11–20 章。第 1–10 章不动（保留"新机制逐章引入"的教学节奏）。

**预期体验**：第 21 章一进场面对的是"炮兵蜂压后排 + 治疗幽灵吊血"，玩家的最优解变成"先绕后切后排"；第 22 章反过来是"冲锋蟹贴脸"，最优解变成"拉开距离、利用untary 水面退路"。**同样的 6 个敌人、同样的数量上限，但"这一章先打谁"换了答案。**

**改动成本**：低。1 个文件、约 20–30 行纯数据 + switch 分支。不涉及预制体、不涉及场景、不涉及 UI、不涉及 Director / AI。预计 1 小时内可完成并跑完校验。

**改动风险**：
- 必须保证 `Create(25,3)` 仍有 ≥5 种不同敌人（现有断言），以及 `Create(2,3)` 无 Shield、`Create(3,1)` 有 Shield（不动前 10 章即可天然满足）
- 每一章的序列仍需满足 `plan 总 Cost ≤ Budget(chapter, wave)` 且长度 ≤ 8
- **第 6–20 章目前没有任何序列层面的回归保护**（`BeachThreatValidation` 只抽查 `{1,4,5,7,11,16,25}` 七章），改这两段需要自测

---

### 建议 P2｜把中后期的地面危险从"两档"改成"三档"（解决 C）

**具体改动（单文件，`Assets/Scripts/Gameplay/BeachMissionPacing.cs`）**
`HeatInterval / Warning / HeatDamage` 目前只有 `chapter <= 3` 和"其它"两档。改为三档，新增的第 16 章之后一档：

| 档位 | 建议间隔（前段/中段/末段） | 建议预警 | 建议伤害 |
| --- | --- | --- | --- |
| 第 1–3 章（现状，不动） | 14 / 10 / 7 秒 | 2.4 / 2.1 / 1.8 秒 | 8 / 10 / 12 |
| 第 4–15 章（现状，不动） | 10 / 8 / 6 秒 | 1.9 秒 | 14 |
| **第 16–25 章（新增）** | **8 / 6.5 / 5 秒** | **1.7 秒** | **18** |

**涉及关卡**：带 `HotGround` 的阶段，主要是 c1/3、c3/3、c7/3、c13/2、c13/3、c15/1、c16/2、c16/3、c20/1、c20/3、c22/1、c22/2、c23/2、c24/…（见附录 CSV 的 `rules` 列）。

**预期体验**：第 16 章之后的地面危险重新具备"必须规划落脚点"的压迫感，而且能和 P1 叠加——"这一章既有更密的地面火，又是远程压制配比"，质感立刻和邻章不同。

**改动成本**：极低。一个 static 类，把一个三元表达式换成两层三元，**约 6 行**。

**改动风险**：低。现有断言只检查 `chapter == 1` 的递减性和 `Warning(1,…) >= 1.8`，第 16+ 档不受约束。唯一风险是"变难了"，需要和 P1 一起小步试，建议第一版只把伤害从 14 → 16、间隔保持现状，先验证再收紧。

---

### 建议 P3｜给第 21/22/23 章换 Route 区域，让后期不再是"同一条路线"（解决 E）

**具体改动（单文件，`Assets/Scripts/Gameplay/BeachStageCatalog.cs`）**
每个 `BeachStageDefinition` 的最后一个参数是 `region`。现在 21/22/23 三章都是默认（等于 wave，即 1→2→3）。改成三段互不相同的排列：

| 章节 | 现状 | 建议 | 效果 |
| --- | --- | --- | --- |
| c21 漩涡锚链 | 1 / 2 / 3 | **2 / 3 / 1** | 从神社出发 → 广场 —> 街埠收尾，和 c20/c22 的动线完全不同 |
| c22 逆流突围 | 1 / 2 / 3 | **3 / 1 / 2** | 开场即 Boss 广场（开路感和神社完全不同），中段回街埠巷战 |
| c23 舰队拆解 | 1 / 2 / 3 | 1 / 3 / 2（或维持） | 至少让第二、三波互换 |

**涉及关卡**：c21、c22 各三阶段；不触碰 operation 章节。

**预期体验**：这三章的"看什么风景、从哪里被包抄、掩体长什么样"彻底错开。玩家体感上会认为这是三张不同的图，而实际上零新增资源。

**改动成本**：极低。**改 6 个整数**。

**改动风险**：**最高的一条，需要认真验。** Region 同时决定了 `objectivePoints`（目标生成点）与 `gates`（增援门）。风险点：
- 目标点可能落在静态物件或水域之外 → NavMesh `TryMissionGatePoint` / `TryObjectiveSpawnPoint` 会拒绝并保留配额，表现为"敌人迟迟不来"
- 区域替换后，某些 `count` 较大的阶段（例如 c23/1 的 Demolish count=5）在该区域 8 个目标点内的分布可能过密
- `BeachAsianTownValidation` 第 88 行会校验"region spawn lane 在安全距离"，需要重跑

**建议的降风险做法**：**只在 c21 一章先试**，跑通再推广。

---

### 建议 P4｜收紧后期"补员间隔"，让密度上升而不是数量上升（解决 B）

**具体改动（单文件，`Assets/Scripts/Gameplay/BeachStageCatalog.cs`）**
`PressureInterval` 是每一阶段自己带的字段，控制"目标未完成时的敌人补充频率"。当前取值由 5 个工厂方法固定：`Secure/Hold=11`、`Recover=12`、`Demolish=12`、`Deliver=13`、`Sprint=15`、`Defend/Survive=8`。可以用 `BeachStageDefinition` 已有的构造参数给后期定点收紧。

建议：**第 21 章之后，`Hold/Secure` 的间隔从 11 秒收到 7–8 秒**，`Demolish` 从 12 → 9 秒。

**涉及关卡**：c21/1、c23/3、c17/1、c17/3、c20/1 等后期 `Secure` 阶段；`Defend/Survive` 本身已是 8 秒，不动。

**预期体验**：同屏上限仍是 6，威胁上限仍是 12——**一个敌人都不多加**。但"清完这一波到下一波出现"的空档从 11 秒压到 7 秒，玩家的喘息窗口被压缩，战斗密度上升。这正是"不靠数量靠节奏"的标准做法。

**改动成本**：低。改几个 float 参数。

**改动风险**：`MissionPressureInterval` 有 `Mathf.Max(4f, ...)` 下限保护，但**不建议低于 7 秒**——低于某个阈值会出现"持续贴脸、永远清不完"的负面体感，且:` spaced spawn 有 `nextEncounterSpawn = now + max(4.5f, spawnInterval)` 的第二层节流，改太快不会产生效果只会堆积 `pendingLand`。

---

### 建议 P5｜把两个"空小队"补满（低成本高感知）

两处纯数据、零风险的补强：

**① 第 5 章第一阶段「光束课」现在没有编排敌人。**
`BeachOperationPlan.Encounter(BeamLesson)` 返回 `Array.Empty<BeachEncounterEntry>()`，整关完全依赖后期 `QueueObjectiveReinforcements` 从 ThreatPlan 补。结果是"第一堂光束课"没有确定的敌人节奏。
→ 建议给一个明确的 3 槽小队，例如 `{ Shooter, Charge, Shooter }`（与 `Capacitor` 同级，符合第一章引入 Saf 的节奏；注意 c5 的 ThreatPlan 里有 Shield，第 5 章是否真出盾兵取决于 §5 待确认第 1 条，所以此处建议**不用 Shield**）。

**② 最终 Boss 的随从只有 2 只。**
`DragonAnchors` 与 `DragonEscape` 都返回 `{ shooter, shield }`，总成本 3。而普通章节同期的小队是 8 槽 16 点。**最后一战的随从压力比第 21 章的普通小关还小。**
→ 建议补到 4–5 槽，从现有 6 个原型里挑（例如 `+ Artillery + Healer`，或 `+ Explosive + Healer`），总成本控制在 ≤ 10，给 Boss 本体留出 `ThreatLimit 12` 的空间（Boss 自身威胁值固定计 5）。

**涉及关卡**：c5/1、c25/2、c25/3。
**改动成本**：极低。`BeachOperationPlan.cs` 里改 3 行 return。
**改动风险**：低。但需要确认 `ThreatLimit` 未被撑爆（Boss 计 5，随从总 cost 建议 ≤ 7），否则可能出现"随从占用威胁预算导致 Boss 招不出来 / 随从排不出"的互相阻塞。

---

### 2.6 既有自动化断言一览（改动时不能踩的线）

| 约束 | 位置 | 会影响哪个建议 |
| --- | --- | --- |
| `Budget(c,w)` 公式必须逐字保留 | `BeachCampaignPacingValidation.cs:27` | **P1 不能改 Budget** |
| `Create(c,w).Length <= 8` | `CampaignPacing:28`、`BeachThreatValidation:12` | P1 队伍仍限 8 槽 |
| `Survive/Defend` 时长跨全 25 章单调不减且 ≤210 秒 | `CampaignPacing:25` | 改时长会被拦（**本报告不建议改时长**） |
| `Get(1,3).Seconds==60`、`Get(9,3)==125`、`Get(24,2)==200` 硬断言 | `CampaignPacing:30` | 这三个锚点不可动 |
| `Get(1,1).Count==2`、`Get(1,2).Count==2`、`Get(3,1).Count==4`、`Get(3,2).Count==3` | `CampaignPacing:31` | **前期 Count 不可动** → 前期加压只能改 `Deadline`，不能改 Count |
| `Create(2,3)` 无 Shield、`Create(3,1)` 有 Shield | `CampaignPacing:32` | Shield 引入点锁死在第 3 章 |
| `Create(25,3)` 至少 5 种不同敌人 | `BeachThreatValidation:15` | P1 改第 25 章时必须保 5 种 |
| `TargetsDepot(i, band)` 三段计数恒为 2/3/4 | `CampaignPacing:38` | 守点重定向机制不可动 |
| 运行时 `LivingCount <= 6` 且 `LivingThreat <= ThreatLimit` | `BeachMissionPressureValidation:116,134`、`BeachTacticalPrototypeValidation:197` | 上限是硬红线 |
| ** ThreatValidation 只抽查 `{1,4,5,7,11,16,25}` 七章 ** | `BeachThreatValidation:8` | **第 6–20 章无序列回归保护，改动需自测** |

---

## 3. 用现有内容让前中后三期各有特色（具体示例）

以下全部只用项目里已存在的 6 个敌人原型、4 种环境规则、3 个区域、8 类目标，**不新增任何素材**。

### 前期（第 1–8 章）：主题是"每章学会一个动作"，差异靠目标而非数值

前期不是"加难"，是**把已经存在的教学意图变得可感知**。这一段的 mission 类型已经最丰富（`Secure / Deliver / Survive / Defend / Sprint / Demolish / Recover` 全都在前 10 章出现），问题在于每个阶段的承载不够明确。

| 章节 | 现有内容 | 让它"有辨识度"的定点动作 |
| --- | --- | --- |
| **c1 登陆校准** | Secure 2 信标 × 6 秒 / Deliver 2 箱 · 限时 120 秒 / Survive 60 秒 | **把 120 秒收到约 70 秒。** 这是全战役第一个"必须放弃清怪、直接赶路"的时刻。不改 Count（被断言锁死为 2），只改 `Deadline` → 零风险。前期的"适度挑战"从"有可能会超时"开始，而不是从"敌人变多"开始 |
| **c2 浮标回波** | Secure 3 浮标 / **Defend 回波中继 75 秒** / Secure 2 据点 | 这是前期唯一有独立失败条件的关卡（`relay-terminal` 被摧毁就输），且已自带"敌人重定向攻击设施"（前段 2 个、中段 3 个、后段 4 个）。**保持原样，但把它当成前期的标杆模版**——后面 c14/2、c17/2 的 Defend 都是它的延长版 |
| **c3 沉船拾荒** | Recover 4 箱 · 限时 100 秒 / Deliver 3 箱 · 140 秒 / Survive 100 秒 | 第一课的标题就是"装甲守卫登场（绕侧 / 绕后 / 用范围技能）"。**前提是盾兵真的会出现**（§5 待确认第 1 条）。如果不出现，这一章的教学台阶就是空的，需要优先修掉 |
| **c4 火药湾** | Demolish / Deliver（搬运炸药时**无法 Dash**）/ Eliminate | 已有 ChainReaction 连锁机制 + 搬运禁用冲刺的限制。**这是全战役唯一"限制玩家能力"的章节**，辨识度已经足够，不动 |
| **c5 黑雨守望** | BeamLesson / Capacitor / Commander 三段操作 | 我已建议把 c5/1 的空小队补上（P5①），让"光束锁定 → 离开法阵"这一课有确定的压力来源 |
| **c7/c8** | 灯塔接力 + Sprint / 炮塔二选一 + InstallationCore | 8/1「先拆炮击塔还是增援塔」是全战役唯一让玩家做战术选择的关卡。**不要给 c8 加量**，它的价值就在于"我选了什么" |

**前期关键词：** `Count 不动，时长优先` · `每章一个专属动词（夺点 / 送货 / 守护 / 爆破 / 躲光束 / 做选择）` · `失败条件从 c2 开始出现`

---

### 中期（第 9–18 章）：主题是"环境规则 × 移动目标"，差异靠组合

这一段已经有 6 个原型中的 5 个、4 条环境规则全部解锁。问题是规则用法开始重复（`Rain` 用得太密）。

| 章节 | 规则组合 | 建议赋予的 identity |
| --- | --- | --- |
| **c11 涨潮时钟** | `Rain|Contested` / `Rain` / `Rain` | "潮水会扫过岸线"——定义为**轰炸主导章**。保持密集，但要让三段有递进：抢占 → 穿越 → 生存 |
| **c13 幽灵船队** | `None` / `Heat|Contested` / `Heat` + Escort | **水面压制章**。当务之急是——「敌人火烧购买「」？/|| 这是唯一让 `WaterPressure` 成为主角的章节（护送船 + 泊位争夺）。应该把 µP rigs 它的 wc14 拉高，让"水上 단위成为敌人"而不仅是"背景" |
| **c15 风墙前线** | `Rain|Heat`（Survive 155 秒）/ `Rain`（Demolish）/ `Rain`（Boss） | **Barrage + HotGround 双规则轰炸章**，也是第一个 Tier-2 Boss。定位为"中期的爆发点"，不需要再加东西 |
| **c16 黑沙撤离** | `None` / `Heat` / `Heat` + Escort | 船体 360 血、只有 2 包维修、船速 2.9（比 c24 的 2.1 快）——已经是塬上有 speed/巧克力 差异。**与 c13 区分的关键：c13 是"等潮汐窗口"，c16 是"维修包不够用"** |
| **c18 深压闸门** | `Rain|Chain` / `Rain` / `Rain|Contested` | 爆破目标数 5（全战役第二高）+ Rain 压制。定义为**"拆得快、还是活得久"的两难章** |
| **c19 失散船团** | 全 `None`、无 Boss、Tier 0 | ★ 全战役最空的一章。建议赋予 identity：**"纯 Navigation 章"**——前三段全在 Water=2 的水面争夺中回收 5 箱漂流补给。若实跑后压力仍不足，退一步给 c19/2 的 `Sprint` 挂 `Contested`（让回收点可被争抢），这是最省力的补强 |

**中期关键词：** `每条环境规则给一个"主场章节"` · `让 c19 从"空白"变成" starvation navigation "` · `别忘了 c14/c17 的 Defend 是 c2 模板的长版本，刻意保留辨识度`

---

### 后期（第 19–25 章）：主题是"同强度下的流程重构"，差异靠配比 + 路由 + 密度

后期不能再提升数值（同屏 6 / 威胁 12 已锁死，敌人血量与伤害从不成长）。要用**同样的预算做不同的事**。三条线叠加：

**① 配比线（P1）—— "这一章先打谁"**

| 章节 | 建议主威胁排序 | 玩家的最优解变成 |
| --- | --- | --- |
| **c21 漩涡锚链** | `炮兵蜂 → 火药蝠 → 治疗幽灵 → 装甲守卫 → 冲锋蟹 → 射手` | 开场必须绕到掩体后掐掉后排远程；被冰 turbo 治疗的 target 必须第一时间断掉 |
| **c22 逆流伏击** | `冲锋蟹 → 装甲守卫 → 火药蝠 → 治疗幽灵 → 炮兵蜂 → 射手` | 贴脸压迫：必须保持移动、利用 Dash 与水面退路；站桩输出会死 |
| **c23 舰队拆解** | `火药蝠 → 炮兵蜂 → 装甲守卫 → 治疗幽灵 → 冲锋蟹 → 射手` | Stanley Standoff：优先清理自爆单位再拆炮台，"拆"的动作被反复打断 |
| **c24 风暴救援** | `治疗幽灵 → 装甲守卫 → 炮兵蜂 → 火药蝠 → 冲锋蟹 → 射手` | 治疗最大化：如果不先切治疗，船体修不过来。与船体破损减速机制强烈耦合 |
| **c25 岛屿之心** | `火药蝠 → 治疗幽灵 → 冲锋蟹 → 炮兵蜂 → 装甲守卫 → 射手` | 终章应有最低的容错度；注意仍需满足 ≥5 种不同敌人 |

**② 路由线（P3）—— "这一章在哪打"**
c21 走 `神社 → 广场 → 街埠`，c22 走 `广场 → 街埠 → 神社`，c23 走 `街埠 → 广场 → 神社`。三章空间流程完全错开。

**③ 密度线（P4 + P2）—— "喘息窗口变短"**
第 21 章之后 `Secure` 补员间隔 11 → 7 秒；`HotGround` 伤害 14 → 16（第一步保守值）、间隔 10/8/6 → 8/6.5/5 秒。

**三段叠加后的效果：** 第 21 章 = 「神社出发 + 远程压制配比 + 7 秒补员」；第 22 章 = 「广场开场 + 贴脸配比 + 双环境规则」。**敌人还是那 6 个、同屏还是 6 只、威胁还是 12 点，但这两关玩起来不像同一关。**

**后期关键词：** `不动上限，只动"怎么花"` · `配比（谁被先排） + 路由（在哪打） + 密度（多久下一波）` · `三章一套，绝不让相邻两章的排序相同或中继相同`

---

## 4. 最值得先尝试的最小改动组（建议第一步只做这一组）

理由：这组 **改动量最小（3 个文件）**、**风险最低（不涉及 AI / 场景 / NavMesh / 预制体）**、**一旦出问题单文件可回滚**，但它同时命中了 A（重复序列）和 B（预算浪费）两个最高优先级问题。

### 最小改动组的内容

| # | 文件 | 改动 | 规模 |
| --- | --- | --- | --- |
| **M1** | `Assets/Scripts/Enemy/BeachThreatPlan.cs` | 在 `Create()` 里加一张**只覆盖第 21–25 章**的主威胁排序表（其余章节走现有算法，完全不受影响）；`Budget / Cost / Unlock / 8 槽上限 / Shooter 兜底` 一行不改 | ~20 行 |
| **M2** | `Assets/Scripts/Gameplay/BeachOperationPlan.cs` | c25/2 与 c25/3 的随从小队从 `{shooter, shield}` 补到 4 槽（从 `Artillery / Healer` 里挑，总 cost ≤ 7，给 Boss 的 5 点威胁留位）；c5/1 的 `BeamLesson` 空数组补为 `{shooter, charge, shooter}` | 3 行 |
| **M3** | `Assets/Scripts/Gameplay/BeachStageCatalog.cs` | 第 19 章第二阶段 `Route()` 改用 `Contested` 规则（回收点可被争抢），让全战役最空的一章有一个明确的 identity | 1 行 |

> **暂不做**：P3 的 Region 路由（风险最高，需单独验证 NavMesh）、P4 的补员间隔（涉及全局手感，建议放到第二轮）、P2 的 hazard 数值（属于纯加法，最容易翻车）。

### 效果验证标准

**静态验收（改完立刻可在编辑器跑，约 10 分钟）**

| 标准 | 通过条件 |
| --- | --- |
| S1 既有回归全绿 | `BeachThreatValidation`、`BeachCampaignPacingValidation`、`BeachMissionPressureValidation` 三个校验全部通过，且**不修改任何一条既有断言** |
| S2 25 章多样性底线 | `BeachThreatPlan.Create(25,w)` 的三个波次，**去重后 ≥ 3 种不同序列**（现在是 3 波完全相同）；且 `Create(25,3)` 仍含 ≥5 种不同原型 |
| S3 后期多样性 | 第 21–25 章 15 个阶段，`new HashSet(Create(c,w))` 的大小 **≥ 4**（现在是 1） |
| S4 全局多样性 | 全 75 个阶段的去重序列数 **≥ 20**（现在是 16）；这是最小组的底线，不必一次到 30 |
| S5 预算不超支 | 对全部 75 个阶段，`Sum(Cost) ≤ Budget(c,w)` 且 `Length ≤ 8`——这一条如果被打脚本自动覆盖最好（可在 `BeachThreatValidation` 里把抽查章节扩到全 25 章，但**这属于新增断言，列为可选**） |
| S6 operation 小队不撑爆威胁池 | c25/2、c5/1 的新小队总 cost：Boss 计 5 之后 c25 的随从 cost ≤ 7，使 `LivingThreat ≤ 12` 仍成立 |

**实跑验收（约 20–30 分钟，产量也是存在 criticized 的短板）**

> 建议**用已有的日志通道**，不写新代码：`EnemyDirector.MissionSpawnDecision` 在 `UNITY_EDITOR || DEVELOPMENT_BUILD` 下会 `[Operation arrival] Arrived via <门> ... role <角色>` 打一条。开着 Development Build 打两关，把日志抽出来就能还原真实的出场序列。

| 标准 | 通过条件 |
| --- | --- |
| S7 上限不被触碰 | c21 与 c24 各打 90 秒：`LivingCount` 峰值 ≤ 6、`LivingThreat` 峰值 ≤ 12（可用 `EnemyDirector.LivingCount / LivingThreat` 实时读） |
| S8 序列真的变了 | 从日志里还原 c21 与 c24 前 60 秒的敌人出场顺序，**两者不应是同一组短语的循环列表**；且各自内部不应在 60 秒内完整重复同一 8 槽序列超过一次以上严重先决条件 |
| S9 c25 最终战手感 | c25/2 与 c25/3：随从补充后，Boss 与随从 **不会出现互相阻塞**（表现为场上长期 `PendingCount > 0` 但迟迟不出怪）。若出现，把随从降回 3 槽 |
| S10 c19 可感知差异 | c19/2 打一遍：回收点在敌人进入争抢范围时**进度确实暂停**，且**仍能正常完成**（不能出现永远差最后一点的情况）。若不可完成，退回原样 |
| S11 前期不动区 | 顺带跑一遍第 1–2 章，确认序列与手感**完全没变**（最小组不应影响前期） |

**主观验收（你自己或试玩者，10 分钟）**
盲测第 21 章和第 24 章，不看章节名。**通过条件：能说出"这两关最烦我的敌人不一样"。** 如果说不出来，说明 P1 的排序表力度不够，需要把差异从"排列顺序"升级到"占比"（例如某章ban掉 `Healer` 、某章 `Artillery` 翻番）——仍在同一张表里调，不需要新系统。

**回滚方式**：M1/M2/M3 各自独立成文件改动，`git revert` 单个文件即可，互不牵连。建议在改之前先确认工作区干净。

---

## 5. 无法从项目确认的信息（请务必先看这一节）

**全部分析基于磁盘静态配置，本次没有进入 PlayMode、没有实跑、没有打包。** 以下事项我标 TBD，请不要当作结论使用：

| # | 事项 | 为什么不确定 | 建议如何确认 |
| --- | --- | --- | --- |
| **1** | **第 3–6 章到底有没有装甲守卫？** `BeachThreatPlan.Unlock(Shield)=3`，但 `Shield.prefab` 的 `unlockChapter=7`。 `SpawnSingleEnemy` 里 tactical 分支（`tacticalEnemyPrefabs.Length==6`，场景中确实是 6 个）会用 `threatPlan[threatCursor]` **直接覆盖** `ChoosePrefab()` 的结果，而 `CanSpawn()` 里的 `UnlockChapter > chapter` 判定走的是另一条路径。**静态阅读倾向于"第 3 章就会出盾兵、prefab 的 7 被静默绕过"，但我无法排除 tactical 之外的 orchestration 会先把它拦掉。** | 两条解锁口径不一致 + 覆盖顺序复杂 | 实跑第 3 章第一阶段，看日志/画面里有没有"正面减伤 80%"的 shield arc。**这条如果真失效，第 3 章的"绕侧教学"就是空的，优先级应高于本报告的 P1。** |
| **2** | tactical 分支是否同样绕过了 `populationLimit` | 同样源于"威胁计划直接指定 prefab"的写法 | 实跑第 11 章+，统计同屏同类敌人是否超过 prefab 的 `populationLimit`（Healer/Artillery=2，其它=4） |
| **3** | **玩家侧的成长幅度未量化** | 只确认了 `BeachBuildState.MaxPicks=7`、每次 3 选 1、 §1 的角色 `healthMultiplier` 等。但"常规节奏下每章实际到手几张卡、等级成长曲线如何"没有拿到 | 需要跑一轮完整章节或读 `BeachRunModel` 的等级曲线。§1.1 里"玩家持续变强"的判断方向可靠，但幅度是估的 |
| **4** | 补给投放密度（`BeachSupplyDirector` / `BeachSupplyRules`）未纳入分析 | 本次没读。补给量直接决定"消耗型难度"，可能会削弱或放大本报告的全部数值建议 | 第二轮再补；**在没读之前，P4（补员间隔）的建议不要单独落到实装** |
| **5** | 各波小关的**实际时长分布**未知 | 只有 `Survive/Defend` 有明确 Seconds。`Eliminate / Demolish / Recover` 的时长由玩家表现决定，无法静态推算 | 实跑计时。这会直接影响"200 秒到底重复了 7 遍"这个估算 |
| **6** | §1.1 里"同屏 6 的场景值" | `EnemyDirector` 字段默认值是 `maxEnemiesAlive: 20`，场景里改成了 `10`，实际 `EncounterLimit = min(10, 6) = 6`。**但 SampleScene 之外可能还有别的 scene 覆写**，以及这个问题ً的 Values 可能被多个位置引用（0.5 | 需要核对 `BeachMainMenu.unity` 及 Pregab 变体。本报告只核了 `SampleScene.unity` |
| **7** | 所有触感/体感结论 | 没有实跑，没有真人试玩数据，也没有留存/通关率等 telemetry | 只能作为待验证假设 |
| **8** | Boss 章节覆盖稀疏 | 确认只有 c4/c10/c15/c20/c24/c25 六章有 Boss（其它均为 Tier 0）。但**不清楚这是不是有意为之** | 需与制作意图对齐。若希望后期每 2–3 章一个 Boss，那是更大的改动，不在本次范围 |

---

## 6. 下一步建议的顺序

1. **先确认 §5 待确认第 1、2 条**（第 3 章有没有盾兵、populationLimit 有没有被绕过）——这两个是事实性问题，10 分钟就能查清，却直接决定"前期教学的台阶在不在"
2. **做最小改动组 M1 + M2**（这两个风险最低、覆盖面最广）
3. 跑静态验收 S1–S6 + 实跑 S7–S11
4. 有效之后再上一次 P3（Region 路由，单独验证 NavMesh）→ 再上 P4（补员间隔）
5. P2（hazard 三档）放最后，因为它是最纯粹的"数值变难"，最容易过头

---

### 附：本次产出文件

| 文件 | 说明 |
| --- | --- |
| `Docs/Design/DifficultyAndVarietyAudit-20261010.md` | 本报告 |
| `Docs/Design/DifficultyAudit-appendix-20261010.csv` | 75 个阶段的全量数据附录（预算/实际队伍/浪费/规则/目标类型/Boss/水压/hazard） |
| `Tools/difficulty_audit.py` | 离线复算脚本，复刻 `BeachThreatPlan` 与 `EnemyAI` 的已发布数值，用于验证上述统计 |
| `Tools/threat_plan_sim.py` | 逐阶段打印敌人序列与重复统计 |

以上均为**只读分析**，未修改任何游戏代码、配置或场景。
