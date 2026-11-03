# UI 精简与标题图（2026-11-03）

删除章节卡片任务说明、已开启状态文字、评分与奖励长说明。大厅隐藏战役目标、进度标签与阶段说明；任务卡缩短，只显示章节与主要入口。开发版本提示缩成一行。

标题仍为“海岸行动”，使用内置 image_gen 生成透明 PNG，已保存至 Assets/Branding/CoastalActionTitle-v2.png 并通过 Unity Editor 绑定主菜单 TitleArtwork。旧标题资源保留。

验证：Edit Mode 下，1920×1080、960×540、1440×1080 的大厅、章节首页和末页共 9 张截图；检查文字溢出、章节选择回调、锁定拒绝、关闭行为与丢失脚本。2933 项检查通过。开发版本会开放全部章节，因此锁定测试单独设置组件的解锁上限以检查已有拒绝逻辑。未进入 PlayMode，未打包或进行真机测试。执行体见 Validate.cs，结果见 Validation.txt。

标题生成提示词（内置工具模式）：

Use case: logo-brand. Create a polished Chinese title logo for an anime-style third-person shooter game set in a sunny Japanese coastal town. Exact and ONLY text: 海岸行动 . Four highly legible Chinese characters in a single horizontal line. Compact wide horizontal composition approximately 3.2:1 with very little empty padding. Bold custom angular typography, warm ivory main letter faces, deep petrol-teal outline, restrained muted brass accents and subtle dimensional depth, crisp graphic contours. The mood is youthful anime tactical action with firearms and coastal-town adventure. Integrate one subtle stylized rifle silhouette or mechanical sight accent along the base and a small breeze stroke; keep typography dominant and readable at 700x220 pixels. No ship, no anchor, no ship wheel, no palm trees, no gigantic waves, no tourist/resort styling, no military camouflage, no additional letters, no tagline, no scene background, no rectangular plaque. Genuine transparent background, clean isolated professional game UI wordmark. Save generated output for integration into the current Unity project.
