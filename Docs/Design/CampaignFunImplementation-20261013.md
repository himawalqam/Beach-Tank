# 章节趣味改造：第一批实施与验证

2026-10-13，Unity 2022.3.62f3c1 / URP 14。用 Unity CLI 操作已打开的 Beach Tank 编辑器，未进入 PlayMode、未打包、未提交或推送。

设计目标见 [25 章 × 3 阶段完整策划](CampaignFunPlan-20261013.md)，修改前的配置见 [75 阶段 CSV](CampaignFunPlan-20261013-baseline.csv)。矩阵表达后续目标；本轮实际完成首批第 1/3/6/8 章及共同的战斗与重开规则。

## 已实现的玩家行为

| 章节/系统 | 实际变化 | 验证范围 |
| --- | --- | --- |
| 1 海玻璃巡线 | 一处信标打开真实通路门；下一段一次货物往返，重建侧掩体；第三段出口自动启动 36 秒，到蓝标撤离，离开岸线/入水暂停启动 | 原地图可达点、CC.Move、单货自动拾取/交付、掩体配置、自动启动和成功后的伤害屏蔽 |
| 3 沉船拾荒 | 一座有盾卫保护的设施，近旁火药桶可辅助破坏；取货后可暂放清路并主动取回，随后走侧口撤出 | 初始枪射线与 10 点伤害、实际桶爆对设施生效、暂放不反复自动拾取、非法地面回退、交付与路线完成 |
| 6 海龟保育湾 | 既有港口样板接入正式第一阶段；强攻、起重机落掩体和断通信都保留；准备结果影响后两段，断通信移除一次治疗支援，救护伤损跨段/续章保留 | 正式章与独立无奖励试玩分开；真实阻挡、操作受伤中断、结果持久化、残余耐久 66%/0%/100% 的存档 |
| 8 炮列沉默 | 一份免费场景充能，只能永久关闭炮击或增援主网；普通枪只摧毁当前区域终端，后两段恢复未停主网的本地风险 | 两种成功选择、受伤/移动/暂停取消且不消耗、本地双拆无永久双收益、旧双停档兼容、核心完成即时停危险 |
| 前期火力 | 前三章按阶段使用 1.6/1.45/1.3 间隔倍率，不同时提高伤害和敌人上限；首次队伍与普通补兵避免重复叠多只蟹 | 预制体实际参数、编队预算、旧射击回归 |
| 冲锋蟹 | 保留 20m/s、13m、0.42s 前摇；普通蟹起手至少 8.5m，近身先重新选位；预警表现约 3m 宽的实际走廊；收招 0.7s；原 GetHit/冲量保持 | 九角色 30FPS 保守移动模型、实际 NavMesh 查询、左右合法避让、警示复用/清理、代理参数恢复和受击回归 |
| 盾兵 | 蓄力到射击期间短暂固定朝向，盾视觉与伤害朝向一致，允许普通枪侧击；移动仍敏捷 | 朝向固定与取消、侧伤/正伤、射击流程 |
| 目标普通补兵 | 持续补充射手/普通蟹/盾卫；治疗、侦察、炮兵、跃袭等特殊支援由有限初始/任务队伍承担，避免普通队列无限复制支援 | 旧预算与队伍解锁检查、任务角色退出/重建、成功清队列 |
| 失败重开 | 结果页“重新挑战本章 · 免费”从阶段 1 满资源与 5/3 开始；继续与原地复活保留剩余次数、选择和精确 Boss HP | 2/5/6/8/25 章完整控制器流程、死亡档、复活、旧回调拒收、钱包/购买/首通记录与其他章节档保持 |

原地广告复活与低血量回血沿用核验后的 SDK 奖励。技能按钮不增加次数文本，次数仍在左下角。新主网充能属于任务工具，不花角色技能、金币或广告。

新枚举只在 `BeachTaskKind` 末尾追加。救护站使用两个加法字段 `rescueIntegrityKnown` / `rescueIntegrity`，明确区分旧档缺失与真实 0 耐久；现有 `operationCampaign` 的 8/16 位记录第 6 章准备。没有修改场景文件、Prefab、导航资产、渲染设置或增加包依赖；原有字体和此前工作保留。

## 已执行的验证

