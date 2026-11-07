# 海岸行动 · Beach Tank

使用 Unity 开发的海岸主题第三人称动作射击游戏，主要面向 Android 横屏，同时支持键鼠操作和编辑器内触控预览。

从海岸小镇出发，选择角色与武器，在不同章节中完成战斗、护送、防守和撤离任务。战斗中的技能、弹药和构筑选择，与局外的角色收藏、武器解锁和永久进度共同组成游戏循环。

![大厅与角色配装预览](Docs/Testing/LobbyLoadout-20261025/Lobby-1600x900-Weapon0.png)

<details>
<summary>查看角色档案预览</summary>

![暖纸风格角色档案](Docs/Testing/FigmaProfile-20261026/Unity-1600x900.png)

</details>

*以上为 Unity 编辑模式下的界面预览。*

## 主要内容

- **章节战役：** 25 个章节、每章 3 个阶段，组合歼灭、护送、防守、物资回收和限时行动等目标。
- **角色与技能：** 角色收藏、人物档案、专属技能，以及独立管理的冲刺和技能能量。
- **武器与构筑：** 多种枪械、瞄准与装填、弹药管理、铁卫专属武器和局内构筑选择。
- **战斗与敌人：** 敌人小队、不同兵种、首领战、受击反馈和技能特效。
- **移动端界面：** 横屏触控、可调整的操作布局、灵敏度与帧率设置，以及海蓝与暖纸风格的大厅、商店和收藏页面。
- **本地进度：** 保存角色、武器、货币、章节解锁和操作设置；章节检查点属于局内状态，不写入永久档案。

## 开发环境

| 项目 | 当前配置 |
| --- | --- |
| Unity Editor | **2022.3.62f3c1**，以 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 为准 |
| 渲染管线 | Universal Render Pipeline 14.0.12 |
| 界面 | uGUI、TextMeshPro 3.0.7 |
| 导航 | Unity AI Navigation 1.1.7 |
| 主要构建目标 | Android，IL2CPP，支持 ARM64 / ARMv7 |
| 版本控制 | Git + **Git LFS** |

Android 打包需要安装对应 Editor 的 **Android Build Support、SDK & NDK Tools、OpenJDK**。包依赖由 [Packages/manifest.json](Packages/manifest.json) 管理。

## 获取与运行

如果只需要在新电脑运行或继续开发当前版本，先安装 Git LFS，再浅克隆默认分支：

```bash
git lfs install
git clone --depth 1 --single-branch --branch cleanup-branch https://github.com/himawalqam/Beach-Tank.git
cd Beach-Tank
git lfs pull
```

1. 在 Unity Hub 中添加仓库根目录，也就是包含 `Assets`、`Packages` 和 `ProjectSettings` 的目录。
2. 使用匹配的 Unity Editor 打开，等待依赖解析、资源导入和脚本编译完成。
3. 打开主场景：`Assets/Scenes/BeachMainMenu.unity`。
4. 点击 Play，从大厅选择角色、武器和章节后出击。

如果图片、模型等资源变成只有几行文字的小文件，先检查 Git LFS 是否安装并完成了 `git lfs pull`。首次导入耗时取决于资源量和本机环境。

浅克隆只取最近的 Git 提交，仍会下载 Unity 工程需要的 LFS 素材。需要完整历史时，从仓库目录执行 `git fetch --unshallow`。

### 清理旧电脑的本地缓存

从仓库根目录打开 PowerShell，更新到最新提交，再预演或执行清理。执行清理需要 Git LFS 3.6.1 或更新版本。

```powershell
git pull --ff-only
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Clear-LocalCache.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Clear-LocalCache.ps1 -Apply
```

不带 `-Apply` 时会列出旧测试 APK 和 LFS 候选项。执行时只清理脚本列出的、被 Git 忽略的测试 APK，以及 Git LFS 确认能从远程下载的旧缓存。Unity 打开项目后会在各电脑上生成自己的 `Library` 缓存。

### 场景入口

| 场景 | 用途 |
| --- | --- |
| `Assets/Scenes/BeachMainMenu.unity` | 大厅、章节选择、商店、角色收藏与设置 |
| `Assets/Scenes/SampleScene.unity` | 海岸战斗场景 |
| `Assets/Scenes/KingdomBattle.unity` | 城镇战斗场景 |

这三个场景也是 Android 构建脚本使用的场景列表。

## 默认操作

移动端使用屏幕摇杆、视角拖动区和动作按钮，布局与灵敏度可在游戏设置中调整。

