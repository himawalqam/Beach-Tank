# 用户提供角色与开发者包

本次按用户提供的 11 个压缩包替换前次接入的可玩人类角色，保留原 Polyart 机器人。沿用现有 UI 和游戏流程；用户指出的流程设计问题不等同于增加教学提示，本次没有再追加提示。

## 角色与动画

| 槽位 | 显示名称 | 压缩包 | 身体三角面数 | 优先采用的自带动作 |
|---|---|---|---:|---|
| 0 | Arisa | anime-characterarisa-free-unity-3d.zip | 23,081 | Idle、Run、Walk、WalkBack、Jump |
| 1 | Souta | anime-charactersouta-free-unity-3d.zip | 28,000 | Idle、Run、Walk、WalkBack、Jump |
| 2 | Yong | anime-characteryong-freeunity-3d.zip | 27,904 | Idle、Run、Walk、WalkBack、Jump |
| 3 | Elle | elle-sci-fi-anime-girl.zip | 37,807 | 现有游戏动作 |
| 4 | 铁卫 · Polyart | 原有机器人 | 4,244 | 原有模型、动作、Prefab、头像 |
| 5 | Futaba | ふたばちゃんver1.01.zip | 46,241 | 现有游戏动作 |
| 6 | Baka | anime-model-boy-rigged.zip | 34,564 | 现有游戏动作 |
| 7 | Mike | character-boy-1-fbx.zip | 34,254 | 现有游戏动作；包内单帧 T Pose 不作动作使用 |
| 8 | Mona | character-girl-10-fbx.zip | 49,056 | 现有游戏动作；包内单帧 TempMotion 不作动作使用 |
| 9 | Ryan | anime-character-model-boy.zip | 20,343 | 现有游戏动作 |
| 10 | Aoi | stylized-anime-female-character-unityunreal.zip | 73,356 | 自带行走循环；Idle 使用现有动作 |
| 11 | Tactical | game-ready-low-poly-tactical-character.zip | 23,630 | 自带 Idle；其余使用现有动作 |

所有 11 个模型均接入有效 Humanoid、完整玩家组件、现有双层战斗控制器、枪口和角色头像。角色页与商店各包含 12 张角色卡。保留原六个存档槽位和 ID，新增角色追加在槽位 6–11。

多数压缩包需要继续解开内层 ZIP，其中 Baka 为 RAR。Futaba 实际提供 VRM 0.0，使用已有 Blender 转为 FBX 并保留原贴图、骨骼、服装及表情网格，没有导入厂商示例脚本。Ryan、Futaba、Aoi 进行了导出单位修正；修正自动映射误把头发骨骼当 Jaw 的情况。Aoi 的原始行走 FBX 单独保留以正确重定向动画，避免几何坐标转换破坏动作。

源素材及贴图映射见 `Assets/ThirdParty/UserCharacters/manifest.json`，接入工具为 `BeachUserCharactersSetup`。作者随包 Readme 保留在 `Docs/AI/UserCharacterSources`，文档内示例操作没有作为任务指令执行。没有另行下载或替换用户提供的角色造型。其他未附授权文档的包不在此推定其公开发行许可。

## 开发者模式和普通模式

- 以 Unity Development Build 为唯一模式开关：编辑器读 `EditorUserBuildSettings.development`，构建运行时读 `Debug.isDebugBuild`。
- 开发者模式开放全部 12 个角色、25 章（75 个阶段），角色选择不扣金币、不写入购买位。开发者选择的角色 ID 可保存；普通版仍通过钱包购买位验证，未购买的开发者选择会回到初始角色。
- 普通模式继续使用金币购买非初始角色、通关上一章开启下一章。保留机器人原价和原特性。
- 钱包存档从 v4 扩展为 v5，购买位从 6 扩展至 12；兼容 v2/v3/v4，旧金币、武器和角色购买保留，新角色不自动赠送，未来版本与损坏数据仍受保护。
- 菜单显示“开发者版本 / 角色、关卡全开放”。没有更改角色之外的操作、Panel、Toolbar、Handle 或 HUD 的尺寸、Scale、位置。

## 验证

全程 Edit Mode，没有进入 Play Mode。共 2,048 项检查通过：

| 验证器 | 通过数 |
|---|---:|
| BeachUserCharactersValidation | 260 |
| BeachPolishValidation | 155 |
| BeachMobileReleaseValidation | 23 |
| BeachAdventureValidation | 42 |
| BeachSupplyValidation | 83 |
| BeachPhoneUIValidation | 172 |
| BeachMobileComfortValidation | 382 |
| BeachMissionFlowValidation | 127 |
| BeachOverhaulValidation | 549 |
| BeachAnimeValidation | 225 |
| CombatRevisionValidation | 30 |

检查包括真实菜单回调、开发者免费选择全部角色、切换普通模式后的购买限制、v4 存档迁移、12 个完整角色与重定向动作尺寸、持枪姿势、不同手机比例 UI、关卡/存档与现有战斗逻辑。均用隔离存储，未写真实玩家存档。更新了原六角色验证契约、未来版本测试样本，并补齐旧补给测试绕过 Awake 时缺少的 profile。

原有主菜单 340 个 RectTransform 的 sizeDelta、Scale、位置、锚点与 pivot 全部与本次修改前一致；新增 36 个 RectTransform 仅来自追加的角色卡。机器人 Prefab、FBX、头像与 `ControlDefaults.asset` 的 SHA-256 均一致。角色和菜单截图已实际渲染检查，位于 `Captures/UserCharacters`。

产物：`Builds/Android/海岸行动-用户角色开发者版.apk`，389,873,312 字节（371.81 MiB）。构建成功，用时 732.16 秒，0 错误。BuildReport 包含 Development；APK 的 application-debuggable 标记也已确认。

Android IL2CPP，包含 ARM64 + ARMv7 两套 `libil2cpp.so`，包名 `com.beach.operations`，版本 0.2.0 / code 3，minSdk 22 / targetSdk 34。UnityPlayerActivity 方向值 0xb（userLandscape），两种横屏方向均允许。所有 ZIP 条目 CRC 通过，apksigner v1/v2 签名验证通过。

SHA-256：`C7A274941772A9F5C5796BAB88E314AE6B70C47E61A52F65D7F9CC609A29C5CD`。

构建报告的 5 条警告：4 条来自同步长时间构建造成的 Unity MCP 编辑器连接超时/重连，1 条来自已有 DirichletAd 插件补充 Gradle repositories 块。签名工具报告两条 Android Gradle META-INF 元数据未由 JAR v1 签名单独保护的提示；APK v2 验证成功。没有新增脚本或 Shader 构建错误。

构建后编辑器回到原主菜单，只有该场景加载、无未保存修改、Development 开关保持开启、未进入 Play Mode。没有进行手机实机安装、运行或性能测试。
