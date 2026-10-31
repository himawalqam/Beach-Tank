# 实际掉血数字

## 接入与行为

- `BeachRunUI.Bind` 使用 `BeachDamageNumbers.Attach(gameplayHud.transform, owner)`。运行时挂在既有 HUD 下，无场景、Prefab 或包变更。
- `Health.DamageApplied(Health, float)` 发布护盾、任务倍率、减伤和血量上限截断后的真实生命差值，在既有受击、血条、死亡回调之前同步触发。旧 `OnTakeDamageEvent` 语义保持不变。
- 仅同场景 `EnemyAI` / `BeachBossController` 的 Health 在 Combat 阶段显示；玩家、护航、普通 Health / 道具不产生数字。商店试用沿用 Combat 阶段。
- 32 个 TMP 标签和一个描边材质在 HUD 接入时创建；每次命中循环复用，饱和时覆盖最早槽位，不创建额外对象。使用现有场景字体、奶白 / 砂金文字与 BeachBreezeSkin 深海描边。
- 数字按固定命中世界位置投影，先向上弹起，再按重力落下，0.4 秒后淡出，0.82 秒回收，附轻微旋转。运动使用缩放时间；离开 Combat 或禁用 HUD 立即回收。
- 相机背后、视口之外、远近裁面外和不透明物理碰撞遮挡目标不显示。触发器、目标自身与玩家身体不作为世界遮挡；无序射线缓冲饱和时保守隐藏。透明无碰撞装饰不阻挡数字。
- 所有 TMP 均不拦截射线，显示层 CanvasGroup 不拦截输入。静态事件于 SubsystemRegistration 重置，显示器在 Disable / Destroy 解绑，临时描边材质销毁时释放。

## TDD / 验证记录

`damage-health-isolated.ps1` 在外部 PowerShell 7 进程编译实际 `Assets/Scripts/Health.cs` 和最小 Unity 数值 / 时间桩，不触发 Unity 导入或程序集重载。

1. RED：修改前运行 `pwsh -NoProfile -File Docs/Testing/RatingFeedback-20261031/damage-health-isolated.ps1`，按预期失败：`FAIL Health publishes actual HP loss for every damage path`，原 Health 尚无事件。
2. GREEN：加入事件后同命令通过 11 项检查：普通、完整/部分护盾、任务倍率叠加减伤、小数、关卡安全/任务门控/无敌/非法输入、治疗与重置不触发、过量致死仅报剩余 7 HP、事件早于会禁用对象的死亡监听、死亡后重复伤害不触发。
3. `damage-health.cs` 为同一组真实 Unity Edit Mode 可执行检查；`damage-presenter.cs` 为 20 项 TMP 池 / 运动 / 普通敌人与独立 Boss 过滤 / 致死后保留 / 投影 / 物理遮挡 / 生命周期检查，由主任务统一编译后运行。结果以主任务保存的输出为准。
4. `damage-capture.cs` 已用既有 `BeachValidationUI.Fixture(false)` 克隆真实战斗 HUD，载入 SampleScene 的既有世界与敌人 Prefab，令真实 `Health.TakeDamage(45)` 经 12 点护盾后扣除 33 HP；画面文字确为 `-33`。在 1600×900 采样 0.1 / 0.4 / 0.7 秒，三个 PNG 分别为 `damage-0.1s-1600x900.png`、`damage-0.4s-1600x900.png`、`damage-0.7s-1600x900.png`，详细位置与 alpha 见 `damage-capture.txt`。已逐张目视检查：文字沿用 HUD 奶白与深海描边，未遮挡操作，末帧下落且 alpha 为 0.286。临时 Fixture 场景与追加打开的源场景均已关闭，未保存场景或调用存档路径。

隔离数值测试不能证明真实 Canvas 渲染、物理查询或 Unity 生命周期；显示专项和编译由主任务协调。未主动进入 Play Mode，未进行完整实战、设备或包体验验证。

## 实现裁决

- 沿用 Health 的现有伤害权威，不在武器或技能命中处分散推算。事件对所有 Health 发布，显示器负责筛选敌人，确保所有伤害路径统一覆盖。
- 选择既有 HUD 的显式 Attach 接入，避免全局查场景或独立 bootstrap；这要求保留 `BeachRunUI.Bind` 中的一行接入。
- 数字常规显示最多两位小数，极小正伤害使用三位有效数，避免显示为零；精确 float 差值仍由事件提供。
- 物理遮挡跟随既有世界 Collider；没有 Collider 的纯视觉面不会隐藏数字。若未来加入专用视觉遮挡层，需要调整此判定。
