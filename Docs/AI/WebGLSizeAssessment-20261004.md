# Beach-Tank WebGL / Tap 小游戏首包体积评估

评估日期：2026-10-04。代码基线：ae4c9eb，加当前工作区已有改动。本轮只读取项目和已有构建，在 `.utmp/webgl-size-audit/` 写入测量脚本/结果；未改变游戏、资源导入参数、场景、ProjectSettings 或 Packages，未进入 PlayMode。

## 结论与证据边界

当前内容全部一起导出并只增加下载压缩，预计远超 60M。不能把此结论当成实测 WebGL 尺寸：现有构建为 Android，纹理编码、引擎/脚本代码及平台资源不同；没有实际 WebGL/Brotli 构建，也没有 Tap 导出包。

本机 Unity 2022.3.62f3c1 的 PlaybackEngines 只有 AndroidPlayer 与 Windows 支持，缺少 WebGLSupport。当前无需安装模块或切换平台就能完成静态评估，但最终尺寸必须通过实际构建确认。

Tap 官方限制为压缩后**首包**小于60M，并允许资源按需加载、AssetBundle 与 Wasm 分包。不能把全游戏总下载量与首包限制混为一谈。

来源：[Tap Unity 接入指南](https://developer.taptap.cn/minigameapidoc/dev/engine/unity-adaptation/guide/)。

## 实际测量

被检查的已有文件：`Builds/Android/海岸行动-开发者广告诊断版-20261004.apk`。

所有 MB 按 1,000,000 bytes 换算；MiB 按 1,048,576 bytes 换算。

| 项目 | bytes | MB | MiB |
| --- | ---: | ---: | ---: |
| 整个现有 APK | 454322602 | 454.32 | 433.28 |
| APK 中 Unity Data，解压后 | 831866680 | 831.87 | 793.33 |
| APK 中 Unity Data，ZIP 压缩条目合计 | 384699078 | 384.70 | 366.88 |
| 同一份 Android Unity Data，完整文件连续 Gzip level 6 重压缩 | 367940129 | 367.94 | 350.90 |

重压缩实验：按顺序拼接 `.splitN` 分片，再对每个完整数据文件连续压缩，防止以 APK 的1MiB分片压缩损失高估体积。只处理已有 Android 数据，不输出凭证或解包文本，不将其标为 WebGL `.data` 实测。

最大的两个游戏数据文件为 `sharedassets0.assets` 和 `sharedassets1.assets`，在 APK 内压缩后分别约170.59/172.13MiB。这说明资源本身需要处理；去掉安卓 ARM 双架构库不足以使这些数据直接降到60M以内。Brotli未测试，不推断具体压缩率。

测量数据及脚本：`.utmp/webgl-size-audit/apk-measurement.json`、`measure_apk.py`。

## 当前首包依赖风险

- 构建启用了 BeachMainMenu 和 SampleScene 两张场景；没有 Addressables 包或已经配置好的远程分组。
- 主菜单直接引用 `Assets/Gameplay/BeachCharacters.asset`，其中12个条目直接引用完整角色 Prefab。角色未解锁并不会自动解除打包依赖；仅只实例化一个角色也不等于只打包一个。
- SampleScene 保留 `Legacy Environment · preserved and disabled` 及多套环境结构。需要检查每套根对象的用途和打包依赖；停用不等于从构建中删除。可以保持原场景和旧资源，通过专用导出流程排除不需要的旧环境，不能直接删用户资产。
- 资源目录有运行时 Resources.Load 使用；Resources 内容及其依赖会进入构建。直接把模型移到 Resources 不能当作远程分包。
- 保守的文本 GUID 依赖遍历得到934个文件、288张可读取尺寸的纹理源文件，其中75张源尺寸至少2048、39张至少4096。**这些是源文件尺寸**，部分导入上限是2048；不是实际运行纹理分辨率、不是精确 AssetDatabase.GetDependencies，更不是已证明的各资源包占用。遍历可能遗漏 FBX 内嵌资产或导入器隐式依赖。
- 动态 TMP 主字体/回退字体引用 ChillRoundF 和 NotoSansCJKsc 完整源字体：原文件合计约22.61MB，单独 Deflate level6 合计约17.21MB。该值是源字体压缩对照，不能直接加到 WebGL 总包上（有重复依赖风险），但字体属于需要预算的内容。优化时必须保留中文覆盖和当前视觉风格，不能为了尺寸再次制造缺字。

依赖检查脚本/结果：`.utmp/webgl-size-audit/inspect_dependencies.py`、`dependencies-source.json`。

来源：[Unity 2022.3 Resources 文档](https://docs.unity3d.com/2022.3/Documentation/Manual/LoadingResourcesatRuntime.html)。

## 达到首包预算的可行路线（本轮未执行）

1. 安装对应 Unity 版本 WebGL Build Support，使用独立输出目录做一次非 Development 的基线构建，取得详细资源报告；开发者解锁逻辑需与性能测试的构建类型区分。官方 WebGL 下载压缩设置对 Release 构建生效，不能用未压缩开发构建作为最终验收。
2. 不删除旧人物、旧环境资产；建立小游戏专用资源装载/导出配置，首包优先保留菜单、必需 UI、一个基础角色与开场可玩区域。其余角色和非首场内容按需下载。目录只是归档而不是运行依赖时，整理打包引用。
3. 只对 WebGL 设纹理上限和合适的 GPU 编码，优先处理小物件高分辨率纹理、冗余材质贴图、模型/动画导入冗余、字体预算及音频；不牺牲近景人物质量或中文覆盖。用实际构建报告确定最大项。
4. 若场景一次加载整个镇，后续关卡只在同一场景切任务，则单纯按“章节”分包不会自动拆掉场景内容；需要专门规划开场区域/环境资产的装载边界。
5. 测量实际 Tap 小游戏导出后的首包 ZIP，目标留出余量（例如40–50MB作为规划目标，并非已实现结果）。测试追加资源下载、选角色、地图切换和存档兼容性。

来源：[Unity 2022.3 WebGL 压缩与部署](https://docs.unity3d.com/2022.3/Documentation/Manual/webgl-deploying.html)。

## 验收状态

- 现有 APK / 数据尺寸与 Gzip 对照：已测量。
- 资源引用、字体、构建场景、模块情况：静态检查完成。
- WebGL 构建 / Brotli 精确尺寸 / Tap 首包小于60M：未验证。
- 浏览器性能、运行内存、小游戏接口、首包下载体验：未验证。
- 本轮没有新增 SDK、重构加载系统、修改资产、进入 PlayMode 或连接手机。
