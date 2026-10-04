# TapADN Android 接入检查（2026-10-03）

## 当前状态

项目已经导入官方 TapADN / Dirichlet Unity SDK 5.3.0.1。本次沿用已导入的 SDK、现有激励视频接口及“支持作者 / 广告额外救援”入口，修正回调处理，没有重复安装 SDK，也没有新增广告类型。

Unity 版本为 2022.3.62f3c1；Android 包名为 `com.beach.operations`。项目已有广告同意面板、游戏隐私说明及广告服务隐私说明入口。

唯一配置资源：`Assets/Resources/BeachAds.asset`。用户随后创建了测试媒体和测试激励视频推广位。MediaKey、MediaId `1110494`、激励视频 SpaceId `1067998` 已通过 Unity SerializedObject 写入并确认保存到磁盘；本说明不记录密钥内容。用户提供的推广位截图显示 Android、测试中、激励视频 / 模板渲染，并已开启后台开关。目前 `enabledForAndroid` 仍关闭，游戏隐私页面地址尚未填写。代码接入与编译检查通过，不代表已成功加载真实广告或产生收益。隐私页面地址齐全后再开启 Android 广告并进行手机验证。

用户明确要求不接入开屏广告。已检查游戏自身 `Assets/Scripts/` 下的调用：广告入口只有玩家主动点击“支持作者”和“广告额外救援”时的激励视频请求，没有启动时开屏、插屏、横幅或信息流请求。原始 SDK 提供的其他广告类型接口保留，游戏不调用它们。

## 从哪里获取参数

