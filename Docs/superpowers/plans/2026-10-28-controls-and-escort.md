# Controls and Escort Implementation Plan

**Goal:** 完成用户提出的五项操作设置与任务反馈修改。
**Architecture:** 延用现有 uGUI、任务 Tick 和护航生命周期；展示只读真实任务进度。
**Tech Stack:** Unity 2022.3、C#、uGUI、URP。
**Spec:** Docs/Design/ControlsAndEscort-20261028.md

## Constraints and review focus

不主动进入 PlayMode；最小修改；保留旧存档兼容；安卓/桌面分支；暂停和中断不虚走；重开恢复不重复生成对象；不污染玩家存档。

## Tasks

- [x] 设置：先复现旧反转存档仍生效；移除反转 UI/运行时读取，安卓隐藏鼠标项，加入商店风格滑条；验证取消、交互及横屏布局。
- [x] 装填：确认两战斗场景的 ReloadFill 图形与绑定；改为透明圆环，验证半程及取消。
- [x] 等待：新增 BeachMissionWait 快照和统一倒计时展示；用 EditMode 对真实任务时钟和暂停/回退/完成作检查。
- [x] 护航：下载 Kenney CC0 风格化 NPC，建立 prefab/动画引用；接入停靠进度、上船/搬运及中断/恢复清理；检查真实船只甲板、模型、动画与资源许可。
- [x] 交付：Unity 编译、相关回归、四画幅截图与 UIAudit；记录结果及验证限制。

## Evidence ledger

开始时 git 工作区 clean；Unity Console 0 errors/0 warnings；旧存档 invertLookY=true 实际仍使输入反转（回归已复现）。官方模型 Google Drive 当前网络不可达，继续寻找可验证的授权分发。

最终采用 Kenney 作者公开分发。251 项专项断言通过（另 1 条信息记录）、30 项战斗与 81 项经济回归通过；无 PlayMode。证据见 Docs/Testing/ControlsEscort-20261028/README.md。动画路径、手柄拉伸与中断抱箱姿态的验证缺陷均已修正；字体预览缓存恢复至开始状态。
