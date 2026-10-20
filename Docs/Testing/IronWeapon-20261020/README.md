# 铁卫持枪、原装武器与商店修复（2026-10-20）

## 原因

- 铁卫 `Polyart_Player.prefab` 与其他人类角色配置不同：没有 `PlayerWeaponPose`，`PlayerCombat.weaponVisual` 为空，仍绑定旧左右手臂旋转槽。原装蒙皮步枪被之前的通用换枪工具隐藏，替换枪挂到 `CoastalWeaponSocket` 后没有人类角色的握点补偿。替换枪的右手接触点在挂点后约 14cm，左右手也没有公共 IK 校正，造成脱手。
- 旧持枪检查仅遍历 `BeachUserCharactersSetup.Sources`，未包括铁卫，所以以前的“所有角色”验证漏掉了这个例外。现在明确包含铁卫，并检查右手接触点与左手握点。
- 商店的冲锋枪、霰弹枪与精确步枪实际绑定了突击步枪/演示枪变体，虽然能射击，外形与商品类别不匹配。项目已有 Styloo 的 mac10、shotgun、awp 独立模型，可直接复用现有正确资源。
- 铁卫原本已有实际可用的电磁护盾；角色目录仍写旧的 60 伤害/6 秒/30 能量，与运行时 90/8 秒/25 能量不一致。

## 完成内容

1. 铁卫接入现有 `PlayerWeaponPose`，校准右手挂点与左手握点，停用旧手臂旋转路径。保留铁卫自己的角色和动画资源。
2. 从原装 `AssaultRifle` 蒙皮网格按原骨骼权重生成独立静态武器派生资源 `IronGuard.prefab` / `IronGuardMesh.asset`，保留原材质，配置枪口与双手接触点。没有修改原始 SciFiWarrior 模型资源。铁卫的编辑器预览和两个战斗场景默认玩家显示原装步枪；实际局内装备仍按商店选择的武器。
3. 武器列表追加稳定索引 5（原五枪索引不变）“铁卫重装步枪”：9 基础伤害、0.11 秒射击间隔、48 发弹匣、2.7 秒换弹、35m 射程，自动射击。价格为 700 金币或 4 海晶，可正常购买、装备、试用和独立升级。
4. 专属武器特性“震荡压制”：同一敌人连续命中 4 发，第 4 发额外造成本次枪伤的 75%，打断存活普通敌人 0.6 秒；首领只受额外伤害，免疫该打断。未命中、切换目标或武器会重置连续命中。熟练度依次增加 12 发弹匣、换弹时间 -15%、改为连续命中 3 发触发。
5. 铁卫专属主动技能继续使用其电磁护盾，并统一目录说明为 90 吸收/8 秒/25 能量/16 秒冷却；附近友方设施护盾保留。
6. 其余三种类别恢复各自实际独立模型；六枪实际模型、枪口、手持和商店图片一一对应。六武器加四模块共十项，商店调整为可容纳四行，并检查四种尺寸，避免挤到当前配装区域或裁字。
7. 十二个玩家预制体都绑定六枪；清理已被替换且隐藏的旧枪渲染组件，并修正相关 LOD 引用。两个战斗场景审计都只发现玩家身上一把可见武器，没有额外游离的场景武器模型。旧未引用的演示/第三方武器资源保留，未做无关资源删除。
8. 钱包版本 8→9，解码旧 v8 时仍要求原来的五项熟练度，再填充第六项为零。旧货币、武器所有权、所选武器、角色和原熟练度保持；没有给真实存档擅自解锁新枪。

## 验证

- `Before.txt`、`NativeGeometry.txt`：铁卫原始组件/挂点及原装武器几何证据。
- `AllWeaponPoses.txt`：5220 项检查通过；12 个角色资源 × 6 枪 × 待机/行走/奔跑/蹲伏/跳跃/下落 × 四种持枪射击状态 × 三个俯仰角，以及换弹释放/恢复和库存检查。每帧采样真实 Animator/IK，要求左手握点误差 ≤3cm、右手接触误差 ≤4cm、枪向误差 ≤15°；铁卫实际记录中双手误差约零。
- `Validation.txt`：130 项新武器、主动技能、旧存档、购买、试用和四尺寸 UI 检查通过，另运行既有 15 项真实物理弹道检查。覆盖第四发/熟练度第三发触发、未命中和换枪重置、首领免控、墙体遮挡、实际护盾吸收、旧五槽熟练度保留、新六槽保存及实际商店按钮购买。
- `References.txt`：三个实际场景的 14867 个组件、29997 个序列化引用检查，无丢失脚本、失效引用或跨场景引用；所有当前角色的六枪列表、持枪组件和冗余旧枪清理检查通过。
- 复跑上一轮准星检查：六枪下 600 项通过，既有 Hitscan 27 项通过；当前场景直接启动与明确章节请求 40 项通过。结果更新在相应 `AimStartup-20261020` 目录。
- 实际预制体渲染：`Iron-Idle_Shoot_Ar.png`、`Iron-Shoot_Autoshot_AR.png`；实际商店渲染：`Shop-Iron-1600x900.png`。均已查看图像。
- Unity 2022.3.62f3c1 编译完成，无错误；两条既有 CS0414（`aimDamageBonus`、`nativeLoadTimeout`）。全程 Edit Mode，没有进入 PlayMode、构建、提交或推送；未新增 Assets 下的 Editor 脚本。所有 Inspector 引用已自动配置。
- 尚未进行 PlayMode 实玩、真机手感及平衡验收。

## 重跑

在主菜单场景、Edit Mode 下执行，验证使用临时场景/内存存档并恢复状态：

```powershell
unity command run_script --project-path 'E:\PrivateFile\UnityProject\Beach Tank' --file 'Docs/Testing/IronWeapon-20261020/ValidateIronWeapon.cs' --entry ValidateIronWeapon.Run --timeout_ms 60000 --timeout 65 --format json
unity command run_script --project-path 'E:\PrivateFile\UnityProject\Beach Tank' --file 'Docs/Testing/IronWeapon-20261020/ValidateIronWeapon.cs' --entry ValidateIronWeapon.Poses --timeout_ms 60000 --timeout 65 --format json
```

修改前的相关预制体、三个场景、目录、代码和武器图片备份位于 `.utmp/iron-weapon-before-20261020/`。用户原有未提交的角色、动画、小镇等修改保留。
