# Unity Pipeline / Unity 2022.3 适配记录

2026-10-13。工程 Unity `2022.3.62f3c1`；包为 Unity Registry 最新 `com.unity.pipeline@0.8.0-exp.1` 的嵌入源码副本，放在 `Packages/com.unity.pipeline`。上游要求 Unity `6000.0`，本地补丁允许当前 2022.3 工程使用；这不是 Unity 官方发布的 2022.3 兼容版本。

## 来源

- Registry 元数据：[com.unity.pipeline](https://packages.unity.com/com.unity.pipeline)。
- 官方源码包：[0.8.0-exp.1.tgz](https://download.packages.unity.com/com.unity.pipeline/-/com.unity.pipeline-0.8.0-exp.1.tgz)。
- 下载压缩包 SHA-1：`62c08c808737255821f3449466689a527a2eea50`，与 Registry 的 `dist.shasum` 一致。
- 上游 revision：`dde7080264d32a1091171d4b358351279fa10ddb`。
- 保留上游许可证、文档和全部源码。bundled DLL 的内容未修改。
- UPM 自动解析并更新锁文件，新增依赖 `com.unity.nuget.mono-cecil@1.11.6`，其官方最低 Unity 版本为 2019.4。工程 `Packages/manifest.json` 未改动。

## 本地补丁

| 文件 | 适配 |
| --- | --- |
| `package.json` | 最低 Unity 声明改为 `2022.3`，保留上游包版本 |
| `Runtime/Unity.Pipeline.asmdef` | 移除当前未安装的 `Unity.InputSystem` 固定引用；工程继续使用旧输入系统 |
| `Runtime/Plugins/CodeAnalysis/*.dll.meta` | 将 Unity 6 的 PluginImporter v3 平台字典转换为 2022.3 支持的 v2 平台列表，保留 GUID 和定义约束；通过 Unity API 显式恢复三个公共 DLL 的 Any Platform / Android / iOS 范围，Roslyn 保持仅 Editor/桌面 |
| `Editor/PipelineAnalytics.cs` | 2022.3 缺少 `IAnalytic` API，跳过这部分编辑器遥测；支持该 API 的版本仍使用原实现 |
| `Editor/Commands/Assets/AssetCommands.cs` | 旧版通过类型别名使用 `PhysicMaterial`；命令继续接受四种新旧、短名和完整类型名 |
| `Editor/Commands/Materials/MaterialCommands.cs` | 旧版读取序列化 `m_CustomRenderQueue`，保留 `-1` 继承语义；Unity 6 使用原 `rawRenderQueue` |
| `Editor/Console/EditorConsoleGroundTruth.cs`、`EditorConsoleEntries.cs` | 旧版通过反射调用 `LogEntries.GetCountsByType`，继续提供真实控制台计数和编译失败状态；定时采样保留 |

Unity 导入过程中还规范化了脚本 `.meta` 的序列化格式，原 GUID 保留。若以后迁移到新 Input System，需要相应恢复或重构该程序集引用；现有输入模拟命令按上游设计返回功能不可用，不改变项目输入设置。

## 验证

- 使用本机 Unity 2022.3 自带 Roslyn 编译器和工程生成的响应文件，五个 Pipeline 程序集均编译成功。
- 主工程 Unity 实际编译成功并完成程序集重载。五个 Pipeline 程序集和五个 bundled DLL 全部加载，本地服务状态为 `ready`；编辑器未进入 Play Mode。
- 主工程 `console_status` 报告 `compilationFailed=false`、`compiling=false`、0 errors / 0 warnings，控制台回填 `seeded=true`。
- 主工程 C# 求值返回 `42`，实际材质兼容读取得到 `[-1,2450,-1]`，无编译诊断；三个公共 DLL 已核对 `Editor=true`、`Any Platform=true`、`Android=true`，且不排除 Android。
- 在 `.utmp/pipeline-2022-validation` 的隔离 Unity 2022.3 无界面工程中实际编译、加载并调用服务。五个 Pipeline 程序集、五个 bundled DLL 全部加载，`compilationFailed=false`。
- HTTP `/api/status` 为 `ready`，命令发现返回 160 个命令。
- `eval` 执行 `return 6 * 7;` 返回 `42`，无编译诊断。
- 四种物理材质类型名的 `create_asset` dry-run 全部成功，均使用 `PhysicMaterial` 和 `.physicMaterial` 扩展名；没有创建探针资产目录。
- 实际调用材质兼容读取函数，继承、覆盖和恢复继承依次得到 `[-1,2450,-1]`，临时材质立即销毁。
- `console_status` 的真实计数为 0 errors / 1 warning，编译完成且成功，控制台回填 `seeded=true`。唯一警告是 `-nographics` 下无法生成环境/反射探针，属于验证环境。
- 隔离验证进程通过完成标记正常退出。

未进入 Play Mode，未构建 Android 或其他 Player；没有验证移动端开发包的运行服务或热重载。主工程临时诊断脚本已移除，诊断和隔离工程只保留在 Git 忽略的 `Temp/` 和 `.utmp/` 下。更换或升级这个嵌入包时，需要重新审阅并应用上述补丁。
