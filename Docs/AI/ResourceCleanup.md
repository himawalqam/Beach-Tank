# 未使用资源清理记录

日期：2026-09-29。Unity 2022.3.62f3c1。仅清理确认未使用的文件，未进入 Play Mode。

## 空间变化

| 项目 | 清理前 | 清理后 | 减少 |
| --- | ---: | ---: | ---: |
| Assets 目录，含 `.meta` | 645.16 MiB | 325.70 MiB | 319.46 MiB（49.52%） |
| 已完成导入的下载包、失败下载及临时预览 | — | — | 25.19 MiB |
| 合计实际删除的文件大小 | — | — | 344.65 MiB |

- 删除 194 个未使用资源及各自 `.meta`，清理 38 个空资源目录及目录 `.meta`。
- 另外删除 27 个 `Temp/CodexUI` 临时文件。正式预览仍保存在 `Docs/AI/Previews`，其他有文档引用的 `Captures` 图片保留。
- 上述大小是文件逻辑大小，不是安装包或整个工作区大小。Unity 正在使用的 Library、包缓存及版本库不在本次删除范围内。

## 删除内容

主要删除整套未使用的城镇建筑及重复 PSD、科幻角色高清/PBR 备用模型与贴图、素材包示例场景及烘焙数据、旧 NavMesh 数据、未使用 UI 图片和演示 Prefab。

| Assets 下目录 | 删除资源数（不含 meta） | 资源及 meta 大小（MiB） |
| --- | ---: | ---: |
| `Assets` | 101 | 137.83 |
| `SciFiWarriorPBRHPPolyart` | 17 | 98.11 |
| `Beach - resort` | 21 | 43.40 |
| `PolygonNatureBiomes` | 2 | 18.48 |
| `Monster Minion Survivor PBR Polyart` | 16 | 13.29 |
| `Scenes` | 1 | 7.08 |
| `TextMesh Pro` | 2 | 0.67 |
| `SimpleSpinner` | 19 | 0.47 |
| `Resources` | 1 | 0.05 |
| `TutorialInfo` | 2 | 0.04 |
| `ThirdParty` | 6 | 0.02 |
| `Prefabs` | 2 | 0.01 |
| `Animation` | 2 | 0.00 |
| `Readme.asset` | 1 | 0.00 |
| `Materials` | 1 | 0.00 |

`PolygonNatureBiomes` 当时只有两个尚未导入、无引用的 `.unitypackage`，本次一并删除。Resources 中额外核对了章节表和互动道具模型名称；`rocks-sand-c.fbx` 没有被任何章节、代码或场景使用，因此删除，其他章节模型保留。

## 保留依据

以 Unity AssetDatabase 的完整依赖图为主，并交叉检查序列化 GUID 与模型导入配置。保留根包括：

- Build Settings 中两个正式场景及当前 Editor 场景、内存中场景引用。
- ProjectSettings 引用、渲染质量配置、平台插件、编译源代码和 Shader。
- 运行时 Resources/StreamingAssets 加载，以及代码中的直接资源路径；章节表和模型生成工具中的拼接路径另外人工核对。
- UI 编辑工具、字体重建源文件、素材许可证及来源记录。

共保留 471 个资源，其依赖递归保留。当前角色、8 种普通敌人、3 种 BOSS、地形、可用导航数据、动画、UI、25 章玩法所需模型和互动道具均保留。

## 清理后检查

- Unity 刷新并完成脚本编译；Console 0 错误、0 警告。
- 534 个原来可解析的保留资源 GUID 仍指向原路径。
- 保留资源没有丢失，对照清理前，全部依赖集合保持一致。
- 942 个保留资源文件及 meta 的 SHA-256 完全未变，包括正式场景、脚本和用户修改过的 BOSS Prefab。
- 两个正式场景及保留 Prefab 的编辑器检查未发现缺失脚本。
- 未进入 Play Mode，未运行游戏测试或打包。最后 Editor 保持主菜单场景。

## 明细

- [删除资源清单](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/ResourceCleanup/DeletedAssets.csv>)：包含原路径、大小、文件/meta 哈希和删除依据。
- [保留资源及依据](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/ResourceCleanup/RetainedAssets.csv>)。
- [临时文件清单](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/ResourceCleanup/DeletedTemporaryFiles.csv>)。
- [空目录清单](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/ResourceCleanup/DeletedEmptyFolders.txt>)。
- [检查结果](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/ResourceCleanup/Verification.json>)。
