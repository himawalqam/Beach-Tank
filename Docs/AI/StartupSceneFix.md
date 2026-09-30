# 场景入口与重复组件警告修复

日期：2026-09-30。没有进入 Play Mode，也没有运行游戏测试。

## 已确认的原因

- 编辑器同时加载了 `BeachMainMenu` 和 `SampleScene`；两者各有一个启用的 EventSystem、Main Camera 和 AudioListener。
- 上次检查时以叠加方式打开战斗场景，收尾没有关闭；这些重复组件会被带入默认的编辑器运行入口。
- Console 的三条警告分别是 EventSystem 启用冲突、两个 AudioListener，以及两个 EventSystem 同时更新。均与当前加载状态一致。
- `BeachRunController.Start()` 原先在 Editor 中没有收到章节请求时直接 `StartRun()`，默认进入第一章；叠加场景中的菜单和战斗入口会同时初始化。

## 修复

- 确认战斗场景没有未保存的修改后，在编辑模式关闭叠加的战斗场景；每个场景自身的 EventSystem 和 AudioListener 保留。
- 新增 `BeachEditorStartup`，通过 Unity 自带的 `EditorSceneManager.playModeStartScene` 将编辑器运行入口设为主菜单。它不会启动 Play Mode，也不会修改或关闭用户正在编辑的场景。
- 删除战斗控制器中 Editor 无章节请求时自动开打的分支。使用独立主菜单的战斗场景若没有有效章节请求，会关闭输入、隐藏过渡 UI 并返回主菜单。
- 战斗启动要求有效章节编号；场景切换拒绝越界编号和重复加载。运行入口继续使用 `LoadSceneMode.Single`。
- 主菜单只有成功发出加载请求后才进入忙碌状态。
- 旧的非独立菜单配置仍可以在其嵌入菜单中手动开始第一章；当前游戏场景的 `useStandaloneHub` 为 1。

## 编辑模式检查

- 新脚本已导入，Unity 编译完成；最终 Console 为 0 错误、0 警告。
- 当前仅加载 `Assets/Scenes/BeachMainMenu.unity`；运行起始场景也为该场景。
- 当前启用的 EventSystem：1；AudioListener：1。
- 两个场景资产各自都包含 1 个 EventSystem 和 1 个 AudioListener。
- 当前已加载场景无缺失脚本，所有 UI RectTransform Scale 为 1。
- 没有修改场景资源、ProjectSettings 或用户存档。

## 用户运行时复查

1. 运行入口应先显示主菜单，等待点击出击。
2. 选择第 9 章后出击，应进入第 9 章并显示一套战斗 UI；再测试第 25 章。
3. 返回主菜单，重新选择另一章；快速连续点击出击应只加载一次。
4. 即使在编辑器打开战斗场景，默认运行入口仍为主菜单；需要从菜单确认要测试的章节。
5. 检查 Console 是否再出现 EventSystem / AudioListener 重复警告。

运行时切换、相机与输入表现尚未实测，按用户要求由用户进入 Play Mode 后验证。
