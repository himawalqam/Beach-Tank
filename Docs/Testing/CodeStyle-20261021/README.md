# 自有代码格式统一（2026-10-21）

按用户提供的新版 AGENTS.md 统一格式。此次以格式为范围，不引入框架、分析器包或业务重构；保留开始前的关卡难度与商店修改。关卡变更与格式整理分开提交。

## 范围与规则

| 范围 | 文件数 |
| --- | ---: |
| Assets/Scripts 自有运行时及 Editor C# | 264 |
| Assets/Editor/McpPythonDebug.cs | 1 |
| Docs 下 C# 检查、配置及预览片段 | 28 |
| Assets/Shaders 自有 Shader | 6 |

合计处理 293 份 C#、6 份 Shader。第三方插件、资源包脚本、TextMesh Pro、Packages、Library 和生成的工程文件不在范围内。Docs 中的 Python 预览工具不套用 C# 大括号规则。

- 类型、方法、控制流、Lambda 块使用 Allman 大括号；独立语句和字段/局部变量声明分别占行。
- 规范四空格缩进、逗号与运算符空格、浮点数字前导零、方法间空行和简洁 XML 注释排版。
- 保留短签名、短调用、简单属性和提前返回的紧凑写法；长调用按实际长度和复杂程度换行。
- 不更改命名、字符串、序列化字段顺序、属性标注和业务数据。多变量 for 初始化保留原有循环作用域。
- 根目录新增 `.editorconfig`，记录基础缩进、空格与大括号约定。它不代替声明拆分等人工检查。

使用本机 .NET SDK 自带 Roslyn 分析语法后编辑源码，未下载依赖、未在 Assets 中新增 Editor 脚本。批量写入时暂缓自动刷新，完成后恢复并请求统一编译。

## 验证

| 检查 | 结果 |
| --- | --- |
| C# 四组条件编译符号下的规范化语法/Token 对照 | 293 × 4 = 1172 次，通过 |
| 再次格式化 | 293 份文件，0 项变化 |
| Shader 规范化 Token 与预处理指令对照 | 6 份、2681 个 Token，通过 |
| Unity 导入及脚本编译 | 完成；0 错误、2 条既有 CS0414 警告 |
| ShaderUtil 编译消息 | 6 份均 0 错误、0 消息 |
| 独立源码审查 | 数组结尾多余空行已修正，复查无剩余发现 |
| git diff --check | 通过 |
| Scene / Prefab / meta / Packages / ProjectSettings 差异 | 无 |

C# 对照使用 Editor/Windows、Android、WebGL、Windows Development 四组符号，检查所有文件与格式化前备份。对照允许顺序不变的声明拆分、控制体加大括号、等值前导零数字及空白/注释排版变化；其余 Token 必须一致。该检查不等同于 Android/WebGL 构建。

最终源码重新执行的 Edit Mode 检查共 688 项：

| 检查入口 | 项数 |
| --- | ---: |
| BeachWeaponGameplayValidation.Run | 15 |
| BeachCharacterResourceValidation.Rules | 114 |
| BeachCharacterResourceValidation.Skills | 34 |
| HitscanValidation.Run | 27 |
| BakaOverclock/ValidateAmmo.cs | 16 |
| BakaOverclock/ValidateWeapons.cs | 136 |
| CampaignBalance/ValidateDefense.cs | 90 |
| CampaignBalance/ValidateCatalog.cs | 150 |
| CampaignBalance/InspectLaterChapters.cs | 106 |

均通过。组件和物理检查使用临时 Edit Mode 场景；相关现有验证通过 BeachValidationStorageScope 隔离真实玩家存储，关卡探针恢复原场景与静态状态。最终 Editor 空闲，仍为 BeachMainMenu，未进入 PlayMode。

既有警告：`PlayerCombat.aimDamageBonus`、`BeachRewardedAds.nativeLoadTimeout` 赋值后未使用。此次格式工作保留它们。没有宣称全部历史验证脚本通过；旧 Economy 检查的库存掩码断言已在 Baka 报告中记录为陈旧检查，本次未运行或改写它。

## 证据与边界

- `Files.json`：293 份 C# 的格式化前后 SHA256；`Shaders.json`：6 份 Shader 对照。
- `Idempotence.json`：最终无变化预览；`Verification.json`：Unity 状态、Console 和回归原始结果。
- 原始字节备份：项目内忽略目录 `.utmp/source-format-before/`；临时格式化工具位于 `.utmp/project-style/`。
- 开始前已有 BeachChapterMission、BeachStageCatalog 和 BeachShopPresentation 修改；格式比较以当时工作区为基准，保留这些变更。关卡业务变更单独提交；商店原有修改只有排版变化，与格式整理一起提交。
- 未进行 PlayMode、Android 构建、真机操作体验或性能测量。结果证明本次格式整理通过上述静态、编译和选定回归检查。
