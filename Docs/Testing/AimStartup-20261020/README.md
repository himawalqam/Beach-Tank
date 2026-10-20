# 准星与编辑器启动修复（2026-10-20）

## 原因和修复

`PlayerCombat.GetAimTarget` 原先从相机近裁剪面直接查询中心射线。相机侧的前景碰撞体会抢走远处目标，枪口到这个点的方向可能向后或近乎横向。旧有点积判断只禁止向后开火，不能阻止略在枪口前方的侧面物体造成横向误射。

现在仍采用相机中心确定意图、枪口弹道确定真实命中的两步方式；目标检测起点先投影到枪口所在的视线深度，再前移 `max(1m, 相机中心射线与枪口的横向距离)`，使汇聚方向与镜头夹角不超过 45°，避免近景把武器拉向侧面。原有枪口弹道、身体到枪口的防穿墙检查、层遮罩、自身排除、Trigger 排除和枪械散布保持。

对照依据：[Unity Cinemachine Third Person Aim 源码](https://github.com/Unity-Technologies/com.unity.cinemachine/blob/main/com.unity.cinemachine/Runtime/Behaviours/CinemachineThirdPersonAim.cs) 的 `ComputeLookAtPoint` 排除角色后方目标，`ComputeAimTarget` 再检查角色到瞄准点之间的碰撞。本项目保留已有 CameraFollow/命中系统，仅补充缺少的近距离视差保护，不安装 Cinemachine 或其他依赖。

启动存在两层重定向：`BeachEditorStartup` 固定 `playModeStartScene`，`BeachRunController.Start` 在没有菜单请求时又回主菜单。前者改为清空覆盖，后者仅在 `UNITY_EDITOR` 下直接开始当前地图的起始章节：海岸第 1 章、小镇第 13 章。菜单明确传入的章节仍优先，发布版原有菜单流程保持。

## 验证结果

- Unity 2022.3.62f3c1，始终 Edit Mode，未进入 PlayMode、构建或提交。
- `Before.txt`：修复前确实选中相机侧碰撞体，目标在枪口后约 4.01m；PlayMode 覆盖为 BeachMainMenu。
- `Aim.txt`：555 项新检查通过，覆盖 2.4/6/8m 镜头、3 个朝向、5 个俯仰角、225 次五枪实际伤害，以及近距离横向误射、真实墙体阻挡、枪口穿墙、自身/Trigger/层遮罩和未绑定枪口回退。固定随机种子，较大的测试靶体容纳武器固有散布。另有既有 `HitscanValidation` 27 项通过。
- `Startup.txt`：40 项实际场景初始化检查通过。临时加载两个战斗场景，调用实际 Awake/Start；无菜单请求分别开始 1/13 章，有请求分别开始 2/14 章，无场景切换请求；玩家武器/准星引用有效、无丢失脚本，原场景及真实 PlayerPrefs 保留。
- `WeaponPose.txt`：既有 `BeachWeaponAimValidation.Validate(true)` 的 3993 项五枪/动作/俯仰/握持检查通过，另含原库存兼容性检查。
- 脚本编译完成，无编译错误。两条既有 CS0414：`PlayerCombat.aimDamageBonus`、`BeachRewardedAds.nativeLoadTimeout`。
- 持枪验证耗时超过旧 CLI 的 5s 主线程回执窗口，CLI 产生一次超时日志；Editor 继续执行并完整写出成功报告，已核实报告首尾。该日志不是编译错误，未清除 Console。
- 未修改或保存场景、Prefab、动画或用户存档；未新增 Assets 下的 Editor 脚本。测试脚本位于文档目录，使用 CLI 内存执行。

## 重跑与实玩复核

在主菜单场景、Edit Mode 下运行，两个战斗场景须未打开，检查脚本会保护已有场景并恢复状态：

```powershell
unity command eval_file --project-path 'E:\PrivateFile\UnityProject\Beach Tank' --file 'Docs/Testing/AimStartup-20261020/ValidateAim.cs' --format json
unity command eval_file --project-path 'E:\PrivateFile\UnityProject\Beach Tank' --file 'Docs/Testing/AimStartup-20261020/ValidateStartup.cs' --format json
```

尚未进行 PlayMode 手感验收。实玩时可分别打开 SampleScene、KingdomBattle 后运行，确认保留当前地图；站在墙角或近景道具旁，让屏幕准星落在相机侧近景上，确认武器不再横向吸附；再把枪口正对墙体，确认实际开火仍被墙挡住。
