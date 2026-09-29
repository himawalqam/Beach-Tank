# 战斗界面、普通敌人和复活改动

2026-09-29。沿用 cleanup-branch 中已有的 25 章系统。全程未进入 Play Mode。

## 战斗界面

- 顶部任务区缩成两行：章节/阶段，目标/剩余敌人/方向距离。
- 弹匣区最大 300×74；删除长期显示的水下说明、操作说明和大补给背景。
- 水下疗愈仅显示一个 46×52 图标，位于弹匣右下侧。灰蓝闭锁为未解锁，青色开锁为已解锁。图标由内置 imagegen 绘制，保留透明度；原始提示词在 `Assets/UI/Beach/WaterRecovery/Creation.txt`。
- BOSS 血条按模型的最高可见位置投影到屏幕，每帧跟随；BOSS 死亡、移出屏幕或暂停时隐藏。
- 屏幕 Canvas 使用 Constant Pixel Size，因子为 1。所有 UI RectTransform 的 Scale 为 (1,1,1)。自定义按钮大小保存值现在只乘宽高，不乘 Transform Scale。
- `BeachHUDLayout` 按安全区尺寸调整宽高；弹窗随窗口尺寸限制在安全区内。可互动时才显示小按钮和一行提示，桌面显示 [E]。

## 普通敌人

新增六种；现有普通敌人保留，敌人池总数为八种。

| 章节开始 | 模型 | 行为/栖息地 |
|---|---|---|
| 3 | Mushroom | 固定位置孢子炮台，较低生命 |
| 6 | Bee | 陆地范围内悬浮、蓄力射击 |
| 9 | Cactus | 地面移动、追击、射击 |
| 12 | Bat | 陆地范围内悬浮、射击 |
| 16 | Ghost | 海域敌人，保留水陆限制 |
| 21 | Demon | 后期高生命、较快攻击节奏 |

后续章节保留此前已加入的模型，按既有刷怪权重和栖息地选择。新资源来自作者 [Quaternius 的 OpenGameArt 发布页](https://opengameart.org/content/textured-cute-monster-pack)，CC0。下载信息、校验值在 `Assets/ThirdParty/Quaternius/NormalEnemiesSource.txt`。既有 Crab_Boss 用户修改未覆盖。

## 场景互动

每阶段生成 4–9 个普通物件；选择可到达的陆地 NavMesh 位置。靠近后按 E，或使用触摸按钮。

- 弹药箱：免费增加 24 备弹；已满不消耗物件。
- 急救宝箱：免费恢复最多 20 生命；满血不消耗物件。
- 第 3 章起火药桶：互动或射击引爆，6 米范围内对敌人造成 75 伤害；射线检查遮挡，播放扩散爆炸圈。
- 第 7 章起岸防炮：向附近敌人射击，95 伤害，共 3 发，间隔 8 秒；检查射程和遮挡，显示弹道。无可命中的敌人时不消耗炮弹。
- 这些物件不会增加任务目标计数或自动弹广告。

## 缺弹与复活

- 弹匣和备弹都为零时，自动询问是否看广告补充 60 备弹；此弹窗仅显示弹药选项，最大 580×420。
- 同一次耗尽只自动邀请一次。跳过后继续游戏；收到弹药或开始新局后重新允许下一次耗尽邀请。
- 玩家零血进入 Revive 阶段：暂停敌人、任务和游戏时间，保留当前敌人、任务进度、弹药及局内强化。
- 15 秒真实时间的选择窗口；选择开始看广告后暂停选择倒计时。取消广告后继续剩余时间，不重置为 15 秒。
- 完整观看后恢复 50 生命，恢复角色控制和动画，给予 3 秒免伤；从死亡位置继续当前阶段。
- 放弃或倒计时结束才清理战斗并展示失败结算。
- 广告仍使用原有占位接口。Editor 和 Windows Player 都可点击“模拟完整观看”；没有接入实际广告 SDK 的移动端不自动发奖。

## 交付检查

Unity 2022.3 编辑状态下完成脚本编译、场景引用检查、材质/贴图检查和静态界面预览。未运行自动化测试、Play Mode 或 Windows 实机游戏；运行行为由用户测试。

最终检查：Console 0 错误、0 警告；新增 UI 引用无缺失，战斗场景全部 RectTransform 的 Scale 为 1。广告层在复活层上方。临时预览模型已丢弃，恢复 BeachMainMenu。

## 静态预览与图标

- [战斗 HUD 与 BOSS 血条](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/Previews/CompactHUD.png>)
- [15 秒复活窗口](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/Previews/ReviveDialog.png>)
- [缺弹窗口](<E:/PrivateFile/UnityProject/Beach Tank/Docs/AI/Previews/EmptyAmmoDialog.png>)
- [未解锁图标](<E:/PrivateFile/UnityProject/Beach Tank/Assets/UI/Beach/WaterRecovery/WaterLocked.png>) / [已解锁图标](<E:/PrivateFile/UnityProject/Beach Tank/Assets/UI/Beach/WaterRecovery/WaterUnlocked.png>)
- [内置 imagegen 绘制说明和提示词](<E:/PrivateFile/UnityProject/Beach Tank/Assets/UI/Beach/WaterRecovery/Creation.txt>)

这些图片是在编辑状态下排布界面和渲染模型获得的，角色姿态及示例数值不代表运行测试结果。
