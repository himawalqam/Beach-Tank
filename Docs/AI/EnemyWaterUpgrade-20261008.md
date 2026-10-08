# 敌人模型升级与子弹水面反馈

2026-10-08 · Unity 2022.3.62f3c1 · 本地项目 Beach Tank

本次已替换两种普通敌人的模型，接好人形动画、持枪模型和枪口；玩家射击及敌方弹丸穿过水面时，会产生水滴、泡沫和扩散波纹。

## 模型替换

| 敌人预制体 | 原外观 | 新外观 | 原三角面 | 新角色网格 / 包含持枪 |
|---|---|---|---:|---:|
| Shooter | 蘑菇射手 | 鱼人射手 Bek-Minch | 868 | 35,328 / 37,258 |
| Shield | 盾甲仙人掌 | 装甲守卫 Shock Bot | 1,500 | 7,776 / 11,169 |

网格数字由 Unity 中实际导入的 Mesh 统计。Shock Bot 页面中的数量为作者对原包的概述；游戏预制体使用主体和一把手持枪，去掉了遮挡角色的重复背挂枪。

新模型都由 Teh_Bucket 在 OpenGameArt 发布，页面标注 CC0：[Bek-Minch](https://opengameart.org/content/bek-minch)、[Shock Bot](https://opengameart.org/content/shock-bot)。完整来源、纹理作者及下载包 SHA256 写在 `Assets/ThirdParty/CoastalEnemyDetail/License.txt`。仅提取 FBX 和 PNG，未导入下载包中的脚本或 Unitypackage。

材质采用项目现有 URP：鱼人使用颜色、法线和高光贴图；机器人使用颜色、法线、金属和发光贴图。实际使用贴图的最大导入尺寸为 2048，启用压缩。鱼人的步枪复用项目已有的 Quaternius CC0 枪械。

两者已映射成有效的 Humanoid Avatar，复用项目的待机、行走、射击和死亡动画；另生成 0.3 秒躯干受击动作。保留 EnemyAI 使用的 `Idle / Move / Attack / Hit / Die` 状态名，关闭 Root Motion，枪口跟随手持武器。后续根据游玩反馈修正为四向混合步行和贴地导航，详见 [敌人移动修复记录](EnemyLocomotionFix-20261008.md)。

两份预制体的 GUID 保留，SampleScene 的 EnemyDirector 继续引用原 Shooter / Shield 地址。血量仍为 55 / 100，碰撞胶囊、导航参数、敌人类型、出生章节、射击伤害与盾兵正面减伤机制保持原值。角色中文名称随外观改为“鱼人射手”和“装甲守卫”。其他四类普通敌人与 Boss 未更换。

## 水面命中反馈

`WaterRefugeZone.TryRaycastSurface` 直接查询已有 `WaterSurfaceProbe` 网格。实际关卡中的探测器位于 Ignore Raycast 层，不参与常规枪线；专门的网格查询能得到准确的水面交点和法线。反向探测兼容从水下射出时碰到单面网格背面的情况，无需修改全局物理设置。

玩家枪线先完成原有命中、伤害和穿透判定，再用最近遮挡点或射程限制水面查询。因此：

- 子弹穿过水面时，可见弹道结束于水面，水花随弹道抵达播放。
- 水下目标仍受到原来的伤害和穿透效果。
- 墙、地面或敌人先挡住枪线时，不会在它们后面的水面产生水花。
- 平行水面的枪线、超过射程的水面、网格范围外和停用的水域不会产生水花。
- 水面反馈使用独立 WaterImpact，不出现硬地面的黄色撞击闪光；普通地面反馈保留。

敌方弹丸在每帧扫掠中查询实际跨越的水面，只在首次穿过时产生一组水花，继续按原规则碰撞与伤害。EnemyAI 显式传入水域，所以攻击护送目标时也能获得反馈。

`Assets/Resources/BeachCombat/WaterImpact.prefab` 包含 16 个水滴、5 个泡沫粒子和 1 个水平扩散环。最长约 0.85 秒，每组最多 22 个粒子，不使用粒子碰撞或动态灯光。新增水花池容量为 12，总特效池上限从 43 调整至 55；连续射击达到容量后复用最早的水花。波纹材质双面显示，避免从水面上方观察时被剔除。

## 验证记录

已在连接的 Unity Editor 中完成编译、真实物理查询、实际 Animator 采样和相机渲染。验证使用临时 Edit Mode 场景，不进入正式游戏流程，不写入玩家存档，也不保存游戏场景。

- `BeachEnemyWaterValidation.Run()`：152 项检查，包括 100 次连续水花播放的复用压力检查；涵盖遮挡、射程、网格边界、从水下射出、水下伤害、敌方和护送目标弹道、实际骨骼运动、受击、死亡、材质、枪口引用及特效方向。
- `BeachWeaponGameplayValidation.Run()`：原有 15 项武器物理回归检查通过，涵盖普通射击、敌人穿透、墙体阻挡和散弹方向。
- 原有 `HitscanValidation.Run()` 的 27 项物理检查、`BeachThreatValidation.Run()` 的 51 项敌人编排与预制体检查通过；四组共 245 次检查，原始结果保存在 `Logs/EnemyWaterUpgrade-20261008/validation.txt`。
- 实际 SampleScene 的水面探测器有效，六类战术敌人引用完整，Shooter / Shield 均引用更新后的原预制体。
- 相机渲染检查了两种敌人的待机、倒地，以及水花在 0.08 / 0.22 / 0.55 秒的效果。检查中修复了重复背挂枪遮挡和水平波纹背面剔除的问题。
- 完成后 Editor 保持 BeachMainMenu，只有一个普通场景加载，场景无未保存修改。

可重复运行菜单 `Tools > Beach Game > Validate Detailed Enemies And Water Impact`。生成资源的工具为 `Install Detailed Enemies And Water Impact`；原 TacticalEnemySetup 也接入了这两种模型，重新生成敌人时会保留升级外观。

本次没有生成 APK，也未测量真机帧率。新角色比旧低模增加了网格和贴图开销，手机表现仍需真机确认；上述验证不能替代完整实机游玩。

## 实际渲染预览

![鱼人射手与装甲守卫](<E:/PrivateFile/UnityProject/Beach Tank/Logs/EnemyWaterUpgrade-20261008/enemies.png>)

![子弹水面命中，0.22 秒](<E:/PrivateFile/UnityProject/Beach Tank/Logs/EnemyWaterUpgrade-20261008/water-220.png>)

![死亡动画](<E:/PrivateFile/UnityProject/Beach Tank/Logs/EnemyWaterUpgrade-20261008/enemies-Die.png>)