| 键鼠输入 | 动作 |
| --- | --- |
| `W A S D` / 方向键 | 移动 |
| 鼠标移动 | 调整视角 |
| 鼠标左键 / 右键 | 射击 / 瞄准 |
| `Left Shift` | 奔跑 |
| `Space` | 跳跃 |
| `Left Ctrl` | 蹲伏 |
| `R` | 装填 |
| `B` | 切换射击模式 |
| `Q` | 冲刺 |
| `F` | 触发专属技能，标记类技能按界面提示选择目标 |
| `F1` | 编辑器游戏运行时切换触控预览 |

## Android 打包

在退出 Play Mode、编译完成后，使用 Unity 菜单 **Tools → Beach Game → Android**：

| 菜单 | 用途 |
| --- | --- |
| `Configure APK` | 配置 Android、IL2CPP、双向横屏等构建参数 |
| `Developer Version` | 切换开发版；开发版开放角色、武器和章节，正式版沿用正常解锁流程 |
| `Build APK` | 构建 ARM64 + ARMv7 APK |
| `Build ARM64 APK (Smaller)` | 仅构建 ARM64 APK |
| `Build AAB` | 构建 Android App Bundle |

输出位置通过文件选择器指定，建议放在 `Builds/Android/`。每次构建还会在输出旁生成 `.build-report` 目录，记录构建结果和资源体积。`Builds/`、APK 和 AAB 不纳入 Git。

构建入口为 [BeachAndroidBuild.cs](Assets/Scripts/Editor/BeachAndroidBuild.cs)。广告 SDK 的 Android / iOS 后处理保留在 `Assets/DirichletAd/Editor/`。

### 广告调试

广告配置资源为 `Assets/Resources/BeachAds.asset`，诊断入口是 **Tools → Beach Game → Ad Diagnostics**。Editor 端使用 Noop 桥接，真实广告加载、播放和奖励回调需要在对应平台的真机上验证。

## 工程结构

```text
Assets/
  Scripts/
    Player/       输入、移动、角色动画与战斗
    Enemy/        敌人行为、小队与首领
    Gameplay/     章节、任务、角色能力、构筑与进度
    UI/           大厅、商店、收藏、档案、HUD与触控
    Platform/     存储和激励广告接入
    Editor/       构建、维护工具与核心编辑模式验证
  Gameplay/       已配置的角色、武器与场景数据
  Scenes/         大厅及战斗场景
  Resources/      运行时加载的配置与界面资源
  StreamingAssets/Licenses/
Docs/             设计说明、验证证据、开发记录与项目上下文
Tools/            素材处理等工程外辅助工具
Packages/         包依赖与嵌入式包
ProjectSettings/  Unity项目设置
```

## 验证与维护

保留的编辑器菜单包括：

- **Tools → Combat → Validate Hitscan (No Play Mode)**：命中与射线检查。
- **Tools → Beach Game → Validate Weapon Gameplay**：武器弹道检查。
- **Tools → Beach Game → Validate Economy Migration and Rewards**：存档迁移与奖励检查。
- **Tools → Beach Game → Validate Run Builds**：游戏内构筑检查，这里的 Build 指局内构筑。
- **Tools → Beach Game → Button Layout Editor**：按钮布局编辑。

近期已精简历史 Editor 安装器和专项验收脚本，公共路径与测试夹具分别集中在 `BeachEditorAssets`、`BeachValidationUI`。早期文档中的部分旧入口已移除，当前入口及完整处置清单见 [Editor 工具清理报告](Docs/AI/EditorToolsDeepCleanup-20261026.md)。

验证结果按具体场景和检查项记录。目前保留的 `IslandGameplayValidation` 仍有旧敌人角色分配夹具断言未更新，不能把历史通过记录视作当前版本全套回归通过。真机表现与广告链路需单独验证。

## 项目文档

- [当前项目上下文](Docs/AI/UnityProjectContext.md)
- [Figma 角色档案实现与视觉验证](Docs/Testing/FigmaProfile-20261026/README.md)
- [Editor 工具清理与已知验证问题](Docs/AI/EditorToolsDeepCleanup-20261026.md)
- [验证记录与截图](Docs/Testing/)

## 素材与授权

第三方模型、音频、界面素材和字体保留各自的授权说明，主要位于：

- [随包素材与字体授权](Assets/StreamingAssets/Licenses/)
- [第三方素材目录](Assets/ThirdParty/)
- [角色档案字体许可](Assets/Resources/BeachDossier/)

仓库目前未提供统一的根目录 `LICENSE`；第三方资源的许可不代表整个工程采用相同许可。
