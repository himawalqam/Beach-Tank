# 射击只叠加双臂

2026-10-20。此记录覆盖同日 CharacterTown 中的全身 Rifle 射击方案。用户反馈歪头、前倾，要求身体保持自身动作，射击只用手部。

## 原因与修复

原 PlayerAnimation 在静止开火时同时播放 Base/UpperBody 的 StandingFire_AR，使 Rifle 的头、躯干、髋部与腿部姿势直接覆盖角色。移动时 UpperBodyWeaponNoHead 仍包含 Body，且 Base 的 Rifle 待机/走跑本身也带有据枪俯身。这些配置共同造成歪头和前倾，仅放大后坐不能解决。

11 个人类的 Rifle profile 已开启 armsOnlyFire；静止开火只进入武器层，不再切换 Base。专用 RifleArmsOnly.mask 只开启双臂、手指、双手 IK，关闭 Root、Body、Head、腿、脚和脚 IK，原共享遮罩与铁卫控制器未改。

每角色使用独立 AnimatorOverrideController，基础身体动作与武器动作使用不同的 clip 键，避免替换身体 Idle 时连带覆盖持枪层。Arisa/Souta/Yong 使用自己的 Idle/Walk/Run；Tactical 保留自带 Idle，Aoi 保留自身 Walk。其余没有自身走跑的角色复用已有更直立的 NewWalk/NewRun；没有自身 Idle 的角色使用原兼容 Idle_Guard_AR。侧向行走保持已有方向步伐，跳跃/下落/蹲姿恢复原角色 profile。射击仍使用 Rifle 的双臂片段。重新校准了实际预制体中的握枪引用和手部轴。

持枪、单发、三连、连射及换弹都遵循双臂遮罩；受击/死亡仍由原 Base 状态处理。伤害、射速、弹药、移动速度、角色权限、技能与场景均未改。铁卫继续原全身射击方式。

作者工具：BeachArmOnlyAnimationSetup.Apply；原 Rifle CreateController/Bind 结束时也调用此配置，避免重新生成时覆盖本次分层。

## 已验证

Summary.txt 全部通过：

- 52,715 双臂射击/头/身体/下半身/髋骨/IK 检查：11 个角色、6 种移动状态、3 种射击模式、每周期 8 次实际 Animator 采样。用相同 Base 时间比较有无武器层的受保护肌肉和真实髋骨变换，确认射击不覆盖身体。HumanPose.bodyPosition 是质心，手臂动作可影响其值，因此髋部检查直接使用真实 Hips 骨骼位置和旋转。
- 1,448 铁卫原全身射击、握枪和切换检查，另调用上述人类双臂验证。
- 366 即时发弹、2,967 动画/IK、3,993 五种武器俯仰/握枪检查。
- FinalReferences.txt：12 角色及三个场景的 16,899 组件、31,366 引用字段，没有丢失脚本、失效或跨场景引用。

arisa/souta/yong/futaba-fire-poses.png 为真实 Animator/IK 渲染。从上至下是站立、前行、跑步开火，每行四列是同周期四个时刻。与上一方案相比头部和身体使用自身运动，动作变化来自身体动画本身，不来自射击层。

编译成功，检查时 Console 当前 0 errors / 0 warnings，isPlaying=false。未进入 PlayMode、构建、提交或推送；真机连续输入和最终手感未测。UI 测试产生的动态 TMP 字形缓存恢复至任务开始时文件。