1. 登录 [Dirichlet 媒体管理平台](https://ssp.dirichlet.cn/)，按提示完成账户、主体信息及协议流程。
2. 新建媒体，即游戏的广告应用，选择 Android 和 TapADN SDK 接入，包名使用 `com.beach.operations`。开发阶段可先建立测试媒体。
3. 找到该媒体的媒体 ID 和媒体密钥，分别填入 `mediaId`、`mediaKey`；具体页面名称以实际后台为准。它们不是 TapTap 游戏 ID、用户 ID 或设备 ID。
4. 在该媒体下新建“激励视频”推广位，开发阶段可先使用测试推广位。将推广位 ID 填入 `rewardedSpaceId`。
5. `privacyPolicyUrl` 应为游戏自身公开可访问的 HTTPS 隐私政策页面；广告平台的隐私政策链接不能代替游戏自己的页面。当前项目没有已配置的游戏隐私页面地址。
6. 参数齐全后勾选 `enabledForAndroid`。通过后台“流量管理 → 测试工具”辅助调试。正式上线前，媒体和推广位需要转为正式、后台开启，并按平台流程审核。

不需要向 Codex 提供登录密码；只需要本游戏的媒体 ID、媒体密钥、激励视频推广位 ID 及游戏隐私页面地址。

参考：[官方接入流程](https://ssp.dirichlet.cn/docs/ssp-guide/)、[官方 Unity 接入文档](https://ssp.dirichlet.cn/docs/dirichlet-sdk/sdk-guide-unity/)。

## 本次实际修改

### `Assets/Scripts/Platform/BeachRewardedAds.cs`

- 保留现有统一奖励接口、请求编号、同意后初始化及 Android / 编辑器 / WebGL 分支。
- 重用广告加载接口；SDK 已初始化时直接加载，不重复初始化。
- 所有 Shown、Closed、RewardVerified 回调同时检查本次请求编号与广告对象，忽略取消后及旧请求的回调。
- 广告关闭时，若核验结果已经到达，按结果结束；若核验未到达，保留 SDK 回调路由，短暂等待。不会以“成功打开”“关闭”或“跳过”替代 SDK 奖励核验。
- 支持“核验先到”和“关闭先到”两种顺序。重复回调不会重复奖励。
- 结束前先撤销请求，清理旧对象不会影响完成回调中发起的新请求。
- 分开处理加载、请求打开、播放、关闭后核验；不再把视频播放时间算入加载超时。
- Android 暂停或失去焦点时暂停前台超时判断，恢复后给予排队回调 0.75 秒处理时间。
- 加载超时 25 秒、前台打开超时 10 秒、关闭后核验等待 5 秒，均为可在组件 Inspector 调整的序列化字段。
- 加载和播放异常会结束为失败；保留短错误说明及 SDK 错误码，不输出媒体密钥。

### `Assets/Scripts/UI/BeachMainMenu.cs`

- 沿用当前广告面板。用户同意后隐藏“同意并观看”按钮，显示加载 / 打开 / 播放 / 核验状态。
- 支持作者广告加载失败时显示结果说明。

### `Assets/Scripts/UI/BeachRunUI.cs`

- 额外救援广告面板显示同样的当前状态，并在同意后隐藏同意按钮。
- 关闭面板时释放对本次广告状态的引用。

### 保留的 Android 设置

没有修改原始 SDK、AAR、AndroidManifest、Java 隐私桥、场景文件或 ProjectSettings。原有“同意前不初始化、不请求广告”的入口、关闭个性化广告及不申请电话 / 定位权限的处理继续使用。

## 验证与限制

- Unity 编辑器脚本编译通过，Console 无 Error / Warning。
- 通过 Unity `PlayerBuildInterface.CompilePlayerScripts` 实际编译 Android 玩家脚本，共生成 22 个程序集，包含游戏及 Dirichlet SDK，Android 专用条件编译分支通过。
- 使用项目配置的 OpenJDK、Android API 34、Unity Android 类库及官方 AAR，编译 `BeachAdPrivacy.java` 与 `TapAdUnityBridge.java` 成功。javac 仅有 source 8 的工具链兼容提示。
- 21 项 EditMode 回调检查通过，覆盖先核验后关闭、先关闭后核验、核验失败、跳过、超时、长视频、重复事件、取消、旧事件、后台返回及回调重入。使用实际 SDK 事件分发与应用处理函数，不加载真实广告。由于普通 MonoBehaviour 不在 EditMode 接收运行时生命周期消息，禁用检查显式调用了 OnDisable。
- 验证记录和可复跑的临时脚本在 `.utmp/tapadn-integration/`。
- 全程没有进入 PlayMode，没有生成新的 APK。活动场景仍为 SampleScene，保持未修改状态。
- 仍需后台参数及游戏隐私页面。配置后需通过手机验证真实广告加载、无填充、播放、提前关闭、核验、切后台、网络中断，以及一次额外救援只发放一次。当前无法确认广告填充或收益。

## 游戏隐私页面交付（2026-10-03）

- 用户授权创建并提交独立公开仓库 `himawalqam/beach-tank-privacy`；没有提交或覆盖 Beach-Tank 游戏仓库的其他修改。
- 用户确认公开运营者名称为 `himawalqam（个人开发者）`，联系邮箱为 `kmhuixing@163.com`。
- 已提交根目录 `index.html`、`README.md`、`.nojekyll` 到该仓库 `main`，最新提交为 `d5b48c30bd8197b53e949110c7014194da5946c0`；远端 HTML 与检查后的本地内容一致。
- 页面根据当前本地存档、可选激励视频、实际 APK 权限和 TapADN 5.3.0.1 编写，没有包含 SDK 密钥；如实披露了默认控制器下可能涉及的网络、标识、传感器及系统可查询应用信息。
- 使用隔离的无界面 Chrome 验证 320 / 390 / 768 / 1280 像素页面，无横向溢出；HTML 结构、目录锚点、公开联系方式检查通过。
- 待用户在仓库 Settings → Pages 选择 Deploy from a branch / main / /(root) 并 Save。预期 HTTPS 页面：`https://himawalqam.github.io/beach-tank-privacy/`。交付检查时该 URL 返回 404，尚未部署。
- 没有将未部署 URL 填入 `BeachAds.asset`，没有开启 Android 广告，也没有进入 PlayMode。页面部署并实际可访问后再继续配置及 Android 真机测试。

## Pages 上线与测试广告配置

- 用户完成 `main` / `/(root)` 发布设置后，GitHub Actions 的 `pages build and deployment` 已成功：[部署记录](https://github.com/himawalqam/beach-tank-privacy/actions/runs/37134810920)。
- 实际访问 `https://himawalqam.github.io/beach-tank-privacy/` 返回 HTTP 200，页面包含游戏名称和已确认的联系邮箱。
- 在确认正确 Unity 实例、未进入 PlayMode、无编译与 Console 错误后，通过 SerializedObject 只更新 `BeachAds.asset` 的两项：填写上述 `privacyPolicyUrl`，并设置 `enabledForAndroid = true`。保存后 `Valid = true`；媒体 ID、激励视频 ID、密钥、GUID 和其他资产内容保持不变。
- 当前使用的仍是后台测试媒体 1110494 / 测试激励视频 1067998。没有请求真实广告、添加开屏广告或生成新 APK；已有 APK 不包含本次新配置，需要重新构建后进行 Android 真机广告验证。
- 更新前配置备份在 `.utmp/tapadn-integration/BeachAds-before-live-policy.asset`，该本地备份包含密钥，不提交到公开隐私仓库。

## 开发者名称与 Android 开发者包（2026-10-04）

- 用户确认对外开发者名称改为 `彗星撞地球（个人开发者）`，联系邮箱不变。已更新独立隐私仓库的 index.html 与 README.md，最新提交 `f1f4d0d5c7a3afb0683b5ff4dc64ee244f7c9ada`。实际 HTTPS 页面返回 200，包含新名称，旧对外名称已替换。
- 交付 APK：`Builds/Android/海岸行动-开发者测试版-20261004-复核.apk`，442856355 字节（422.34 MiB）。Android / IL2CPP / ARM64 + ARMv7，版本 0.2.0（code 3），包名 `com.beach.operations`。
- 使用 Development 构建；确认统一 DeveloperVersion 由 Debug.isDebugBuild 决定，12 个角色与 25 个章节全部可用，未改写存档或永久赠送解锁。
- 初次构建成功，但出现编辑器待编译改动提示；请求编辑器编译刷新后重新构建。最终构建任务 `build-7fac81bc86` 成功，0 个构建错误，仅保留已有的字体资产对象名 BeachRound / 文件名 BeachSans 不一致提示。最终报告在 `.utmp/ad-developer-build-20261004/final-build-report.json`。
- APK 完整 ZIP CRC 检查通过；两套 libil2cpp、原生 TapADN SDK、Unity Java 桥与关闭个性化的隐私桥均存在。实际读取 APK 内 BeachAds 序列化资产，确认广告开启、测试媒体/激励视频 ID、媒体密钥与当前配置一致、已上线隐私网址均已打入包内；没有输出密钥。
- APK v1 / v2 签名校验通过，沿用旧测试包的 Android Debug 签名。SHA256：`24ed73de4be733dd8ce283a5fdbd08848d5a684980e9d1decacee6f0465534a0`。
- 构建前后两个正式场景、广告配置和广告脚本 SHA256 一致，活动场景无未保存修改。全程没有进入 PlayMode，未添加开屏广告，未在电脑或设备上请求真实广告。
- 真机验证入口为主菜单“支持作者”，以及满足现有复活流程条件后的“额外救援”。真实填充、播放、回调奖励、网络中断和后台恢复仍需 Android 设备测试。

## 真机广告加载 400 排查（2026-10-04）

- 用户报告安卓真机显示“广告加载失败 · 400”。目前仅有错误码，没有 SDK Message / session_id，尚未确认服务端拒绝的具体原因。
- 原包实际序列化广告配置已核验，测试媒体 ID 1110494、激励视频广告位 ID 1067998、密钥及隐私网址均已打入；不能由 400 单独推断实名认证未通过。
- 官方 Android 文档要求同时记录 Code / Message，Message 中的 session_id 可交给技术支持定位；官方常见错误码表未列出 400。
- `BeachRewardedAds.FailNativeSdk` 为初始化、加载失败保留详细 Message，隐藏媒体密钥及具名标识/凭证字段，转义 TMP 富文本字符，再记录单次日志并完成失败回调。取消或旧请求的错误不会改写当前错误或发奖。
- `BeachMainMenu` 在开发者版本中沿用广告面板停留显示错误详情，隐藏观看按钮、保留返回按钮；普通版菜单只显示简短状态。没有调整场景、UI 尺寸、SDK、后台参数或广告类型。
- 25 项 EditMode 回调检查通过，新增详细原因/session_id 保留、旧请求失败隔离、密钥和标识脱敏、空消息及失败不发奖检查。记录在 `.utmp/tapadn-integration/callback-validation.json`。
- ADB 当前没有已连接设备；没有进入 PlayMode，也没有由电脑发起真实广告请求。仍需真机返回完整错误文本才能确定 400 根因。
- 诊断包：`Builds/Android/海岸行动-开发者广告诊断版-20261004.apk`，432.89 MiB，SHA256 `14c6354d2f1a13e68b0dda787b3708a905584544118c5e789357ec695c929767`。Android 开发者构建成功（0 错误）；原有字体对象名提示及编辑器待编译改动提示仍出现，共 2 条构建警告。实际 APK metadata 包含新诊断方法，IL2CPP 代码包含 SDK Message 读取，配置、两种 ABI、签名和 ZIP CRC 检查通过。构建后再次请求编辑器完整刷新及编译；本次未修改任何编辑器后处理脚本。
- 构建证据、实际 APK 配置验证、场景及配置未改变的哈希记录在 `.utmp/ad-400-diagnostics/`。这是诊断能力修正，不代表 400 或真实广告填充已修复。
- 完整刷新/编译后再次构建复核包 `Builds/Android/海岸行动-开发者广告诊断版-20261004-复核.apk`，最终任务 `build-ca529e98eb` 成功、0 错误、1 条原有字体对象名警告，待编译改动警告不再出现。最终 APK 大小及 SHA256 与首轮诊断包一致，配置、ABI、CRC、签名复核通过；最终报告 `final-build-report.json`。交付使用复核包。

### 真机截图补充：HTTP 400

- 用户在诊断版提供完整截图，详细消息为 `HTTP error: status=400`，未包含 session_id。当前已确认 HTTP 层返回 400；仍不能据此确定哪个服务、参数或后台状态导致拒绝。
- 继续逐层检查 C# 初始化参数、MediaId 转字符串、Java Long 解析、SpaceId JSON、Java AdRequest Builder 和 RewardVideoAdListener.onError。当前 ID 传递及加载接口匹配 SDK，未发现可证实的参数串位。
- SDK Java 初始化仅确认本地 TapAdSdk.init 未抛异常，因此初始化成功不等于服务端已验证媒体密钥。包内密钥与用户提供值一致，也不等于后台当前密钥及投放配置有效。
- 官方常见错误码表的“无填充”为 103002；截图的 HTTP 400 不能直接归因无广告库存或实名认证审核。
- SDK 中还存在文件下载的 HTTP 失败，但其可读 Java 错误文本为 `HTTP error:` 加数字、错误码为 1007，与截图文本不同，不能把截图直接认定为广告素材下载失败。
- 广告后台浏览器读取超时；ADB 没有设备。待用户完成 Wi-Fi/移动数据对照，并核对后台媒体及广告位开关/测试工具结果，或连接 USB 读取本应用日志。此次没有进一步修改游戏或 SDK，也没有再次打包。

## 续接记录（2026-10-04，用户要求今晚停止、明天继续）

- 当前未解决问题：Android 真机激励视频加载失败，Code 为 400，完整 Message 为 `HTTP error: status=400`，没有 session_id。不能把此错误直接归因于实名认证审核、无填充或某一个参数。
- 测试手机：iQOO Z9 Turbo，OAID Demo 截图显示 vivo V2352A、Android 16 / API 36。用户已获取非空 OAID 并在平台测试工具登记设备，重试仍返回相同 400。此记录不保存设备 OAID 原值。
- 测试工具的官方定位为广告预览与调试；登记测试设备没有解释服务端拒绝原因，不能以此确认游戏 SDK 实际上报了相同 OAID。Wi-Fi / 移动数据对照结果尚未得到用户确认。
- 媒体 ID 1110494、激励视频广告位 ID 1067998；包名 com.beach.operations；核心 SDK 5.3.0.1。实际 APK 中的参数与用户提供值一致，但 SDK 本地初始化成功不证明服务端已验证参数。
- 已交付诊断开发者 APK：`Builds/Android/海岸行动-开发者广告诊断版-20261004-复核.apk`。详细 SDK 错误会保留在现有主菜单广告面板，密钥脱敏；25 项 EditMode 回调检查通过，Android 复核构建成功。不要为同一份泛化错误再次盲目改参数或打包。
- 明天（2026-10-05）用户回来后优先连接手机 USB，读取本游戏的失败请求日志；确认实际请求服务、SDK 上报的设备标识是否取得，以及可用的响应/请求标识。若客户端仍只有泛化 400，则整理媒体/广告位、SDK 版本、包名、设备系统和实际失败时间，供用户交平台技术支持查询服务端拒绝记录。未经用户授权不要向外发送日志或消息。
- 持续约束：不进入 PlayMode；保留当前游戏、场景、UI、存档及所有现有工作区改动；不改广告类型，不添加开屏广告。当前 ADB 未连接设备，后台页面读取超时。
- 用户明确要求今天休息，记录后停止本轮工作；未约定自动执行时间，不创建自动运行或提醒。

## USB 真机续接结果（2026-10-04）

- 用户明确恢复排查，手机已授权 USB 调试，com.beach.operations 已安装且运行。已安装 APK 哈希与交付诊断开发者包完全一致。
- 起初游戏主进程日志为空；短时调整日志标签并重启游戏后成功采集 Unity 和原生 SDK 日志。系统拒绝修改 persist.sys.log.ctrl，没有绕过限制。
- 关键新证据：2026-10-04 12:31:08 与 12:33:02（手机 UTC+08:00），DirichletNative 均输出 `dirichlet::host_api::functions: GlobalConfig HTTP error: 400`，随后 Unity 错误回调显示 `HTTP error: status=400`。用户确认 Wi-Fi 与切换后的手机流量都失败。
- 目前定位到 GlobalConfig HTTP 请求失败，没有实际请求地址、响应正文或 session_id，具体拒绝条件仍未确认。不能继续凭 400 猜测实名认证、密钥或 OAID。
- 采集结束，临时日志标签已恢复原值；未修改游戏/SDK/广告配置、未打包、未进入 PlayMode。
- 完整脱敏记录与可交技术支持的材料见 [TapADNDevice400Report.md](TapADNDevice400Report.md)。下一步需要平台查询对应时间的 GlobalConfig 拒绝记录，核对当前媒体密钥/准入状态及 SDK 请求校验。材料未对外发送。

## 编辑器诊断续接（2026-10-04）

- 用户要求停止手机测试，改为编辑器按钮和日志诊断。已添加无需 PlayMode 的 `Tools/Beach Game/Ad Diagnostics` 窗口。
- 检查 SDK 源码确认：Unity Editor 使用 Noop，Init/Load/Show 模拟成功，无真实网络或广告。不能承诺编辑器真实观看或用编辑器限制代替真机 400 的原因。
- 本地窗口检查同一份运行时 SDK 参数构建和实际包装层映射，并输出编辑器限制及已有 400 历史日志；编辑器游戏入口不再模拟观看成功。运行时增强完整脱敏错误日志和初始化/加载阶段日志。
- Editor/EditorWindow/Android 分支离线编译成功，19 项真实 SDK 参数映射和日志检查通过。当前 MCP 本地服务未运行，live Editor 按钮验收等待连接；未连接手机或进入 PlayMode。
- 使用说明与限制：[TapADNEditorDiagnostics.md](TapADNEditorDiagnostics.md)。400 根因仍未确认，接入代码没有被排除。

## 手机 TMP 错误详情（2026-10-04）

- 用户要求在手机 TMP 显示完整错误。移除 1024 字符截断，菜单/额外救援失败面板持续显示完整 Code/Message 和脱敏的请求配置上下文，长文字在原区域内竖向滚动；奖励核验 Message 同样保留。重新请求恢复普通提示样式。
- 未改场景布局、字体、SDK、广告 ID/密钥、存档或奖励发放条件。SDK 没有提供的响应正文不编造；HTTP 400 根因仍未确认。
- 离线 Editor/EditorWindow/Android 编译及 19 项检查通过。没有连接手机、进入 PlayMode 或重新打包。
