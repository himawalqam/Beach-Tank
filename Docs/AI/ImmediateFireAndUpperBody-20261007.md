# 按下立即开火与 Idle 上半身射击（2026-10-07）

基线：`cleanup-branch` / `691136b`，Unity 2022.3.62f3c1。修改前仅有用户未跟踪的 Docs/Blog、Docs/Release、Docs/Video，均保留。

## 证据与修改

- `PlayerCombat.Shoot` 原先给首发加入 `firstShotDelay=0.25s`，协程在发弹前等待；现在第一枪在协程首次 yield 前扣弹、发出射线并触发声音和后坐，射速只限制后续枪次。单发冷却不再叠加首发等待。
- 原单发动画 0–0.2s 的胸部/脊椎几乎没有后坐，射击还要经过 0.1s 渐入和武器层增权。`PlayerAnimation.PlayShot` 现在直接 `Animator.Play` 到实测的开火姿势：单发 0.25s（归一化 .5）、三连发 0.20s（.4）、自动射击 1/30s（.1）。地面整个武器层当帧权重为 1；空中仍为 .5。单发尾段计时相应缩为 .25s。
- 实际共享 AvatarMask 的 Body/双臂已经启用，角色 Override 未替换射击片段。没有另外删改动画或扩大蒙版：起始帧直接保留射击片段的胸部、脊椎、肩臂动作。原有 Head/Neck、腿部归 Base Layer 控制的规则保留。
- `PlayerWeaponPose.ReleaseShotPose` 在开火时立即释放右手校准控制权，避免第一帧被握枪 IK 拉回 Idle。左手仍跟随握把，退出时沿原有路径恢复。
- 自动射击的冷却记录改为从实际发弹时间计算；松开按钮不再重新添加一段冷却。仍遵守正常射速、换弹、死亡、空弹匣和松开停止规则。
- 修正单发协程同步完成后残留的协程引用。

## 验证

新增 `BeachAnimationOwnershipValidation.ValidateImmediateFire`，菜单 Tools / Beach / Validate Immediate Fire (Edit Mode)。所有实例在临时 Preview Scene 内销毁，不进入 PlayMode、不保存角色或场景、不操作真实存档。

- 1092 项立即开火检查：11 个 Humanoid × 3 模式；不推进时间就已进入开火帧、整层权重、右手控制权、实际躯干肌肉差异、Base 的头颈/腿部控制、协程首次执行即扣弹、后续枪次等待、释放不延长冷却、空中权重，以及换弹/死亡/空弹匣/松开停止。
- 原有 2967 项真实 Animator/IK 控制权检查通过。
- 原有 15 项真实 Unity 物理弹道检查通过。
- Unity 编译无 Error；重新编译显示两个既有 CS0414：PlayerCombat.aimDamageBonus、BeachRewardedAds.nativeLoadTimeout。
- `git diff --check` 通过。完整动画验收报告位于 `.utmp/immediate-fire/validation.txt`。

代码验证阶段没有进入 PlayMode。实际触屏手感待用户游玩验收：站立轻点应立刻发枪并出现胸肩后坐；单发重复点按遵守射速；三连发保持后续两枪间隔；自动射击松开停止，间隔已满后重按无额外等待；移动、蹲下、跳跃和换弹握枪正常。

## Android 开发者版导出

- 用户随后要求导出开发者版，最终 APK：`Builds/Android/海岸行动-射击修复开发者版-0.3.3-20261007.apk`。
- 0.3.3 / versionCode 7，`com.beach.operations`，Development Build，开放开发者角色/章节，IL2CPP ARM64 + ARMv7，Android API 22–34。沿用现有签名，可覆盖安装上一版。
- 364,112,409 字节，约 364.1 MB。BuildReport 的累计体积还计入其他构建文件，不等于 APK 文件大小。
- 首次构建 693.6s、0 errors / 7 warnings；含“尚有代码待编译”及构建期间 MCP 心跳断开提示。完整刷新/重编译后增量打包成功（47.6s；BuildPipeline 41.0s），最终 0 errors / 2 warnings，仅字体对象/文件名称不一致和既有 Android SDK XML 元数据版本提示。
- APK 全部 926 条 ZIP/CRC 通过，包名、版本、开发者标记、两套 `libil2cpp.so`、本次 `PlayShot` / `ReleaseShotPose` 方法核验通过，v1/v2 签名有效并与 0.3.2 一致。
- SHA256：`E05CB116A9C5031BEE211480C546A388AB07AAC7A2A11FA50FFF48A6FB589F67`。
- 最终构建完成于 2026-10-07 13:55:02（中国时间）。报告和核验记录在 `.utmp/immediate-fire-build/`。
- 版本设置更新为 0.3.3 / code 7；TMP 构建钩子清除了 `BeachSans.asset` 的动态图集缓存，保留该自动生成变化，没有改源字体或样式。代码 diff 检查通过；生成缓存包含 Unity 写出的 `_typelessdata` 尾空格。
- 编辑器仍在干净的 BeachMainMenu，未进入 PlayMode、安装手机、推送或提交。待用户实机测试。
