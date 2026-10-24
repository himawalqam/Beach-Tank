# 玩家反馈验证 · 2026-10-24

基线 fc75fa7a，Unity 2022.3.62f3c1。原始工作区干净；本轮使用现有 CoplayDev MCP 与 Unity CLI，没有安装/更新包或改存档格式。用户补充的手机性能问题继续在 performance-* 中记录。

## 已完成的原始反馈

- **射击转向**：单发协程同帧结束，原 `IsShooting` 无法跨帧驱动身体；蹲姿另有无条件早退。改为复用现有动作计时 `IsFiringAction`，允许蹲姿开火/瞄准转身。未更改射击频率、弹药和相机。
- **任务指导**：从真实任务/阶段推导常驻动作、名称和进度；世界指引显示目标名称与距离；新步骤短暂提示。普通倒计时、血量和拦截数量变化不重复新目标提醒；撤离提示明确要求停留在区域内。
- **海岸商店**：既有控件原位重排为双列补给清单和独立详情区。隐藏整图边框、模糊与旧底板，保留商品插画和交易、确认、试用、配装行为。最终截图为 `Shop-尺寸-类别.png`（0 武器，1 装备，2 委托），使用隔离测试钱包。

## 检查结果

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| 修复前射击转向 | 312 项中 108 项失败 | 12 个真实角色 × 三种朝向，站立单发、蹲姿单发、蹲姿瞄准失败 |
| 修复后射击转向 | 324/324 通过 | combat-regression.txt；增加动作到期释放朝向 |
| Hitscan | 27/27 通过 | combat-regression.txt |
| 武器弹道/真实物理 | 15/15 通过 | combat-regression.txt |
| 任务提示状态/布局 | 306/306 通过 | mission-results.txt；75 阶段、步骤变更、普通进度、四种画幅和两场景引用 |
| 商店真实 Canvas/事件 | 2557/2557 通过 | shop-validation.txt；四种画幅、全部商品、文字、raycast、安全区、购买和取消确认 |
| 存档隔离 | 四个真实存档值前后相同 | shop-validation.txt |

商店主文字/底板的计算对比度：深色正文/纸白 11.92:1、深色正文/货架 10.67:1、纸白/海绿 7.17:1、次要正文/纸白 7.28:1。第一轮实际截图发现旧 LoadoutPaper 遮盖配装底栏，已修复并完成第二轮确认。

## 当前验证边界

`BeachAnimationOwnershipValidation.ValidateImmediateFire()` 仍在旧断言 `arisa/Single Firing keeps configured base pose without advancing time`（源码约 321 行）失败。失败发生在 `PlayShot` 的 Animator 基础姿势检查，尚未进入其弹药循环；该路径不调用本轮修改的 HandleRotation。本轮没有修改 Animator 图或放宽旧断言，不能把它算作通过。

本轮针对原始三项使用隔离 Edit Mode 场景、真实预制体和 Canvas 验证；没有宣称完成手机实玩、触摸手感或 Android 包验证。任务提示专项的完整结果和真实 HUD 图见 mission-*。

## 手机第十三章起掉帧：已查明的场景差异

用户确认发生在手机安装包。`BeachSceneFlow.BattleSceneFor` 在第 13 章切换到 `KingdomBattle`。Android 默认质量为 Balanced（索引 1），与 Editor 当前 HighFidelity（索引 2）不同；调查使用 Balanced 的克隆和既有 `BeachPerformance` 60 FPS 配置，不修改全局质量设置。

`performance-static-before.json` 的源场景盘点：

| 指标 | 海岸 SampleScene | 城镇 KingdomBattle |
| --- | ---: | ---: |
| 活跃 Renderer | 150 | 1798 |
| 源三角面（包含全部 LOD） | 280101 | 约 111.7 万 |
| 投影 Renderer | 83 | 1796 |
| BatchingStatic 标记 | 143 | 0 |
| LODGroup | 0 | 0 |

这能解释城镇显著更高的渲染负担，但不是手机 Profiler 捕获，不能据此断言手机唯一瓶颈。任务提示正常刷新有 0.3 秒节流（`BeachRunController`），不是每帧刷新；没有为此次问题扩展任务状态缓存。

全场景合批曾在隔离预览中验证，因生成网格内存过高被排除。最终已向城镇保存 **693 个**固定、非动画、至多 256 顶点、URP Lit 不透明物件的 BatchingStatic 标记。场景 git diff 仅增加这 693 处标记覆盖；没有其他属性变更。静态合批在构建时处理，不引入运行时 `Combine` 或要求源模型开启 Read/Write。

主代理独立重新读盘的 `Validate()` 通过。`performance-setup.txt` 确认保存前 9332 个组件序列化与 2880 个物体状态不变；`performance-verification.json` 确认 693 个 Renderer 实际合为 **4 份网格缓冲**（不是 4 个 Draw Call），新增 9,776,516 bytes（约 **9.32 MiB**），低于 12 MiB 回归预算。保守保留源 MeshFilter、MeshCollider、SkinnedMeshRenderer 与新缓冲的并集由 18,246,148 升至 28,022,664 bytes。2880 个 Transform、1664 个碰撞网格组件、785 个脚本序列化与 693 份材质绑定相同。两处稳定诊断视角的几何/材质覆盖逐像素相同，另一个自身控制帧不稳定的视角排除。详见 [performance-README.md](performance-README.md)。

性能测量边界：桌面 Intel Iris Xe / D3D11，隔离预览相机，不是手机帧时间。`UnityStats` 在空相机对照中仍返回相同计数，判定为陈旧数据，未用作 Draw Call 改善证据。多轮 `Camera.Render` 代理耗时波动，未报告确定的提速百分比。MeshFilter 去重引用内存差值也不代表进程总内存差值，因为碰撞体和已加载资源仍可能持有原始网格。本机没有可用的 Android adb，未进行连接手机或 APK 构建验收。

## 最终工作区状态

最终 `force/all` 刷新与编译请求结束后，Editor 实际执行返回 `isCompiling=False; scriptCompilationFailed=False; active=Assets/Scenes/BeachMainMenu.unity; dirty=False`，Console error/warning 查询 0 条。`git diff --check` 通过；动态字体缓存未保留改动，包、项目画质配置、NavMesh 和真实存档未改。未提交 Git commit。中途 Editor 外部场景修改弹窗及暂态导入冲突的恢复记录见 editor-recovery.txt。
