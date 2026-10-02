# 章节节奏、续玩与安卓环境

2026-10-01。Unity 2022.3.62f3c1 / URP。所有游戏检查和界面预览均在 Edit Mode 完成，没有进入 Play Mode。

## 章节为什么反复出现 0/3、0/4

旧实现每个阶段都重新创建同一种章节任务，目标数量还按 `ObjectiveCount + wave - 1` 增加。守军清完而目标没完成时，又会重新派出整批敌人，所以玩家容易以为只能一直打怪。

现在每章仍有三个阶段，但核心任务只出现一次：

1. 核心任务：本章的占领、回收、破坏、护送、限时生存或清敌任务。
2. 突破敌群：短清敌阶段。
3. 首领战或撤离清场：完成后结束章节。

核心任务目标数量固定，完成即可进入强化选择；不用再等剩余守军全部清完。先清完守军时不会为未完成的目标反复生成新守军。第一章的陆地敌人数由 4 / 6 / 8 降到 3 / 4 / 5；后续清敌阶段最多 7 个陆地敌人。第 5、15、22 章的第一阶段生存时间分别调整为 30、35、40 秒，占领每个信标最多需要 6 秒，破坏目标的耐久也降低。

现有地图、Terrain、TerrainCollider 和 NavMeshSettings 保持不变。

## 任务如何辨认

顶部显示章节、阶段、阶段名称和具体操作，例如“站进蓝色大圈守住信标 1/3 · 剩余 6 秒”。2026-10-01 的手机 UI 修正将任务压缩到顶部两行，方向与距离也放入这两行，取消浮动屏幕指针和悬浮大段世界文字。当前目标保留蓝色地面范围及较细的光柱；占领完一个信标，标记自动移到下一个，已完成目标不继续显示为待办。详见 [安卓 UI 与触摸修正](PhoneUIAndTouchFixes.md)。

回收任务说明走近蓝光补给箱，破坏任务说明射击蓝光设施，护送任务指向当前航段的岸边护航点。目标生成位置会检查干燥地面、地图范围和完整 NavMesh 路径，优先选择玩家能够到达的位置。

## 每章续玩存档

每章分别保存阶段、任务完成数量与对象掩码、计时和占领进度、护送已停靠站、局内等级及经验、强化、已得金币统计、救援使用状态。完成目标、阶段、强化选择、暂停、回营地、应用失焦或退出时保存；战斗中另外每 5 秒保存一次。

再次选择有续玩档的章节，会出现“继续进度 / 重新开始 / 返回营地”窗口。继续会恢复目标、等级和强化；当前阶段未清敌人重新部署，玩家生命和弹药恢复，护送从已完成的停靠站继续。重开只清除本章续玩档。章节胜利后删除该章续玩档，其他章节的档保留。

钱包已经实际结算的金币不会因为读取续玩档再次发放。章节中途选择强化前退出，回来仍停在强化选择，完成阶段不会重复结算。历史上未保存的战斗无法追溯恢复；新增存档从本次更新后的出击开始记录。

资料快照写入版本由 1 升到 2，继续读取已有 v1 档。PlayerPrefs 键仍为 `BeachTank.Profile.v1`，保留原资料及备份；不会启动即强制覆盖旧档。未来版本、非法存档和读取失败仍受原存储保护。

## 开发版与正式版

`Tools > Beach Game > Android > Developer Version` 是带勾选状态的开关，与 Unity Build Settings 的 `Development Build` 是同一个设置。

- 勾选：编辑器测试及生成的开发版开放全部 25 章，主页标明开发者版本。
- 取消勾选：正式版使用正常通关进度，新用户从第 1 章开始逐章解锁；已有玩家进度保留。

运行在 Windows 不再自动视为开发版。开发版跳到后面的章节测试，不会把正常通关档直接解锁到该章；按已有进度正常通关仍可保存解锁。

## 安卓工具链安装

Unity Hub 原来未安装 Android Build Support。使用本机 Hub 发布清单中与 **2022.3.62f3c1 / 1623fc0bbb97** 完全匹配的官方安装包安装该模块，模块位于编辑器的 `Editor/Data/PlaybackEngines/AndroidPlayer`。安装包签名验证为 Valid，MD5 与 Hub 清单一致；依赖压缩包进行了 CRC 检查。

