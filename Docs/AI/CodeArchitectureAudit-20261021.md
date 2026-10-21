# 代码架构、规范与维护性审查

2026-10-21，基线 `d2b22fb7`。Unity 2022.3.62f3c1 / URP 14.0.12 / Android。

本轮审查不实施全项目重构、不删除遗留代码、不安装第三方包。唯一业务变更是用户确认的 Baka 超载与售价调整，验证记录见 `Docs/Testing/BakaOverclock-20261021/`。此前触控第一阶段仍停留在检查与计划阶段。

## 总体判断

**已有项目自己的业务架构，值得继续沿用；还没有形成完整、自动约束的架构与编码规范。** 不需要为了“有框架”另装大型框架。主要维护成本来自大协调类共享状态、规则与说明分散、旧工具预期过期，以及少量未清理入口。

全量统计 `Assets/Scripts`：153 个运行时文件，17,145 行；111 个 Editor 文件，19,499 行。统计排除项目外生成目录和第三方包。重点阅读了流程、经济/存储、角色技能、输入/武器、任务 partial、敌人生成/生命周期、相关验证工具及序列化引用。不是对全部 264 个文件逐行审计，也不是完整静态分析器扫描。

## 已有的框架与设计思路

| 边界 | 当前实现 | 评价 |
| --- | --- | --- |
| 流程状态 | `BeachRunModel` 的 Phase 与显式转换方法 | 有有限状态机思路，不是每种状态一个对象的 GoF State 实现；当前规模可用 |
| 规则与呈现 | RunModel/Progress/WeaponAmmo 等规则对象，Controller 编排，UI 呈现 | 已有分离，但几个 Controller 集中了过多工作 |
| 存储 | `BeachSaveRepository` / `BeachProfileRepository` + `IBeachStorage` + `BeachPlatformStorage` | 仓储、适配器和依赖反转边界清楚，内存存储便于隔离测试 |
| 输入 | `BeachTouchControl → PlayerInputRouter → 移动/相机/战斗` | 共享命令快照与路由，不是完整的可撤销 Command 框架；无需并行增加新输入系统 |
| 角色/武器数据 | CharacterCatalog、WeaponCatalog、CharacterAbilities | 有配置入口；序号、技能数值与文本的重复定义仍需注意 |
| 通知 | Health 死亡/受伤事件及订阅者 | 有观察者模式思路；个别订阅生命周期不完整 |
| 复用 | `BeachVfx` 的容量预算和缓存，ShotFeedback 的复用轨迹槽 | 有真实复用与预算机制 |
| 组合 | 移动、战斗、动画、角色技能、装备效果组件组合 | 好于为每个角色复制整套 PlayerController；本轮延续这条路径 |

## 优先级发现

### A1 · P2 · 确认：旧经济验证与现行赠送规则冲突

`Assets/Scripts/Editor/BeachEconomyValidation.cs:43` 要求 v5 旧钱包解码后的 WeaponMask 仍为 15。当前 `BeachProgress` 构造函数在持有铁卫时赠送专武，增加 bit32，所以实测解码成功、SelectedWeapon=3、CharacterMask=4095、WeaponMask=47。该验证在 `All old inventory slots preserved` 断言处失败。

这是旧验证契约过期，不是本次 Baka 调价导致的库存损坏；失败路径尚未执行到角色价格检查。相关构造/解码规则在本次 diff 中没有修改。后续应保留旧槽位不丢失的断言，同时允许当前明确的赠送规则，不能为了让旧断言变绿而删除现行规则。本轮仅记录，没有修改该验证。

### A2 · P2 · 静态确认、未执行：部分旧章节验证仍假设 checkpoint 持久化

`BeachProfileStore.cs:31` 将 checkpoints 标为 `[NonSerialized]`，仓库注释明确永久档不保存章节资源；`BeachCharacterResourceValidation.cs:83` 和 `BeachOperationV2Validation.cs:206` 的新检查遵循该规则。可是 `BeachCampaignOperationsValidation.cs:43,67`、`BeachMissionFlowValidation.cs:45` 在 JSON 往返后直接访问不存在的 checkpoint 字段。

这些旧工具执行到对应断言时会与当前契约冲突。后续修改为内存状态传递/不持久化的预期，并核对其他旧入口。不能据此恢复旧的章节存档行为。本轮未执行这些工具。

### A3 · P2 · 条件性缺陷，尚未运行复现：EnemyDirector 重新启用缺少死亡事件恢复

`EnemyDirector.cs:721` 的 OnDisable 移除敌人死亡订阅；订阅只在生成敌人时建立，类中没有对应 OnEnable 恢复。如果在敌人存活时禁用再启用 director，之后的死亡可能不再递减 `currentEnemiesAlive`，影响清场完成条件。

没有找到现有普通玩法主动切换该组件 enabled 的路径，因此不能称已复现正常游戏卡关。以后可以明确“禁用即结束 encounter”，或成对恢复订阅并校准存活计数。

### A4 · P2 · 确认的代码异味：partial 拆文件没有拆开任务职责

`BeachChapterMission` 横跨 7 个 partial 文件，合计约 2,084 行，共享任务、设施、交互、危险区、表现等状态。新增模式常需同时改 Begin、Tick、Interact、Refresh、Cleanup。`BeachRunController` 约 850 行，还编排角色绑定、时间缩放、UI、广告购买、结算与保存。

这不是“长文件一定错误”，而是同一次模式修改需要触及多段共享状态。后续只在修改某个模式时，提取一个有明确状态/生命周期的任务处理器，保留现有入口；不在本轮把所有任务改成通用策略框架。

