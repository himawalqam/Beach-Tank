# 背景候选与通讯提示调整

Reference 为实际 Unity 场景取景，Handpaint 为参考同场景后用内置 image_gen 生成的手绘候选；Preview 为临时主页副本叠加角色与现有 UI 的效果。

用户选定两张手绘后，已导入 Assets/UI/Beach/BeachLobbyCourtyard-Handpaint.png 与 BeachLobbyKingdom-Handpaint.png，并在 BeachMainMenu 绑定。Render 按当前选择的出击章节切换：1–14 庭院，15–25 城墙村落。旧背景保留。Final-Chapter14/15 为正式绑定后效果。

切换验证：通过实际章节按钮回调，检查 1、14、15、25 及回到 14 的背景、选择结果与关闭状态，960×540 / 1440×1080 共 30 项通过。未写入真实存档。执行体见 ValidateBackgroundSwitch.cs。

- Reference-SampleScene / Handpaint-Asian：青瓦木构庭院。
- Reference-KingdomBattle / Handpaint-Kingdom：城墙与茅草木屋村落。

通讯提示纳入顶部任务卡，预留 92 单位高度与间距，支持换行。护送、首领及反馈随卡片高度下移；6 秒通讯提示结束后沿用任务栏的平滑收起。

验证：3 种画幅 × 75 条通讯 × 教学提示开关 × 单护送/护送首领同时出现，5862 项检查通过。检查提示换行、任务卡容纳、与任务文字及血条和反馈的矩形不重叠、结束后恢复高度。截图为 Edit Mode 人工组合状态，不代表完整实玩。未进入 PlayMode 或打包。

载入两个场景进行预览时 Console 有 Terrain 邻接 heightmap 分辨率不同的引擎提示，未修改地形；本次没有 C# 编译错误。临时战斗场景已关闭，用户已有字体缓存保留。

手绘候选生成提示词见 Prompts.txt，使用内置 image_gen。背景候选的建筑来源为项目实际的 SampleScene 与 KingdomBattle。
