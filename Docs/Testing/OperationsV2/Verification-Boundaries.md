# 验证范围与修正记录

本轮遵守不进入 Play Mode、不提交 Git。基线工作区干净，HEAD 为 5fe8f448。全部任务检查使用隔离内存存档、临时对象、加法打开真实 SampleScene；结束删除夹具并恢复原活动场景，不保存场景。

## 实际证据

- Collision-Before.tsv：主地图 461 个 Collider 的具体层级/类型/组件状态/边界清单。它是审计库存，不是全地图遍历验收；被禁用父层级内的原美术也列在内，其组件 enabled 不代表参与碰撞。
- Baseline.txt：使用原角色实际高 1.8、半径 0.3、中心 y=0.97、skinWidth 0.03 的 CharacterController，经 Move 走近旧蓄能器，能到 root 距离约 1.33m。旧盒没有必然堵死原 2.5m 判定；用户手机上的唯一失败根因仍未知。
- Collision-After.tsv：四章生成的具名炮台/机器/救护站，用主体网格 bounds 匹配实体盒，文字/法阵/线条排除；配置相同边界的 NavMeshObstacle。第一炮台因靠市场建筑，在锚点附近向西移动三米留净空。场景墙/桥/地面、全局层矩阵未改。
- EditMode.txt：实际场景路径、实际 CharacterController.Move 到外部站位、真实枪口与 HitscanWeapon 射线、普通 10 伤害连续射击。第五章、八章目标、第二十五章身体都无需诱导/无敌窗口。炮台四向贴边、Dash 大步 Move、跳落 Move 和相机 radius 0.2 SphereCast 均单独记录；这是查询/控制器证据，不等同手机输入。
- 同一文件的 arrival/retreat/stun：实际 Director 排队与 ObjectPool.Spawn，玩家普通/入口边/入口中三个合法初始位置；角色成功到场、袭击扣站血并减少活敌数，死亡事件/击杀/经验/金币均不增长。实际 AI Hit 状态和暂停阻断任务 Tick。角色初始化调用 Awake/Health.ResetHealth，避免 Edit Mode 下使用运行时延迟销毁回调。
- 同一文件的 state/save/migration：明确标为状态检查，包括必要角色名额保留、两个拆塔顺序、同一巨龙/供能器实例跨 HP 阶段、暂停取消攻击、真实 Profile 校验和序列化。V1 已结算阶段进入下一节点；旧最终 Boss 已死保留死亡事实，直接去掉信号步骤，避免再付一次击杀奖励。
- Regression.txt：经济迁移、武器射线、用户角色移动/IK/换弹，以及按下即时射击/全上半身姿势的现有验证。不是重新编写“镜像代码”的测试。
- Flow.txt：现有真实菜单的继续/重开/正式版章节锁定、断点流转、其余任务回归。
- Previews：四章真实场景静态渲染，未运行游戏；不能由静态图推出动画、手机画质、帧率结论。

## 调查过程中处理的事项

新受击闪光初版在 MonoBehaviour 字段初始化中构造 MaterialPropertyBlock，会被 Unity 拒绝；已移到 Initialize，并重新清空控制台后复测。字体/TMP 装饰曾混入模型 bounds，已明确排除。路径夹具初版只顺着未更新切割的旧导航路径，会撞新目标；修正为经合法外侧路线 Move，拐角若被可见市场墙挡住则走可见另一侧，不穿墙/瞬移。

工具服务器在 Editor 重载后掉线。用临时、只有 validate/preview/regression/flow/build 等有限动作的 Editor 交付脚本继续执行；该脚本不包含进入 Play Mode 操作，交付前移除，不打进 Player。

## 未测范围

运行时 NavMesh carving 的更新与活敌绕行、真实触摸输入/新手理解、动态相机手感、低画质视觉与手机 FPS 尚需用户真机检查。Controller.Move 夹具对每步手动提供移动/重力向量，不代表完整 PlayerController 的输入仿真。角色 prefab 实例尺寸逐一读取一致；主要路线用同尺寸原角色实际 Move 验证。不能把整张地图 461 个 Collider 说成全部“碰撞完美”。
