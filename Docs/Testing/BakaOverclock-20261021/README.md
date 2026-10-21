# Baka 超载与售价调整

2026-10-21。基线 `d2b22fb7`。用户确认：按既有有界方案实施，Baka 售价最终设为 **5 海晶**。

## 行为

- 8 秒内不消耗弹匣/备弹，不进行手动、自动或战术换弹；空弹匣也能射击。
- 开启时取消正在换弹的状态与待执行 FinishReload；结束后继续使用真实库存，不补弹、不凭空恢复一个旧库存快照。
- 保留射速 +35%、后坐力 -40%、20 能量、12 秒冷却。其他角色和泛用旧 Overclock 保持原有有限弹药规则。
- HUD 在能力启停时刷新，超载显示“不耗弹”；期间不自动弹出缺弹补给。
- 实际目录中 Baka 在稳定槽位 6，旧价为 3，改为 5；其他角色价格逐项保持。已拥有角色不重新收费，库存和存档格式不迁移。

## 职责与改动范围

技能定义持有 `UnlimitedAmmo` 能力，SkillRuntime 将它传给 Combat。Combat 统一拥有临时状态、开火资格、扣弹和换弹判断，内部没有 Baka 字符串分支。WeaponAmmo 继续只维护真实有限库存；HUD 和补给入口只查询能力状态。

修改的七个现有脚本：

- `Assets/Scripts/Gameplay/BeachCharacterAbilities.cs`：Baka 能力与说明。
- `Assets/Scripts/Gameplay/BeachCharacterSkillRuntime.cs`：接收定义并启动能力。
- `Assets/Scripts/Gameplay/BeachAdventure.cs`：配置、现有内存恢复路径传递定义。
- `Assets/Scripts/Gameplay/BeachEconomy.cs`：仅 Baka 槽位价格改为 5。
- `Assets/Scripts/Player/PlayerCombat.cs`：临时能力、统一扣弹、换弹取消、空弹开火及自动射击循环。
- `Assets/Scripts/Gameplay/BeachRunController.cs`：超载期间抑制缺弹补给入口和自动邀请。
- `Assets/Scripts/UI/CombatHUD.cs`：能力变化参与缓存失效和“不耗弹”显示。

资源只修改 `Assets/Gameplay/BeachCharacters.asset` 的 Baka specialty，通过 MCP 的 Editor 资产 API 单独保存。未修改 Prefab/场景、增加框架或新增 Assets 下的 Editor 脚本。代码及资产的局部备份位于 `.utmp/baka-overclock-before/`。原有 BeachSans.asset 的修改保留。

## 验证

`ValidateAmmo.cs`、`ValidateWeapons.cs` 是供 MCP execute_code 执行的方法体，保存在 Docs 下，不参与 Unity 游戏/Editor 编译。

- 功能测试先执行再修改：初版 16 项中 8 项失败，之后实现并验证；价格断言后来纠正为从真实角色 ID 反查槽位，最终专项 16/16 通过。
- 136 项实际射击枚举器/物理检查：五把 Baka 合法武器、Single/Burst/Auto，验证有限弹药基线、免耗弹库存不变、实际伤害不变、空弹仍造成伤害、到期后空弹停止，以及零间隔循环仍然 yield。零间隔用例同样先失败后修复，避免持续射击在一帧内无限执行。
- 现有 WeaponGameplay 15、CharacterRules 114、CharacterSkills 34、Hitscan 27，共 190 项通过。
- 内存钱包验证 5 海晶购买成功且余额归零，4 海晶拒绝且余额不变；Baka Prefab Missing Script=0；真实存档快照未改变。
- Economy 旧回归失败：旧库存预期 WeaponMask=15，现行铁卫赠送专武后为 47。相关代码未在本次修改，审查报告已记录，未擅自改旧测试或取消赠送规则。
- Unity 编译无错误，保留两条既有 CS0414：aimDamageBonus、nativeLoadTimeout。git diff --check 通过。独立代码审查无待修复发现。

完整回执见 `Evidence.txt`。这些是 Edit Mode 隔离组件、手工推进的枚举器和真实物理查询；没有在实际帧循环运行技能 8 秒，也没有验证 Invoke 的实时回调、持续按住自动射击跨到期的动画衔接或 Android 手感。未进入 Play Mode、构建或执行真机/性能测试。
