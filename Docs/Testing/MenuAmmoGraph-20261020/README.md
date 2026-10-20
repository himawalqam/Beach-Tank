# 主界面无枪 Idle、缺弹广告及玩家 Animator 连线

## 修改

- 九个可玩角色从自身 Idle 渲染无枪展示图至 `Assets/UI/Beach/Portraits/`。仅在临时渲染对象中移除枪和关闭行为组件；实际战斗 prefab、枪械和第三方源图不改。角色目录及场景图片引用已自动绑定。主界面保持静态图片，不额外运行一套角色动画。
- 两个实际战斗场景的缺弹弹窗增加 `WatchAmmoAd`，与 100 金币按钮并排。两种方式均按原规则补充 120 发备弹；零金币时广告按钮仍可用，SDK 未配置时按钮禁用。仅缺弹弹窗显示广告选项，战术试玩仍免费补给。
- `AmmoRefill` 追加在原奖励枚举末尾，复用现有激励视频 SDK、单请求门控、取消流程和奖励服务。完整核验后发放；未完成、取消、重复、旧章节/旧令牌、角色死亡均不发放。广告奖励不扣钱包，不占复活/重抽/结算奖励额度。
- 改造已有 `PlayerGameplay.controller` 和 `IronGuard.controller`：分别 16 / 17 个参数、Base 13 / 7 条连线、Upper 19 / 14 条连线。没有替换原动画资源、Avatar、遮罩或 Override。铁卫新增原生四向行走混合树，静止射击的原生上半身及约 48° 根参考系补偿保留。
- `PlayerAnimation` 现在发布移动、开火模式、瞄准、换弹、受击和死亡意图，使用触发器重启连续的射击事件；运行时代码不调用 `Animator.Play` 或 `CrossFade`。状态选择和过渡时间配置在控制器连线中。弹药、物理、受击锁定时间、IK、层权重及铁卫骨骼补偿仍由各自组件管理。

## Animator 参数

| 参数 | 含义 |
|---|---|
| Movement | 0 Idle、1 Walk、2 Run、3 Jump、4 Fall、5 Crouch |
| MoveX / MoveZ | 原有二维移动混合参数 |
| Firing / FireMode | 开火状态及 Single / Burst / Auto 枚举值 |
| Aiming / Reloading / Dead / GettingHit | 当前玩法状态 |
| HasWeapon / ArmsOnly | 武器可用性及仅上半身开火配置 |
| BaseShot / UpperShot / Hit | 分层重入射击及受击触发器 |
| ShotOffset | 保留各角色原有射击起始偏移 |
| NativeReloadSpeed | 铁卫原生换弹与实际耗时同步 |
| GraphEnabled | Awake / Reset 启用。资产默认关闭，允许 Editor 工具显式采样单独片段；运行时自动开启 |

修改行为应调整现有连线条件和 Transition duration。原串行状态名入口只保留兼容事件适配，不再直接跳动画。原先只读取 `currentAnimations` 私有缓存的跳跃验证已改查实际 Animator 状态；单片段持枪验证显式关闭 GraphEnabled，图流转由独立集成检查覆盖。

## 验证

- `Graphs.txt`：377 项九个可玩角色真实 Animator 求值；走跑跳蹲、三种射击、走停、触发器重入、换弹、受击、死亡、重置，以及直接修改 Inspector 参数触发连线。
- `MenuAmmo.txt`：44 项无枪主界面引用/角色切换、四尺寸弹窗布局/文字、实际 100 金币按钮购买，以及真实奖励回调处理方法的成功、取消、重复、过期和死亡边界；真实用户存档未改。
- `Jump.txt`：209 项 11 个普通角色 prefab 的输入起跳/下落/落地回归。
- `../IronNative-20261020/UpperHeadingValidation.txt`：590 项铁卫上半身朝向/枪械同步/连续 240 帧无漂移检查。
- `../IronNative-20261020/SharedPoseRegression.txt`：3993 项普通角色五枪握持/射击/瞄准回归。
- `../IronNative-20261020/References.txt`：16248 组件 / 30728 引用，无丢失脚本或破损引用；`SceneIntegration.txt` 26 项两个实际场景的原生角色、专武、朝向数据及当前场景启动检查。
- Unity 编译无错误；两个既有 CS0414。全程 Edit Mode，未 PlayMode、构建、提交或推送。SDK 真机视频加载/播放/核验未测试；回调验证在临时场景调用实际奖励完成处理，不模拟成功的真实广告请求。

已查看 `Home-Casual.png`、`Home-IronGuard.png`、`EmptyAmmo-CoinAndAd.png` 及由真实连线驱动的 `casual-GraphFire.png`、`polyart-GraphFire.png`、`polyart-GraphWalkFire.png`。

备份 `.utmp/menu-ammo-graph-before/`。Editor 操作脚本 `.utmp/menu-ammo-setup.cs`、`.utmp/player-graph-setup.cs`，未新增 Assets 下 Editor 脚本。旧动画验证中直接跳状态的夹具需用 GraphEnabled=false 采样片段，或改为设置玩法参数并等待过渡完成。