SDK、NDK、JDK 安装到有写权限的独立目录，并配置到 Unity Android External Tools，避免依赖文件写入 Program Files 被拒绝：

| 工具 | 路径或版本 |
| --- | --- |
| SDK | `D:\UnityAndroid\2022.3.62f3c1\Toolchain\SDK` |
| NDK | `D:\UnityAndroid\2022.3.62f3c1\Toolchain\NDK`，23.1.7779620 / r23b |
| JDK | `D:\UnityAndroid\2022.3.62f3c1\Toolchain\OpenJDK`，11.0.14.1 |
| Gradle | 编辑器 AndroidPlayer/Tools/gradle，7.5.1 |
| Android 平台 / Build Tools | API 34 / 34.0.0 |
| ADB | 1.0.41，platform-tools 32.0.0 |

SDK 许可已接受。JDK、ADB、Clang、Gradle 和 AAPT 的命令行检查成功，Unity 已识别 Android Build Support。依赖选取遵循 [Unity 2022.3 Android 环境说明](https://docs.unity3d.com/2022.3/Documentation/Manual/android-sdksetup.html)，准确下载地址和清单位于 `D:\UnityAndroid\2022.3.62f3c1\manifest.json`；安装日志位于同目录。

`Tools > Beach Game > Android > Configure APK` 设置 APK、IL2CPP、ARM64 + ARMv7、target API 34，保留最低 API 22。原模板包名调整为 `com.beach.operations`。`Build APK` 使用当前开发版开关，打包主页和原战斗场景，输出到 Assets 之外。

## APK 实际构建结果

已成功构建 `Builds/Android/BeachTank-Developer.apk`，实际文件大小 **229,560,866 字节**（约 230 MB / 219 MiB）。完整首次构建约 23 分钟，主要耗时在安卓着色器和 IL2CPP 原生编译；构建缓存保留，供下次增量打包使用。Build Report 的总输出大小另包含调试符号，不能当作 APK 文件大小。

`aapt dump badging` 确认包名 `com.beach.operations`、版本 `0.1.0` / code 1、最低 API 22、目标 API 34、`application-debuggable`、`arm64-v8a` 和 `armeabi-v7a`。`apksigner verify --verbose` 验证通过，v1、v2 签名有效。这是本地开发测试包，未发布到 TapTap，未在手机上安装或运行。

SHA-256：`63ECC11CBFF37ADB25F224972FCB46E40061716D41DE773036A62F3D8DC46839`。

编辑器现在保持 **Android** 构建目标，**Developer Version / Development Build 已勾选**。生成正式版本时取消该勾选，正常解锁逻辑便会生效；正式发行的签名与设备验收仍应在发布时处理。当前开发包也没有真实广告。

真实广告仍按用户要求只预留接口，未安装广告 SDK，未自动插播广告。

## 验证记录

九组 Edit Mode 检查共 **3060 项**通过：任务及续玩 127、设置角色及碰撞 95、资源动画与 Boss 687、手游 UI 316、主页及布局 1596、游戏循环 88、补给 80、成长存储 42、战斗 29。

第 11 章三个信标均验证可达，进入蓝圈后能占领；第二阶段不再生成四个信标。非顺序回收的箱子能按对象掩码恢复，护送已完成停靠站、强化待选择、开发版跳章与正式版锁章均有隔离检查。

验证通过内存存储隔离。实际钱包和资料的主档、备份四个字符串检查前后完全一致；本轮检查时真实档为 1870 金币、永久强化 5、已解锁第 3 章、角色 default。

两份场景原对象 ID 全部保留；地形、地形碰撞和 NavMesh 配置与本轮备份一致。新脚本、蓝色目标材质与对应 `.meta` 均已导入。续玩窗口静态截图为 `Captures/MissionFlow/Resume1600.png` 和 `Resume960.png`。实际移动、战斗节奏及安卓触屏由用户继续实机测试。

安卓完整构建成功后，再次通过 127 项任务／续玩／开发版 Edit Mode 检查；构建和复核均确认四个真实存档字符串保持不变，Play Mode 为 false。最后 Unity Console 无错误、无警告，两份作者场景已保存且没有未保存修改。安装时编辑器需要重启才能注册新平台程序集；恢复连接的临时脚本已移出 Assets，没有留在游戏代码中。
