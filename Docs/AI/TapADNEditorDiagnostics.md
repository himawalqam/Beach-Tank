# Unity 编辑器广告诊断（2026-10-04）

## 操作入口

Unity 菜单 **Tools → Beach Game → Ad Diagnostics**。不需要启动游戏或进入 PlayMode。

- **检查实际 SDK 参数**：读取 `Assets/Resources/BeachAds.asset`，使用与运行时相同的 Builder，检查 SDK 的 `ToPlatformOptions / GetAppIdString / ToBridgePayload` 映射。显示媒体 ID 的 long/string 传递、广告位 ID 的 long 类型、奖励字段和密钥映射一致性；密钥不显示。
- **尝试观看激励广告（检查平台）**：输出本地限制码 `EDITOR_NATIVE_ADS_UNSUPPORTED` 及说明。该码由游戏的诊断工具产生，不是 SDK 服务端错误，也不是 HTTP 400。当前 SDK 无法在 Unity Editor 播放真实广告。
- **查看已采集的 400 日志（历史记录）**：从本地已有脱敏采集文件显示 GlobalConfig 和 Unity 错误；明确标为历史记录，不连接设备、不产生新请求。

三个按钮的结果同时显示在窗口和 Unity Console，支持选中复制。窗口不修改场景、存档、配置或 SDK 状态。

## 编辑器限制的代码证据

`Assets/DirichletAd/Runtime/DirichletAdSdk.cs` 的桥工厂仅在 `UNITY_ANDROID && !UNITY_EDITOR`、`UNITY_IOS && !UNITY_EDITOR` 使用原生桥。其余平台选用 `NoopDirichletBridge`。Noop 的 Init、Load、Show 返回模拟成功，没有真实广告或网络请求。

以前 `BeachRewardedAds.Request` 在 DesktopTesting 提前返回，菜单使用“模拟完整观看”直接完成回调。因此编辑器原来没有执行真实 Android 请求。现在 Unity Editor 的真实广告入口明确失败并打印原因，不再模拟观看成功或发奖。WindowsPlayer 的现有测试入口保留。

这项改动不能通过编辑器复现真机 HTTP 400；不得把 Noop 的返回、编辑器本地检查或历史日志当成服务端响应。当前手机 GlobalConfig 400 仍可能来自我们的参数/接入代码、SDK 请求或服务端校验，根因尚未确认。

## 日志与运行时改动

- `BeachAdDiagnostics` 共用 SDK 配置/请求构建；没有更改媒体 ID、密钥、广告位或奖励内容。
- 同意后实际初始化和加载步骤在开发者构建中打印阶段、时间、本地 requestId、应用/媒体/广告位。localRequestId 是客户端关联号，不是服务端 session_id。
- SDK 失败的 Console 与手机 TMP 均保留完整 Code / Message，不再限制 1024 字符。消息里的 session_id 若存在则保留。
- 初始化、加载、展示的异常不再只给泛化文字，记录异常类型和脱敏原因。
- 密钥、具名设备标识、Bearer token、URL 查询签名脱敏；不打开 SDK 全局调试，不修改官方 SDK，不添加自行拼接的私有接口请求。
- 游戏菜单的编辑器错误面板保留原因及返回按钮，原有 UI 尺寸和场景布局不变。

## 本轮验证

- 使用当前 Unity 2022.3.62f3c1 自带 Roslyn 和项目生成的编译参数，在 `.utmp` 独立输出：运行时 Editor 分支、EditorWindow 和 Android 分支均编译成功。Editor 分支保留 `nativeLoadTimeout` 仅在 Android 使用的 CS0414 提示；Android 与 EditorWindow 编译无警告。
- 19 项离线检查通过：实际 SDK Builder 的媒体 ID/密钥/名称映射、JNI appId、广告位/奖励字段类型，日志脱敏，Console 与手机 TMP 完整消息一致，空错误及编辑器限制说明。没有使用真实账号密钥发请求。
- 验证代码和输出在 `.utmp/ad-400-diagnostics/`。离线检查不是 Unity 运行时或 EditMode 场景验收。
- 本地 MCP HTTP 服务拒绝连接，CLI 未安装，现有 Unity Editor 进程仍在运行；已请求用户连接 MCP。窗口点击、当前场景不变和实际 Unity Console 输出尚未通过 live Editor 验证。
- 不连接手机测试，不进入 PlayMode，不重新打包，不改 ProjectSettings 或任何场景/资产配置。

## 手机 TMP 错误详情（后续修正）

- 主菜单的支持作者、局内额外救援失败后，保留原广告面板及返回/关闭按钮。普通包和开发者包都可以查看完整错误，不再仅显示首行或立刻关闭面板。
- `BeachAdErrorText` 在原 TMP 区域内创建竖向 ScrollRect，固定原字号、自动换行、禁止富文本解释，长消息上下滑动查看。复制原 anchors、尺寸和 Scale；不修改任何场景或 Prefab。再次请求前恢复原文字样式和普通提示布局。
- 错误详情包括失败阶段、SDK Code / Message、发生时间、客户端关联号、平台、包名、版本、媒体/广告位 ID。日志与屏幕均脱敏，不显示密钥和设备标识。奖励核验失败也保留 SDK Message。
- 复活错误面板打开期间，沿用现有倒计时暂停规则，关闭后可重新请求，不发放失败广告奖励。
- 若 SDK 仍只返回 `HTTP error: status=400`，会明确显示缺少响应正文/具体原因；不会把客户端关联号冒充服务端 session_id。这次改动用于显示诊断，并未修复未确定的 HTTP 400 根因。
- Editor、EditorWindow、Android 分支均通过离线编译；19 项离线映射/脱敏检查通过，其中长消息尾部 session_id 在 UI 和 Console 都完整保留。未做 PlayMode 或手机视觉/触摸验收，未生成新 APK；需要重新打包安装才会更新手机 UI。
