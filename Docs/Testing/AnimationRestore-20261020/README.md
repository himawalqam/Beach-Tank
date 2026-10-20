# 恢复本聊天最后确认的动画（2026-10-20）

恢复目标：2026-10-10 最后确认的完整站立射击及原持枪方案；跳跃保留操作开始时的实际动画。未进入 PlayMode、未构建、未提交或推送。

## 完成内容

- 十二个现有可玩角色全部使用同一套恢复规则，包括新恢复的 Arisa、Souta、Yong。十一名人类的实际 prefab 重新绑定 `UserCharacters/AnimationProfiles` 中原 profile 与原 `PlayerGameplay`/各自 overrideController；铁卫原本已是该方案，文件未修改。
- 待机、行走、左右移动、奔跑、蹲下、下落、换弹与移动射击恢复原动画。站立射击完整播放原始只读 `Shoot_Autoshot_AR`，两层同步使用该片段，沿用上层握枪 IK。
- 按恢复后的动画重新校准十一名人类的武器插槽、双手握持与五把现有枪的手掌接触偏移。
- 十二个角色的跳跃片段 GUID/local ID、资源依赖哈希、速度、循环偏移、脚 IK、速度/时间参数开关在恢复前后完全一致，见 `Jump-before.txt`、`Jump-after.txt`。跳跃资源、角色移动/跳跃物理源码均未修改。
- 未修改动画运行时源码、共享原控制器、原 profile、原跳跃资源、武器模型、角色名单、经济、场景、导航或其他玩法。后来的 Rifle 资源和工具仍保留，但当前角色已不引用 Rifle profile/controller；它们是手动工具，没有自动运行入口。

修改前完整相关资源备份：`.utmp/animation-restore-20261020-102841/`，包含当时未提交内容及 `working-tree-before.patch`。角色 prefab 通过 Unity Editor API 修改，未手工编辑 YAML。

## 验证

| 证据 | 结果 |
| --- | --- |
| `StandingFire.txt` | 17,684 个实际 Animator/IK 断言通过，十二个角色 × 三种开火模式，含待机持枪、左右行走/奔跑、完整站立射击、移动/站定、蹲下、空中、换弹、死亡和重新开始。 |
| `Ownership.txt` | 2,967 个原动画控制权、后坐、握把及空中混合检查通过。 |
| `ImmediateFire.txt` | 366 个首发即时发弹及相关阻止条件检查通过。 |
| `WeaponAim.txt` | 3,993 个五枪/十一名人类/多姿态/俯仰瞄准与握持检查通过。 |
| `References.txt` | 十二个可玩 prefab 的 14,934 个显示/隐藏序列化对象引用检查，无丢失脚本或损坏引用。 |

复用原验证脚本，仅使 `ValidateArmsOnly` 对实际启用该模式的 profile 执行，避免全身射击回归末尾硬性要求已经停用的双臂模式；完整站立射击测试覆盖全部十二个角色，当前双臂模式测试数为零。未新增 Editor 脚本。编译完成后 Console 无错误/警告，当前仍为 Edit Mode。

上述为临时 PreviewScene 中真实 Animator 的编辑模式采样；没有实际 PlayMode 游玩或真机手感验证。
