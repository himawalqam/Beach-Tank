# 三星评价与战斗反馈

2026-10-31；基线 `abfe9c34`，Unity 2022.3.62f3c1。先经本机 Clash 7897 代理 fetch，同步 cleanup-branch（快进，无冲突），随后显式代理 LFS pull 确认全部资源。初始本地字体缓存备份在 `.utmp/rating-feedback-20261031/BeachSans.local.asset`，按用户要求采用远程版本。

## 已实现

- 结算页三枚独立矢量星章，逐颗亮起、轻微弹起和摆动，使用不受暂停影响的时间；保存重试不重播。训练/失败无获星。新增3段原创提示音（C5/E5/G5，末段叠C6，44100Hz单声道），通过既有BeachAudio声音池和音效音量/静音/焦点管理播放，无额外AudioSource。
- 25章章节卡显示账本中的历史最高星级，锁定/未玩显示空章；界面说明60/85阈值、26/39/60累计金币及重玩差额。结算显示本次星级/总分/历史、实际统计与入账/待保存状态。原有剧情与海蓝/海绿/奶白/暖纸风格保留，终章状态移到标题右侧以避免遮挡。
- 六武器独立镜头与持枪上跳/侧摆/后撞，弹簧回位有上限；沿用瞄准、角色、熟练度、局内稳定加成。人形在双手IK前施加同一持枪姿势，铁卫胸部/双武器辅助骨一起运动。重开/取消/禁用清理，最终镜头偏移重新检查墙体，不改伤害/散布/弹药权威规则。
- 实际生命扣除事件在护盾/减伤/生命下限后、死亡回收前发布。敌人与Boss每次受伤显示真实扣血，沿用现有TMP字体/奶白与砂金/海蓝描边；先抛起，再重力下落、倾斜淡出。32个预热数字复用，墙后/镜头后/屏幕外拒绝，暂停/隐藏清理，不拦截触控。

## 规则评价

当前规则总体适合轻度闯关，较宽松。击杀/生命/时间/复活各25/25/30/20分；通关保底一星，60二星、85三星。击杀和时间满分、无复活时，剩余生命40%即可三星；一次复活需80%，两次复活最高80分。时间T内效率满分，至2T线性衰减；暂停/构筑/补给/安全走访不计时。

25章目标由实际阶段与Boss数据推导，未发现不可达三星或奖励漏洞，保持现阈值和经济。生命按最终剩余值评估，治疗/资源管理有利；目标型关卡击杀分可能鼓励额外交战。跨章实际难度与时间公平性仍需整章实玩数据，不能仅凭配置断言平衡。完整评估/25章表见 [rating-audit.md](rating-audit.md)、[rating-audit-targets.csv](rating-audit-targets.csv)。

## 验证

|项目|结果|证据|
|---|---|---|
|现有评级/经济/存档/失败重试|101+81+19通过|regression.txt|
|25章评分边界|150通过|rating-audit.md|
|星图/逐星时序/输入透明/音频资源|148通过|stars-final.txt|
|实际扣血|11通过|damage-health-final.txt|
|数字池/生命周期/遮挡/Boss致命伤|20通过|damage-presenter-final.txt|
|后坐数学/30与120FPS等时/上限/归零|15通过|recoil-math-final.txt|
|实际人形/铁卫/镜头/握持|55通过|recoil-integration.txt|
|近墙与最终后坐位置碰撞|3通过|recoil-collision.cs及工具回执|
|四画幅结算/章节卡|56通过，8张图|ui.txt、ui-final.txt|
|原射线与弹道|27+15通过|regression.txt|
|当前可用角色即时开火|747通过，9角色/41种搭配/全部6枪|recoil-current-fire-final.txt|

上述有计数项合计1448项通过。第一次图形裁剪检查发现CanvasRenderer缺失，已修正；第一轮终章布局发现旧标签遮挡新增统计，已修正并通过四画幅确认。旧动画整体检查 `BeachAnimationOwnershipValidation.ValidateImmediateFire()` 仍失败：验证脚本Rebind后未恢复GraphEnabled，且把ShotOffset循环偏移误当状态normalizedTime；在零后坐、零发弹和禁用IK时同样失败，实际ResetForRun初始化后即时进入StandingFire。证据见recoil-animation-triage-grounded.txt。未修改这份旧验证器；已用当前可用角色的747项真实首发/阻止/弹药/缩放检查覆盖本轮变化，不能将此表当作全部历史验证全绿。

预览为Edit Mode实际Canvas/角色克隆和隔离确定性数据，并非完整通关截图。`Result-*.png` / `Chapters-*.png`四画幅；`damage-0.1s/0.4s/0.7s-1600x900.png`来自真实Health.TakeDamage(45)，护盾12后实际扣33；三帧位置/透明度见damage-capture.txt。保留各验证脚本供复跑。

## 范围和边界

没有新增包、修改场景/Prefab/项目设置、真实存档、经济规则或角色动画资源，没有提交/推送。源码遵循远程.editorconfig：UTF-8、四空格、Allman、CRLF。UIAudit见 [UIAudit.md](UIAudit.md)。

本轮遵守项目既有“不主动Play Mode”约定：没有运行整章、Android打包/真机或主观射击手感验收；骨骼、生命周期和动画为Edit Mode采样。音效资源与声音池路径已核查，未以运行时录音确认实际混音。不要将这些检查解读为真机帧率、全战役平衡或发布认证。

最终状态：Unity编译/导入已结束，Console0错误、2条既有CS0414（aimDamageBonus/nativeLoadTimeout）；仅BeachMainMenu打开且clean、非PlayMode；新增脚本及3个音频资源GUID均可解析。最终diff仅本轮脚本/新增音频/文档；场景、设置、原有字体、角色资源无变化。独立源码审查未发现待修复重要问题。
