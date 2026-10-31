# Campaign combat variety — final authored map, 2026-10-31

This records the integrated source map in `BeachStageCatalog.ApplyCombatCampaign`, independently read after integration. It is not a claim that actual-scene playability, navigation or resource balance has been verified. The independent audit used no Unity calls; subsequent authorized edits updated campaign memory and chapter-result handoff text only. The parent agent owns gameplay implementation and runtime validation.

## Authored campaign map

Keep 25 chapters × 3 waves. `BeachSceneFlow.BattleSceneFor` sends chapters 1–12 to SampleScene and 13–25 to KingdomBattle. Chapters 1–5, chapter 8's three operations, chapter 14/2 Courier and chapter 25's continuous final operation are retained. Actual boss wave 3 entries in **4, 10, 12, 15, 18, 20, 23 and 24** remain intact; chapter 24 keeps its special protected rescue vessel / bombing context.

`G` = ordinary Defend, `E` = friendly Escort, `D` = ordinary Demolish, `R` = new DualRelayDefense, `I` = new ConvoyIntercept, `B` = new BatterySiege. Durations below are the current source values; battery and convoy use their runtime-owned clocks.

| Chapter | Wave 1 | Wave 2 | Wave 3 |
|---|---|---|---|
| 1 海玻璃巡线 | Preserve PreparedRoute | Preserve Deliver | Preserve AutomaticExit |
| 2 浮标回波 | Preserve RelayTransfer | Preserve G45 | Preserve Sprint |
| 3 沉船拾荒 | Preserve D1 | Preserve CargoWindow | Preserve Sprint |
| 4 火药湾 | Preserve D2 | Preserve Deliver | Preserve Nightmare boss |
| 5 黑雨守望 | Preserve BeamLesson | Preserve Capacitor | Preserve Commander |
| 6 海龟保育湾 | **G45** 保卫救护中继 | Preserve **Intercept** | Preserve **RescueSignal** |
| 7 灯塔接力 | **R55** 双线保卫 · 守住灯塔供电 | **E** 护送灯塔补给船 | **G38** 守住最后的光, Heat, 300 HP |
| 8 炮列沉默 | Preserve TowerChoice | Preserve RemainingTower | Preserve InstallationCore |
| 9 补给渡航 | **E** 接应补给船 · 沿岸护航 | **D3** 拆掉卸货区火力点 | **G45** 守住卸货终点, 375 HP |
| 10 海盗梦魇 | **D2** 拆封锁炮阵 · 打开入口 | **R60** 双线保卫 · 稳住进攻阵地 | Preserve Nightmare boss |
| 11 涨潮时钟 | **I** 机动截击 · 截停敌方运输车 | **R60** 双线保卫 · 护住潮位中继 | **Survive55** 炮雨求生 · 稳住岸线, Rain |
| 12 海底密舱 | **D3** 破开密舱外层炮阵 | **R60** 双线保卫 · 掩护情报发送 | Preserve chamber boss |
| 13 旧港来信 | **E** 接应船登陆 · 打开进城路 | **I** 机动截击 · 拦下城门补给 | **G48** 保卫旧港登陆中继 |
| 14 城门失联 | **D3** 拆除街口警报炮位 | Preserve **Courier** | **B** 炮组破袭 · 打断充能，击破核心 |
| 15 风墙围城 | **Survive65** 读炮击预警 · 找安全口袋, Rain + Heat | **B** 炮组破袭 · 拆掉龙巢供能炮 | Preserve Calamity boss, Rain |
| 16 伤员转运 | **E** 护送伤员船 · 接应救援 | **G50** 保卫旅馆救护中继 | **I** 机动截击 · 截住追击运输队 |
| 17 集市反守 | **B** 炮组破袭 · 夺回集市火力线 | **G55** 保卫居民街口, 450 HP | **R65** 双线保卫 · 稳住撤离防线 |
| 18 内门压力 | **D4** 连爆压力锁 · 打开外门, Rain + Chain | **B** 炮组破袭 · 阻断内庭供能 | Preserve Nightmare boss, Chain |
| 19 失散商队 | **E** 护送商队救援船 | **I** 机动截击 · 截住商队掠夺者 | **R65** 双线保卫 · 守住幸存者信号 |
| 20 龙巢暗流 | **R65** 双线保卫 · 建立龙巢阵地 | **B** 炮组破袭 · 切断龙巢支援 | Preserve Soul-devouring boss, Heat |
| 21 遗迹锁链 | **I** 机动截击 · 拦截遗迹运输车 | **B** 炮组破袭 · 关闭遗迹炮网 | **E** 护送遗迹接应船 |
| 22 窄街突围 | **B** 炮组破袭 · 打开回港火力口 | **E** 护送回港救援船 | **R70** 双线保卫 · 稳住回港通道 |
| 23 军械库警报 | **D4** 连爆炮位 · 解除军械库封锁, Rain + Chain | **R70** 双线保卫 · 掩护供能图发送 | Preserve armory Calamity boss, Rain |
| 24 最后一船 | **E** 清靠岸航路 · 护送居民船 | **G55** 保卫最后登船中继, 500 HP | Preserve rescue boss / protected vessel |
| 25 岛屿之心 | Preserve FinalChoice | Preserve DragonAnchors | Preserve DragonEscape |

