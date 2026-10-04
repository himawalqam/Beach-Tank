# TapADN：成功 Android Demo 与 Unity 对照修正（2026-10-04）

本轮基于 cleanup-branch 当前工作区，先只读比对，随后仅修改激励视频相关参数、桥接与传输依赖。未进入 Unity PlayMode。保留此前动画、枪械等未提交修改。

## 读取与追踪的证据

- 成功 Demo：`C:/Users/himawari/Downloads/dirichlet_ad_HaiAnXingDong/DirichletAdDemo`。真正的启动路径为 `MainActivity.kt`，不是旧 `reward/RewardHostActivity.java`。
- 已读 MainActivity 初始化/请求/缓存/展示/奖励/跳过/关闭，`App.java`、`PrivacyApplication.java`、`DemoPrivacy.java`、AndroidManifest、network_security_config、app/build.gradle、gradle/common.gradle、channel_space_ids.json。
- Unity：BeachRewardedAds、实际参数工厂 BeachAdDiagnostics、BeachAds.asset、SDK C# Config/Request/Android JNI、TapAdUnityBridge、BeachAdPrivacy、Manifest、Gradle 注入器和依赖 XML。
- Demo 与 Unity 的 `dirichlet_ad_5.3.0.1.aar` SHA256 完全一致：`1048479f6f687a716de18cdde91477e2401160095d0fbd8abc6546a86917470e`。MediaKey 程序比对相同，64 字符，报告不记录密钥。
- 使用 javap 实际读取同一 AAR 的 TapAdConfig、AdRequest、CustomUser、TapAdCustomController、TapAdSdk、WasmAdnCoreEnvironment、AdnRuntimeBootstrap、OAID 与 AndroidDeviceFacts 等字节码。core.drch 是原生运行时封装，未解密其内部 HTTP/服务端协议。

## 关键差异与因果边界

| 项目 | 成功 Demo | 修正前 Unity | 本次诊断包 |
|---|---|---|---|
| MediaId / Key / SpaceId | 1110494 / 同一密钥 / 1067998 | 相同 | 原样保留 |
| MediaName | 海岸行动 | Application.productName=海岸行动 | 相同 |
| MediaVersion | 未设置，原生对象 null | 0.2.0 | 不设置 |
| 原生启动 media_version | **"1"**（SDK 明确的默认值） | **"0.2.0"** | **"1"** |
| GameChannel | null；启动负载中空字符串 | TapTap；C# 未设置时还会补 default | 显式 null，Java 不调用渠道 setter |
| Demo 的 channel="tap" | 广告位 JSON 的本地选择器 | Unity 把 TapTap 当 SDK 渠道传入 | 不把本地选择器当 SDK 渠道 |
| Debug / shake | true / true | false / false | true / true |
| CustomUser | 1,1,1,-1,1,1,1,1 | null | 同一固定测试画像，仅 debug 构建 |
| Extra1 / UserId / Query | {} / 123 / 格斗 | 未设置 | 相同，仅诊断构建 |
| RewardName / Amount | 未设置；原生 null / 0 | 海岸支持或额外救援 / 1 | 不设置；原生 null / 0 |
| init 上下文 | Activity | Application | Activity |
| 初始化成功判定 | isInitialized=true | 不抛异常即成功 | 检查原生 isInitialized |
| 展示时机 | Cached 后且 Activity 在前台 | Load 后立即展示 | Cached 后且应用在前台 |
| OkHttp | 3.12.12 | 3.12.1 | 3.12.12 |

SDK 字节码证明 mediaVersion/gameChannel 会进入启动负载，并非仅用于日志。已知 Unity 原始错误是 **GlobalConfig HTTP 400**，因此当前最值得验证的是初始化参数在 C#→Java→原生启动请求之间的差异，尤其 media_version 与 game_channel。尚不能证明服务器具体拒绝了哪个字段，或宣称 400 已解决。

SDK 内部把 init 上下文统一转换成 applicationContext，因此原有 Application/Activity 差异不能单独解释 HTTP 400。缓存前展示是已确认的流程问题，也不能解释之前发生在加载阶段的 400。Debug 本身主要控制日志等级。

