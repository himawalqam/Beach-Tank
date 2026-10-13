# 冲锋蟹命中与玩家 GetHit

Unity 2022.3.62f3c1，Android，用户要求仅使用 Unity CLI；全程 Edit Mode，未打包或提交/推送。保留上一轮章节次数、低血量广告恢复、AI 以及用户字体改动。

## 资源与动作

通过 Unity Search 和 AssetDatabase 检查文件及 FBX 内嵌片段。项目已有 UnityChan `DAMAGED00`，路径为 `Assets/ThirdParty/AnimeHarbor/UnityChan/Animations/unitychan_DAMAGED00.fbx`：Humanoid、非循环、1.1333 秒、无动画事件。另一个 `DAMAGED01` 长 3.5667 秒，本轮使用较短的前者。没有下载资源，也没有修改第三方 FBX 或导入设置；原项目来源、署名及 StreamingAssets/Licenses 继续保留。

通过 CLI 的 Editor API 给原共享 `PlayerGameplay.controller` 新增一个 Base Layer `GetHit` 状态，速度 1.8，片段实际约 0.63 秒；受击控制时间为 0.65 秒。九个可玩角色（含 stylized/tactical 的现有 Override Controller）继承这一状态。保留两层控制器、原 Avatar Mask、Base/UpperBody IK Pass 和已有射击状态。

## 命中表现

- 冲锋蟹原有 16 点伤害及每次冲刺只命中一次的规则不变。扫过玩家的命中点统一触发接触特效、GetHit 和击退；中途与结束时的扫掠共用处理。
- 水平初始推力 9 米/秒，在 0.22 秒内线性衰减；无障碍理论距离 0.99 米。推力通过现有 CharacterController.Move 与重力一起处理，不直接修改根位置。积分限制在实际剩余时间内，低帧率不会增加总距离。
- 复用现有 `BeachAnime/Impact` 接触特效及其有限池；原生命伤害事件继续播放 PlayerHurt。镜头增加 0.18 秒的小幅瞬时位移/摆动，不累积改变观察角度。
- GetHit 期间取消射击/换弹动作并临时阻止移动、跳跃、冲刺和技能启动，避免扣除失败的技能次数；上半身持枪层及手部 IK 让出动作控制权。结束后恢复原有移动和持枪表现。
- 无敌或阶段保护拒绝伤害时不触发击退；护盾吸收伤害仍有实体接触反应。致死时死亡动画优先，重开、复活和禁用清理受击/推力状态，死亡/禁用取消镜头反馈。原 Leaper 伤害规则保留。

## 验证

CLI `recompile_status` 显示完成、无编译错误；最终控制台记录单独保存。`BeachChargeImpactValidation.Run()` 在临时预览场景检查实际冲刺 Tick、九角色真实 Animator、动画/IK 优先级、护盾、无敌、单次命中、死亡、低帧率积分与清理，共 186 项。真实角色骨骼姿势变化及 GetHit 状态通过，动画未移动游戏根对象；Futaba 接触效果预览已检查。

| 回归 | 通过数 |
| --- | ---: |
| 原全身射击、待机持枪、侧移与状态转换 | 13,256 |
| 原 Animator / IK | 2,967 |
| 11 个 Humanoid、三模式即时发弹 | 366 |
| AI 规则与真实 NavMesh 查询 | 32 |
| 原敌人/首领/存档 | 20 |
| 技能次数与资源存档规则 | 111 |
| 实际章节继续、复活与失败重开 | 36 |
| 低血量广告确认控制器/四尺寸 UI | 101 |

报告和预览在 `Docs/Testing/CrabImpact-20261013/`。原生 CharacterController 碰撞运动、NavMeshAgent 运动、真机手感与性能没有模拟，也没有进入 PlayMode；这部分需实机观察。

CLI beta.6 将 `--timeout` 作为全局秒数参数消费。给 `eval` / `eval_file` 的毫秒预算需放在 `--` 后，例如 `unity --format json command --project-path "..." --timeout 60 eval_file --file "..." -- --timeout 60000`。本轮动画回归用此方式完成，已移除本任务的临时 delayCall，不留下待执行验证回调。
