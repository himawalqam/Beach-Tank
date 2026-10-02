# 二次元港湾重制 — 2026-10-02

这次按最新反馈替换人物和港湾环境，重做战斗特效、开场引导及增援/敌人攻击规则。未进入 Play Mode。未重建用户调好的触控 UI。

## 已集成素材

| 内容 | 来源 | 许可 | 实际用途 |
|---|---|---|---|
| 大鸟琥珀战斗服与经典服、藤原美咲、神林优子、大鸟佑司 | https://unity3d.jp/unity-chan_contents/index.php?lang=en | Unity-Chan License 3.0 | 5 个已绑定 Humanoid 的可玩角色、URP 卡通材质、实模头像 |
| 港湾房屋、灯塔、码头、棕榈、礁石 | https://github.com/Unity-Technologies/BoatAttack | Unity Companion License | SampleScene 中的 Anime Harbor |
| 爆炸、烟尘、火花、收集、水花遮罩 | https://kenney.nl/assets/particle-pack | CC0 | 5 类分层粒子效果 |

UnityChan 来源及许可：https://unity3d.jp/unity-chan_contents/license.php?lang=en 。所需许可文档随包放入 StreamingAssets/Licenses；人物菜单显示署名。Boat Attack 的许可不是 MIT，按 Unity Companion License 使用在 Unity 游戏中。未把厂商示例脚本和旧渲染器导入游戏。

角色约 1.58 万至 3.38 万个三角面（主体蒙皮），适中面数。原 Polyart 机器人仍在角色目录中，原预制体、FBX、头像的 SHA256 与改动前一致。旧人类模型已从可玩目录撤下，旧源资产保留用于回溯。

## 玩家能理解的规则

- 首章首战首次体验：先实际移动 3 米，再转视角或瞄准，再实际开枪，最后显示躲避弹道和蓝色任务光圈提示。学会移动/视角前不刷怪，不靠计时自动跳过。完成状态保存在原有版本化档案中。
- 3 个陆地街口、2 个水域入口。每批增援先出现橙色光圈、光柱、入口名称和 HUD 倒计时；实际刷怪使用该预告入口，距玩家至少 9 米。首章每批 2 只、间隔至少 6 秒，首章同屏上限 4；后续每批最多 3 只。
- 怪物组合由章节、阶段、批次序号决定；陆地/水域类型遵守各自入口和栖息区域。陆地怪生成前检查完整导航路径。
- 敌人看不到目标时会沿导航接近；射程内稳定站位并蓄力，侧翼角色做固定侧移，队友挡枪时重新站位。普通敌人至少 0.85 秒蓄力；攻击锁定蓄力时位置，随后发射 18 米/秒的可见弹道，可侧移躲避、由掩体截住。
- 保留后续 25 章 / 75 阶段的收集、搬运、守点、护送、撤离和 Boss 合约。首章任务取消额外增援压力和撤离倒计时。

## 视觉与触控

暖色沙地保留卡通地面。港湾使用统一的船港模型组与原绘制贴图；房屋、礁石、灯塔和棕榈树干具有实体碰撞，并重新烘焙导航。海面使用新 Harbor Water 的柔和色带与缓慢波纹，修复原海面颗粒伪影。

枪口/命中/爆炸/水花/拾取分开设计；有接触闪光、飞溅火花、烟尘、余烬、波纹等层。28 组粒子实例总上限，32 个敌人弹道实例上限；无逐粒子灯光和物理。拾取/水花/冲击波圆环按接触面朝向显示。

用户现有 Width / Height / Scale、ControlLayoutPanel Toolbar、Handle 保留。ControlDefaults SHA256 与本轮备份相同：68CB3110EB44C8D721057E3FDB49B62BBBC6E51CBC4860FC7D0D86BA78B270BC。未运行旧 UI 全量安装器。

## 检查与可复查结果

本轮 Edit Mode 验证：181 项新重制规则、519 项关卡/可达性/模型/HUD、30 项战斗与栖息路径、95 项角色/设置/碰撞、127 项任务/检查点、172 项手机 UI、382 项按键/布局/反馈，共 1506 项。保存测试使用隔离存储，真实存档快照不变。修改完成时编译控制台无错误或警告。Android 构建另有 1 条现有 DirichletAd 插件自动补 Gradle repositories 的提示，构建 0 错误。

预览是编辑模式相机渲染与粒子 Simulate，不是实机运行截图：Captures/AnimeHarbor；角色头像使用实际绑定后的预制体。

尚未验证：Android 真机帧率、持续触控手感、完整关卡通关体验。遵守用户不进 Play Mode 的限制，以实际导航/碰撞/状态机/Canvas 编辑模式夹具及 IL2CPP Android 构建作验证；不能把这些检查表述为实机试玩通过。
## 导出包

Builds/Android/海岸行动-二次元港湾重制.apk，224207937 字节（213.82 MiB），发布配置，IL2CPP，ARM64 + ARMv7，SDK 22 / Target 34，顺序解锁章节。Unity 构建成功，ZIP CRC 完整性通过，两个架构的 libil2cpp.so 和 UCL 许可文档均在包内。Player Activity 的 screenOrientation=11（userLandscape），两个横屏方向允许旋转。

SHA256：425123AB8F022AB231CBA98CDF66E02B21EFD9A51F31050691824417FEE42B69。

额外核对原 SampleScene 332 个 RectTransform：331 个作者定义的子节点尺寸、缩放、锚点、位置及旋转保持一致。Root Canvas 和 localPosition 是 CanvasScaler / 布局系统产生的值，不当作用户编辑的控制尺寸。

APK 的 apksigner 校验通过，v1 / v2 签名有效。检查器另提示两个 Android 自动生成的 META-INF 元数据条目不受 JAR 条目签名保护；未修改构建工具生成的元数据。
