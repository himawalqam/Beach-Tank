# 上下持枪与枪械模型修正（2026-10-04）

## 原因与修正

基于 cleanup-branch 当前工作区继续修改，没有回退项目。对照 HEAD 中的 PlayerWeaponPose 后，用真实 Animator 的 Edit Mode 临时场景复现：普通持枪观察时枪没有跟随视角；射击时，瞄准旋转先作用在校准姿势上，再被 0.1 的右手权重及动画摆角限制削弱，典型偏差约 31°。

PlayerWeaponPose 现在先混合本角色的动画、右腕比例校准和后坐，再独立将整套右腕/武器姿势绕胸部旋转至视角方向，最后计算臂长约束与左手目标。装备且非换弹时启用平滑瞄准，上下观察无需按住 Aim。不同姿势的大幅武器摆角上限为 10°，瞄准校正范围为 75°，保留细小后坐。没有在 LateUpdate 再转 Humanoid 的枪，没有硬改头部。

原生 Base 动画、UpperBodyWeaponNoHead.mask、UpperBody IK Pass、右手后坐放权（射击 0.1、空中 0.5）、左手 IK 保持使用。Animator Controller、Avatar Mask、动画源文件和地图均未修改。原机器人 Prefab 保留原有模型及持枪实现。

## 枪械

来源：Quaternius [Ultimate Guns Pack](https://quaternius.com/packs/ultimategun.html)，作者标注 CC0，可用于商业游戏。仅导入三个 FBX，没有导入整包或插件。授权说明保存在 Assets/ThirdParty/QuaterniusGuns/License.txt。

| 商店选择 | 模型 | 三角形 | 配置 |
| --- | --- | ---: | --- |
| 海风步枪（0） | 原 BeachRifle | 原模型 | 保留，初始装备 |
| 浪花速射枪（1） | SubmachineGun_2 | 1374 | 维持原射速、伤害和弹匣配置 |
| 珊瑚重击枪（2） | Shotgun_2 | 746 | 维持原重击枪的单射线伤害逻辑，没有新增散弹系统 |
| 海岸巡逻步枪（3） | AssaultRifle2_1 | 1930 | 160 金币；与初始步枪性能相同，提供另一种外观 |

生成的 URP Simple Lit 材质与 Prefab 在 Assets/Gameplay/Weapons/。枪管统一朝 +Z，按右手握持点挂载，枪口按实际网格端面确定，前握把按模型分别调整。三个模型没有 Collider，无动画、纹理或物理刚体开销。

BeachWeaponVisuals 在 11 个用户提供的 Humanoid Prefab 上共用：保留原枪 Renderer、RightHandWeaponSocket、FirePoint 和校准后的左手旋转；更换时启用对应模型、更新枪口与前握把位置；再次选择初始步枪可恢复原模型。模型首次使用时实例化，章节/等级刷新不会重复创建。

现有商店只追加第四个选择，继续使用既有购买流程。WeaponMask/SelectedWeapon 仍使用已有存档字段和版本 5，只扩大合法位范围；旧版 2–4 的校验范围维持原状，旧存档不会获得新枪或丢失现有库存。新选择使用原步枪音效，不会把索引 3 误当作 Dash 音效。

## 验证

- 未进入 Play Mode。Unity 实际求解 Animator/IK，而不是只检查字段。
- 11 个角色 × 4 把枪 × Idle/Walk/Run/Crouch/Jump/Fall × 持枪/单发/三连发/自动射击 × -50°/0°/+60°：3168 组；另有 33 个换弹释放、恢复与旧枪恢复检查，共 3201 项。
- 加入前握把到实际网格的距离检查，避免只到达一个放在空气中的标记也算通过。三个新枪的标记与网格最近顶点距离均小于 6 cm（标记是腕部位置，不是手指接触点）。
- 最差枪口方向偏差小于 10°（保留动画摆动）；左腕与握点误差低于报告的 0.00001 m 精度。
- 之前 2967 项后坐、蹲姿、跳跃/落地、上下层与握枪回归检查通过。
- 第四把武器购买、重复购买不扣款、真实 Encode/Decode 存档往返、旧库存兼容检查通过。
- 临时场景渲染确认新枪装配与向上持枪姿势；没有保存临时测试对象到正式场景。

## 本轮文件

- PlayerWeaponPose.cs、PlayerCombat.cs：瞄准与视觉挂接。
- BeachWeaponVisuals.cs（新增）：共用模型切换。
- BeachWeaponCatalog.cs、BeachProgressStore.cs、BeachSaveRepository.cs：第四外观选择、合法库存范围和音效映射，存档字段/版本不变。
- BeachShopUI.cs、BeachMainMenu.unity：现有商店第四选项及原行的宽度适配。
- Assets/Gameplay/UserCharacters/User_*_Player.prefab：11 个 Prefab 的共用组件与可配置偏移/范围。
- Assets/ThirdParty/QuaterniusGuns/：三个原始 FBX、导入设置及来源/授权说明。
- Assets/Gameplay/Weapons/：三个派生 Prefab、共享 URP 材质。
- BeachWeaponAimValidation.cs、BeachWeaponModelSetup.cs（新增 Editor 文件）：验证与可重复的定向资源配置；未增加 Tools 菜单项。

之前的广告诊断、字体等工作区修改保留。广告 HTTP 400 尚待平台排查，本轮没有修改广告凭据或接入逻辑。真机连续操作、镜头切换与遮挡下的最终视觉仍需要安装新 APK 测试。

## 导出结果

- Builds/Android/海岸行动-开发者持枪与新武器版-20261004.apk
- 454,322,110 字节（454.32 MB）。SHA256：0e0183fa937389d2a0bdfab3966614cf7d4c0620f0b7561678c0f1e1ccb5a3a3。
- Unity Android IL2CPP 构建成功，0 错误、1 条既有字体命名警告：BeachRound 主对象名与 BeachSans 文件名不同。
- APK 签名、ZIP 完整性、ARM64/ARMv7、开发者开关和双向横屏通过；角色和关卡走既有 Debug Build 全开放路径。
- 最新 BuildReport 与 APK 分段资源中确认包含三把新枪和原 BeachRifle；运行时代码包含 BeachWeaponVisuals，新 Editor 配置/验证工具没有进入 APK。
- 构建后 Editor 非 Play Mode、非编译中、当前主菜单场景没有未保存改动。真机未运行本 APK。