Unity CLI `recompile` / `recompile_status` 最终结果：`completed`、`failed=false`、`errors=[]`、`compilationFailed=false`。最终 Console 0 errors；重新编译显露两个已有 CS0414 字段警告：`BeachRewardedAds.nativeLoadTimeout`、`PlayerCombat.aimDamageBonus`。没有通过删字段或清 Console 掩盖它们。

验证全部串行运行，存档使用内存仓库，场景使用临时/additive fixture 并恢复活动场景；最终为 `BeachMainMenu`、`playing=false`。

| 入口 | 最终结果 |
| --- | --- |
| `BeachCampaignOperationsValidation.Rules()` | 33 主网/救护状态与实际 Profile 编码检查通过 |
| `BeachOpeningThreatValidation.Run()` | 64 移动模型/导航/预警/收招/侧击/射速检查通过；最小模型横移余量 0.378m |
| `BeachChapterRetryValidation.Run()` | 86 重开/继续/死亡救援/精确 Boss/清理及真实 PlayerPrefs 不变检查通过 |
| `BeachCampaignPilotValidation.Run()` | 56 原地形角色胶囊、枪线、任务与边界检查通过 |
| `BeachCampaignOperationsValidation.Flow()` | 213 原地形救援/主网/枪击/操作中断流程检查通过 |
| `BeachCharacterResourceValidation.Rules()` / `Flow(true,false,...)` | 111 资源规则与 37 实际控制器/四尺寸次数 UI 检查通过 |
| `BeachHealthRecoveryValidation.Run(...)` | 低血量规则、广告奖励核验、存档和实际控制器/UI 流程通过；各子结果在 Regression.txt |
| `BeachEconomyValidation.Run()` | 71 内存经济/迁移/奖励检查通过 |
| `BeachThreatValidation.Run()` / `Agility()` | 53 预算/骨架与 32 规则/导航/代理复位检查通过 |
| `BeachChargeImpactValidation.Run(...)` | 186 GetHit、九 Humanoid、冲量、优先级与生命周期检查通过 |
| `BeachAnimationOwnershipValidation.ValidateImmediateFire()` | 366 十一 Humanoid / 三模式即时射击检查通过 |
| `BeachCampaignPacingValidation.Rules()` / `BeachMissionFlowValidation.Run()` | 182 策划配置/预算与 130 阶段/检查点/权限检查通过 |
| `BeachTacticalPrototypeValidation.Run()` | 68 旧独立样板与实际通路/射线检查通过；没有调用进入 PlayMode 的入口 |
| `BeachOperationV2Validation.Run(newDirectory)` | 857 条分开标记的 CC.Move/枪线、状态及 Boss 证据完成；不是 857 次实战通关 |

证据位于 `Docs/Testing/CampaignFun-20261013/`：`FirstPass.txt`、`FirstPass-Failures.txt`、`Recheck.txt`、`Regression.txt`、`Regression-Failures.txt`、`FinalRecheck.txt`、`FinalRecheck-Failures.txt`、`Pilots.txt` 和各子目录。历史失败文件保留；最终 `Recheck-Failures.txt` 和 `FinalRecheck-Failures.txt` 为空。

## 验证发现与处理

- 新侧掩体曾进入普通货箱目标列表，影响数量和导航。已从任务列表移除，真实单次往返复验通过。
- 独立战术试玩曾继承上一局的准备，已在每次开始时清理；正式章仍保留跨段结果。
- 旧第 8 章回归要求“两塔都拆并永久双停”，已改为本地损伤与单次主网选择，并保留旧双停档兼容。
- 免费重开测试最初在复活保护期内再次扣血，实际没有进入失败；修正隔离场景的保护期条件后验证真实死亡再重开。
- 旧破坏者测试复用了上一用例的救护伤损；独立用例现先清章节状态，跨段伤损由专门新用例验证。

## 尚未证明与后续范围

没有进行手机实战、触控手感、真实 NavMeshAgent 冲锋移动、运行时 carving、连续零广告通关或帧率测量。编辑模式真实胶囊移动/枪线与保守计算证明任务结构和反制参数有依据，不能代替真人证明游戏好玩。

其余 21 章、新标记狙击鱼、浮雷工兵、正式模型下载/动画和更完整的智能支援行为尚未实施。资源候选和 75 段差异化、护船/警报去重、Boss 组合、限额与软锁规则在完整策划中。后续优先兑现第 2/4/5/7 章，再扩展重复最明显的护船与报警章节。
