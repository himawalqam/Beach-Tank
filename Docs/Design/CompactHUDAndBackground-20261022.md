# 提示区收起、目标区配色与主界面背景

依据玩家最新两张截图调整现有uGUI，保留海蓝、金色、厚边与渐变材质。五张背景制作后，玩家明确选择第1张“青瓦海岸·晨光出发”。

## 实现

- HUD常态只保留阶段与当前目标，高度从190降到92个设计单位；指导行和阶段记忆按实际显示情况增加34、26，最大152。
- 普通指导说明显示6秒，重复的同一说明不会持续重置计时；操作状态变化或新阶段会重新显示。新手操作说明保留到对应操作完成，避免自动收起阻断教学。
- 收起高度使用不受Time.timeScale影响的短暂缓出；展开立即给文字留足空间。首领、护送条跟随面板下缘移动，任务标记继续按实际边界避让。
- StartRun显式清理指导缓存，解决同一章节第一阶段重开时说明已经过期、无法再次显示的问题；Resume不清理缓存。
- 大厅CampaignGoal复用TealButton并使用蓝绿色调；待完成徽记复用OceanFrame和浅色文字，进行中保持金色，已完成使用TealButton。暂停页原有纸框配色保留。
- 通过EditMode相机查看SampleScene、KingdomBattle：分别为青瓦木构海岸城镇和石墙吊桥王国。五张图以实际建筑、地形和材质为依据，留出角色和菜单空间，未复刻原热带度假海滩。
- 用户选定的背景已导入`Assets/UI/Beach/BeachLobbyCoastalTown.png`并绑定主场景。原图1672×941，Sprite Single、sRGB、Bilinear、Clamp、压缩质量100、MaxSize2048，无mipmaps和CPU可读副本。原背景、其余四张原图与五张带实际菜单的预览均保留。

业务源文件直接编辑，场景与Inspector通过现有Unity MCP配置，无新增Editor脚本或依赖。

## 验证范围

59项收起、计时、重开、教学、动画数值和冷色徽记检查；1501项既有战役UI、数据、旧档及四尺寸排版专项通过。三个场景15101组件、30644对象引用检查无丢失脚本或破损引用；75阶段战斗配置继续只允许上一轮7/3的38秒、300耐久差异。

已查看实际Canvas的初始/收起HUD、配色与最终选定背景预览。动画缓出函数在30/60/120 FPS步长下检查收敛与不越界，未进入PlayMode、构建或真机验证；不声称实机动画流畅度已验证。旧全量测试套件的既有失败见此前文档。

证据：`Docs/Testing/CompactHUD-20261022/`。背景、提示词与两场景参考：`Docs/Art/BackgroundCandidates-20261022/`。字体按本轮开始备份还原，保留用户原有修改。

设计参考：[Frontend Design](https://github.com/anthropics/skills/tree/main/skills/frontend-design)、[UI/UX Pro Max](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill)、[Figma MCP接入说明](https://help.figma.com/hc/en-us/articles/39888629089175-Codex-and-Figma-Set-up-the-MCP-server)。工程实现以项目实际uGUI结构为准。
