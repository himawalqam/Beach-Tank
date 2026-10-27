# 海岸提示、商店与图标验证

Unity 2022.3.62f3c1；全程Edit Mode，未进入PlayMode、打包或真机测试。

## 实际结果

- `shop-validation.txt`：2703项通过，0失败。复用既有隔离钱包与Canvas夹具，检查1600×900、960×540、2400×1080、1440×1080三分类所有商品的真实GraphicRaycaster/指针选择、名称价格排版、按钮边界、金币购买、海晶确认与取消、返回和重复打开。12张实际Canvas截图。
- `hud-validation.txt`：1528项通过，0失败。四画幅遍历25章×3阶段的初始真实Prompt文案，检查标题/动作/指导的字符边界、任务条安全区、指导与章节记忆互斥显示、收起高度、首领/护送/目标指针避让，以及无目标指针时最近尾敌方位仍保留。8张Canvas截图。
- `scene-references.txt`：两战斗场景各0丢失脚本、0破损序列化对象引用。章节记忆与阶段提醒已自动配置CanvasGroup，纯显示且不阻挡点击。大厅新图集引用已通过Editor绑定。
- Unity实际重新编译完成，Console 0错误；2条既有CS0414警告（PlayerCombat.aimDamageBonus、BeachRewardedAds.nativeLoadTimeout）。最终大厅场景clean，只有一个已载入场景，Play关闭。
- `git diff --check`通过；原有`mikeIdle.png`修改保留。预览引发的3份动态字体缓存变化已恢复，未作为本次字体资产修改交付。

## 复现与边界

`run-shop.cs`与`hud.cs`为Unity MCP Execute Code方法体，不放入Assets。`run-shop.cs`编译并复用`Docs/Testing/Presentation-20261025/presentation-validation.cs`，仅重定向类型名和本次输出目录；使用`/nostdlib`及Unity实际加载的Mono/Unity引用，避免Windows系统mscorlib与Unity Mono重复定义。

HUD探针在隔离对象上设置实际任务定义与视图输入，验证显示，不生成关卡敌人或运行任务逻辑。场景背景为原场景当前静态状态，角色不代表一次真实实玩。试用入口只验证可达与布局，不执行试用场景跳转；未声称广告、触控手感、帧率或战役实玩已测。HUD覆盖初始任务文案及最近敌人分支，不代表所有中途任务状态逐帧验证。

源码独立审查发现并修复一项P2：有任务Prompt但没有目标标记时，仍需要保留最近敌人的方向与距离。新专项已检查有/无标记两个分支；其他审查范围无重要问题。

图标源为`Docs/Art/CoastalKit-20261027/icons.svg`，`export.cjs`用现有sharp导出1024×1024图集及两张九宫格平面底图，无图片生成模型、无新第三方依赖。原图集保留。
