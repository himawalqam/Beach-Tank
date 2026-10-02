# 海岸行动：名称、血条、UI 与声音

本次修改保留用户在 SampleScene 中调整的操作按键及弹药面板位置；没有重新运行旧版整套 UI 安装工具。怪物和首领只显示血条，护送船继续显示船体生命。

## UI 调整

- 保留按钮外观、触摸区域、左右开火、按住蹲下、推满摇杆奔跑以及已保存的自定义布局。
- 主页按钮文字 32 → 30，出击文字 40 → 36，常见弹窗标题 42 → 38、正文 28 → 27。用户的弹药文字 35.9 → 32，保留其面板位置与尺寸。
- 任务栏背景由用户当前的 135.6 高度收紧到 66 个参考单位；章节/阶段和任务目标使用 24 / 25 字号，两行继续保留阶段、数量、方向与距离。
- 主页与暂停页的“操作 / 声音”页新增音乐、音效两个滑杆；拖动即时预听，保存后生效，取消或写入失败恢复原音量。滑到 0 为静音。

## 名称与图标

Android 应用显示名称：**海岸行动**；版本 0.1.1 / versionCode 2。新 APK 使用海岸行动作为文件名。Android application ID 仍为 `com.beach.operations`，便于覆盖安装并沿用现有存档。

图标路径：`Assets/Branding/CoastalOperationsIcon.png`。已配置默认图标及 Android Legacy、Round、Adaptive 六种密度；Adaptive 前景/背景都使用同一张不透明海岸图，重要角色集中在中央。

图标由内置 image_gen 生成，原图保留在 Codex generated_images 中。提示词：

> Use case: stylized-concept. Asset type: final square Android launcher icon for a colorful low-poly beach action shooter named 海岸行动 (Coastal Operations). Create a polished painterly 3D game icon, full-bleed opaque square. A cheerful adult female coastal scout in a teal beach patrol outfit, sun visor and short chestnut hair, holding a compact stylized blaster across her chest, as a strong readable bust silhouette. Behind her a single bold turquoise curling wave and small warm golden sun, coral accents. Friendly adventurous summer vibe consistent with a low-poly tropical island shooter. Strong central face and wave emblem, clear silhouette even at 48px, vivid teal/ocean blue and golden sand palette, soft rim lighting, restrained clean details. All important content within central 60% for Android circle/squircle adaptive masks. Fill all four corners with ocean-blue background, do not paint a rounded-square border. No text, no letters, no watermark, no logos, no Unity logo, no tank, no tiny UI elements.

## 音频

所有下载均来自作者/发行方页面，均为 CC0。只复制所用的 22 个音频文件，原始内容不改动，合计约 5.6 MB；授权说明随 APK 打入 `StreamingAssets/Licenses`。

| 内容 | 作者与来源 |
| --- | --- |
| 营地循环音乐 Tropical Loop | wipics — https://opengameart.org/content/tropical-loop |
| 战斗循环音乐 Beach Stage | MintoDog — https://opengameart.org/content/beach-stage |
| 按钮、领取、升级、结果提示 | Kenney — https://kenney.nl/assets/interface-sounds |
| 三种武器射击、换弹、冲刺、潮汐、怪物死亡 | Kenney — https://kenney.nl/assets/sci-fi-sounds |
| 脚步、落地、受伤、命中与敌人攻击 | Kenney — https://kenney.nl/assets/impact-sounds |

`BeachAudio` 每个场景只有一个，不跨场景常驻。每个拥有 1 个音乐 AudioSource、12 个固定音效 AudioSource，重要提示保留 2 个声道，避免连射挤掉按钮/奖励反馈。开火对应真正消耗子弹的时刻，技能只在成功释放后播放，怪物命中、受伤、击杀跟随 Health 事件，购买仅在成功保存后播放领取反馈。

音乐使用 Streaming / Vorbis；短音效使用 Mono / DecompressOnLoad / Android override。敌人声音按位置和距离衰减；人物及 UI 声音保持 2D。暂停时收低音乐并停止战斗音效；切换章节通过 DOTween 淡出；应用切入后台暂停声音。音乐/音效默认 55% / 80%，音乐额外混音系数 0.42，避免掩盖开火和命中。

## 验证范围

遵守用户要求，全程未进入 Play Mode。验证覆盖声音资源、场景绑定、声道数量、全部 Android 图标、旧存档默认音量、静音、音量保存/取消/写入失败、触摸交互，以及桌面/1.5K/2K 排版。场景原有对象 ID、地形与导航数据保留。

手机实机听感、音效频率与最终音量平衡留给用户测试；离线检查不能代替实机播放。

## 本次结果

- 3,566 项 Edit Mode 断言通过；另有 453 个文字排版检查覆盖桌面、1.5K、2K，并检查了新的声音设置页面。
- Android IL2CPP 构建成功，0 错误；开发者测试版，ARM64 + ARMv7，API 22–34。
- 构建报告确认全部 22 个音频实际打入包；APK 内的音频授权文件、最新音频事件代码、血条隐藏名字代码与自定义图标均检查通过。
- APK CRC 检查通过；签名 v1 / v2 验证通过；显示名称为海岸行动，版本 0.1.1 / versionCode 2。
- 文件：`Builds/Android/海岸行动-开发者测试版.apk`，233,252,537 bytes。
- SHA256：`D1C78634AA7B38B15BBD09FD213F09AA61A4648190050C0061288EA8BE8447EF`。
- 四项真实存档在验证和构建期间保持不变；主页和触摸按键的原始 RectTransform、原有场景对象 ID、摄像机、灯光、地形与导航数据保留。

关键实现：`Assets/Scripts/Audio/BeachAudio.cs`、`BeachUIAudio.cs`，现有角色/敌人/战斗流程的事件接入，以及 `Assets/Scripts/Editor/BeachIdentityAudioSetup.cs` 的场景与图标配置。已有设置界面和存档模型扩展了可选的音量字段。
