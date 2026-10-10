# 站立射击使用完整原始动画

基线：`cleanup-branch / 58aa97b5`。Unity 2022.3.62f3c1、Android。修改开始前菜单场景和字体资产已有本机修改，本轮保留；本轮改动留在工作区，未提交、未推送。全程未进入 PlayMode，未构建 APK。

最终范围按用户反馈收缩：仅保留站立射击全身动画，恢复原先的未开火 Idle 持枪、移动持枪及 IK 执行方式。上一轮关闭待机持枪层、改为 Base 执行 IK 的方案已撤回。

现在站立射击的 Base 状态 `StandingFire_AR` 直接引用 `Assets/SciFiWarriorPBRHPPolyart/Animations/Shoot_AutoShot_AR.fbx` 中只读的 `Shoot_Autoshot_AR`。单发、点射、自动射击站立时都使用这个全身动画；UpperBody 同步播放同一原始片段，沿用原来的上层握枪 IK，不再叠加不同的手部动画。两层同速、同起始时间，躯干、头部、腿脚均验证与原始完整动画一致。原始 FBX 和导入设置没有修改，射速、弹药、伤害和发弹时机保持原实现。

站立未开火时恢复原方案：Base 为原角色配置的 Idle，UpperBody 为 `Idle_Shoot_Ar`，握枪 IK 正常启用。停止射击、换弹结束、重新开始都恢复这个持枪状态。行走、奔跑、蹲下、跳跃和下落继续使用原 Base 动作及既有武器层；持续开火中站定后重新切入完整射击。换弹、死亡和重新开始均清除站立射击状态。

Animator Base IK Pass 恢复为 false，UpperBody IK Pass 保持 true，`PlayerWeaponPose` 的持枪条件和 OnAnimatorIK 层判断恢复原先实现。仅站立全身射击首帧会立即启用握枪权重，移动与普通 Idle 的处理恢复原方式。

## Idle 资源实际情况

当前九个可玩角色中，战术角色自带 `Armature|ArmatureAction` 待机，铁卫使用原科幻角色包的 Idle。Elle、Futaba、Baka、Mike、Mona、Ryan 和 Aoi 的导入资源未包含可用的原生 Idle，现有 profile 使用 `Idle_Guard_AR` 回退动作；本轮保留这些配置，不把静态 T-Pose 或 Aoi 的行走片段当成 Idle。历史退出阵容的 Arisa、Souta、Yong 的自身 Idle 引用仍保留。若要让这些无原生 Idle 的角色拥有独有待机，需要另行提供或制作动画。

## Edit Mode 验证

复用 `BeachAnimationOwnershipValidation`，未新增 Editor 脚本。临时 PreviewScene 中实例化实际角色 prefab、手动推进真实 Animator，最后销毁临时对象。未保存菜单场景或角色 prefab，未触及玩家存档。

- `ValidateStandingFireMotion()`：13,256 个断言通过，覆盖九个可玩角色、三种射击模式。核对原始 FBX 引用、Base 无遮罩、原持枪层/IK 路由、待机双手握枪/枪朝前、射击时躯干/头部/腿脚与未加 IK 的完整动画输出一致、握枪、循环推进和物理根不移动。
- 同一验证覆盖持续开火中移动/站定、奔跑、蹲下、跳跃、下落、停火、换弹开始/结束、死亡及重新开始。新增左右侧向行走/奔跑在开火和未开火两种情况下的枪口朝向和握把误差检查，全部通过。
- `ValidateImmediateFire()`：366 个检查通过，包含实际弹药协程首发即时耗弹、阻止换弹/死亡/空弹/松开后的发弹，以及空中混合。
- `Validate()`：2,967 个既有 Animator/IK 回归检查通过。站立/移动停火后恢复原持枪权重，空中保持原半权重。
- 刷新编译后没有编译错误；曾出现原有的两条 CS0414（`PlayerCombat.aimDamageBonus`、`BeachRewardedAds.nativeLoadTimeout`）。最后 Console 查询无错误/警告，Editor 为 idle、playing=false、compiling=false，当前场景仍为 `BeachMainMenu`。

没有 PlayMode、真机手感或 APK 验证；上述结果证明编辑模式下的实际动画输出和状态切换。
