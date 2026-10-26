# Editor 深入清理：最终33份

用户反馈第一轮偏保守。本轮继续拆开仅为路径常量、角色清单或UI夹具而存在的依赖链，不再整套保留旧安装器和按历次需求堆积的专项验收工具。

## 最终结果

| 项目 | 数量 |
| --- | ---: |
| 原Assets下Editor脚本 | 119 |
| 第一轮删除 | 26 |
| 本轮继续删除 | 62 |
| 提取共享辅助脚本 | 2 |
| 最终保留 | **33** |

累计删除88份原有脚本及对应meta，新增2份小型共用脚本，净减少86份（约72%）及约3.4万行C#。没有为了减少文件数把多个大工具塞进一个文件；实际资产、场景、Prefab、动画和运行时代码保持不变。

完整原119份及新增2份的逐项处置见[最终清单](../Testing/EditorCleanupDeep-20261026/Inventory.csv)。本轮62份候选在解除共用数据依赖后，保留Assets/Packages源码和程序集配置对其类型的引用为0，序列化GUID引用为0。通过Unity AssetDatabase删除脚本及meta。

## 本轮删除范围

- **20份历史Setup/Repair：** 旧大厅、初版游戏循环、港湾/城镇重建、角色导入与动画改版、武器/VFX生成、加载动画烘焙等。产物已经保存；构建路径和角色清单迁出后不再需要其生成代码。完整旧工具仍可从清理前提交1bda6ed2恢复。
- **40份历史专项Validation：** 按旧版章节、商店、手机布局、历次角色/场景改版生成的验收与截图工具，不是打包回调或自动化CI入口。本轮按是否适合持续复用评估，未用“测试失败”作为删除标准；已有历史结果保留在Docs。
- **1份历史预览：** BeachOperationPreview，固定旧章节构图和输出目录的截图脚本。
- **1份Unity模板编辑器：** ReadmeEditor，模板欢迎页和自定义Inspector；游戏资产与打包不依赖它。

部分删除的专项工具含InitializeOnLoadMethod，用于在手工启动PlayMode后续跑旧验收；这些是测试续跑钩子，没有构建后处理职责。游戏的BeachEditorStartup及SDK构建回调保留。Packages和广告SDK源码没有清理。

## 33份保留内容

- **真正的构建/维护工具6份：** BeachAndroidBuild、BeachAdDiagnosticsWindow、BeachButtonLayoutWindow、BeachEditorStartup、BeachChineseFontRepair、BeachKingdomBatchingSetup。
- **SDK平台后处理2份：** Android Gradle依赖注入、iOS Xcode/CocoaPods配置。
- **核心回归22份：** 弹道/命中、构筑、存档/奖励、角色资源和技能、输入跳跃/射击朝向/动画所有权、敌人移动/威胁/任务机制、帧率设置及低血恢复等。具体入口见清单。
- **验证隔离1份：** BeachValidationStorageScope，避免检查污染真实存档。
- **共享辅助2份：** BeachEditorAssets只提供场景路径、角色清单与武器模型路径；BeachValidationUI保留约200行可复用Canvas/指针/排版夹具，替代旧PhoneUI验证类中的公共部分。

打包的三个场景路径不变。既有核心验证和Docs中的实际资产/夹具调用已迁移到共享辅助类，包括刚交付的Figma档案页验证。历史文档中记录的旧安装/验收入口是当时证据，不承诺所有历史脚本可直接重跑。

## 验证结果与已知问题

- Unity2022.3.62f3c1、Android、Edit Mode；共享提取和删除后均完成Unity编译，没有编译错误。
- **344项清理检查通过：** 33份Editor脚本；共享提取完成、删除前记录的202份保留源码/构建配置/场景/SDK/字体文件，在删除及回归后的验证时SHA256保持一致；活动场景、打开场景和dirty状态不变；APK、ARM64 APK、AAB菜单、可调用Build方法及Android SDK后处理仍存在。提交前仅移除新UI辅助文件末尾一个空行，TrimEnd后的文本完全相同，记录见Formatting.txt。
- **公共数据迁移：** 角色slug/id/模型路径与旧读取结果逐项相同；209项输入跳跃、324项射击朝向检查通过。
- **UI夹具迁移：** 复跑308项Figma档案页检查，0失败；新输出放在独立目录，没有覆盖原设计证据。
- **核心检查：** 构筑34、弹道15、存档/迁移/奖励81、Hitscan 27项通过。BeachBuildValidation是游戏内“构筑”验证，不代表APK已构建。
- **存档测试维护：** 清理前实测Economy旧断言要求武器掩码15，忽略了现有铁卫赠专武逻辑。保留全部旧槽位检查并按现行规则精确期待15加铁卫专武位；修正后81项通过，未改存档或奖励运行时。
- **未通过的保留检查：** IslandGameplayValidation在加载战斗环境后仍于“Three tactical roles distributed”失败。该脚本及运行时/Prefab未改动；旧夹具只创建同一敌人，未经过现行EnemySquadCoordinator的按兵种角色分配。此次不改游戏逻辑或删除断言来使其通过，完整记录失败。第一次直接在大厅调用还因缺环境前提失败，已调整调用前提后重测。
- 失败保存在专项记录；最新实时Console为0错误/0警告、compilationFailed=false，命令捕获缓冲另有第一轮的旧状态探测错误。Console为空不代表22份核心回归全部通过，清理结构检查及上述具体通过项分别统计。
- 未进入PlayMode，未重新打包APK/AAB或验证iOS/真机。

独立只读复核未发现待修复问题；证据保存在Docs/Testing/EditorCleanupDeep-20261026。按用户随后要求提交并推送当前分支。
