# 玩家动画控制权修正（2026-10-04）

基于 `cleanup-branch` 当前工作区。广告 400 等待平台回复，本次没有继续改广告、UI、地图、移动参数、存档或角色资源。

## 实际修改

- `Assets/Scripts/Player/PlayerAnimation.cs`：统一计算 UpperBody 最终权重；增加空中系数默认 0.5；沿用 `layerFadeSpeed=5` 的 MoveTowards 过渡。Play / StopLayer 仍负责启用武器层，空中 Fire / Reload / 返回 Hold 不会把实际权重强制恢复到 1。增加只读 IsWeaponFiring，结合射击指令、当前/下一 Animator 状态和现有 Combat 状态判断完整射击时段。
- `Assets/Scripts/Player/PlayerWeaponPose.cs`：右手采用状态控制权权重，左手继续按原握把权重平滑跟随；LeftHandGrip 的预测位置/旋转使用混合后的实际右腕目标。右腕目标以当前动画混合姿势加现有角色校准差值求出，取消站姿胸前锚点及 2.5cm 运动截断。臂长约束在混合完成后计算，保证释放后坐时左手仍能实际够到握把。仍保留原 Socket、Grip、腕轴校准、瞄准及 Reload 释放逻辑。
- `Assets/Scripts/Player/PlayerController.cs`：仅增加 `IsAirborne` 只读查询，直接读取现有 Grounded / Jumping / Falling 状态；没有改变状态机或任何物理代码。
- `Assets/Scripts/Editor/BeachAnimationOwnershipValidation.cs` 及 `.meta`：新增可从 Tools / Beach / Validate Animation Ownership (Edit Mode) 执行的验收。只在临时 Preview Scene 中实例化角色并调用 Animator.Update；不保存 Scene / Prefab、不进入 PlayMode。显式本地请求文件存在时可在脚本导入后执行一次，报告写到 `.utmp/animation-ownership/validation.txt`。

## 根因与修正边界

1. **射击后坐被压掉**：原双手 IK 权重均为 gripWeight（持枪时达到 1），每次动画求值后会拉回固定腕部姿势。单发发弹协程会先结束，IsShooting 不能单独覆盖射击动画尾段。因此根据完整武器动画时段释放右手，并在退出动画过渡后恢复；左手跟随释放后的枪姿势。
2. **Jump / Fall 上半身僵硬**：武器层和双手 IK 不区分地面/空中，满权重覆盖原生胸肩/手臂动态。武器层降低至 0.5、右手降低至 0.5，左手保留完整跟随握把，落地沿原有路径平滑恢复。实际采样发现，空中左手仅保留 0.9 会在 Fall 中偏离握把约 8cm，因此最终采用 1。
3. **Crouch 位置/方向冲突**：旧 IK 把右腕相对站姿的位移压缩到 2.5cm，再拼接到站姿胸前目标，未保留动作的完整位移。释放右手后，Edit Mode 采样又复现 Crouch + Shoot 的武器朝向偏离前向；该组合的 Retarget 腕部朝向不能完全直接使用。现使用当前右腕 + 既有校准差值，并将武器相对校准方向的过大摆角限制在 35°，保留范围内的原生后坐。按武器几何计算，不增加蹲姿/人物专用分支；采样中的 11 人地面持枪前向点积均为 1，所有 Crouch + Shoot 前向检查通过。

### 低权重求解的补修

真实 Animator 验收发现 Arisa 射击时左腕约 3cm 偏差。原 FBX 包含 HandT / HandQ，直接调用 SetIKPositionWeight / SetIKRotationWeight 设置低权重，会与源动画的手部目标混合，无法保证实际右腕等于当前腕姿势的线性预测。最终改成先在当前人物实际右腕姿势上按 0.1 / 0.5 等控制权权重混合，再让求解器实现已经混合好的目标，避免再次混入源骨架目标。原生后坐保留在目标内；不是把求解目标固定回站姿。左手的目标从同一最终右腕位置/旋转与原 Grip 相对关系推导，保持一致。

## 默认混合规则

