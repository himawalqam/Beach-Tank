# 小倒计时、水下视野与第四章 B 方案验证

日期：2026-10-29。Unity 2022.3.62f3c1 / URP 14.0.12，MCP连接 Beach Tank。全程 Edit Mode；没有进入 PlayMode、完整实玩首领战、打包或 Android 真机验证。

## 实际修改

- 倒计时 Prefab 根尺寸64×64，任务栏右侧、阶段号下方。保留原字体、海军蓝底和青色剩余圆环；删除下方两种说明标签，只保留秒数与“秒”。任务栏负责当前动作、受阻原因及限时含义，不重复动态秒数。
- 两战斗场景新增原网格的水面背面与相机水下色调。按相机实际位置判断入水；抬头看到水下表面，浅水近裁剪时清屏也是水色。相机独立启用 Volume 并在渲染后恢复，离水后无残留滤色；不改全局 RenderSettings、原正面 ShaderGraph、模型或碰撞。
- 第四章按用户明确选择 B：闭甲减伤70%→60%，破甲眩晕3→4秒；首次弹药箱生命≤70%或总弹药≤当前武器两弹匣，第二箱生命≤50%，最多两箱。步枪的低弹药线为总60发。生命1290、攻击招式、补给可达性和拾取逻辑不变。保留上一轮医疗兵移除。

## 检查与结果

| 检查 | 通过 | 证据与范围 |
| --- | ---: | --- |
| 本轮真实逻辑 | 17 | `logic.cs`、`logic-latest.txt`；Health真实护甲/眩晕、NavMesh上真实生成补给、70%边界903/904HP、60/61发、第二箱及上限、Prompt语义 |
| 四画幅真实UI夹具 | 156 | `ui.cs`、`ui-latest.txt`；1600×900、960×540、2400×1080、1440×1080安全区，109秒/受阻12秒、环形进度、面板避让、隐藏及输入穿透 |
| 实际GPU渲染 | 11 | `water.cs`、`water-latest.txt`；水底背面、原水面正面、浅水近裁剪、可见物体滤色、出水、后处理/Volume掩码/中途禁用恢复 |
| 任务与第四章回归 | 29 | `../CountdownAndChapter4-20261029/logic.cs`，本轮再次执行；医疗兵移除、阶段/护航时钟及单一秒数来源 |
| 等待时钟回归 | 22 | `../ControlsEscort-20261028/wait-cases.cs`，本轮再次执行 |
| 威胁回归 | 53 | 本轮调用现有 `BeachThreatValidation.Run()`，返回53项通过 |
| 合计 | **288** | 全部通过；不包含已被替代的大倒计时布局旧UI断言 |

`logic-red.txt`、`ui-red.txt`、`water-red.txt`记录修改前或初步实现未满足要求的检查。每个专项的当前结果以`*-latest.txt`为准。测试脚本作为 MCP Execute Code 方法体执行，使用临时对象/加法场景，结束清理；不修改真实存档。

`SceneIntegrity.json`对比Git原场景的Transform、Camera、网格、渲染器、碰撞与Terrain：SampleScene 2685项、KingdomBattle 7704项，共10389项无差异；每场新增2个对象。Editor内检查两战斗场景相机/水区/Volume引用有效、Volume闲置时关闭、Shader无错误。源码/Shader/Docs的`git diff --check`通过；场景YAML含Unity自动生成空字段的尾随空格，未手工改写序列化文件。

最终Unity已完成编译，实时Console没有错误或警告；编译期间已知两条CS0414无关警告仍为原有字段。两份动态字体资源SHA256与本轮开始备份一致。仅恢复打开BeachMainMenu，场景clean，PlayMode关闭。独立代码审查未发现重要待修复问题。

## 视觉证据

- `Countdown-*.png`：四画幅正常/受阻共8张。为了同时检查避让，夹具主动展示首领条、护航条及开场反馈，并非一个真实关卡会同时出现的任务状态。
- `World-Above.png`、`World-Underwater-Up.png`、`World-Underwater-Level.png`、`World-Underwater-Near.png`：实际SampleScene游戏相机渲染，拍摄后恢复相机与场景。`capture-world.cs`和`world-captures.txt`保留过程及入水状态。
- `Water-*.png`：临时场景GPU诊断，使用洋红背景检测漏天空，白色物体检测水下滤色。

限制：静态截图与受控时间步进证明布局、渲染及逻辑边界；不代表Android实机性能或完整首领战手感已验证。水下实现为水面背面、色调与背景，并非体积雾系统。
