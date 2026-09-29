# UI、Console 与桌面测试修正

日期：2026-09-29。Unity 2022.3.62f3c1，当前工作分支 cleanup-branch。

## 布局

- 在 BeachMainMenu 和 SampleScene 的既有层级上修改 RectTransform，保留对象及引用。
- 主菜单、章节页、角色页、操作布局页及广告、强化、暂停、结算、补给面板采用比例锚点。章节和补给卡片按可见数量排布。
- 战斗 HUD 的任务文字区域加高，Boss 信息放在其下方；金币、暂停、生命、弹药、操作按钮及补给入口各自留出空间。补给提示增加深色底板。
- 自定义操作布局使用父 RectTransform 的归一化锚点，保存的个人布局继续有效。
- 场景修改前的副本保存在 Temp/CodexUI/SceneBackups；首次备份不被后续修正覆盖。
- Tools/Beach Game/Repair UI Layout 可重新应用这些布局设置，仅支持 Edit Mode。

## 当前 Console 问题

基线记录为 87 条 TMP 中文缺字警告，以及 3 条 TerrainPalmTree 的 Soft Occlusion 着色器错误。

- 从官方 Noto Sans CJK SC 源字体重新生成 823 字符子集，原位更新 BeachSansSubset 和 BeachSans，保留 GUID、OFL 许可及场景字体引用。静态图集扩为 2048×2048。
- 将 37 个绘制棕榈实例转成同位置、朝向、缩放和色调的网格 prefab 实例，颜色由 BeachPalmTint 持久保存。
- 战斗场景使用独立 BeachArenaTerrain 数据，TerrainCollider 引用同步更新。原 New Terrain 数据及其 37 个实例保留；没有重新烘焙 NavMesh。
- MCP for Unity 10.0.0 通过 Unity Package Manager 嵌入项目。修正关闭连接时的取消检查、异步 Socket 引用以及接收/心跳循环的取消分支，正常重载不再报告未初始化 Socket；连接有效期间的真实异常仍保留诊断。说明位于 Packages/com.coplaydev.unity-mcp/PATCHES.md。

## 广告与桌面能力

- 波间强化直接选择，不再每波要求看广告。
- 补给光束和缺弹不再自动打开面板。靠近补给后，点击“领取补给”，或在电脑上按 E，才打开选择页；再主动选择一项奖励才显示广告面板。
- 正常首个补给延迟 45 秒，后续间隔 60—90 秒。缺弹可以提前出现首个光束，但不会绕过领取或跳过后的冷却。
- Editor 和 WindowsPlayer 都可选择全部 25 章，不因查看或选择而改写正式章节解锁进度。
- 两个平台都显示“模拟完整观看”。完整模拟发奖一次，关闭或取消不发奖；其他平台仍保留原广告桥接行为。

## 检查范围

- 全程没有进入 Play Mode，没有运行战斗、平台构建或游戏运行测试。
- Unity 脚本编译检查；823 字符覆盖检查没有缺字。
- 37 个网格树实例的位置、缩放与原数据差值为零；原树数据保留。
- 146 个可展示按钮/文本区域在 1920×1080、1024×768、2560×1080、1080×1920 下的锚点边界计算没有越出画面。此检查不等同于真机安全区或运行时验证。
- 在 Edit Mode 渲染查看主菜单、章节页、广告面板和战斗 HUD；临时预览状态已恢复，编辑器返回 BeachMainMenu。
- 在 Edit Mode 检查 MCP 取消后的发送、接收以及有效连接的错误分支，三项结果符合预期；再次脚本重载后，最终 Console 为 0 条错误、0 条警告，编辑器未编译且 Play Mode 关闭。

用户后续检查：Editor 与 Windows 中选择第 25 章；广告完整模拟、取消及重复点击；靠近补给按 E 或点击领取；波间直接强化；不同窗口比例和自定义操作布局。
