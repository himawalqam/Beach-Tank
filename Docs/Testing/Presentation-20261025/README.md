# 海岸界面与特效修订 · 2026-10-25

后续收藏按钮/大厅配装迭代的完整回归仍为 7739/7739；当前复跑日志及最新截图位于 `../LobbyLoadout-20261025/Regression/`。本目录 `all-validation.txt` 在后续复跑时因用户正在查看的 PNG 被映射锁中断，原通过结果保存在 `final-ui-cli.json`；中断说明见后续 README。

基线 `4f8cdbd15d4b58d2d37d140f23a803873e601569`，开始时工作区干净。通过项目已有 CoplayDev MCP 和 Unity CLI 连接 Unity 2022.3.62f3c1；当前目标平台为 Android。未安装/更新包，未修改场景、预制体、关卡配置、画质设置或真实存档。

## 实际改动

- 商店：海军蓝顶栏、暖纸货架、独立海绿详情区；恢复现有物品图、货币图标和统一按钮层级，明确选中、已装备、价格和试用。所有交易方法与存档格式保持原有实现。
- 收藏：放大角色立绘，名称、状态、能力分区，简化页头与操作区；修正按目录索引定位到实际卡片。角色档案放大立绘并整理介绍、技能和建议，移除重叠的旧装饰标题/分隔线。
- 章节：五幕进度、章节编号、当前/解锁/重玩状态；最后一页改用准确页码，避免将实际 23–25 章错误标成 25–25。
- 战斗表现：完整且线宽稳定的危险边界，跟踪/锁定不同预警；分层冲击波、电弧亮芯和余辉；八种首领特效加入少量不同形状的轨迹。冰霜使用合并晶簇与软化地面边缘，护盾使用透明网格，技能旋转保留原倾角，所有自有材质按时淡出。

## 已执行验证

| 验证 | 结果 | 证据 |
| --- | --- | --- |
| 真实 Canvas / 字形边界 / GraphicRaycaster / 指针事件 / 解锁与购买取消 | **7739/7739**，四尺寸，24 张图 | `all-validation.txt`, `final-ui-cli.json` |
| 角色档案、解锁选择、返回及文字 | **145 项、252 标签通过**，四尺寸 | `dossier-final.txt`，两张 After-Dossier 图 |
| 特效边界、子层淡出、倾角、复用与取消 | **28/28** | `final-vfx-cli.json` |
| 射线命中 | **27/27** | `combat-regression.txt` |
| 武器弹道 / 真实临时场景物理 | **15/15** | `combat-regression.txt` |
| 全部 18 类特效、73 实例上限、饱和/取消与 Shader | **24/24** | `combat-regression.txt` |
| 游戏规则源码对照 | **23 个权威文件逐字节未改** | `gameplay-source-invariants.json` |
| Play Mode 实际动态特效烟测 | 帧数推进；25 轮触发；9/73 实例；无报错；存档一致 | `playmode-smoke.txt`, `PlayMode-Vfx.png` |
| 首领、陷阱和角色技能的实际资源/调用截图 | **17 张分阶段图** | `Vfx/CaptureNotes.txt` |
| 最终 Unity 编译 / Console | 编译成功，0 Error，2 条原有 CS0414 | PlayerCombat.aimDamageBonus / BeachRewardedAds.nativeLoadTimeout |
| 差异完整性 | `git diff --check` 通过 | 最终终端检查 |

四尺寸：1600×900、960×540、2400×1080、1440×1080；包含非对称安全区。验证钱包使用内存副本，完整 UI 矩阵确认四个真实 PlayerPrefs 值与键存在性前后相同。Play Mode 使用无菜单/存档脚本的临时中性地面场景，结束后恢复 `BeachMainMenu`、退出播放、恢复原 `runInBackground=false`；原自动 tick 已启用，保持不变。主场景最终 clean，`isCompiling=false`、`scriptCompilationFailed=false`。

## 明确保留的失败与边界

旧 `BeachShopValidation.Run()` 停在 `Independent v7 fixture migrates four masteries without granting fifth weapon`；旧 `BeachEconomyValidation.Run()` 停在 `All old inventory slots preserved`。这两项涉及已存在的铁卫赠枪/旧库存迁移断言，本轮没有修改对应经济、库存与存档源码或放宽测试。实际购买、取消确认和钱包隔离通过本次真实 UI 专项验证。完整失败输出保留在 `combat-regression.txt` 和 `final-combat-cli.json`，不宣称旧套件全绿。

修订初期实际复现了 10 项特效问题。首次 UI 导入查出旧货币图标为空节点，之后修复；小屏触控高度、Tactical 字形外伸与角色档案旧装饰重叠均由真实验证/截图发现并修复。`shop-baseline.txt` 为旧程序集的功能基线；最终以 `all-validation.txt`、`dossier-final.txt` 为准。

`Vfx/Compare-*` 左侧为同一原始特效 Prefab，右侧为当前实际池化入口，使用相同粒子种子与 0.24 秒采样。角色技能图使用真实 TryActivate/Tick 和临时导航地面。它们是编辑器分阶段截图；Play Mode 图也只是隔离表现烟测。**未进行 Android APK 构建、手机实玩、真机 Profiler 或全战役通关验证**，不能据此承诺手机帧率/通关难度。没有新增震屏或改变伤害、弹药、冷却、攻击预警时长、命中半径；危险范围仍由原游戏逻辑决定。

## 可复现工具

外置探针均在本目录，不放入 Assets，避免增加项目 Editor 代码。使用 `unity command run_script --caller plugin --skill unity-build-validation --file <probe.cs> --entry <Type.Run> --format json`。UI 主入口为 `PresentationValidation20261025.Run`；VFX 为 `CombatPresentationProbe.Run`；表现截图为 `CombatPresentationCapture.Run`；战斗回归为 `PresentationCombatRegression.Run`。Play Mode 探针需按 Prepare/Begin/End/Restore 顺序驱动现有 Editor，仅供隔离视觉验证。
