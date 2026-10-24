# 第 13 章手机掉帧调查与受限静态合批

2026-10-24，Unity 2022.3.62f3c1。用户反馈发生在手机安装包；未提供机型，当前环境没有可用 adb，因此没有手机 CPU/GPU 帧耗时或 FPS 数据。本轮先量化场景变化，再在临时 PreviewScene 中只改变静态合批这一因素，最后限制改动范围。

## 可定位的场景差异

`BeachSceneFlow.BattleSceneFor(chapter)` 在 `chapter >= 13` 时从 `SampleScene` 切换到 `KingdomBattle`，与用户反馈的起点吻合。后者保留原始 Medieval Kingdom demo 的布局、地形、光照、相机与后处理。静态场景清点结果见 `performance-static-before.json`，采集程序为 `performance-inspect.cs`。

| 已启用对象的源数据 | SampleScene | KingdomBattle |
| --- | ---: | ---: |
| 活动 Renderer | 150 | 1,798 |
| 源三角形（所有作者放置网格，不等于当帧提交） | 280,101 | 1,116,926 |
| 阴影投射 Renderer | 83 | 1,796 |
| MeshCollider | 44 | 1,663 |
| MeshCollider 源三角形 | 15,972 | 1,021,976 |
| LODGroup | 0 | 0 |
| 初始 BatchingStatic Renderer | 143 | 0 |
| 材质 | 24 | 32 |

Kingdom 的四个固定观察点有 1,545 / 1,277 / 1,072 / 648 个 Renderer 与视锥相交；这个数字不包含深度遮挡判断，不是 draw call 统计。两场景 `m_OcclusionCullingData` 都为空。Kingdom 存在 186 组重复网格及材质组合、合计 1,640 个 Renderer，却完全未标记静态合批，是本轮有明确证据且可保持玩法与外观的改进点。

Kingdom 地形为 1025 高度图、1000×600×1000 范围、未开启 instanced terrain、basemap distance 6655；Sample 的活动海岸地形为 257 高度图、200×24×200、instanced terrain、basemap distance 110。Kingdom 有水面/草 Shader Graph 和两个引用同一配置的全局 Volume；两个 Volume 不等于多渲染一遍画面。脚本清单的额外环境行为主要是四个 Rotator；没有证据表明第 13 章新增了普遍的逐帧脚本循环。较多碰撞体只说明需要手机物理 Profiler 继续定位，不等于它们全部每帧窄相碰撞。

因此，场景复杂度跃升已确认；手机到底受 CPU 提交、GPU 阴影/地形/后处理还是物理约束，尚不能由静态清点确定。本轮不改变地形、阴影、遮挡数据、碰撞或数量。

## 测量预算与弃用指标

Android 默认是 `Balanced`（index 1），运行中的 Editor 是 `High Fidelity`（index 2）。A/B 没有沿用 Editor 高保真：临时克隆 `URP-Balanced.asset`，调用 `BeachPerformance.ConfigureMobilePipeline(clone, source, 60)`，得到 render scale 1、shadow distance 40、单级 1024 阴影、无 MSAA、SRP Batcher 开启。源 URP 与全局画质设置没有保存改动。

`performance-batching.cs` 在临时 PreviewScene 内依次采集基线、只改变静态合批后的三视角；960×540、4 次预热、7 次同步 `Camera.Render` 取中位数，GPU readback 单独计时。该实验运行于 Intel Iris Xe / D3D11 Editor。最新提交代理时间分别从 5.19 / 6.47 / 4.79 ms 变为 8.09 / 8.57 / 4.17 ms；前一轮的方向也不同。这些数值受 Editor、驱动、预热与同步影响，不能据此宣称确定提速或换算手机 FPS。

`UnityStats` 在有物体和空相机后均返回 21 draws / 786 triangles，显然不对应本次同步渲染；已弃用其 draw-call/batch/triangle 数值。保留原始 probe 供核查，最终以 `Renderer.isPartOfStaticBatch` 和实际生成的组合 Mesh 为机制验证。

## 范围与内存取舍

全量合批实验已拒绝：1,760 个 Renderer 成功组合，但去重后的 MeshFilter 引用内存从约 15.8 MB 升到 132.7 MB。这个差值不是进程总内存，也没有包含仍被 MeshCollider 等保留的源网格，但已足以说明全量方案不适合本轮手机优化。

最终规则仅选择非玩家根下、启用且活动、源网格 **不超过 256 顶点**、所有材质为不透明 URP/Lit 的 MeshRenderer；排除 Animator、Animation、Rigidbody 的后代，排除所有脚本祖先，唯一允许静态作者标记 `NavMeshModifier`。因此四个 Rotator、角色、Gameplay 移动节点、水面/草和较大建筑均不会被标记。候选数为 693；不改导入器，也不需要开启 Read/Write。

