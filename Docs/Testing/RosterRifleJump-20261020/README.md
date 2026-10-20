# 移除前三角色，接入 Rifle 跳跃

用户要求 Character0/1/2 暂时移除，跳跃明确换成 `Rifle_01_v25` 动画。备份 `.utmp/roster-rifle-jump-20261020-104348/`。本轮直接修改两处业务源码，通过 MCP Execute Code 批量配置 Unity 资产和 UI；没有新增 Editor 脚本，没有进入 PlayMode、构建或提交推送。

- Character0/1/2 对应 Arisa/default、Souta/summer、Yong/tide。三项设为 Retired，清除目录的 prefab/portrait 引用，菜单卡隐藏并禁用；内部槽位和历史库存位保留，不重排其他角色。开发版与正式版均不能选择这三项。原素材保留，不执行资源目录删除。
- 旧存档若仍选中三项之一，原菜单/章节入口逻辑自动回退至免费默认角色 Futaba/casual。使用内存存储验证了实际章节入口；未重置或改写玩家真实存档。
- 跳跃来自只读源 `Assets/Rifle_01_v25/FBX/Animation/MIL2_M3_W2_Stand_Aim_Jump.fbx`，裁取 0.70～0.96 秒的腾空收腿段，生成 `Assets/Animations/PlayerRifleJump.anim`，播放时长 0.3464102 秒，对齐原 1.2 米 / -20 重力的基础上升时间。源资源和导入设置未修改。
- `PlayerRifleFall.anim` 使用同源 0.96 秒的腾空姿势，循环保持至落地。九个现有可玩角色统一绑定这两个资源。起跳不循环，不带原片段的长时间地面准备；保留源动画的根高度提取设置，角色高度和位移仍由 CharacterController 控制。
- 共享控制器相对本轮备份仅 Jump/Fall 两条 Motion 引用变化；其他状态、站立完整射击、持枪 IK、移动和换弹保留。PlayerController.cs 与备份哈希一致，跳跃输入和物理未改。

## 编辑模式证据

| 文件 | 结果 |
| --- | --- |
| Jump.txt | 396 个实际 Humanoid 采样、绑定、根位移及下落资源检查通过；九角色均有明显收腿，脚部局部抬高约 0.48～0.74 米，髋部局部高度变化约 0.06～0.11 米，无动画驱动物理根位移。 |
| Rules.txt | 114 个角色/资源/存档规则检查通过，含九角色技能和前三角色双版本禁选。 |
| CharacterFallback.txt | 48 个真实章节入口/角色回退/资源恢复检查通过，覆盖三项退役 ID。 |
| StandingFire.txt | 13,256 个九角色三种开火模式、待机/移动/侧向奔跑/空中/换弹等状态检查通过。 |
| Ownership.txt | 2,967 个原 Animator/IK 回归检查通过。 |
| WeaponAim.txt | 3,993 个五枪瞄准与握持检查通过。 |
| References.txt | 九个可玩 prefab 的 12,576 个显示/隐藏对象引用检查，无丢失脚本或损坏引用。 |

菜单源 Character0/1/2 按钮确认 inactive 且 non-interactable。编译完成，Console 无错误/警告。以上不包含 PlayMode 实玩或真机手感验证。
