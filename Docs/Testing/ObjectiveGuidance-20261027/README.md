# 当前一步任务指引：实现与验证

## Git存档点

开始本轮产品改动前，按用户要求提交并推送了原版本到origin/cleanup-branch：`2dfd1953`，提交说明`Polish coastal shop icons and battle objective presentation`，23份LFS对象上传成功。当前目录记录的是此提交之后的新改动，尚未再次提交或推送。

## 实现

- 商品选中项使用海绿底与1.5参考单位砂金色细边，未选中项保留低对比轮廓，无发光或缩放。
- 任务条移至中上，最大664×112参考单位；4:3会收窄并为右侧钱包留空。主动作36号、最低30号，进度独立一行，阶段号仅保留1/3。长互动句只在HUD缩短，暂停页保留完整动作。
- 必需教学可再占一个短行；普通入场长文与章节记忆不再扩大HUD。真实进度、倒计时、无目标标记时的尾敌方向和距离均保留。
- 暂停页显示当前动作、进度、完成方法和当前机制说明。帮助来自实际Mission/Task/Operation及携带/撤离状态，首领特殊机制从原UpdateGuidance输入保留，不因HUD收简而消失。
- 暂无任务时清理上一阶段暂停标题，并隐藏会与说明重叠的战役徽章。两份战斗场景已通过Editor保存中上布局，无需手工绑定。

## 证据

| 记录 | 结果 | 实际范围 |
|---|---:|---|
| guidance-logic.txt | 50通过 / 0失败 | 各任务/操作类型的说明、拾取到搬运、点击到按住、撤离启动完成、药箱/通信官/主网选择状态 |
| hud-validation.txt | 3052通过 / 0失败 | 四画幅×75阶段初始HUD与暂停文字；全部操作类型；任务中途状态；教学可见/普通长文收起；4类首领机制保留；尾敌方位；安全区/指针/首领/护送避让；暂无任务时暂停兜底 |
| shop-validation.txt | 2703通过 / 0失败 | 四画幅三分类、真实商品选择与射线命中、文字边界、金币交易、海晶确认/取消、返回和重复打开 |
| scene-references.txt | 两场景均0丢脚本 / 0破损引用 | SampleScene、KingdomBattle |
| final-state.txt | Edit Mode、未编译中、大厅clean | 一个加载场景，未进入PlayMode |

共24张实际Canvas截图：12张商店，4张任务条，4张首领/护送并存的紧凑HUD，4张暂停任务说明。

Unity实际编译完成，Console 0错误，2条已有CS0414（PlayerCombat.aimDamageBonus、BeachRewardedAds.nativeLoadTimeout）。字体预览生成的动态缓存不纳入交付。

## 失败与修复记录

- 新说明实现前，反射检查确认ObjectiveHelp缺失；实现后50项说明检查通过。
- 4:3初检发现10条长动作句换行溢出；HUD改为简短的动作和对象，暂停保留完整原文。扩展操作/中途状态又发现主网、联动和撤离完成句过长，已缩短并通过。
- 独立只读审查发现首领Mechanic会随Guidance隐藏；暂停页接入未过期丢弃的原始guidanceSource，4种机制文本在四画幅验证完整显示。
- 暂无任务时标题残留与战役徽章重叠的8项断言先失败，统一暂停兜底后全部通过。

外置探针`guidance-logic.cs`、`hud.cs`、`run-shop.cs`通过Unity MCP Execute Code在内存中编译执行，不放入Assets。商店复用前一轮隔离测试，并将输出重定向到本目录，未覆盖旧记录。未把单元/静态排版检查等同于实玩。

## 验证边界

全程Edit Mode；未PlayMode、APK、真机、Profiler或真人新手测试。本轮证明信息与状态匹配、可排版和现有交易可操作，不能证明玩家理解率或手机上实际阅读体验已经改善。HUD探针使用隔离任务字段/定义，不模拟敌人AI和完整关卡时序。

网络参考及设计取舍见`Docs/Design/ObjectiveGuidance-20261027.md`；UIAudit见同目录`UIAudit.md`。
