# 编辑器夹具修正记录

早期夹具使用 EditorJsonUtility.FromJsonOverwrite 复制场景对象引用，检查发现 townLayout 未被正确复制。已改为直接复制带 SerializeField 的字段，并明确断言与实际场景 townLayout 引用一致；最终路线、地面、碰撞与静态预览使用真实地图。

旧 BeachMissionFlowValidation 以 v3 默认 Profile 伪装 v1，漏掉真实旧版的 unlockedCharacters 字段；另一个续玩夹具在所有权迁移完成前保存检查点，保存被原有保护逻辑拒绝。已补完整旧版数据，先通过原钱包迁移再保存，未修改生产存档的安全规则。

最后 Console 检查发现临时敌人显式调用 EnemyAI.OnEnable 后会订阅 HandleDeath，其中原有 Destroy(gameObject, 3f) 仅适用于运行时，编辑器死亡检查因此报告 “Destroy may not be called from edit mode! Use DestroyImmediate instead.”。已记录这一测试问题；夹具现在只初始化 AI 依赖及真实 Health，不订阅运行时动画/延迟销毁回调，保留待测任务的真实 Health 死亡事件、职责回调和门控。临时对象统一由 finally 中 DestroyImmediate 清理。没有为了编辑器测试修改生产敌人的死亡动画或回收行为。

最终阶段检查计数为 141；143 到 141 的变化来自移除第八章重复发射源后的两个导航点，而非停用失败断言。详细 PASS 清单、最终 Console 与构建结果一并保存。APK 的运行时代码不受以上编辑器夹具修正影响。
