# 战役目标与UI验证（2026-10-22）

仅EditMode。使用已连接Unity MCP的 `execute_code` 执行本目录 `Validate.cs`、`References.cs` 的完整内容；它们是可重复探针，不导入Unity Editor程序集。

`Validate.cs` 采用现有 `BeachValidationStorageScope` 和临时Canvas Fixture，通过1,328项功能、边界和文字检查，并确认4份真实玩家存档不变。`Checks.txt` 为完整结果。

`References.cs` 检查三场景缺失脚本、对象引用、战役UI必需绑定和75阶段配置。`StageBaseline.txt` 是改动前不含标题的阶段快照。`References.txt` 为结果。

`Regressions.txt` 保留既有验证的实际输出，包括失败；`LegacyFailures.txt` 记录两处旧checkpoint断言空引用栈。详细分类和限制见 `Docs/Design/CampaignGoalAndUI-20261021.md`，本轮不声称全项目回归通过。

`Hub.png`、`Chapters.png`、`Briefing.png`、`HUD.png`、`HUDMemory.png`、`Pause.png`、`Finale.png` 为真实Canvas的EditMode预览，均已查看。未执行PlayMode、设备或构建验证。

验证旧帧率套件产生的历史截图及字体缓存副产物已恢复；原有BeachSans改动按会话起点快照逐字节保留。
