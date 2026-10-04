# 海岸行动：真机激励广告 HTTP 400 排查材料

## 可发送给平台技术支持的内容

Android 游戏「海岸行动」接入 TapADN Unity SDK 5.3.0.1，使用测试媒体和测试激励视频广告位。真机点击自愿观看入口、同意后加载失败，请协助查询下面时间附近的 GlobalConfig 请求及具体拒绝原因。

- 媒体 ID：1110494
- 激励视频广告位 ID：1067998
- 包名：com.beach.operations
- 应用版本：0.2.0，versionCode 3；Unity 2022.3.62f3c1，IL2CPP 开发者构建
- 设备：iQOO Z9 Turbo，vivo V2352A，Android 16 / API 36
- 失败时间（手机时间，UTC+08:00）：2026-10-04 12:31:08、12:33:02
- 网络对照：第一次 Wi-Fi；用户切换到手机流量后再次失败，原生日志一致
- 用户已在测试工具登记该手机的非空 OAID；尚未确认游戏 SDK 实际读取和上报的 OAID 是否相同
- 已核验已安装 APK 的 SHA256 与交付诊断版完全一致；实际 APK 媒体 ID、广告位 ID、媒体密钥与用户提供的配置一致

原生 SDK 日志：

```text
10-04 12:31:08.445 E DirichletNative: dirichlet::host_api::functions: GlobalConfig HTTP error: 400
10-04 12:31:08.459 W Unity: [Beach-Tank/TapADN] 广告加载失败 · 400
10-04 12:31:08.459 W Unity: HTTP error: status=400

10-04 12:33:02.418 E DirichletNative: dirichlet::host_api::functions: GlobalConfig HTTP error: 400
10-04 12:33:02.535 W Unity: [Beach-Tank/TapADN] 广告加载失败 · 400
10-04 12:33:02.535 W Unity: HTTP error: status=400
```

客户端错误 Message 和本次原生日志没有提供 session_id、具体请求地址或响应正文。请检查测试媒体 1110494 的当前密钥、启用/准入状态和 GlobalConfig 请求参数校验，并确认该 SDK 版本在 Android 16 上是否存在相关已知问题。如需请求编号，请告知此失败阶段如何获取。

## 本地调查结论与边界

- 已成功通过 USB 读取本游戏的 Unity 与原生 SDK 日志，不再仅依赖界面截图。
- 直接证据把失败范围缩小到 SDK GlobalConfig HTTP 请求。当前无法确认具体是媒体配置、签名校验、SDK 请求兼容性或其他服务端拒绝条件；不能据此宣称实名认证、密钥、OAID 或库存是根因。
- 两种网络均复现，削弱“只由当前 Wi-Fi 导致”的假设；未取得实际请求 URL，不能完全排除共同的网络中间环节。
- 同时观察到旧 OkHttp 通过反射访问部分 Android 16 Conscrypt 隐藏接口被拒绝。没有捕获到相关 SSLHandshakeException，不能把这些提示直接认定为 HTTP 400 的原因。
- 已安装 APK SHA256：14c6354d2f1a13e68b0dda787b3708a905584544118c5e789357ec695c929767。
- 脱敏采集记录：`.utmp/ad-400-diagnostics/device-ads-20261004-123045.log`，30 条广告/网络相关日志。只按游戏 PID 采集，不保留其他应用日志，不保存媒体密钥及设备标识原值。
- 初始主进程日志为空。显式日志过滤、短时调整日志标签并重启游戏后收到 Unity 启动日志与上述失败记录。日志总开关属性修改被系统拒绝，没有绕过限制，不能把成功采集归因于这个未成功的修改。
- 结束后已恢复：`log.tag=M`、`log.tag.Unity` 为空、`log.tag.TapAdUnityBridge` 为空；`persist.sys.log.ctrl=no` 保持原值。采集进程已结束。
- 本轮没有修改游戏脚本、SDK、广告配置、场景或存档，没有重新安装/打包，没有进入 Unity PlayMode，没有向平台发送消息。

官方错误处理及 session_id 说明：[TapADN Android 接入文档](https://ssp.dirichlet.cn/docs/dirichlet-sdk/sdk-guide/)。本文是待用户提交的排查材料，不代表问题已经修复。
