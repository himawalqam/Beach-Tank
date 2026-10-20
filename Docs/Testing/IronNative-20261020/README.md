# 铁卫原生动画、专武及静止射击修正

本记录覆盖 `IronWeapon-20261020` 的通用 IK / 六枪共用方案。用户要求铁卫使用自身动画和枪械，专武只供铁卫使用，解锁角色即赠送；随后指定静止射击的上半身使用走路射击片段。

## 静止向左偏转的根因与补充修正

用户提供的实玩截图证明此前只替换上层片段不足以修复。实测 `Idle_Guard_AR` 与 `WalkFront_Shoot_AR` 的根朝向约差 48°；上层 AvatarMask 的 Root=false，仍继承静止髋部参考系，导致头、手和原装枪整体向左偏。原 370 项测试验证了片段/遮罩及状态切换，却没有将最终上半身世界朝向与正确的走路姿势比较。

现从铁卫自身 Avatar 实际求值的走路髋部旋转采样 121 个相位，四条归一化曲线自动绑定至铁卫 prefab 和两个战斗场景。在 PlayerCombat 原生 LateUpdate 俯仰之前，仅将 Spine 及两个原生枪械辅助骨骼从当前髋部参考系转到对应走路参考系。髋部和双腿的位置、旋转不变；补偿随射击层权重和退出过渡淡出，其他原生状态不应用。没有改整个角色朝向或弹道，没有新增控制器/动画片段/Assets 下 Editor 脚本。

`UpperHeadingValidation.txt` 的 590 项检查覆盖三种角色朝向、整段与非采样点相位、头/胸/双臂/双手/枪口对比、髋及双腿保护、实际 Combat 俯仰路径、移动/换弹/空层不变，以及连续 240 帧无漂移。原约 48° 的枪口姿势差已降至比较阈值 0.15° 内。`Heading-Before.png`、`Heading-After.png`、`Heading-WalkingReference.png` 已查看，使用相同背面相机；预览显式刷新同帧蒙皮缓存。`Idle-Walking-Upper.png` 也已更新。原生回归 3646 项及状态切换 370 项再次通过；实际场景初始化检查更新为 26 项，含朝向曲线绑定。最终编译无错误，未进入 PlayMode，未进行实玩验收。

配置脚本 `.utmp/iron-heading-setup.cs`，本次备份 `.utmp/iron-heading-before/`。

## 当前实现

- 铁卫 prefab 和两个战斗场景绑定独立 `Assets/Gameplay/IronGuard/IronGuard.controller`，源自原装 SciFiWarrior 控制器，保留原 Avatar、移动、跳跃、死亡及换弹。独立 UpperBody mask 保留原生辅助骨骼曲线。
- 恢复原装 AssaultRifle 蒙皮及 ArmPosition / magazine / Trigger 骨骼。移除铁卫通用 PlayerWeaponPose、BeachWeaponVisuals 和静态换枪挂点。枪口跟随原生武器骨骼，抬枪俯仰同时旋转胸部与枪械辅助骨骼。
- 新上层状态 `IdleFire_WalkUpper_AR` 使用原装 `WalkFront_Shoot_AR`。只有铁卫静止开火进入该状态，底层仍为 `Idle_Guard_AR`，双腿保持待机。走动时恢复原装各射击状态；停下回到新上层；连续更新不会反复重置动画。换弹、死亡和其他角色保持各自逻辑。
- 铁卫专武固定索引 5；普通角色只能用前五枪，铁卫自动使用专武。商店购买、装备、试用、开发测试入口和战斗配置均限制角色。普通角色的上次武器选择独立保留。
- 解锁铁卫免费赠送武器；已有角色所有权的旧存档自动补送，钱包升级至 v10，不修改原货币、普通武器选择及已有熟练度。
- 专武基础伤害 16、60 发、45 米、0.1 秒射击间隔；每 3 次命中追加 100% 伤害并打断普通敌人 0.6 秒，首领免控。满熟练度 72 发、换弹减 15%、每 2 次命中触发。

## 验证

- `IdleUpperValidation.txt`：370 项静止射击采样、双腿保护、三种开火模式、走停切换、换弹及死亡检查。
- `Validation.txt`：3646 项原装姿势比较、枪械蒙皮/弹匣、俯仰同步、真实伤害、赠送迁移、角色限制及四尺寸商店检查。
- `SceneIntegration.txt`：26 项两个实际战斗场景初始化、原生角色与专武和朝向数据绑定、当前场景启动及真实存档保护检查。
- `SharedPoseRegression.txt`：3993 项普通角色五枪持枪/射击/瞄准回归。
- `References.txt`：三个场景及可用角色 prefab，16218 组件 / 30662 序列化引用，无缺失脚本或破损引用。
- Unity 已完成编译，最终 Console 无错误，保留两条既有 CS0414 警告。未进入 PlayMode，未构建、提交或推送；实玩手感未验证。

最终静止射击预览 `Idle-Walking-Upper.png`、专武商店预览 `Shop-Native.png` 已查看。测试脚本在本目录及 `.utmp/`，没有新增 Assets 下 Editor 脚本。备份为 `.utmp/iron-native-before-20261020/` 与 `.utmp/iron-idle-upper-before/`。
