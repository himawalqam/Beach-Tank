# UI 尺寸与全屏遮罩修正 · 2026-10-28

- 按键布局工具栏由 937.34 加宽到最多 1120 参考单位（约 20%），宽度受预览区域 88% 限制，并水平居中。原高度和上下位置保留，窄比例不会偏出安全区；下方状态文字恢复浅色。
- HUD 阶段编号由 20 号提高到 30 号，显示框由 52×34 提高到 80×44，单行居中；目标文案相应留出空间，避免重叠。
- BeachFullScreenModal 的根遮罩统一为无圆角贴图的矩形 Image，继续通过拉伸锚点和 Canvas 边界补偿覆盖整个画布，包括安全区外侧。内部 Card/Body 独立控制尺寸并保留原有美术。修正了 CampaignDialog、ExitPanel、ResumePanel 根遮罩误用 OceanFrame 的配置。

已用 Unity Editor API 保存三场景的工具栏和遮罩配置，没有手工修改场景 YAML。

验证：validate.cs 的 72 项检查通过，覆盖 1600×900、960×540、2400×1080、1440×1080；检查工具栏安全区、文字溢出、1/3～3/3 字号及避让、出击遮罩完整 Canvas 边界和返回操作。Toolbar/Preferences/Sortie/HUD 截图各四张。

另复跑三场景引用与换弹圆环的 12 项检查，通过，无丢失脚本或失效引用。编译0错误；保留 PlayerCombat.aimDamageBonus、BeachRewardedAds.nativeLoadTimeout 两条既有 CS0414。全程 Edit Mode，没有进入 PlayMode、打包或 Android 真机验证。预览产生的字体缓存已恢复，之前 NPC/操作设置修改保留，未提交或推送。