Plain guard waves: **2/2, 6/1, 7/3, 9/3, 13/3, 16/2, 17/2, 24/2** (8). Friendly escort waves: **7/2, 9/1, 13/1, 16/1, 19/1, 21/3, 22/2, 24/1** (8).

There are **9 dual relay, 5 convoy and 7 battery waves**. The new objective types first appear at chapters **7 / 11 / 14**. No Recover, Deliver, Sprint or legacy Task entry remains after chapter 5. Chapter 6 retains two real combat operations rather than its removed medicine pickup/transport wave. Courier's small automatic intelligence recovery remains part of the actual chase operation.

## Current new scenario rules

The new `BeachCombatObjectiveKind` is a separate field on `BeachStageDefinition` and survives its Region-fill copy. The three runtime scenarios are owned by `BeachChapterMission` through `BeachCombatScenario`, with Health damage determining progress. None completes through proximity or ring occupation.

| Scenario | Current source behavior | Failure / success |
|---|---|---|
| DualRelayDefense | Two 320 HP relays, 55–70 second chapter durations, 4 second damage grace. Ordinary enemy arrivals alternately attack the two actual targets, with every third retaining player pressure. Two nearby repairs restore 70 HP with a 10 second cooldown. | Both survive the action timer; either relay destroyed fails. |
| ConvoyIntercept | One 400 HP moving vehicle with two 40 HP side engines. Each destroyed engine deals 70 vehicle damage and slows travel by 25%; minimum speed multiplier 45%. Longest complete candidate NavMesh route of 16–125 m, about 50 seconds unimpeded movement after 4 second grace. Overall timeout 68 seconds. | Destroy vehicle to win. Reaching the endpoint or time limit fails. |
| BatterySiege | Two 200 HP guns. Each has a 30 HP orange weakpoint active in its 5 second windup. Interrupting deals 35 core damage and opens the core for a 6 second cooling window. 1 second reload, first arrival offsets 4 / 10 seconds. A friendly 120 HP relay receives 30 damage per unbroken shot. Overall timeout 100 seconds. | Destroy both cores. Friendly relay destroyed or timeout fails. |

Read [the independent review](CombatVariety-20261031-review-critical.md) for source findings sent to the parent implementer, including arrival arming and obsolete story handoffs. The timing and HP values above describe the review snapshot and should be reconciled with any subsequent fixes before final handoff.

## Specialist progression and encounter budget

New enemy unlocks are independent from scenario unlocks:

- Chapter 11: **ConduitWarden / 导能守卫**. Links up to two visible nearby squad allies with a bounded damage reduction lease. Its external 38 HP conduit can be shot to break support and interrupt it. Body remains damageable.
- Chapter 15: **SiegeBomber / 攻城轰击手**. Locks a visible protected facility or current combat target, shows a 1.65 second ground warning, then applies 24 area damage within 3.2 m. Moves into a legal range and recovers between attacks.
- Chapter 19: **BurrowHunter / 潜地猎手**. Shows origin/destination warnings, winds up for 1.3 seconds, travels underground for 0.55 seconds, revalidates the endpoint and warps there, then applies a 20 damage burst within 2.7 m. No damage is swept through its path.

Each specialist costs 3 threat points, with at most one of each in a roster. Chapters 11+ cap the starting roster at 6 units / 12 threat points. New specialists replace budgeted familiar units rather than add a second unbudgeted wave. Chapter 24 and the final palette combine all three. They reuse authored base rigs with distinct runtime silhouettes and their own controller behavior; the director remains owner of spawn budgets and rewards. Pause / disable / death cancel special actions and warnings, Warden links clear, Burrow restores visibility and collision.

## Escort scene bindings

