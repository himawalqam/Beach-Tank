# 补给模型、护送任务与 UI 修订

日期：2026-09-30。全部操作在 Unity 编辑模式完成，未进入 Play Mode。

## 补给模型

- 急救箱：Proxy Games 的 [Low Poly Medkit 3](https://opengameart.org/content/low-poly-medkit-3)，CC0，166 个三角面。带提手和急救标识，正面朝向玩家生成。
- AmmoBox：DanKit 的 [Poly Haven Ammo Box](https://polyhaven.com/a/ammo_box)，CC0，4,382 个三角面。带锁扣、提手、弹药标识和磨损细节。
- 仅导入所选 FBX、颜色贴图和 OpenGL 法线；Unity 贴图限制为 1024，使用 URP Lit 材质。来源、下载地址和 SHA256 记录在各模型目录的 Source.json。
- Prefab 位于 `Assets/Gameplay/Supplies`，宽度分别为 0.70 米和 0.85 米，带适配模型的 BoxCollider。场景内已有直接引用；普通道具仍可免费领取生命或备弹。

## 护送任务

航线保存在 `Assets/Gameplay/BeachEscortRoutes.asset`，依据现有地形、水面、静态障碍物和可达岸边生成。船体净空半径为 3 米；不依赖随机陆地点位。

| 章节 | 内容 | 船体 / 维修包 | 航线长度（各阶段） |
| --- | --- | --- | --- |
| 9 补给渡航 | 分站转运，每站停留 4 秒并修复 25 船体 | 300 / 3 | 70.6、140.7、72.6 米 |
| 13 幽灵船队 | 每 18 秒包含 12 秒通航窗口，停靠守住泊位 | 300 / 3 | 87.2、172.3、87.7 米 |
| 16 黑沙撤离 | 航速更快，每站接应 6 秒，维修物资更少 | 360 / 2 | 102.2、200.1、100.4 米 |
| 24 风暴救援 | 低于 30% 船体后减速，最后阶段保留首领战 | 420 / 3 | 118.1、231.3 米；第三阶段首领 |

- 岸边有接船与停靠标记，HUD 指向对应岸边位置。离队时船等待，靠近后继续。
- 接船后，附近水路敌人改为攻击船体；船边拦截者阻止推进和停靠计时。阶段结束后恢复敌人的玩家目标。
- 船上方显示耐久条。靠近按 E 或点击交互按钮使用维修包，每包恢复 60，冷却 6 秒；受击后需等 2 秒。
- 玩家误射不伤害救援船。船体归零时显示护送失败原因。
- 任务计时和移动由战斗阶段驱动；暂停、补给确认、广告和玩家复活选择期间均冻结。

## UI 与光束

- HUD 使用深色渐变底板、亮边、底部阴影；菜单与按钮增加明暗层次。
- 所有 RectTransform 的 Scale 为 1，CanvasScaler 的原有设置保留。长任务文案通过字体尺寸适配宽度，交互说明只在可交互时显示。
- 进入光束可见圆环范围（1.2 米）自动打开广告补给确认页；附近仍可按 E 打开。只有点击补给项才调用广告请求。
- 每个光束只触发一次；离开确认页后，仍按原有 60–90 秒刷新间隔安排下次补给，首次等待 45 秒。
- 原有 Editor / Windows 模拟完整观看功能保留，真实广告 SDK 仍为占位实现。

## 编辑模式检查

- Unity 编译完成，最终 Console：0 错误、0 警告。
- 11 条航线、1,976 个水路采样点：0 个不安全水路点，0 个不安全岸边引导点。
- 已加载场景：0 个缺失脚本，0 个 Scale 非 1 的 UI；补给 Prefab、航线和标记材质引用已设置。
- 中文字体已重新裁剪并生成 847 个字形，原有字体 GUID 保留。
- 模型实物、HUD 与广告确认页已在编辑模式渲染查看；临时预览对象已移除。
- 没有执行游戏运行测试或构建。碰光束、敌人攻击船体、维修、停靠、沉没、复活衔接及难度需要用户实测。

预览与检查记录：

- `Previews/RevisedSupplyModels.png`
- `Previews/RevisedDepthHUD.png`
- `Previews/RevisedSupplyConfirmation.png`
- `Previews/RevisedEscortRoutes.png`
- `EscortRevisionValidation.json`

编辑工具：`Assets/Scripts/Editor/BeachEscortRevisionSetup.cs`。地形或水面改变后需重新生成航线；其入口检查禁止在 Play Mode 调用。