| 状态 | UpperBody | 右手 IK | 左手 IK |
| --- | ---: | ---: | ---: |
| 地面持枪（Idle / Walk / Run / Crouch） | 1 | 1 | 1 |
| 地面射击（三种模式） | 1 | 0.1 | 1 |
| Jump / Fall 持枪 | 0.5 | 0.5 | 1 |
| 空中射击 | 0.5 | 0.1 | 1 |
| Reload / 未装备 / 死亡 | 按原有层启用逻辑和空中系数处理 | 握把平滑释放至 0 | 握把平滑释放至 0 |

表中左右手权重是**动画到校准姿势的控制权混合比例**，不是 Unity 原生求解器的最终权重。已混合的目标使用满求解权重实现，握把释放后原生求解权重为 0。控制权比例均平滑变化，额外乘原有 gripWeight。快速后坐放权参数 0.06s、握把恢复参数 0.18s、瞄准参数 0.16s、最大武器动画摆角 35°。新增可调参数均为 SerializeField，无角色专用分支。

## 资产检查

- `PlayerGameplay.controller` 保持 Base + UpperBody 原结构，UpperBody Override / IK Pass 开启，未修改。
- 复用 `UpperBodyWeaponNoHead.mask`，Body / Arms / Fingers / HandIK 开启；Root / Head / Legs / FootIK 关闭，未修改。
- 检查了 11 人 AnimationProfile 和现有 5 个 OverrideController：引用 GUID 可解析，控制器仍指向 PlayerGameplay。Arisa / Souta / Yong 仍使用自己的 Idle / Walk / Run / NativeJump / Fall；其他人的现有原生动作/回退规则不变。
- 原机器人、旧角色、旧动画、Socket Offset、Goal Offset、动画裁切脚本均未删除或改写。Root Motion 不启用。

## 验证记录

- 项目 Runtime、Editor、Android Runtime 使用现有 Unity 2022.3 的 Roslyn / Bee 参数进行独立编译：通过。已有广告 nativeLoadTimeout 的未使用字段警告与本次无关。
- 对修改范围进行差异及资源哈希检查；没有修改 Controller / Mask / Prefab / Profile / Scene / ProjectSettings。
- 在用户要求导出时 Unity Editor 连接恢复，确认项目路径、主菜单无未保存修改、development=true、playing=false，随后完成实际 Editor 导入及临时 Preview Scene 验收：**11 人 2,967 项通过**。覆盖 Idle / Walk / Run / Jump / Fall / Crouch、三种射击、单发动画尾段、持续射击状态、落地过渡、Crouch + Shoot、握把误差和 IK 前后的实际后坐轨迹。没有进入 PlayMode。
- 持枪动作采样左腕误差在报告 0.00001m 的输出精度内为 0；11 人地面持枪枪口前向点积为 1。Arisa 的 Idle/Crouch 三种射击保留了原始腕部轨迹幅度；Jump 中保留明显后坐。该证据不代替真机连续操作、摄像机瞄准及视觉穿模检查。

## 开发者 APK 导出

- 输出：`Builds/Android/海岸行动-开发者动画修正版-20261004.apk`。
- Unity BuildReport：Succeeded，0 errors，3 warnings，约 247s（含收尾）；全过程 playing=false。
- 警告：已有字体资源内部名称 BeachRound 与文件名 BeachSans 不一致；另外两条是构建阻塞 Editor 期间的 MCP WebSocket 心跳/连接中断，连接已恢复。未更改字体以消除命名警告。
- 文件大小：454,322,201 bytes（454.32MB / 433.28MiB）。SHA-256：`9bfb7c40a06aedf48fbe518683f08b2569d7d5348acffc59c14ab66ae359f508`。
- 检查通过：APK 签名、ZIP 完整性、com.beach.operations、Development 标记、ARM64 / ARMv7 IL2CPP、横屏双向旋转、最新动画方法/配置字段存在、Debug.isDebugBuild 驱动角色/关卡开发者解锁、现有广告配置和隐私地址保留。
- Editor 工具类未进入 APK 元数据；Scene / 广告配置 / ProjectSettings 哈希保持不变，主菜单无未保存修改。
- 未安装或启动手机游戏。广告 HTTP 400 仍等待平台查明原因，本包没有声称修复该错误。