## 隐私、OAID、Android 配置

- 两边都在同意后才初始化。Demo 接受后的 Controller 开关默认 true；Unity 的空 Controller 继承同一 SDK，开关也是 true，getDevOaid 默认 null。
- 保留 Unity `personal_ads_type=0`、不申请电话/定位权限和当前隐私说明；Demo 没有该个性化限制。这是**有意保留的差异**，不能为了对照默默改变已有同意承诺。
- Demo 有额外 `oaid_sdk_1.0.23.aar`，同意后尝试加载 msaoaidsec。Unity 未添加它；5.3.0.1 AAR 自带 VivoImpl 和 Manufacturer/MSA/OAID 来源链。当前无证据证明额外 MSA 库是这台 vivo 的必需项，需要用诊断日志确认游戏内 OAID 路径，未把截图中的 OAID 硬编码进游戏。
- Demo 的包名是 com.dirichlet.ad.demo、targetSdk 36；Unity 保持 com.beach.operations、targetSdk 34。未复制 Demo 的 Activity、应用类、广泛 UI 依赖或信任用户 CA 的网络配置。
- AndroidManifest 保持原样；SDK AAR、签名、应用版本、IDs、密钥、场景、UI、存档与角色逻辑均不因本轮更改。
- 固定 UserId=123 和 CustomUser 是 Demo 对照用的测试数据，不表示真实玩家的年龄、性别、支付情况。发行包关闭 SDK debug、无测试画像，保持原业务 RewardName/Amount；应在真机定位后再决定发行请求的最终参数。

## 实际修改文件

1. `Assets/Scripts/Platform/BeachAdDiagnostics.cs`：诊断初始化/请求参数工厂；去掉显式 mediaVersion，显式清空渠道；debug 构建采用 Demo 请求；诊断摘要说明实际默认值。
2. `Assets/Scripts/Platform/BeachRewardedAds.cs`：保留原奖励门控、核验、取消与全部业务入口；记录 init 成功/缓存完成，缓存成功后等待前台再展示。
3. `Assets/DirichletAd/Runtime/DirichletAdSdk.cs`：保留调用方显式 null 渠道。未调用 WithGameChannel 的原有 SDK 调用方仍得到 Builder 的 default，ToBuilder 也保留 null。
4. `Assets/Plugins/Android/DirichletAd/src/main/java/com/dirichlet/unity/TapAdUnityBridge.java`：Activity init + 原生状态检查；debug 测试画像；缓存后且仅一次成功回调；失效缓存保护；释放本次激励 AdNative；实际原生参数及 Load/Cached/Show/ValidShow/Verify/Skip/Close 日志。其他广告类型实现未调整。
5. `Assets/DirichletAd/Editor/DirichletGradlePostProcessor.cs`：传输依赖改为 Demo 的 OkHttp 3.12.12。
6. `Assets/DirichletAd/Editor/DirichletAdDependencies.xml`：同步声明 3.12.12，避免依赖解析器恢复旧版本。
7. 本报告。

## 静态/编译验证

- Edit Mode 执行实际 C# 参数工厂、ToPlatformOptions/GetAppIdString、ToBridgePayload：ID 类型/值、密钥与 asset 相同、null 渠道/版本、debug/shake、4 项请求字段均通过。正常默认渠道与 ToBuilder 的 null 保留也通过。
- JVM 执行**实际 Java Bridge 的私有 buildConfig/buildRequest**和同一原生 AAR 的 Builder，比对 Demo 的配置/控制器/画像/请求公开字段：修正前 10 项差异，修正后 0 项。发行配置没有测试 CustomUser。测试不发送广告请求、不模拟加载成功。
- Java Bridge 编译通过。Unity 刷新编译通过，无 C# 错误。Editor 条件编译可出现原字段 nativeLoadTimeout 的未使用警告（它只在 Android Player 初始化中使用）。
- 构建与 APK 检查结果见下方，真机状态与构建结果分别记录。