### A5 · P2 · 确认：角色标识与价格槽位分离，说明有陈旧副本

运行时按稳定角色 ID 选择技能，价格则按库存序号确定。本轮核实 Baka 的实际槽位是 **6**，旧价 **3 海晶**；槽位 3 属于另一角色，价格为 2。本轮初始判断误用了槽位 3，已修正，并把测试改为 `catalog.Find("baka")` 反查槽位，再核对全部其他角色价格。

Baka 资产说明原为“6 秒 / +30% / 照常耗弹”，而现行运行时已经是“8 秒 / +35% / -40% 后坐力”。本轮同步了 Baka 的资产说明、技能定义、卡片与传记；其他角色的陈旧说明未在本轮批量修改。

后续在角色目录入口验证 ID/稳定库存槽位/价格映射，并让运行时说明从同一技能定义派生。存档槽位不能随意重排。无需现在迁移全部目录或存档。

### A6 · P3 · 确认的遗留接口与清理候选

- `BeachRunController.SaveCheckpoint()` 为空但仍有多处调用；`BeachSceneFlow` 接收 resume 却固定 pendingResume=false；主菜单的 resume 参数也不参与行为。应在将来整理内部无效参数与调用，避免误导维护者。Checkpoint 类型仍有内存传递和验证用途，不能一起删除。
- `Weapon/Bullet.cs` 未找到 C# 使用，其脚本 GUID 在扫描的场景、Prefab、asset、controller、动画等中无引用；`ApplyWeaponBuff` 及其 coroutine 也未找到 C# 或序列化方法名调用。这是高置信度清理候选，仍需考虑未纳入源码的外部二进制/动态资源边界。本轮未删除。
- 编译器仍报告 `PlayerCombat.aimDamageBonus`、`BeachRewardedAds.nativeLoadTimeout` 未被代码读取。删除前应检查序列化和 Editor 工具依赖。
- ObjectPoolManager **不是死代码**：EnemyDirector.SpawnSingleEnemy 正在使用，两张战斗场景有引用。它与 VFX 池职责不同。不过敌人死亡/清场直接 Destroy，当前敌人链路主要将其当生成工厂，不能宣称敌人已经池化复用。可变 name 作为池键是低优先级扩展风险。

## 可读性与规范

Allman、大部分私有序列化字段、相关字段分组和短 guard 可以保留。紧凑本身不是问题；密集嵌套三元、同一行混合多个状态变化、跨 partial 读写隐式状态才更影响理解。本轮不全项目格式化。

未发现仓库自己的 `.editorconfig` / `.ruleset` / `stylecop.json`，`Assets/Scripts` 下没有第一方 asmdef。前者说明规范尚未工具化，后者说明依赖边界主要靠约定；均不代表必须立即重构或拆 assembly。

建议后续轻量落地：

1. 将既有风格写成团队规范与 `.editorconfig`：4 空格、Allman、最终换行、尾随空格；不强制 var/表达式体/字段命名重排，不强行限制所有行长。
2. 先修旧验证契约，建立当前可信的测试入口，区分历史验证与持续回归。
3. 只启用确有价值的 Unity 正确性和生命周期警告；新增代码遵守，旧代码随改随整理，不批量 autofix。
4. 新技能变化先进入技能定义，再由 Runtime 传递能力、Combat 执行；新任务变化先明确状态和清理边界。需要更多真实变化时才增加策略接口。

## 用户提供的三个仓库

这些是静态代码分析/规范工具，不能替代业务架构或自动判断单一职责是否合理。

| 工具 | 核对结果 | 对本项目的建议 |
| --- | --- | --- |
| [Microsoft.Unity.Analyzers](https://github.com/microsoft/Microsoft.Unity.Analyzers) | Unity 专用 Roslyn 诊断与抑制器；VS Unity 工作负载自带 | 优先利用现有版本。生成的 Assembly-CSharp.csproj 已引用本机 DLL，文件确实存在，无需再下载 |
| [Roslynator](https://github.com/dotnet/roslynator) | 通用 C# 分析、重构与修复工具；当前仓库明确 IDE 扩展不含分析器，诊断需对应 NuGet 包 | 可作为第二步按规则选择；只读审查不需要现在安装，避免全量自动改写 |
| [StyleCopAnalyzers](https://github.com/DotNetAnalyzers/StyleCopAnalyzers) | C# 风格规则，可逐条配置严重级别 | 先定团队规则再选子集；不直接强推默认格式，避免与当前紧凑风格冲突 |

生成的 csproj 只证明 IDE 配置中有 Microsoft 分析器，不能据此声称 Unity 编译/CLI/CI 都执行了同一组诊断。本轮没有独立跑 Roslynator/StyleCop，也没有修改生成的 csproj。当前最新版包与 Unity 2022 编译器的兼容性、确切发布版本及许可证应在需要安装时再核对并由用户确认。

## 本轮验证与边界

Baka 专项：16 项能力/弹药/价格/HUD 检查及 136 项真实射击枚举器/物理检查通过，覆盖 Baka 可用的五把枪与 Single/Burst/Auto 路径，并补上零间隔仍须逐帧让出的保护；不是实际帧循环。

现有回归：WeaponGameplay 15、CharacterRules 114、CharacterSkills 34、Hitscan 27，共 190 项通过。旧 Economy 回归在 A1 处失败，未掩盖为全套通过。真实钱包/资料及备份快照比较未变。

Unity 编译无错误，两条既有 CS0414 警告如 A6。独立变更审查未发现需要修复的 Baka 问题。未执行 Play Mode、Android 构建、真机、Profiler 或长时间运行验证；实际计时到期、持续按住自动/连发、动画退出和移动端体验仍需验证。
