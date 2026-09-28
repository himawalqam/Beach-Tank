# 本轮补给、抖音存储和游戏感设计

后续更新：所有可选补给改为广告占位确认后领取，并增加独立大厅、个人操作布局与章节存档。当前实施与验证记录见 [BeachMainMenuAndBoss.md](BeachMainMenuAndBoss.md)；本文的早期“免费补给”描述不再适用，平台 SDK 仍未接入。

## 平台边界：先查官方要求，再设计接口

抖音 Unity 小游戏不等同于直接托管一个普通 WebGL 网页。官方有 Android 原生与 WebGL/WASM 两条方案，仍需适配 SDK/转换链；当前保留 Unity 2022.3.62f3c1 与 StandaloneWindows64，没有擅自切平台、装 SDK 或发布。将来应先确认所选 TTSDK 对当前 Unity 版本的兼容性，并完成开发者账号/Unity 游戏类型注册。[官方 Unity 接入指南](https://developer.open-douyin.com/docs/resource/zh-CN/mini-game/develop/guide/game-engine/rd-to-SCgame/unity-game-access/install-connect/sc_access_guide)

`BeachProgressStore` → `BeachSaveRepository` → `IBeachStorage`：Editor/桌面使用 PlayerPrefs 单份 JSON；普通浏览器 WebGL 使用 localStorage；检测到抖音 `tt` 时使用官方同步缓存。`tt` 出错不静默改写到 localStorage，避免同一用户出现两份钱包。桥接位于 `Assets/Plugins/WebGL/BeachPlatform.jslib`，通过 `UNITY_WEBGL && !UNITY_EDITOR` 与 DllImport 隔离，不能把 Editor 测试当作平台接入完成。[tt.setStorageSync](https://developer.open-douyin.com/docs/resource/zh-CN/mini-game/develop/api/javascript-api/data-caching/tt-set-storage-sync)、[tt.getStorageSync](https://developer.open-douyin.com/docs/resource/zh-CN/mini-game/develop/api/javascript-api/data-caching/tt-get-storage-sync)、[Unity JS 插件示例](https://docs.unity3d.com/2022.3/Documentation/Manual/web-interacting-code-example.html)

只保存金币、永久武器等级、schema version=2 与完整性校验；HP、备弹、波数、免费强化、广告能力都是本局状态，不存档。主键 `BeachTank.Progress.v2`，备份为 `.backup`。写新主键前保存上一份有效快照；两次写入不是跨键数据库事务，但任一时刻有完整备份可恢复。损坏主存档从有效备份恢复；两份都损坏或发现未来版本时保留原数据、禁止覆盖并显示提示。读取失败也不覆盖未知进度；写失败提示并可在后续保存重试。

首次无 v2 时迁移旧 PlayerPrefs 的 v1 钱包，旧键不删。跨设备、桌面到抖音不自动同步；换设备、清缓存、卸载可能丢本地数据。没有云存档、账号同步、加密或防作弊；未来接排行榜/付费资产需服务端权威，不应信任客户端校验码。存储量很小，只有清波/购买/进入后台等有意义时写，不每帧写。

## 补给与广告

第一束约 10 秒，重复间隔随机 18–28 秒；同时最多一个，复用 3 个 LineRenderer（金色光芯、海蓝光晕、领取圈），不用实时点光源或实体子弹。位置需在附近干燥 NavMesh、边界内且有完整路径，深海无合适点时等待回岸重试。HUD 给出相对镜头方向和距离。耗尽所有弹药会提前尝试生成，免费加弹始终存在，不把继续战斗锁到广告后面。

触碰后暂停：备弹 +60；生命 +30；看广告获得本局海水疗愈。免费选择立即生效且单次结算，跳过也消耗当前光束并恢复战斗；满额选项禁用但不会卡死。能力每局锁定，解锁后入水等 2 秒、每秒 +0.5 HP、受伤暂停 4 秒。重新开始清除，不改变海敌的视野和伤害。

`BeachRewardedAds` 使用唯一请求 ID 和一次性回调，取消/重开/重复/过期回调不发奖。JS `show()` 成功只说明展示，不是奖励依据；`onClose` 中有 `count` 时判断 `count>0`，否则要求 `isEnded===true`，未知结果、onError、show 拒绝均视为未完成，并解绑监听。按官方建议直接在用户选择时调用 show，而不是依赖 load→onLoad→show。[完整观看回调](https://partner.open-douyin.com/docs/resource/zh-CN/mini-game/develop/api/javascript-api/ads/rewarded-video-ad/rewarded-video-ad-on-close)、[激励广告注意事项](https://partner.open-douyin.com/docs/resource/zh-CN/mini-game/develop/api/javascript-api/ads/rewarded-video-ad/videoAdNotice)

现在 Editor 仅有明确“模拟完整观看”的测试按钮，不会计时自动发奖；关闭面板不会获得能力。正式包不编译模拟代码。主页/结果的“此处有广告”仍只占位。真正上线仍需 TTSDK、真实 adUnitId（BeachGameLoop 的 BeachRewardedAds 组件）、宿主 `tt` API 可用性验证、小游戏后台流量主配置及真机完成/早退/错误/切后台检查。未安装 Google/LevelPlay 广告 SDK，不能拿其他平台 SDK 代替抖音官方能力。

## 游戏感：商业参考与下一步选项

参考商业休闲动作游戏的短局、逐步变强和局内随机组合，不照搬高怪量。Habby 的 Survivor.io 官方商店文案包含随机技能、组合、单手操作与递增挑战；这里借鉴“短战斗→得到选择→感受到变化”的节奏，不复制代码、素材，也不把商店文案当收益/留存数据。[Survivor.io 官方商店页](https://play.google.com/store/apps/details/Survivor.io?hl=en-US&id=com.dxx.firenow)

以下是对本项目的设计推论，尚未全部实现；建议按顺序小步试，不一次塞进所有系统：

1. **声音与受击层次（优先）**：低音量海浪/海风，进入水中切低通；玩家与敌人不同开火音色；命中轻脆、击杀短提示、补给柔和提示。配合现有弹道/受击圈，不加全屏炫光和大幅震屏。先做声音开关和音量控制，网页需用户操作后解锁音频。
2. **波次记忆点**：第二波一个明显蓄力的精英，第三波短撤离目标；把视野/走位/水域风险作为变化，不只加血量。广告回血保留可选，不能变成必需技能；先测 100HP/180 初始子弹能否形成合理压力，再决定时长与数值。
3. **连续小成功**：连续命中或短时间击杀累计小倍率，受伤/超时重置；清波给简短评级“精准/迅速/无伤”，不暂停太久。永久钱包只接确认的清波奖励，避免把瞬时连击 UI 直接当存档资金。

本轮已实现探索光束与补给选择，下一步建议优先声音层次，再做一个波次记忆点。专门游戏策划插件检索没有找到适合本项目的工具；未额外安装无关插件。Firecrawl 缺少访问凭据，研究改用网页检索官方资料。

## UI 资源与生成记录

用内置 imagegen 一次生成、未用 CLI 或额外图像模型调用：`Assets/UI/Beach/BeachPanelIllustrated.png`。六种 Panel 复用一张图，中心留白、文字原生、按钮保留响应式与 SafeArea。PNG 外围透明；Sprite Single、alphaIsTransparency、max 1024、无 mipmap、不可读，中文 340 字符静态 atlas。仅更新既有 Card 内的背景与装饰，未重建全部 Canvas。

生成提示：Use case: stylized-concept. Create one reusable transparent mobile game UI panel sprite, NOT a game screenshot. Beach holiday, casual anime/chibi cartoon. Landscape aspect about 1.7:1. A large warm cream rounded paper card filling 92% of frame, a clean teal double outline with small coral accents. Small palm fronds at the upper left, a friendly sun/cloud motif at upper right, shells and starfish at lower corners, a gentle wave ribbon along the bottom edge. Keep the central 82% clean and empty for native Unity labels and buttons. Palette #fff7df #2a91b4 #f28174 #224c60. Soft polished painted highlights, friendly shapes, no busy decoration. No text, logos, buttons, center icons, weapons, people or characters. True alpha transparency outside the panel.

## 验证记录与手测

本轮未 Play、未切平台/构建、未写真实钱包。Edit Mode 5 组共 264 项（68+88+49+32+27）通过，另 25 项独立 JS 桥接检查通过。验证当前 398 个海域三角区域不被陆敌接纳、浅滩复现点被拒绝，陆/水各 3 条实际 NavMesh 路径检查通过。Geometry 215 / tree instances 37 / transform+tree fingerprint -2088864084 与修改前一致。

Unity 编译没有脚本错误/警告；域重载偶有 MCP WebSocket 重连警告，属于连接工具，不是游戏脚本异常。菜单、补给和横屏 HUD 在临时场景渲染后清理，`Captures/BeachSupply-*` 是 Editor 预览，不是 Play/手机截图。

手测重点：岸边/入水时陆敌不越海；Swarm08 可攻击水中玩家；打 7 发后换弹消耗 7 备弹；波间扩容不加总弹量；光束显示/触碰/跳过/重复选择；取消广告不解锁，模拟完整观看才解锁，重开能力清除；连续三波和失败的节奏；退出重开钱包保存。正式平台还未验证 SDK 转换、IL2CPP/WebGL 构建、真机广告和缓存跨启动，不能声明发布就绪。