| Scene | Bound route asset | Exact keys in source asset | Geometry |
|---|---|---|---|
| SampleScene, chapters 1–12 | `Assets/Gameplay/AsianCoast/TownEscortRoutes.asset`, GUID `882d10d01a3f61340b3c6a3f3516691b` | 9/1, 13/1, 16/1, 24/1 | 104 m; water x95 y-12.97, shore x77, z-40…64; checkpoints 3/6/8 |
| KingdomBattle, chapters 13–25 | `Assets/Gameplay/KingdomTown/KingdomEscortRoutes.asset`, GUID `c123d42a4188b1149acf599eb3058df0` | 13/1, 16/1, 24/1 | 80 m; water x69 y12.08, shore x79, z5…-75; checkpoints 3/6/8 |

`BeginEscort` first requests the exact chapter/wave, then falls back to **9/1 coast or 13/1 town inside the same assigned asset**. Chapters 7/19/21/22 choose `ship-pirate-medium` rather than mistakenly instantiating the chapter's crate, cannon or barrel objective prop as the vessel. New Rescue entries use region 1.

The similarly named `Assets/Gameplay/BeachEscortRoutes.asset` is historical and not bound by either current scene. Do not use its old coordinates as a scene fallback.

New chapters inherit generic 300 HP, 3 repairs, 2.4 m/s sailing and 4 second dock activity. Original special behavior remains: chapter 9 dock healing / cargo, chapter 13 tide pauses, chapter 16 360 HP / faster movement / longer docks, chapter 24 420 HP / engine slowdown at low hull. Late new escorts need actual hull-survival validation.

## Mission, ratings and presentation integration

- Begin and Tick dispatch the new scenario before generic Defend behavior. Cleanup disposes it before deleting the mission root. `SetOperationActive` forwards pause state. `ProtectedFacility`, Prompt, Wait, interaction repair and pause help query the actual scenario.
- Hostile combat targets are in the objective blast list, and friendly targets reject untargeted player hits. Scenario Health damage gates stop damage during the 4 second grace, pause, player death, completion and disposal. Batteries additionally gate core/weakpoint damage by their real cycle phase.
- Scenario kill targets add at most 3 ordinary kills per wave, so success does not require farming the full canceled arrival queue. Convoy and battery objective Health targets are not ordinary rewarded enemy kills.
- Scenario rating time budgets are relay duration +45 seconds, convoy 105 seconds, battery 135 seconds. Escort remains minimum 150 seconds; ordinary waves minimum 90; boss chapters retain the +180 second allowance. Secure's old `Seconds * Count` formula no longer misprices dual relay defense.
- World simulation intentionally restarts on checkpoint resume; player resources, ability usage and rating statistics are serialized. New scenario clocks and targets are not serialized as legacy task masks. Any resource-version-zero legacy restore should be exercised separately.
- Stage titles, immediate scenario prompts and most chapter 6–24 story communications derive from actual current mechanics. `BeachStoryValidation` limits communications to 36 characters including speaker and handoff text to 62. The independent review corrected the separate chapter 6–24 memory strings and changed chapter-result handoffs that still promised removed actions; the new memories are 13–18 characters. Act 4 now describes transport interception, artillery attacks and protecting the return route.

## Validation evidence and outstanding checks

This audit performed source inspection only. The parent agent reported clean Editor compilation and new scenario / specialist Health-ray validation passing. The parent owns those results and actual-scene navigation / playability checks; they are not independently reproduced here.

Required completion evidence should cover:

1. 25×3 catalog, 8 plain guards / 8 escorts, 9/5/7 new scenario counts, exact first-introduction chapters, preserved bosses and operation contexts.
2. First dual relay 7/1, new coast escort 7/2, first convoy / Warden 11/1, first battery 14/3, first Bomber 15/1, first Hunter 19/1 or subsequent land fight.
3. New town escort keys 19/1, 21/3 and 22/2, with same-scene route fallback, ship hull and dry shore markers.
4. Each actual scene's convoy route body clearance, battery/weakpoint gun sightlines, dual relay spacing, legal player entry and reachable ammo.
5. Success, failure, pause, retry, cleanup and completion-frame safety. Proximity alone must never advance the new objectives.
6. Default weapon / low-upgrade ammo sufficiency without rewarded supply, and realistic travel time before timed scenario pressure begins.
7. Story / layout / reward / encounter rhythm / threat regression, chapter 23 boss and 24 rescue context, and chapter 25 continuous final boss.

Primary sources inspected: StageCatalog, ChapterCatalog, SceneFlow, ChapterMission and new CombatMission partial, CombatScenario / BatteryCycle / CombatTarget, EnemyDirector / ThreatPlan / specialist partials, current scene YAML and route assets, ChapterRating, MissionPresentation / Guidance / Wait, CampaignCatalog, StoryCatalog and existing validation scripts.
