# 补给装箱：加载与换景动效方案

本轮先确认Git状态：当前工作区原本已干净，caf7d530（修改海岸商店UI，优化提示机制）与origin/cleanup-branch一致；再次push返回Everything up-to-date。没有制造空提交。

此目录是设计提案和可审看的动效样片。没有修改Assets下的正式换景代码或原图，未进入PlayMode。样片进度为模拟数据，背景采用项目现有大厅背景和已保存的战斗Canvas截图，不是真实异步加载录像。

## 推荐：把进度收进补给箱

保留已认可的螃蟹小队、暖纸底和配色，把补给箱正面的三道浅色封签作为唯一的完成度表达。未完成时是低亮槽，随真实准备进度由下往上逐格填亮；螃蟹原有循环负责表达“仍在工作”，封签负责表达“完成了多少”。不额外放百分比、底部横条、地图路径或多组抢注意力的装饰。

这利用了画面里本来就存在的三个形状，视觉焦点始终是同一只补给箱。相比增加一条蟹脚印路线，它不会把主体缩小；相比仅做海浪遮罩，它还表达了等待进展。

## 连续的三个阶段

| 阶段 | 建议表现 | 规则 |
|---|---|---|
| 点击后的收画 | 约0.28–0.32秒，浅纸色潮面自下向上铺开，带一条低起伏海绿边 | 立即反馈点击；遮罩至少完整呈现一帧后，再进入可能阻塞主线程的重工作 |
| 等待 | 原生螃蟹循环继续；箱体三格跟随实际加载准备量填亮 | 完成度只追随真实数据，允许平滑追赶，不能超过真实目标或靠计时爬满 |
| 到场 | 新场景准备好后填满最后一格，约0.30–0.34秒潮面继续同方向退开；小队轻移18参考单位离场 | 保持同一张画面接力，避免加载页突然消失，再跳出另一张黑色遮罩 |

以上是本项目的初始动效取值，不是引用资料给出的强制标准。真实加载很快时直接压缩中段，不要求螃蟹完整走完一次循环。慢加载或进度暂时不变时，封签停在真实位置，肢体循环继续，不能假装还在增加完成度。无法量化的场景激活阶段只显示“正在进入海岸”，不编造剩余秒数。

## 当前代码中需要一起解决的点

1. BeachSceneLoader只循环“正在加载”的点数，未把operation.progress映射为可见完成度。动画已经有了，但“是否接近完成”没有反馈。
2. Launch/ReturnToHub先创建LoadSceneAsync，再启动显示加载页的协程。设计落地时需要保证出场遮罩有首帧，再开始可能造成主线程停顿的工作。
3. 旧场景的panel在场景卸载时销毁；新场景的arrivalShade在Start即开始通用淡出。没有明确的加载页—到场遮罩交接协议，不能仅依靠两次独立淡入淡出获得连续转场。
4. 商店试用场直接调用BeachSceneFlow.LaunchPractice，内部Launch(1)不延迟激活，绕过了BeachSceneLoader。这条路径必须统一，否则部分入口仍然硬切。
5. Unity的allowSceneActivation=false会让progress停在0.9。0.9不是“新场景首帧已经可看”，最后一格与退场应等激活及到场准备确认后触发。

建议沿用现有每场景Canvas归属，使用轻量过场状态在离场与到场加载页之间交接同一章节、封签状态与姿势；不为此增加常驻全局管理器。到场页先保持不透明，等必要初始化和首帧就绪，再退潮并开放输入。正式实现还需覆盖出击、回营、重开、试用、极快加载、慢加载、暂停状态下发起及销毁中断。

## 研究依据

- [Katie Sherwin / Nielsen Norman Group：Progress Indicators Make a Slow System Less Insufferable](https://www.nngroup.com/articles/progress-indicators/)：即时反馈、活动与完成度反馈的区别，以及避免让加载中的小游戏抢走主要任务。本文主要研究网页等待体验；这里借用反馈原则，不声称其阈值已经在本游戏验证。
- [Google Material Design：Choreography](https://m1.material.io/motion/choreography.html)：跨状态保留单一焦点和共享元素，避免多元素交错抢注意力。因此把箱体作为稳定锚点，潮面负责两侧场景接力。
- [Google Material Design：Duration & easing](https://m1.material.io/motion/duration-easing.html)：位移距离与动效时长相关，并避免为了动画增加等待。此页是历史版动效指导，只取连续性与节奏原则，不将旧数值包装为当前统一标准。
- [Unity 2022.3：AsyncOperation.allowSceneActivation](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AsyncOperation-allowSceneActivation.html)：确认0.9加载暂停和场景激活行为，约束可真实表达的进度。

尝试访问的GDC《Deathloop UX》公开演讲PDF返回403，Nintendo访谈页超时，因此未把未读内容作为论据。Tavily连接失败后使用内置浏览工具检索和核对上述官方/原作者来源，没有引用社区代码拼装教程。

## 文件与检查

- supply-crate-normal.gif：6.5秒示意，含一段模拟进度停顿，显示原地活动与完成度不同。
- supply-crate-fast.gif：快加载示意，中段很短，不强留完整循环。
- progress-states.png：开始、加载中、就绪三个状态的静态对照。
- motion-study.cjs：按现有24张原生帧渲染UI样片；三格轮廓从原封签位置提取，叠加矢量UI填充，原PNG不改写。
- encode-preview.py：把已渲染UI帧编码为GIF，不编辑原始美术。
- preview-checks.txt：模拟完成度单调及24个姿势对应三个封签的检查记录；156+48帧已导出，抽看了入场、部分填充、退出与战斗落点。

没有接入真实加载，没有新的Unity编译/性能/真机验证结果。设计样片不能证明实际激活过程中不卡顿，也不能用动画隐藏错误或无限等待。
