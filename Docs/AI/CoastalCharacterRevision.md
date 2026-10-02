# 人物重制（2026-10-02）

按反馈移除上一轮 Superhero 人物，恢复原有大头、卡通、海岸服装方向。
五个人类采用 Blender Studio Rain / Snow 底模，重新整理为普通 Humanoid
骨架并制作泳装、巡逻服、海盗服和便装。角色 ID、目录顺序、解锁与能力保留。

原始 Polyart 机器人保留原预制体、FBX、动画控制器和头像；这三个文件在此次
修改前后的 SHA-256 一致。机器人不参与人类模型的替换或面数要求。

## 资源与显示

- 新人类预制体和 URP 材质：`Assets/Gameplay/CoastalCharacters/`。
- 来源 FBX：`Assets/ThirdParty/BlenderStudioCoastal/`。
- 近距离显示完整模型，远距离使用同一骨架的 LOD1；角色头像使用完整模型。
- 旧低模人类及被拒绝的人物共移除 111 个相关资源，删除前确认没有外部引用。
- 可恢复副本含原 `.meta`，位于 `.utmp/character-revision/removed-models/`。
- 原有机器人资源目录 `Assets/SciFiWarriorPBRHPPolyart/` 未修改。
- 原有模型生成入口已改用 `BeachCharacterRevisionSetup.Install()`，不会重新引入旧人物。

人类三角面统计（不含独立步枪；每次只显示一种 LOD）：

| 角色 | 完整模型 | LOD1 |
| --- | ---: | ---: |
| 海风泳装 | 134,295 | 33,615 |
| 珊瑚泳装 | 133,442 | 33,401 |
| 海岸巡逻 | 114,744 | 28,727 |
| 珊瑚海盗 | 176,100 | 44,065 |
| 夏日便装 | 156,298 | 39,113 |

所有人类使用 52 根普通游戏骨骼，沿用 `PlayerGameplay.controller`。面部形状保持
静态，未引入 Blender 的控制骨骼、驱动器或嵌入脚本。衣物使用独立表面和收边，
皮肤与衣物共用变形骨架。没有承诺设备帧率；尚未进行安卓实机性能测试。

## 来源与许可

- [Rain v3.3](https://studio.blender.org/characters/rain/v3/)
- [Snow v4.2](https://studio.blender.org/characters/snow/v4/)
- [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)

要求的 Rain / Snow 署名已放入角色页，同时保存在
`Assets/Resources/BeachCharacterCredits.txt`，随发布版本分发。许可与修改说明保存在
`Assets/ThirdParty/BlenderStudioCoastal/LICENSE.md`。转换脚本和操作说明在 `Tools/Art/`。

## 检查范围

本次全程没有进入 Play Mode。脚本编译无错误。APK 构建报告为成功、0 错误，
2 条警告均为 UnityMCP 在构建阻塞期间的 WebSocket 连接中断记录，连接随后恢复。

- 512 项大改造编辑器检查通过，含角色绑定、Humanoid、LOD 面数、75 个关卡契约及四种比例的 HUD。
- 172 项手机 UI 检查通过，四个真实存档快照保持不变。
- 95 项角色属性、解锁、设置和碰撞检查通过。
- 五个人类的站立、行走、射击共 15 次编辑模式骨骼采样通过，检查了变形顶点的有限性与范围。
- 原机器人预制体、FBX、头像的哈希保持一致。

整体预览：`Captures/Characters/RevisedRoster.png`。
角色选择页预览：`Captures/Characters/CharacterMenu.png`。

上述静态采样不等于游戏运行或完整动画过渡验证。本次不进行 Play Mode 测试。
上一轮 `海岸行动-大改造.apk` 包含旧人物；本次新包使用独立名称
`Builds/Android/海岸行动-人物重制.apk`。Android Release 构建成功，实际文件大小
241,562,781 字节（约 230.37 MiB）。构建统计的 1,181,250,298 字节是构建报告
口径，不是 APK 文件大小。
APK ZIP 完整性检查通过，包含 ARM64 和 ARMv7 的 Unity / IL2CPP 原生库。
