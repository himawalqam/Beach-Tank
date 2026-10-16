# Ryan 长按慢动作锁定

2026-10-15。Unity 2022.3.62f3c1，CLI 连接当前项目。未进入 PlayMode，未构建安装包或进行真机测试。

## 已实现

- Ryan 的猎杀标记：按住技能键进入 10% 世界速度；同一手指拖动技能键，或另一手指滑动原有视角区域，都沿用现有镜头输入。键盘按住 F、移动鼠标、松开 F 也使用同一机制。
- 镜头平滑使用未缩放时间，世界和物理保持一致的慢速。瞄准时抑制普通枪械射击。
- 优先选择准星附近、原有 40 米范围内的可见活敌人，有锁定框与短提示；从角色和镜头两处检查遮挡。
- 松手重新验证目标后释放原有 8 秒标记、45% 枪伤加成和打断；沿用原有 20 能量、一次激活和 12 秒冷却。无目标、目标死亡或已被遮挡时不扣资源。
- 按暂停、进入复活、阶段结束、禁用按钮、切后台和失焦时取消。恢复捕获的速度与物理步长；不覆盖已有暂停或其他速度控制者。
- 其他角色仍使用原来的点击释放。绑定由现有 Configure 流程自动完成，无需手动挂脚本或绑定 Inspector。

## 验证证据

- [Targeting.txt](Targeting.txt)：27 项隔离场景检查，包含实际指针事件、第二手指、遮挡/距离/相机背后、释放前目标死亡、重复释放、消耗、冷却、输入所有权及取消清理。
- [AuthoredScene.txt](AuthoredScene.txt)：16 项实际关卡检查，在内存存档中选择 Ryan，通过 uGUI 分发指针和拖动，调用真实暂停、继续和死亡流程。
- 共 43 项相关 Edit Mode 检查通过。其中实际 HUD 的字体边界覆盖 960×540、1600×900、2400×1080、1440×1080；截图是 UI 静态预览，不是 PlayMode 运行画面。
- 已查看 960、1600 和 1440 宽的截图，新锁定框和提示位于屏幕内。
- Unity 重编译完成，未报告编译失败。验证后 Console 实时计数：0 errors、0 warnings。CLI 的历史缓冲计数另含早期消息，不代表当前 Console。
- 验证只使用 BeachValidationStorageScope 的内存存储；临时场景关闭后恢复原主页，主页仍为未修改状态。未保存场景或修改项目设置。
- 原有 BeachSans.asset 已有未提交改动，本次验证前后文件哈希保持 EE707250A5B13BFD838298D883366BBF74576382E9FE38A7DB8BB9379CE2344B；未保存字体缓存或替换用户字体。

运行 `BeachMarkTargetingValidation.Run()` 可重做 27 项核心检查。通过 CLI `run_script --file Docs/Testing/RyanLockOn-20261015/AuthoredProbe.cs --entry RyanAuthoredProbe.Run` 可在主页场景中重做完整 43 项检查及截图。若战斗场景已经打开，该探针会拒绝修改它。

## 旧全流程验证的已知不一致

额外运行 `BeachCharacterResourceValidation.Flow()` 时，它在 `ActivationChecks` 的旧断言停止：`Actual ability entry points reject exhausted use limits even with full energy`。

该断言同时要求“次数耗尽、能量为 100 时不能恢复”。现有 `BeachAbilityEnergy.CanRefill` 明确允许次数耗尽时恢复，`BeachRunController.CanRefillEnergy` 进一步检查海晶余额；这两段业务规则未在本次改动。旧断言与现有“用海晶恢复能量和次数”冲突。此次没有为让旧脚本变绿而改动恢复规则或删除该断言，不能把该全流程脚本声称为通过；上面 43 项是独立实际执行并通过的相关检查。

## 商店电击枪的状态

电击枪已加入商店设计稿和配装预览：潮电发射器，初拟 1200 金币永久解锁，三次命中叠电后短暂打断普通敌人，有免疫间隔，Boss 不受新增硬直。它与现有电鳗构筑区分。商店、装备、跳跃及该枪的业务功能仍处于设计阶段，未宣称已经在游戏中上架。