## 最终 APK 验证结果

- 构建成功：Unity 2022.3.62f3c1，Android IL2CPP，Development Build，ARM64 + ARMv7，角色/关卡全开放；没有进入 PlayMode。
- 输出：`D:/unityProject/Beach-Tank/Builds/Android/海岸行动-TapADN对照诊断开发者版-20261004.apk`。
- 实际 APK 大小 **454,322,110 字节（454.32 MB）**；BuildReport 的 1,766,641,886 字节是构建内容统计，不能当成 APK 文件大小。
- APK SHA256：`a1af95276a1809f5395e505f0544c90216d6d1f55d69b7d5651f7954b62d6988`，与旧持枪版不同，已确认包含新的缓存完成及诊断桥代码。
- 最终 BuildReport：**Succeeded，0 errors，2 warnings**。警告分别为原字体对象名称 BeachRound/文件名 BeachSans 不一致，以及 Gradle 注入器在没有 repositories 块时自动添加仓库的提示；依赖与构建均完成。Console 未清空，之前的失败记录保留供排查。
- 第一轮因系统提交内存耗尽导致 Burst/IL2CPP 失败；其部分写入的 Burst 哈希缓存又导致第二轮 AccessViolation。保留失败记录，将 `Library/BurstCache/Android-Arm` 的生成缓存移入 `.utmp/tapadn-demo-compare/burst-cache-before`，重新生成后构建成功。仅本次构建使用 2 个并行任务，IL2CPP 参数及进程环境已恢复，未关闭 Burst 或任何校验。
- APK 签名、ZIP CRC、包名 com.beach.operations、版本 0.2.0 / code 3、target SDK 34、双向横屏与 debuggable 均通过；Manifest 无新增电话/定位/全应用列表权限。
- 从 APK DEX 的实际 BuildConfig 静态字段读取 **SDK 5.3.0.1 / 50300001**。core.drch、两种 ABI 的 libdirichlet.so、Ionia 数据与同一成功 Demo AAR 字节相同。
- 实际 APK 的 BeachAds 序列化对象仍为 **MediaId 1110494、SpaceId 1067998、原密钥**；整个源 BeachAds.asset 未修改。
- Gradle 工程实际依赖 OkHttp **3.12.12**；对**本次 Gradle 编译出的 debug Bridge 类**再运行原生 Builder 参数比对，仍为 0 差异。
- Android IL2CPP 生成代码确认新初始化工厂、诊断请求和开发者模式判断均已进入 Android Player；编辑器诊断窗口未打包。
- TMP 在构建中自动保存了动态字体的两个默认标点字图缓存。构建后只恢复该自动保存到本轮开始的文件内容，保留原有用户字体修改；不更改字体设计或任何 UI。该运行时字图生成不影响广告参数校验。
- 当前 adb devices 为空：**没有完成本游戏新 APK 的真机加载、展示或奖励验证，不能把成功打包视为 HTTP 400 已消失。**

验证详情存于 `.utmp/tapadn-demo-compare/` 的 parameters、oracle、APK verification、manifest 和 scope 报告；其中没有输出媒体密钥原值。

## 真机复测步骤

1. 用新 APK 覆盖安装，保留原存档。当前 USB 未检测到设备，本轮未安装或请求真机广告。
2. 主菜单点击“支持作者”，同意后观察 nativeConfig：MediaId=1110494，version/channel=null，debug=true；启动负载版本默认 1。
3. 预期：init isInitialized=true → loadRewardVideoAd → onRewardVideoAdLoad → onRewardVideoCached → showRewardVideoAd → onAdShow → onAdValidShow。
4. 完整观看依赖 onRewardVerify=true 发一次奖励；跳过/关闭不能独立发奖。重复点击、取消加载、后台加载后回前台也应保持一次回调和无后台弹出。
5. 若仍是 400，保留新诊断日志的时间、失败阶段、SDK 返回 message，并逐项隔离剩余差异。不要把“参数一致/成功构建”当作广告服务成功。
