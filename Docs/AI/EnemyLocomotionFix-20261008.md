# 新敌人方向动画与悬浮修复

2026-10-08 · Unity 2022.3.62f3c1

鱼人射手和装甲守卫现在根据身体朝向与实际移动方向播放前进、后退、左移或右移动画；取消了旧模型留下的随机飞行高度和上下浮动。

## 原因与修改

- 原 `Move` 状态只引用 `WalkFront`。AI 面向玩家并横移时，身体朝向和移动方向不同，但动画始终前进。现使用 `MoveX / MoveZ` 和四向混合树，输入来自导航代理实际速度转换到角色局部坐标后的结果；斜向混合相邻动作。
- 原移动动画只在 AI 决策时更新，存在方向响应延迟。现逐帧更新，换方向时保持同一个 `Move` 状态和动作相位；停止时清零参数并过渡到待机。射击准备和受击期间保留对应动作。
- 鱼人仍继承蘑菇的 0.9–1.7 米飞行高度；机器人虽标记贴地，仍有随机抬高和通用悬浮抖动。两份预制体现在明确使用贴地模式，导航高度偏移与悬浮幅度为零；运行逻辑也跳过飞行、水面抬升与抖动，重新启用时不会恢复悬浮。
- 待机和移动状态启用 Humanoid Foot IK。原有飞行敌人的飞行配置保留，未增加地形射线足部 IK 系统。

保留现有血量、伤害、移动速度、敌人类型和预制体 GUID。鱼人原配置速度为零，本次未改变其战术定位；专项验证中临时赋予速度以检查四个方向。资源生成工具也同步采用新配置，重新生成这两种敌人后仍会保留修复。

四向混合采用 Unity 的 [Simple Directional 2D Blend Tree](https://docs.unity3d.com/2022.3/Documentation/Manual/BlendTree-2DBlending.html)，使用项目已有的四个 Humanoid 步行片段，无需重新下载模型。

## 验证

`BeachEnemyLocomotionValidation` 在独立空场景中进入 Play Mode，临时构建真实 NavMesh，使用两份正式预制体检查：四向片段权重、角色旋转后的局部方向、斜向混合、换方向相位连续、停止、决策间隔内更新、射击准备、受击、出生与重新启用后的高度，以及实际蒙皮网格脚底位置。脚底相对导航表面的误差要求小于 5 厘米。未加载正式游戏流程，结束后恢复原场景与运行设置。

- 54 项移动与贴地专项检查通过。
- 152 项模型与水花、15 项武器弹道、51 项敌人编排、27 项 Hitscan 回归检查通过。
- 合计 299 项检查。原始结果保存在 `Logs/EnemyLocomotionFix-20261008/runtime-validation.txt` 和 `regression.txt`。
- Unity 编译成功；检查结束后恢复 `BeachMainMenu`，场景无未保存修改。

可通过 `Tools > Beach Game > Validate Enemy Locomotion` 复跑专项检查。修复配置入口为 `Repair Detailed Enemy Locomotion`。本次未生成 APK，专项检查不代表完整关卡实机游玩验收。

![左移步行动作与地面位置](<E:/PrivateFile/UnityProject/Beach Tank/Logs/EnemyLocomotionFix-20261008/left-15.png>)