实现仅 OR `StaticEditorFlags.BatchingStatic`，保留每个物体的其他标记，在构建阶段由 Unity 合批；不新增运行时合批组件。Android static batching 原本已开启，setup 只验证它。运行时 Renderer 数仍保持原数，物体剔除边界也保留；这并不妨碍它们共享组合缓冲。

最终 `performance-verify.cs` 从保存后的场景重新验证：**693 个 Renderer 实际静态合批，生成 4 个 combined Mesh，合计 9,776,516 bytes（9.32 MiB）**，低于回归预算 12 MiB。这 4 个网格分别包含 39,963 / 31,178 / 3,300 / 2,234 顶点；4 个网格不等于 4 个 draw call，仍有多个材质与 submesh。

| PreviewScene 中独立 Mesh 对象的 Profiler 引用口径 | bytes |
| --- | ---: |
| 合批前去重 MeshFilter 引用 | 15,777,408 |
| 合批后去重 MeshFilter 引用 | 24,242,464 |
| MeshFilter 引用差值（不表示总增量） | 8,465,056 |
| 原 MeshFilter + MeshCollider + SkinnedMeshRenderer 并集，199 个 Mesh | 18,246,148 |
| 保守保留全部原网格，再加入 4 个 combined Mesh | 28,022,664 |
| 新生成 combined Mesh 的全部字节 | 9,776,516 |

具体数据见 `performance-verification.json`。较小的 MeshFilter 差值没有计入仍被碰撞体/资源保留的原网格，**不能作为总内存增量**；新生成 combined Mesh 的全部字节才是本轮独立计量的额外网格缓冲代理。这仍不是进程峰值、APK 体积或手机内存：驱动副本、构建剥离和临时构建开销须设备/构建测量。

## 视觉与玩法验证

保留三视角原始着色截图 `performance-before-view*.png` / `performance-after-view*.png`。原始场景含随时间变化的水、草、阴影和后处理，不能将两张截图的任何差异都归因于合批。

另做临时诊断捕获：使用同 BaseMap、UV、BaseColor、裁切参数的无光照材质，暂时隐藏水/草并关闭后处理/抖动，只用来核查不变的几何、材质绑定与覆盖关系；这些变化从未保存。`performance-static-before/after-view1.png` 与 `view2.png` 的各自重复控制帧差异为 **0 像素**，合批前后也为 **0 像素**。view0 的基线重复控制自身已有 54,066 像素变化，因此该视角排除于精确视觉结论。不能将诊断图的零差异称为所有原始着色效果逐像素一致。

setup 在保存前确认 **9,332 个 Component 序列化与 2,880 个物体状态不变**，只保存 `KingdomBattle`；其他打开场景的活动/dirty 状态保持，不使用 `AssetDatabase.SaveAssets`。磁盘规则回归在应用前准确失败，应用后通过；重复应用新增标记为 **0**。另从磁盘重新打开 PreviewScene，核对所有静态标记恰等于安全候选集合，再临时实际组合：2,880 个 transform、1,664 个 MeshCollider（含 inactive，故比活动清单多 1）、785 个脚本序列化、693 组材质绑定均不变。导航/路线/Gameplay 数据没有修改。详见 `performance-setup.txt` 与 `performance-verification.json`。

场景 Git 差异为增加 3,465 行、删除 0 行，即 693 组 `m_StaticEditorFlags = 4` 的 Prefab override；没有其他场景内容变化。ProjectSettings 与源 URP asset 无差异。

## 复跑入口与手机验证边界

- 应用/幂等 setup：菜单 `Tools > Beach > Apply Small Town Prop Batching`，或 `BeachKingdomBatchingSetup.Run()`。应在 Idle Edit Mode、KingdomBattle 未打开时运行。
- 磁盘规则回归：`BeachKingdomBatchingSetup.Validate()`。该入口应在应用前报告静态集合不匹配、应用后通过。
- 完整引用内存和机制回归：将 `performance-verify.cs` 作为 C# 方法体交给 Unity MCP `execute_code` / Unity CLI `eval`；只打开临时 PreviewScene，额外 combined Mesh 预算 12 MiB。
- A/B 原始方法体：`performance-batching.cs`；原始 inventory：`performance-inspect.cs`。它们不进入 Play、不写存档、不改活动场景。

本轮不包含 Android 构建或手机实测。下一步需在同一机型、同一分辨率/帧率设置与相近温度下，对第 12/13 章相同路径的首次进入及稳定游玩采集 Main Thread、Render Thread、GPU frame time、GC 与内存；再判断本轮减少重复提交准备的机制是否转化为收益，以及剩余瓶颈。本地 Editor 的代理时间和内存数字不会作为手机提升承诺。
