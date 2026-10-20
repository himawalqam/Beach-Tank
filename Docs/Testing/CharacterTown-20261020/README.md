# 角色恢复、射击表现与小镇疏减

2026-10-20。Unity 2022.3.62f3c1，官方 CLI 1.0.0-beta.6，Pipeline 本地服务 7800，状态 ready。该版 status 的路径匹配应使用 Windows 反斜杠；所有编辑器命令显式定位 `E:\PrivateFile\UnityProject\Beach Tank`。没有进入 PlayMode、构建、提交或推送。

## 完成内容

- 非铁卫的 11 个角色共用 RifleGameplay。持枪待机改为 Rifle `Stand_Aim_Idle_v2`；跑步改为据枪 `Jog_Aim_F_Loop_IP`，保留原四向行走树。
- 站立、走路、跑步射击更换为三个 Rifle 派生片段：Single/Burst 0.5 秒，持续射击使用更明显的 Single 后坐与恢复，循环 0.24 秒。躯干相对原动作的变化放大 2.2 倍，相关上臂 1.6 倍；保留原关键帧和切线，Humanoid 肌肉值限于合法范围。没有改变伤害、射速、发弹时机、移动速度或射击/换弹/受击控制权。
- Character0/1/2 恢复为 Arisa/Souta/Yong，原 ID 分别为 default/summer/tide，原库存槽位不变。三者按现有零价格配置作为基础角色可直接选用，不改写钱包或库存位。Futaba 继续为默认角色，铁卫资源与原 PlayerGameplay 控制器未改。
- Arisa 配应急救护，适合短冲刺支援；Souta 配海浪脉冲，适合近身解围；Yong 配武器超载，与原快速换弹特性配合。档案、头像和收藏按钮均接通。
- KingdomBattle 删除 141 / 467 个候选小装饰，保留各地块的装饰样本，类型包括重复散货、袋子、木桶、花和蘑菇等。1975 个 Prefab 实例降至 1834 个，保留实例的序列化块逐一比较，变化数为 0。建筑、城墙、灯光和任务位置未调整；源 Demo 未改。导航已在 Editor 重新烘焙。

场景备份为 `.utmp/town-before-thinning-20261020.unity`，删除清单见 RemovedProps.txt，实例对照见 SceneDiff.txt。重新生成动画通过 BeachRifleAnimationSetup，恢复收藏配置和场景疏减通过 BeachCharacterTownRevisionSetup；均为显式 Editor 操作。

## 验证

最终 RegressionSummary.txt 全部通过：17,684 站立/切换/握枪、2,967 动画控制权、366 即时发弹、3,993 五枪瞄准、120 资源与存档、34 技能、81 经济、118 收藏界面、48 实际角色章节入口/资源、35 导航点、103 后半段 39 阶段配置检查。

FinalReferences.txt：12 个角色和菜单/海岸/小镇三个场景，共 16,899 个组件、31,366 个序列化引用字段，未发现丢失脚本、失效引用或跨场景引用。当前编译成功，isPlaying=false，仍停留在 BeachMainMenu。

PoseMotion.txt 和四张 fire-poses.png 是真实 Animator/IK 采样；图片从上至下为站立、走路、跑步射击，四列为同一周期四个时刻。RestoredCollection.png 为恢复后的实际收藏界面，Thinned-*.png 为隔离灯光渲染的小镇。

修正两类旧测试假设：v6 钱包固定为当时的四种武器；角色章节入口遵循当前整章从第一阶段开始的规则，另外直接验证会话内资源恢复。没有为通过测试修改经济或整章存档行为。UI 采样生成的 TMP 字形缓存已恢复至任务开始时的文件。

## 边界和警告

本轮为 Edit Mode 验证，未测实战手感、输入、整章通关或真机性能。当前 Console 0 errors / 3 warnings：第 25 章三个阶段的“护甲供能”点仍触发四周通行空间的设备复核提示；35 个任务/出生点路径和 39 阶段配置检查通过，但不能据此声称供能物件四周均已实机验收。本轮未重排这些任务点。

ConsoleFinal.json 还保留本轮历史消息，包括新待机源 FBX 的 Rig/Animation 导入提示及中间保存时的资产名称提示。实际 Avatar 与 Humanoid 片段有效，后续动作/握枪采样通过；这些历史消息不等同于当前编译错误。
