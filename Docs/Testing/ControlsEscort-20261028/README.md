# 操作设置、等待倒计时与护航 NPC · 2026-10-28

已实现：Android 隐藏鼠标转向，所有平台移除反转视角入口且旧存档反转值不再作用于输入；商店暖纸/海绿/砂金滑条；两个战斗场景换弹按钮绑定透明圆环；任务等待显示秒数、进度及受阻原因；护航停靠有三名海员/搬运工行走登船、抱箱与放箱表现。

NPC 使用 Kenney 本人发布的 [Animated Characters 1](https://opengameart.org/content/animated-characters-1)，CC0。原许可与来源位于 Assets/Art/CoastalCrew/，发行许可位于 Assets/StreamingAssets/Licenses/CoastalCrew.txt。只保留平民模型、平民皮肤、Idle/Run FBX；不包含僵尸皮肤。Unity 动画绑定已映射到实际 Model/Root 骨骼。货箱和木栈道复用工程现有资源。

## 验证证据

全程 Unity 2022.3.62f3c1 Edit Mode，没有进入 PlayMode、打包或 Android 真机测试。

- logic.cs / logic.txt：18 项通过。旧反转存档、真实护航 Tick、距离中断/恢复、检查点重建、潮汐、零 delta 暂停、动画骨骼实际运动与比例。
- wait-cases.cs / wait-cases.txt：22 项通过。安装/抢修/联动回退、20 秒联动窗口、两类撤离、占领受阻/恢复、生存、主网/起重机/维修、吊放 ETA 与落点占用。
- ui.cs / ui.txt：199 项断言通过，另有 1 条环形图形状态记录。Android/桌面分支、实际 Slider 指针拖动、文本溢出、取消不修改档案、真实 PlayerCombat 装填半程与取消显示。
- scene-checks.cs / scene-checks.txt：12 项通过；三场景遍历未发现丢失脚本或失效对象引用；两战斗场景圆环透明中心、径向填充与引用正确。
- combat-regression.txt：现有 CombatRevisionValidation 30 项通过，包含 waterPaths=3 / landPaths=3。首次未加载战斗场景时因无 Terrain 未运行成功；补齐场景夹具后实际通过。
- economy-regression.txt：现有经济/迁移/奖励 81 项通过，仅使用内存存档。
- 独立代码审查发现的抱箱中断姿态已修正；最终无确认的待修复问题。
- Unity 脚本编译完成，Console 无错误；保留 PlayerCombat.aimDamageBonus 和 BeachRewardedAds.nativeLoadTimeout 两条既有 CS0414 警告。

## 图像证据

设置与普通/受阻倒计时均覆盖 1600×900、960×540、2400×1080、1440×1080。截图来自 Unity 的可销毁编辑模式 Canvas 夹具，不是 Android 设备截图。Reload-Half-1600x900.png 及 Reload-Detail.png 展示装填半圈；Crew-Carrying.png 使用游戏实际船只、木栈道、货箱和下载的骨骼角色。

## 范围说明

等待 UI 不自建计时器，读取原任务时钟。覆盖占领、防守、生存、自动撤离/保护撤离、安装/抢修/联动、修复装置、干扰主网、操作起重机/吊放、船只停靠与潮汐。位置/拦截条件未满足时暂停并显示原因；玩家先完成某个动作的目标不编造预计时间。现有增援预告、技能与复活倒计时沿用原实现。

没有改动关卡时长、经济、输入框架或永久存档结构。护航完成停靠的一帧不再重复使用同一个 delta 推进航行，避免大 delta 下立即跳到下一个停靠点。真实移动设备性能、物理碰撞、完整战役实玩及真人操作体验尚未验证。

[UIAudit 技术审查](UIAudit.md)
