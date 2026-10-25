# 收藏操作与大厅配装 · 2026-10-25

用户继续反馈并明确授权最终 Git 提交、推送及开发日志标记。角色卡片保留，档案按钮移到卡片下方左侧，解锁/选用在同一操作行右侧；返回大厅留在右上，改用既有金色按钮和深海色粗体。大厅角色下方铭牌扩大为武器插画、角色名与当前武器名称。

所有六把武器直接复用商店独立图片，包括铁卫原生专武；不依赖预览模型，因此无模型情况也能展示。选中武器使用 BeachEconomy.SelectedWeapon(progress, CharacterId)，保持角色武器限制和开发者版本选择。缺图时清除上一张图并保留准确名称。没有改价格、交易、枪械模型、角色卡片、战斗配置、存档格式、场景或 Prefab。

## 验证

- 修订前基线：668 项中 61 项失败，复现缺少武器展示、档案按钮位于顶部、返回与档案样式相同等；见 `baseline.txt`。
- 本轮专项：**692/692 通过**。四画幅各切换六把武器，核对图片/名称/角色限制、装备不扣钱、真实 Canvas 字形、按钮尺寸/GraphicRaycaster、缺图清旧图、商店真实装备并返回大厅即时更新及四个真实存档值一致。见 `validation.txt` 和 `final-cli.json`。
- 既有完整 UI 专项：**7739/7739 通过**。通过 `.utmp/lobby-ui-regression.cs` 运行原 `presentation-validation.cs`，唯一改变是输出目录；完整结果在 `Regression/all-validation.txt`、`ui-regression-cli.json`。共 24 张回归截图。
- Unity 编译通过，Console 无 Error；两条既有 CS0414 未改。主场景保持 `BeachMainMenu`、clean、Play Mode 关闭，见 `editor-state.txt`。
- 代码/截图独立审查无 Important/Critical 遗留；审查涵盖初始化/刷新、铁卫原生图、缺图、对象复用及多比例截图。

四画幅是 1600×900、960×540、2400×1080、1440×1080，使用非对称安全区和内存存档。新增 24 张六武器大厅图及 4 张收藏图；基线与回归图均可直接查看。未做本轮 Android 打包或真机验证。

首次全量 UI 回归在写入用户正在查看的 `After-Collection-1600x900.png` 时遇到 Windows 1224 文件映射锁；没有 UI 断言失败。保留 `ui-regression-interrupted.*`，改用独立 Regression 目录后通过。首次新探针中六项 raycast 失败来自 Edit Mode 未完成 Canvas 布局/渲染的采样顺序，补齐与既有 Fixture 相同的 Layout/Camera.Render 后通过，未为此更改生产代码。

上一轮两项旧库存迁移断言仍以原记录为准：`BeachShopValidation` 的独立 v7 fixture、`BeachEconomyValidation` 的旧库存槽位断言。其对应游戏规则源码保持不变，详见上一轮 Presentation README。没有宣称所有历史套件全绿。

## 提交约定

本轮与上一轮已完成而尚未提交的 UI/VFX 实现在当前 `cleanup-branch` 一起提交。使用 annotated tag `devlog-start-2026-10-25` 指向交付提交，正常推送当前分支与此标签。开发日志查阅方式见 `Docs/Devlog/2026-10-25-start.md`。
