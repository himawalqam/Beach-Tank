# 项目体积与 Android 打包检查（2026-10-20）

## 检查范围

统计项目工作目录、构建缓存、大文件、相同内容的源文件；读取上次 Android BuildReport、APK ZIP 条目；检查当前三张正式场景、Resources、StreamingAssets 和 Android 贴图设置。没有进入 PlayMode。

初始工作目录共 34,014,707,397 字节（34.01 GB，31.68 GiB）。其中 Library 23.13 GB、Git/LFS 4.90 GB、Assets 2.96 GB、Docs 1.92 GB、Builds 0.78 GB。详见 SizeSummary-Before.json。

结束统计约 17,294,347,539 字节（17.29 GB），比初始快照减少约 16.72 GB；Library 剩余约 7.12 GB。这是目录观察值，包含用户手动删除旧 APK、构建缓存重建和本轮清理的共同变化。本轮显式删除的构建缓存为 13.71 GB。

开发文档、开发视频、截图、测试记录、Git 历史、签名资料、资源包原件均保留。Library 中清理目标内的 .log/.txt/.html 共 136 份，另外复制到 PreservedBuildLogs 后再清理。ShaderCache、Artifacts 导入缓存、PackageCache、当前 Editor 脚本编译缓存保留。原有两个 APK 由用户手动清理，已在对话中确认；本轮曾误生成的检查包也已删除，所有检查报告保留。

## 已确认并处理

- 自定义 Tools/Beach Game/Android 打包原先硬编码 BeachMainMenu 与 SampleScene，漏掉第 13 章后需要的 KingdomBattle。现在校验并包含这三张正式场景，排除资源包 Demo 和临时验证场景。
- StreamingAssets/Licenses/UnityChan 中四份 Logo 设计资料被逐字节打包。共 6,268,819 字节，在旧 APK 内也占相同字节数。已通过 AssetDatabase.MoveAsset 移到 Assets/Editor/ThirdPartyLicenseSources/UnityChan，保留 GUID 和内容。UCL 中日文许可、实际 Logo 图和其他署名文件仍保留在 StreamingAssets。
- 12 张实际依赖的大型 uGUI Sprite 从 Android 未压缩 RGB/RGBA 改为 ASTC 4x4、高质量、原有最大尺寸；源图片、切片、UI 布局和其他平台导入设置不变。完整清单在 OptimizedAssets.txt，原 meta 保存在 .utmp/project-size-before。
- 详细报告确认 33 张海滩小道具贴图为 4096×4096，且占据大量贴图数据。只把这些道具的 Android 最大尺寸改为 2048，保持 ASTC 6x6，原始 4K 图片和其他平台有效设置保留。清单在 AndroidPropTextures.txt，原 meta 在 .utmp/android-prop-textures-before。角色、地形及其他资源包没有套用这项尺寸限制。
- 普通 APK 保留 ARMv7 + ARM64。新增 ARM64 APK 入口，只在该次构建中选择 ARM64，结束后恢复双架构；新增 AAB 入口，供按设备架构分发。未缩减普通 APK 的设备范围。
- 构建使用 LZ4HC 数据压缩并启用 DetailedBuildReport；每次在输出文件旁写入 .build-report/Summary.txt 和 PackedAssets.tsv。成功提示使用实际 APK/AAB 文件长度，避免把 BuildReport 中包含其他构建文件的总量当成安装包大小。

## 保留的资源与候选

- Assets/Rifle_01_v25 约 887.5 MB。它是动画源资源包，现有 BeachRifleAnimationSetup 仍有直接路径引用，不能当作缓存删除。已从历史检查包的实际资源报告确认该源资源包没有进入包内。
- 三个旧角色 arisa/souta/yong 的 NewPose、NewWalkBack、NewIdle 动画内容完全相同；SHA-256 已核对，相比共享一份多占约 84.2 MB。清单在 DuplicateSources.json。当前保留，后续若统一源动画，需要一并迁移角色与控制器引用。
- Docs/Video 约 1.54 GB 属开发记录，全部保留。Git LFS 约 4.81 GB 属版本历史与本地对象，未进行 prune 或重写历史。
- Resources 中存在运行时按字符串加载的模型、战斗特效、技能材质、广告配置及 TMP 设置，不能仅凭没有场景引用判为无用。中文字体需要动态补字，未删减字体源。
- SourceReviewCandidates.csv 记录了 2,011 个未落入已知运行依赖的资源文件，约 1.95 GB；这是复查候选，包含编辑器制作素材与源动画包，不能当作“可安全删除清单”。本轮没有批量删除这些源资源。
- Unity 会按构建依赖排除大多数无引用资源；项目目录体积不能直接等同 APK 体积。Resources 和 StreamingAssets 是本次重点检查对象。参考 [Unity 2022.3 文件体积说明](https://docs.unity3d.com/2022.3/Documentation/Manual/ReducingFilesize.html) 和 [StreamingAssets 说明](https://docs.unity3d.com/2022.3/Documentation/Manual/StreamingAssets.html)。

## 验证与实测

本轮直接清理 13,709,024,857 字节的构建缓存（6,200 个文件）；目录清单在 CacheCleanupPlan.json。只涉及 Library/Bee 的 Android/Windows 构建产物及 PlayerDataCache，不涉及源资源或当前 Editor 脚本编译缓存。后续用户手动构建时，这些缓存会重新生成。

最终检查：45 张贴图的 Android 覆盖有效；源图片大小和修改时间、GUID、切片及其他平台有效设置保持一致。旧版 meta 经 Unity 保存时有序列化版本升级，验证时单独归一化已知默认字段，记录在 TextureImportVerification.json。33 张道具在当前 Android 编辑器导入中确认为 2048×2048。三张场景共检查 14,877 个组件和 106,093 个对象引用字段，缺失脚本与断开引用均为 0；25 章的场景目标均在打包场景列表内。最终 Console 错误数为 0，未进入 PlayMode。

DevelopmentRecordsVerification.json 核对初始快照中的 4,111 个受保护文件，缺失为 0；原有 Docs、Captures、.Captures 文件大小变化为 0。

用户明确要求不要擅自打包后，没有再次启动构建。此前检查包为 488,010,707 字节，构建 0 错误、5 警告，ZIP 全条目 CRC、双架构、许可和广告运行时包检查通过；但它早于最后 33 张道具的 2K 调整，不能用它表示最终包体。该检查包已删除，历史报告保存在 Baseline3Scenes-*、EarlierBuild.buildreport、ApkVerification.json 和 RemovedAuditBuildReports。五条历史警告涉及 Pipeline 运行时配置、字体对象名、构建时未编译改动提示、PlayerCombat 未使用字段以及广告 SDK 仓库补充，详情在 FinalEditorChecks.txt。

最终 Android 贴图优化未重新打包，实际 APK 节省量、ARM64/AAB 构建、真机画质和运行效果未验证。需要打包时由用户自行选择 Tools 菜单，或明确授权后再执行。

完整前后文件清单压缩为 FileInventory-Before.json.gz / FileInventory-After.json.gz，减少检查记录自身的体积。SizeSummary-Before.json / SizeSummary-After.json 记录目录统计；净变化还包含用户手动删除旧 APK 和构建缓存重建的变化，不能全部归为本轮显式删除操作。
