# Editor 工具清理评估

> 本文是第一轮记录。用户要求继续精简后的最终状态为33份，见[第二轮最终报告](EditorToolsDeepCleanup-20261026.md)。

## 结论

Assets下共119份Editor C#：116份项目自有工具、2份广告SDK构建回调、1份Unity模板Readme编辑器。本轮删除26份自有脚本及对应meta，剩余93份；删除源代码8401行，连同meta共8687行。没有新增Assets下的Editor脚本。

删除依据是用途已完成、没有保留源码依赖且没有序列化引用，而不是文件名中带Setup或不参与游戏运行。没有执行任何旧安装器，也没有删除它们已经生成的场景、Prefab、动画、音频或图片。

完整116份自有脚本的分类、依赖与处置原因见[评估清单](../Testing/EditorCleanup-20261026/Inventory.csv)。

## 删除清单

以下除McpPythonDebug外均位于Assets/Scripts/Editor；对应meta同步删除。

| 脚本 | 删除原因 |
| --- | --- |
| Assets/Editor/McpPythonDebug | 写死本机Python路径的一次性MCP排障工具，现有桥接已工作 |
| BeachChapterOperationValidation | 仅转发BeachOperationV2Validation.Run的旧兼容别名，后者保留 |
| BeachAbilityUISetup | 已执行的技能能量条安装器，现有场景已保存 |
| BeachAdventureSetup | 旧冒险循环及资源安装器，运行时代码与资产已独立存在 |
| BeachBossFeedbackSetup | 旧首领反馈素材批处理，已产出资源；没有保留方调用 |
| BeachChapterMenuSetup | 早期章节选择界面安装器，现有章节界面已序列化 |
| BeachCharacterTownRevisionSetup | 历史角色恢复与场景装饰裁剪，已完成的专项改版 |
| BeachCoastShopPresentationSetup | 商店旧版换肤与模糊背景批处理，已被后续表现迭代 |
| BeachCombatRevisionSetup | 历史战斗UI及敌人创建批处理，依赖的旧UI修复一并清理 |
| BeachControlsRevisionSetup | 已应用的操作和字号改版，不再作为当前布局维护入口 |
| BeachEscortRevisionSetup | 已保存到资产的护送专项安装，未被构建或保留工具调用 |
| BeachFrameRateSetup | 已完成的帧率按钮创建/连线及旧布局安装；帧率运行时和验证保留 |
| BeachHarborSetup | 早期港湾场景布置安装器，历史环境生成入口 |
| BeachIdentityAudioSetup | 已完成的角色表现和音频连线，实际资产与验证保留 |
| BeachMissionFlowSetup | 旧任务/检查点整合安装器，场景和运行时已存在 |
| BeachMobileReleaseSetup | 已完成的移动发布/广告场景安装；真正的构建脚本及SDK回调保留 |
| BeachMobileUISetup | 旧移动端UI换肤安装，后续页面已经多次改版 |
| BeachPolishSetup | 历史角色/设置页表现改版，当前配置已保存 |
| BeachShopLedgerSetup | 商店旧版账本换肤，当前商店运行时与资产保留 |
| BeachSupplySetup | 早期补给与插画UI安装器，实际补给逻辑和验证保留 |
| BeachTacticalEnemySetup | 已执行的战术敌人批量安装，其唯一工具依赖一并清理 |
| BeachUIVariantSetup | 已完成的旧装饰变体批处理 |
| BeachWeaponModelSetup | 旧武器模型整合安装器，现有模型及仍被使用的武器工具保留 |
| BeachPhoneUISetup | 历史手机/摇杆布局安装，仅被本轮删除的旧UI工具调用 |
| BeachUIRepair | 旧版全局UI布局重写，唯一调用方是本轮删除的战斗改版工具 |
| BeachEnemyWaterSetup | 旧敌人/水面表现安装，其保留方调用为零；当前敌人验证保留 |

## 保留判断

- **打包必需：** BeachAndroidBuild保留APK、ARM64 APK、AAB、开发版开关及配置；DirichletGradlePostProcessor和DirichletAdIOSPostProcessor保留SDK依赖注入与平台后处理。
- **打包间接依赖：** BeachHubSetup、BeachKingdomTownSetup仍提供构建场景路径；本轮不拆改这些依赖。
- **持续编辑工具：** Button Layout Editor、Ad Diagnostics、BeachChineseFontRepair、BeachEditorStartup和BeachKingdomBatchingSetup保留。Assets/Editor/ThirdPartyLicenseSources也保留。
- **角色/动画与素材工具：** 仍存在Sources、BakedBounds、ModelPath、Bind等真实调用，保留UserCharacters、StylizedGun、Rifle、ArmOnly、NativeAnimation等整条依赖链及其基础工具。
- **回归与预览：** 保留62份Validation、存档隔离工具和静态预览。BeachBuildValidation验证的是游戏内“构筑”，不是Android打包，不因名称误判其用途。

剩余90份自有脚本分为22份Setup/Repair、62份Validation和6份其他工具。部分旧验证存在先前已经记录的陈旧断言；本轮没有借清理掩盖这些失败，也没有声称62份全部通过。历史Docs中的旧入口名称作为当时证据保留，若需要重现旧安装过程，可从清理前提交1bda6ed2恢复工具。

## 验证

- 清理前工作区干净；Unity2022.3.62f3c1，Android目标，Edit Mode。
- 删除集合外Assets/Packages C#、程序集配置与工具配置无候选类型调用；候选脚本GUID在场景、Prefab、asset、controller、动画和时间轴中无引用。
- 通过AssetDatabase批量删除26份脚本及meta，Unity完成重编译，实时Console为0错误、0警告，compilationFailed=false。
- **327项清理检查通过：** 删除类型不再进入项目Editor程序集；257份保留代码、SDK回调、构建配置与三个场景SHA256不变；APK/AAB菜单和Android SDK构建回调仍存在；打开场景、活动场景和dirty状态不变。
- **34项构筑逻辑、15项真实Unity物理弹道检查通过。** 使用临时附加场景，结束后再次核对场景与受保护文件未变。
- 未进入PlayMode，未生成APK/AAB，未验证iOS构建。本轮保留打包入口不等于已经重新打包成功。
- 独立只读复核未发现待修复问题，再次确认删除范围、调用/GUID、构建依赖及257份文件哈希；未额外操作Unity状态。
- 连接探测曾误用不存在的status命令，产生一条工具调用错误；已改用editor_status。没有手动清Console；重编译后实时Console为零，捕获缓冲仍保留该历史记录。

原始清单、哈希基线及执行结果保存在Docs/Testing/EditorCleanup-20261026。
