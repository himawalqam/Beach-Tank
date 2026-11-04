# Unity Project Context

## 2026-11-04 三把异枪、Boss灵动性与全体敌人协同

槽位1/2/3改为折跃脉冲枪（硬墙反弹）、潮汐黏爆炮（飞行附着+1.1秒引信）、潮核贯穿枪（按住蓄力松开发射、贯穿衰减）。同包AR2/Launcher1/AR3模型、11角色引用和商店图已绑定，修正新槽位握点。保留0步枪/4电击/5铁卫及价格和存档槽位，电击3海晶。模块/合约跟随新机制，黏弹按每发结算试用次数，蓄力在受击/技能瞄准/暂停等取消。

Boss四类情境选招+接近/横移/后退/换位，修复第四章7–8米停攻带，保持承诺期和恢复窗口。全11兵种分工、掩护、侧翼、支援和重压调度；SampleScene未证实水底到岸的完整原生路径时采用保守回退，Kingdom验证3处出口。无导航重烘焙或新依赖。

Unity验证：武器42规则+89运行时，Boss27+124，小队34+17+两地图56/65；旧武器7共享+复用新套件、装备34、构筑34。23保留资源哈希不变，九持枪姿态已查。独立审查重要项修复；编译/Console零错误，主菜单clean，未提交推送。代理未主动进入PlayMode；未验证原生逐帧移动、整局手感/平衡和Android性能。详情Docs/Testing/WeaponBossAI-20261103/README.md；设计已获用户确认，后续反馈可据此调优。

## 2026-11-02 KingdomBattle 扩区、布点与精英修复

第二场景扩至约360×455米，八区域按章节分布，分别配置玩家入口/敌人入口/装置空地。两个场景的保护装置增加占地净空、地面可达与间距检查，补给避开设施和运输车路线；任务变体使用实际章节区域。三种新精英仅KingdomBattle出现，首场敌人计划回退原类型。专用模型以真实Idle蒙皮尺寸贴地，修复蜘蛛/机械悬空及整体腾空动画；落点检查拒绝高台、侧墙并保留配额重试。保留双炮窗口机制，增加现场反馈并降低首次压力；海员按位移同步现有Run派生循环。

用户在查看后取消主页商店式改版，主页及弹窗源码/场景已还原341f16bb，原海港背景和金色按钮保留。禁止PlayMode，验证仅编辑模式；未提交推送。结果与运行限制见 Docs/Testing/KingdomExpansion-20261102/README.md。

## 2026-10-31 中后期战斗目标与三种精英

第1–5章教学保留，第6–24章移除碰点搬运/跑标Task主目标，新增BeachCombatScenario独立运行时：9双中继保卫、5真实NavMesh运输车截击、7充能弱点/冷却核心炮组；普通Guard和Escort各8阶段。保留6/2+3真正拦截救援、8章主网选择和全部原Boss。CombatMission接现有阶段/HUD/失败/暂停/走访/清理，抵达12米后才启用时钟/伤害/增援，胜利一次+30备弹；星级权重金币不改，调整新任务评分预算。新增友方目标不受玩家普通枪线，敌方目标和精英节点有实际掉血数字。

11/15/19章引入导能守卫/攻城轰击手/潜地猎手，独立专精时钟/行为；旧8类型枚举保留。Director以原Healer/Artillery/Leaper模型显式构建新种类和轮廓部件，晚期6名/12威胁、每种最多1个；普通敌人2/3攻击双中继保留水域/边界环境。5060项混合逻辑/EditMode组件/NavMesh/回归检查通过，21新阶段+8护航在两实际地图部署/暂停/到场启动通过。Unity0编译错误，2既有CS0414。潜地原生Warp因EditModeAgent不注册未验证；无PlayMode/真机/全战役平衡/提交推送。证据Docs/Testing/CombatVariety-20261031/README.md，章节表Docs/Design/CombatVariety-20261031.md。

## 2026-10-31 实玩反馈：纸色结算、砸星与Boss声音

按用户截图改结算为海岸商店纸底/深页头/海绿与金按钮，新BeachResultPresentation复用既有贴图字体；仅星级一句评价＋实际金币/保存状态，隐藏重复剧情/评分明细，规则与奖励不改。BeachStarRatingUI变为0.4s间隔上方加速落地/压扁小回弹，声音在接触触发；三WAV重做低击金属音，默认峰值约高12dB。镜头枪后坐降低35%、受伤偏移/滚转降低，枪体反馈保持。海员世界牌与HUD去长剧情，保持25%/30发二选一及跳过。

Boss原7cue与触发有效，但普通池抢占、28m听距和低增益使其难听清；BeachAudio在原12音源内保留Boss2通道、12–55m衰减/优先级48，预警/爪击/重击/格挡针对性增益，普通音量与共享静音保持。562项有计数验证及海员真实Flow通过；四画幅UI和落地采样通过。无主动PlayMode/打包/真机/实际混音试听，未提交推送；原字体/设置改动保留。证据Docs/Testing/FeedbackPolish-20261031/README.md。

## 2026-10-31 三星界面与战斗反馈

先通过本机Clash7897代理同步远程cleanup-branch abfe9c34，无冲突，LFS资源齐全；初始BeachSans本地缓存备份.utmp/rating-feedback-20261031/BeachSans.local.asset，采用远程。星级权威/经济/存档规则未改；新增BeachStarGraphic/BeachStarRatingUI，结算逐星动画与3段原创提示音接现有BeachAudio声音池/音量，章节卡读历史星级；保留深海蓝/海绿/奶白/砂金风格。CameraFollow与PlayerWeaponPose/原生铁卫共用BeachRecoil有界回弹，6枪独立、保持瞄准/角色加成，最终镜头再查碰撞。Health.DamageApplied发布实际生命损失，BeachDamageNumbers随GameplayHUD生命周期复用32个TMP，抛起/重力/淡出，遮挡与镜后拒绝。

1448项评分/经济/存档/首发/弹道/后坐/扣血/UI检查通过，4画幅8张UI图及3帧真实伤害事件预览。Unity0编译错误，2条既有CS0414。旧ValidateImmediateFire因Rebind图参数及循环偏移/状态时间假设仍失败，在零后坐零发弹和禁用IK也复现；未修改旧验证器，当前9可用角色41搭配747项首发检查通过。无场景/Prefab/设置/真实存档/角色资源改动，无PlayMode/打包/真机/提交推送。评分总体偏宽松，保持60/85与26/39/60差额奖励；跨章难度需实玩。详情/限制/截图：Docs/Testing/RatingFeedback-20261031/README.md。

## 2026-10-30 连续故事、安全走访与正常首通成长

用户授权代理定方案直接实施，允许混用MCP/CLI，禁止主动PlayMode。新增BeachStoryCatalog，25章起因/75通信/75阶段后果/25结果接现有界面；HUD原透明通信已恢复并加短底衬。BeachFieldRest在普通前两波真完成后拦截清关，停敌停危险但自由走动，海员交接显式继续、可跳过医疗25%或备弹30互斥支持；连续/已结束整章首领及训练/原型不插。保持整章重开，无新永久局内存档。

BeachEncounterRhythm限制普通旅行/搬运重复增援2批/至少18秒，占点拆除3批/至少14秒，原初始敌群/特殊Operation/防守生存护航保留。正式版每章首次胜利+1海晶沿用ChapterMask防刷，与原里程碑合计30；开发版不发新增支持。SettleChapterVictory先确保胜利钱包保存，再写通关/里程碑/解锁，失败结果可重试，避免漏发。

1452项有计数专项/经济构筑敌人回归通过，另走访状态、真实控制器触控/暂停/发支持/交接与两场景导航检查通过；双画幅真实UI预览/120项版式检查通过。Unity编译无错误，两条既有CS0414。三份用户字体及ProjectSettings修改哈希不变，主菜单clean，无PlayMode/打包/真机/完整实战/收益验证。未加依赖或广告位、未提交推送。设计Docs/Design/CoastalAdventure-20261030.md，证据Docs/Testing/CoastalAdventure-20261030/README.md。

## 2026-10-29 商店大图滚动、五章分页与大暂停按钮

按截图反馈保留现有UI风格：BeachShopUI将原商品按钮接入运行时纵向ScrollRect/Grid/ContentSizeFitter，行高至少208参考单位，尽量完整显示两行；三分类同一大图区、右侧详情图放大，页签/打开回顶，选择/购买/缩放保位置，原交易与固定底栏不变。4:3图位276.88×137.16参考单位，商品297.72×212.65，图片纵横比保留。

BeachChapterMenu改为每页5完整卡、共5页，左右各4留白，去掉旧3.12露边公式；用户确认保留原剧情分幕，当前页涉及的幕同时高亮，五页为1、2、2+3、3+4、4+5。翻页/拖拽/缩放同步，原选择、锁定与解锁规则不变。BeachHUDLayout暂停70→112、图标42，至少内移到20边距，钱包左移36，任务条右侧预留同步调整。

444商店和221章节/暂停，共665项检查通过，含四画幅、真实滚动/底行射线、购买装备回调、缩放保位、五页/幕同步/锁定拒选/误触拦截与暂停命中。源码及截图独立审查无重要问题。编译0错误/2既有CS0414；两字体与主菜单/海岸场景SHA256与本轮开始一致，只打开clean主菜单。全程Edit Mode，无PlayMode/Android/运行中暂停实玩，未提交推送。预览、UIAudit与限制见Docs/Testing/ShopChapterPause-20261029/。

## 2026-10-29 第四章补给收紧与透明水下折射

用户实玩反馈上一轮Boss太易、水底面挡住外景。本轮保留B方案的生命/攻击/60%减伤/4秒眩晕和70%或低弹首箱、50%次箱，只将Boss保底箱原计算量乘2/3取整，例如步枪210→140、零弹270→180、最低30→20。普通24发、付费补给、每杀自动2发和应急卡18发不变；整数很小的箱量不能严格达到30%～35%，已记录。

第四章现有阶段结束三选一与重抽在未拥有时固定包含EmergencySupply，选过后排除，其余仍随机；没有新增章节入场选卡或自动发卡。掉箱计数由直接武器Hit移至现有一次性死亡奖励链，技能/次级击杀也能累计，每3杀18发；重复通知、抑制、复用与重置已检查。含自动返弹后三护卫总回补24发，60%命中率步枪净耗约4～8发的估算仅作参数依据。

BeachWaterUnderside现为Transparent/Cull Front/ZWrite Off，使用URP Opaque Texture对真实外景波纹折射；相机保留天空，水下临时申请颜色纹理并恢复精确CameraOverrideOption。滤色减轻至(0.65,0.88,0.95)，原水面正面不变。使用自然近裁剪，水面在近裁剪内时外景可见但不持续绘制水面折射；无新Feature/包/反射相机。

20选卡补给、17真实死亡链、8GPU、14相机生命周期及17B/34构筑/53威胁回归，共163检查通过。GPU外景对比度0.89、6181像素折射位移，真实场景截图可见外景；独立审查无重要问题。证据Docs/Testing/Chapter4Refraction-20261029/，设计Docs/Design/Chapter4Refraction-20261029.md；全程Edit Mode，无完整Boss实玩/运行掉箱流程/Android验证，未提交推送。

## 2026-10-29 小倒计时、水下视野与第四章 B 轻量降难

本条替代同日上一轮的大倒计时布局：WaitCountdown Prefab 缩至64×64，放在任务栏内部右侧阶段号下方，只留数字/秒与原色圆环；删除下方动作和受阻标签，由任务栏准确表达当前动作、等待原因和限时语义。四画幅含三位秒数/受阻/开场反馈/首领与护航条均检查，无重复实时秒数或输入拦截。

SampleScene、KingdomBattle 复用各自水面网格新增 Cull Front 水底面，原正面材质及碰撞不变；游戏相机绑定 BeachUnderwaterView、水区及局部 Volume。实际相机入水时临时开启水下色调和水色清屏，抬头及浅水近裁剪不会直接露出天空，出水/渲染结束/禁用时恢复相机、Volume和掩码，不修改全局RenderSettings。保留原模型、美术与上一轮第四章医疗兵移除。

用户明确选择 B：闭甲减伤70%→60%，破甲眩晕3→4秒；首箱Boss生命≤70%或总弹药≤两弹匣（步枪60发），第二箱≤50%，最多两箱；生命1290及攻击招式不变。原来50%才补给，初始弹药又由前三阶段共享，存在到达补给线前缺弹的可能。

本轮17逻辑、156 UI、11 GPU，加29任务/医疗兵、22等待、53威胁回归，共288项通过。两场景10389项原空间/相机/网格/碰撞属性对比无差异，每场只增两个对象并绑定引用；两份动态字体缓存已恢复任务开始版本。独立审查无重要问题，Unity编译结束，最终Console无错误/警告；主菜单恢复clean，全程Edit Mode，无PlayMode/完整首领实玩/打包/真机。证据、截图及UIAudit见Docs/Testing/WaterCountdownBossB-20261029/，本轮未提交推送。

## 2026-10-29 第四章医疗兵移除与圆形倒计时

移除 EnemyDirector 第四章第三阶段医疗兵解锁豁免及定时增援，保留射手/冲锋兵补员；第六章正常解锁不变。任务 Prompt 与护航停靠/潮汐状态不再重复实时秒数，阶段硬限时由 BeachMissionWait 优先显示。新增 Resources/BeachCountdown/WaitCountdown.prefab，自动绑定中央数字/秒、Radial360 剩余环和受阻说明，复用现有 Circle/CooldownRing/纸色与字体；BeachRunUI 加载一次，依顶部面板左边界定位，避开开场 Feedback 及首领/护航条。29 逻辑、183 UI、22 等待时钟及53威胁检查通过，独立审查无重要问题；字体缓存、原场景/设置/存档未改。编译无新增错误，2条既有CS0414，全程Edit Mode，无PlayMode/打包/真机。证据与UIAudit见Docs/Testing/CountdownAndChapter4-20261029/。

## 2026-10-28 工具栏加宽、阶段字号与全屏遮罩

按截图反馈，控制布局工具栏由937.34加宽至最多1120参考单位、受88%预览宽度限制并居中，修复4:3越界；HUD阶段20→30号、80×44单行居中，目标文案预留右侧间距。BeachFullScreenModal根遮罩统一无圆角贴图矩形，Canvas全屏覆盖，Card/Body保留独立尺寸和造型；CampaignDialog/ExitPanel/ResumePanel误用OceanFrame已通过Editor API修正并保存三场景。72项四画幅与12项引用/圆环检查通过；编译0错误、2条既有CS0414。全程Edit Mode，无PlayMode/真机；证据Docs/Testing/UILayoutFollowup-20261028/。保留前一轮NPC与设置修改，未提交推送。

## 2026-10-28 操作设置、等待倒计时与护航海员

Android 隐藏鼠标转向；三场景删除反转视角入口，输入忽略旧存档反转值，保存时归零但不改变档案结构。设置改为商店纸色/海绿/砂金滑条，手柄尺寸与真实拖动已检查。两战斗场景 ReloadRadial 从 UIWhite 改为透明 CooldownRing。

新增只读 BeachMissionWait 与 BeachWaitCountdown，覆盖占领/防守/生存/撤离/安装维修联动/主网起重机/泊位潮汐等真实时钟，受阻显示原因，置于任务与首领/船体信息下方，目标指针避让。护航增加 BeachEscortCrew，Kenney CC0 平民骨骼模型及 Idle/Run 动画自动配置，三名海员登船/抱箱/放箱，暂停与检查点恢复同步；栈道货箱沿用现有模型，实际甲板局部 Y=2.1 已校准。

251 项专项断言、30 项战斗与 81 项经济回归通过；四画幅设置/倒计时、真实装填半圈、真实船只演出截图与 UIAudit 在 Docs/Testing/ControlsEscort-20261028/。编译0错误、2条既有CS0414；全程Edit Mode，未PlayMode/打包/Android真机。未提交或推送。

## 2026-10-27 中上简约任务条、暂停步骤说明与细选中边

用户确认上一版后要求先存档再继续。上一版已提交并推送cleanup-branch的2dfd1953。当前新改动：商店选中项1.5参考单位砂金细边；HUD最大664×112、中上位置，动作36号最低30，进度独立一行、阶段仅1/3，普通入场长文不扩大任务条，必要教学保留。新增BeachMissionGuidance只读ObjectiveHelp，暂停页显示实际动作/完成方法及原始guidanceSource，保留首领特殊机制；任务为空时清标题/徽章兜底。价格、任务权威和存档不变。

50项任务说明、3052项四画幅HUD/暂停/中途状态/机制/兜底、2703项商店检查通过，两战斗场景0丢脚本/0破损引用；Unity0错误、2条既有CS0414。全程Edit Mode，无真人新手/真机理解度验证。24张截图、网络依据、UIAudit与边界见Docs/Testing/ObjectiveGuidance-20261027/及Docs/Design/ObjectiveGuidance-20261027.md。本轮新改动未再次提交推送。

## 2026-10-27 战斗任务条、哑光商店与平面装备图标

按用户截图反馈调整顶部任务信息、海岸商店及装备图标。BeachHUDLayout使用左上哑光任务条，阶段/动作/进度分层，指导与章节记忆共享附加行；有目标指针时移除重复方向，无指针清敌时仍保留最近敌人方位。商店复用原购买逻辑，改为暖纸/海军蓝/海绿平面货架，使用现有Noto Sans SC，保留六把武器模型图。新增BeachCoastalKit的16格图集与九宫格底图，矢量源在Docs/Art/CoastalKit-20261027，无生成插画/新依赖。两战斗场景自动配置纯显示CanvasGroup，大厅绑定新图集。

2703项商店与1528项HUD EditMode检查通过，四画幅、75阶段初始文案、实际商品选择/金币支付/海晶取消/返回、目标指针避让及尾敌方向已查；两战斗场景0丢失脚本/0破损引用。Unity编译0错误、2条既有CS0414；未PlayMode、打包或真机。20张截图及UIAudit记录见Docs/Testing/CoastalUI-20261027/。保留原有mikeIdle.png修改，预览生成的动态字体缓存未纳入变更。

## 2026-10-26 Editor深入清理：最终33份

用户反馈第一轮偏保守后，继续删除62份历史生成器/专项验收/预览及模板Readme编辑器，提取BeachEditorAssets和BeachValidationUI两个小型共用辅助类。累计删除88份旧Editor脚本及meta，新增2份，119→33，净减少约3.4万行C#。保留6份构建/维护工具、2份SDK回调、22份核心验证及1份存档隔离辅助；打包不再依赖旧Hub/Kingdom生成器。Docs中实际路径/夹具调用已迁移，包括Figma档案验证。

Unity编译通过；344项清理检查、209跳跃、324射击朝向、308 Figma、34构筑、15弹道、81存档及27 Hitscan检查通过，202份受保护文件和场景状态不变。Economy旧断言补上现有铁卫赠专武位后通过；保留的IslandGameplayValidation旧夹具仍在三战术角色断言失败，未修改运行时或移除断言，不能声称22份验证全绿。未PlayMode/重打包/提交。最终清单与限制见Docs/AI/EditorToolsDeepCleanup-20261026.md及Docs/Testing/EditorCleanupDeep-20261026/，以下第一轮记录为历史。

## 2026-10-26 清理冗余Editor工具

按用户要求评估Assets下119份Editor C#，删除26份无保留源码调用/序列化引用的历史安装器、重复验证别名及本机Python诊断，连同meta删除8687行；现剩93份，其中90份自有工具。保留APK/AAB打包、广告SDK平台后处理、构建路径依赖、角色/动画工具、字体修复、布局/广告诊断窗口、静态批处理及62份回归验证。未执行旧安装器，未修改场景/Prefab/运行时脚本或Packages。

Unity实际重编译通过，实时Console 0错误/0警告；327项清理检查、34项构筑逻辑、15项物理弹道检查通过，257份受保护文件SHA256与打开场景状态不变。未PlayMode或重打包，不代表所有旧验证都通过。逐项原因与完整清单见Docs/AI/EditorToolsCleanup-20261026.md及Docs/Testing/EditorCleanup-20261026/。历史文档中的已删除入口需要从1bda6ed2恢复才能重跑。

## 2026-10-26 角色档案改为严格依据 Figma 实现

用户否定首版近似效果，明确要求按已确认Figma原稿一比一复刻。当前BeachCharacterProfileUI依据Assets/Resources/BeachDossier/layout.json的两套实际测量数据布局，使用Noto Sans SC 400/700、Nunito 800、原稿SVG图标/水纹和同一张Mona立绘；纯色纸底、圆角/描边/阴影均替代旧纸张贴图。旧BeachRound与原模型Mona图片不再是此档案的视觉基准；其他8角色仍用无枪原模型立绘。角色数据和返回操作保持真实交互，触控扩大区域与旋转/安全区偏移时的阴影跟随已保留。

308项编辑模式检查通过、0失败，包含56项真实元素坐标核对与九角色/四画幅交互；两套同尺寸并排截图和逐像素误差见Docs/Testing/FigmaProfile-20261026/。Unity实际编译0错误/2既有警告，未PlayMode/构建/真机。Mona原图GUID不变，Font/Sprite在专用Resources文件夹自动加载，无需手动Inspector配置。

## 2026-10-26 暖纸角色档案与无枪自然立绘

按用户确认的 Figma 暖纸方案重排 BeachCharacterProfileUI：立绘、姓名/定位、技能效果与消耗/冷却、冲刺、故事和底部建议分区；新增轻量 BeachDossierDecoration，面板宽版上限1540×820。原序列化引用、BeachRound字体和Open/Close保留。9张Assets/UI/Beach/Portraits/*Idle.png使用原模型副本、无武器Idle01重新拍摄，GUID不变；大厅与收藏自动复用，大厅独立武器图保留。未用AI姿态图作正式素材，未改Scene/Prefab/战斗动画。

Unity实际编译0错误/2警告；四画幅、九角色的1260项档案检查与10项大厅收藏检查通过，另有九角色透明取景/手部姿态/GUID检查。独立源码审查无确认的重要运行时问题。未PlayMode/APK/真机；主场景保持clean。证据Docs/Testing/CharacterProfile-20261026/README.md。

## 2026-10-25 收藏操作、大堂配装与开发日志标记

用户保留卡片，要求档案按钮移至中下位置、返回大厅醒目，大厅显示所有所选武器，并授权提交/推送及打标记。档案现位于卡片下方左侧，选用/解锁在右侧，返回保持右上并改金色。大厅铭牌显示角色、当前枪名和对应武器图，复用商店六张图片，铁卫原生专武按 ForCharacter 选择显示；缺图清掉旧图并保留名称。无新模型、场景/Prefab、经济或战斗变动。

692项新专项与7739项现有UI回归通过；四画幅/六武器/真实按钮/缺图/商店回大厅/存档一致已测，独立审查无待修复重要问题。未本轮APK/真机。证据 Docs/Testing/LobbyLoadout-20261025/；开发日志说明 Docs/Devlog/2026-10-25-start.md；约定 annotated tag devlog-start-2026-10-25 指向本次最终提交并推送 cleanup-branch。

## 2026-10-25 商店、收藏、章节与特效表现

用户授权自主完成并测试。现有 uGUI 商店重排为海军蓝页头、暖纸货架与海绿详情；收藏放大立绘并分开名称/状态/能力，档案修复旧装饰重叠；章节新增五幕进度、清晰编号与准确页码。预警保留实际完整范围和稳定线宽，首领/炮击增加受限轨迹，电弧分层，冰霜合并晶簇并柔化地面，护盾透明网格；技能全材质淡出且保留旋转倾角。12 份运行时脚本/Shader 修改，无场景或Prefab更改，23 份伤害/经济/存档/关卡权威源码未改。

7739 项真实 UI/触控/字形/交易与四画幅检查、145 档案检查/252 标签、28 特效专项、27射线/15弹道/24池化与Shader检查通过；17张特效图及Play Mode隔离烟测25轮触发、帧数推进、无报错、真实存档一致。旧Shop/Economy迁移断言仍失败，明确记录。编译0错误、2既有CS0414；未APK/真机/全战役实玩。主场景恢复clean、Play关闭。证据 Docs/Testing/Presentation-20261025/README.md，设计 Docs/Design/Presentation-20261025.md。

## 2026-10-23 左右横屏与手机系统旋转锁

之前AutoRotation及Landscape Left/Right开关已正确，但Android autoRotationBehavior仍为User，生成包使用userLandscape，可能受手机旋转锁影响。现通过Editor API改为Sensor，并在BeachAndroidBuild.ConfigureAPK固定此策略；两个Portrait继续关闭。既有横屏验证新增Sensor断言；专项设置检查由5/6变6/6，编译完成、实时Console无错误/警告。未PlayMode/重打包/真机，ADB无设备；新设置需新包安装后生效。位置Player→Android→Resolution and Presentation→Orientation，先选Auto Rotation才显示Auto Rotation Behavior。证据Docs/Testing/LandscapeRotation-20261023/。

## 2026-10-23 第四章常驻护卫、第八章断援与金币涨价

第四章全章普通配方去盾，Boss 第三阶段额外射手+冲锋兵各一名，死亡后经原入口预警补员，禁用该战通用目标压力队列以免叠加。额外治疗兵22秒后首次排队，最短28秒间隔、最多一名，优先治疗受伤Boss；只为该战豁免治疗兵第6章解锁规则，威胁预算11。第八章第一阶段接收器射毁后真正 StopMissionReinforcements，清预告与待刷队列；炮塔原取消预警/停陷阱逻辑保留，动态提示按实际停止状态显示。原一次充能主网选择和后两段规则保留。

所有现行金币价格×1.5向上取整，覆盖武器/装备/熟练度/局内构筑/补给/修船，补弹150、急救24、海水54、修船45；海晶、免费、收益与旧退款不变。四份旧验证中的直接价格断言同步更新。Android增加stateNotNeeded=true、alwaysRetainTaskState=false；当前源码本来不保存章节现场，此配置仅补充Activity无旧状态重建策略，未确认手机症状根因，不代表真机清后台重开已验证。

142项专项EditMode检查通过（80价格与扣款、37队列/治疗/设施拆除、25存档/冷启动请求/场景引用），独立源码审查未发现生产代码高/中风险缺陷；未PlayMode/构建/真机，未改Scene/Prefab或真实存档。详见Docs/Testing/CampaignRevision-20261023/README.md及实际输出。

## 2026-10-22 提示区自动收起与选定主界面背景

HUD从固定190改为按可见行布局：常态92，指导+34，阶段记忆+26；普通说明6秒后收起，同文案不反复重置，新机制或新阶段重开，教学提示保留至完成。收起使用unscaledDeltaTime缓出，展开立即留空间；首领/护送信息随下缘移动。StartRun显式ResetStageGuidance，修复同阶段重开时过期说明不再显示；Resume不重置。大厅CampaignGoal改为蓝绿TealButton、OceanFrame待完成徽记与浅色文字，进行中保留金色。无新增Editor脚本。

已查看SampleScene、KingdomBattle并用内置图片工具生成五张背景。用户确认1“青瓦海岸·晨光出发”；正式Sprite Assets/UI/Beach/BeachLobbyCoastalTown.png已绑定BeachMainMenu/BeachBackground，原背景保留。五张原图、提示词和菜单预览在Docs/Art/BackgroundCandidates-20261022/。59项时序/动画/配色、1501项战役专项、15101组件/30644引用与75阶段基线通过。未PlayMode/构建/真机，动画只做数值步进与静态Canvas检查。说明Docs/Design/CompactHUDAndBackground-20261022.md，证据Docs/Testing/CompactHUD-20261022/。

## 2026-10-22 玩家截图反馈：立体方牌、暂停页与HUD修整

战役进度胶囊过扁，九宫格边框占满内部，现改为有内边距和阴影的双行方牌，复用PaperFrame/GoldButton/TealButton，三种状态按sprite呈现。大厅和暂停页使用沙色纸框；暂停960×640，Breeze运行时换肤保留Gold/Teal按钮。HUD阶段标题、当前目标、指导、短时记忆独立分行，保留充能/本区设施区别，指导不再拼进标题；任务指引标记避开顶部任务板与展开的首领/护送信息。通过MCP更新三场景，无新增Editor脚本或图片。

用户明确要求7/3保护时间+5s、中继耐久-50：最终38秒/300HP，覆盖前文33秒/350HP。1501项专项、90真实防守任务、75阶段差异和15101组件/30644引用通过；未PlayMode/构建。证据Docs/Testing/CampaignUIPolish-20261022/，说明Docs/Design/CampaignUIPolish-20261022.md。字体按本轮开始备份保留用户原始修改；旧回归失败仍记录于上一轮文档。

## 2026-10-22 战役目标、五幕进度和章节记忆UI

新增BeachCampaignCatalog/BeachCampaignPresentation，复用现有纸框、海蓝/金色按钮和字体，在大厅、章节卡、出击简报、HUD、暂停、强化及结算表达25章战役目标。五幕按1–5/6–12/13–18/19–22/23–25；徽记从已有解锁、ChapterMask和终章里程碑推导，不把开发者开放当通关。Profile v6只追加campaignIntroSeen；正常出击需一次可返回简报。75阶段非标题字段完全一致，文案按实际机制收实，未补造原建议中的开关、可携诱饵、炸药暂放等动作。

1328项专项、75阶段配置、15071组件/30575引用通过；标题33、构筑34、低血113、帧率411项通过。旧Hub/金币/PhoneUI/Operations/MissionFlow/Retry验证仍有陈旧断言或布局失败，不能声称全绿。编译无错误，两条原有CS0414；未PlayMode/构建/真机。没有新增Assets下Editor脚本，三场景通过MCP绑定。原有BeachSans脏改动按本轮起点快照完整保留。实施差异与清单见Docs/Design/CampaignGoalAndUI-20261021.md，证据Docs/Testing/CampaignGoal-20261022/。

## 2026-10-21 按新版 AGENTS 统一自有代码格式

用户明确要求全量规范格式。处理 Assets/Scripts 264份、Assets/Editor 1份、Docs 28份 C#，及 Assets/Shaders 6份 Shader；第三方、生成文件、场景/Prefab/meta和Packages未改。统一Allman、独立声明/语句单行、空格/缩进/前导零和合理长行，加入根目录.editorconfig。保留本轮前关卡与商店改动，没有业务重构或下载依赖；关卡变更与格式整理分开提交。

原始备份在.utmp/source-format-before；四组符号1172次规范化语法等价检查通过，最终格式预览0变化；6Shader共2681规范化Token一致且Unity0编译消息。688项EditMode武器/技能/存档/Baka/关卡回归通过，Unity编译0错误、原有2条CS0414；独立源码复查无剩余发现。未PlayMode/构建/真机/Profiler。证据Docs/Testing/CodeStyle-20261021/README.md。

格式化开始前尚未交付的难度变更仍在：7/3为33秒350耐久、9/3为45秒375、17/2为55秒450；Defend计时与HUD区域统一以实际中继位置为中心，修复17/2站在中继旁不计时。对应90项防守、150项75阶段配置对比、106项后续路径/计时检查通过；这不代表真机通关率。原始探针在Docs/Testing/CampaignBalance-20261021，最终回归输出也保存在上述CodeStyle验证记录。

## 2026-10-21 第七关防守容错与75阶段配置检查

用户确认7/3从55秒、275中继耐久改为40秒、350；其他阶段先评估。StageDefinition增加可选DefenseHealth（0沿用240+chapter*5），Guard配置并在补全Region的定义复制中保留，SpawnDefense读取；只改StageCatalog/ChapterMission两份业务脚本。未改AI、敌人、增援、地面预警、场景或Prefab；压力分段仍按完成比例缩放，因此切换时刻变为16/30秒。

75阶段修改前150项静态规则通过，修改后150项逐字段对比通过。真实中继EditMode检查30通过、1既有失败：17/2的中继在计时区域外，站在中继旁计时不动（目标28,12.75,-50；中心-4,12.55,-35，水平半径18）。第七关40秒/350HP、30与60步长边界、承伤、失败/完成、重开、状态文字均通过。30组射手持续暴露包络只作调参比较，非通关率；9/3与17/2承伤压力高，15/1双危险与16/3、21/3限时路径待复查。编译0错误、2条既有CS0414，独立源码审查无发现。未PlayMode/真机/构建/Profiler，未新增Assets下Editor脚本，尚未提交本次改动。详细证据`Docs/Testing/CampaignDifficulty-20261021/README.md`，字体原有脏改动保留。

## 2026-10-21 架构审查与 Baka 免耗弹超载

用户要求只读检查维护性、不全面重构，并确认 Baka 售价最终设为5海晶。实际稳定库存槽位为6，原价3；其他角色价格不变。Baka 的8秒超载由 CharacterAbilities.Definition 的 UnlimitedAmmo 能力配置，经 SkillRuntime 传给 Combat；空弹可射、开技能取消换弹、期间不扣弹/不换弹，到期使用真实库存，不补弹。原+35%射速/-40%后坐力/20能量/12秒冷却保留，其他泛用超载仍有限弹药。HUD显示“不耗弹”，期间抑制缺弹邀请；自动射击保证每次循环让出一帧。只更新Baka目录说明，未改Prefab/场景、未新建Assets下Editor脚本。

152项专项加190项现有回归通过，编译无错误、两条既有CS0414；旧Economy回归的库存掩码断言失败（期望15，现行铁卫赠专武为47），明确记录而未掩盖为全套通过。真实存档快照未变。未PlayMode/构建/真机/Profiler。独立变更审查无待修复发现。证据 `Docs/Testing/BakaOverclock-20261021/`，备份 `.utmp/baka-overclock-before/`。

架构已有状态模型、仓储/存储接口、输入路由、组件组合和受限特效池；不需要另装大型框架。维护问题及陈旧验证、冗余代码候选见 `Docs/AI/CodeArchitectureAudit-20261021.md`。ObjectPoolManager仍用于敌人生成，不能误删；Bullet/ApplyWeaponBuff仅列清理候选。Microsoft.Unity.Analyzers已在本机IDE工程配置中，未下载分析器。此前触控第一阶段仅完成检查和计划，尚未实施。

## 2026-10-20 无枪主界面、缺弹广告、玩家 Animator 参数连线

九个可玩角色主界面改用自身 Idle 渲染的无枪 PNG，`Assets/UI/Beach/Portraits/`，目录和场景引用已绑定，战斗枪械不变。两个战斗场景缺弹弹窗并排 100 金币与看广告，均补原有120备弹；零金币仍可看广告。复用现有SDK和RewardService，AmmoRefill枚举追加，完整核验回调才发，取消/重复/旧令牌/旧章节/死亡不发，不扣钱包或其他广告额度。

现有 PlayerGameplay / IronGuard 控制器迁为参数+连线，分别16/17参数、13/7条Base与19/14条Upper连线，保留原clip/avatar/mask/Override；铁卫有原生四向行走BlendTree，静止上半身朝向补偿保留。PlayerAnimation不再调用Animator.Play/CrossFade，只发布Movement/Firing/FireMode/Reloading等意图和触发器，连线决定实际状态及过渡时长。物理、弹药、受击计时、IK、层权重、铁卫骨骼补偿仍由组件管理。GraphEnabled资产默认false用于Editor单片段采样，Awake/Reset自动true；单片段验证需显式false，图验证必须true。旧currentAnimations缓存已移除，跳跃验证改查实际状态。

377图流转、44主界面/弹窗/实际奖励回调、209输入跳跃、590铁卫上半身、3993普通角色握持及26实际场景初始化检查通过；16248组件/30728引用无缺失脚本/破损引用。图驱动的实际射击和UI预览已查看。编译无错误，2条既有CS0414；未PlayMode/构建/提交，真实广告SDK手机播放未测。未新增Assets下Editor脚本。证据 `Docs/Testing/MenuAmmoGraph-20261020/README.md`，备份 `.utmp/menu-ammo-graph-before/`，配置 `.utmp/menu-ammo-setup.cs` / `.utmp/player-graph-setup.cs`。

## 2026-10-20 修复铁卫静止开火整体向左偏转

用户实玩截图指出静止开火仍向左、走路开火正确。此前仅替换上层 WalkFront_Shoot_AR 漏掉了根参考系：原静止/走路 RootQ 约差48°，UpperBody mask Root=false，实际上半身继承了静止髋部朝向。现在按铁卫实际 Avatar 采样走路髋旋转为121相位四曲线，绑定 Polyart_Player 和两个战斗场景；PlayerCombat 原生 LateUpdate 俯仰前调用 PlayerAnimation.AlignNativeIdleUpperBody，仅补偿 Spine 和原装枪辅助骨骼，髋和双腿不动，并按射击层/退出过渡权重淡出。不是转角色根节点或修改弹道，其他原生动作和普通角色不应用。

新增590项最终姿势与正确走路对照（原约48°差降至0.15°阈值内），含三种角色朝向、非采样相位、实际抬枪、240连续帧无漂移和下半身保护；3646原生/专武、370状态切换再次通过，实际场景检查26项含曲线绑定。相同背面相机 Before/After/WalkingReference 预览已查看，旧 Idle-Walking-Upper 预览已更新。编译无错误，未PlayMode或实玩；无新增Assets下Editor脚本/控制器/动画。证据 `Docs/Testing/IronNative-20261020/README.md`，备份 `.utmp/iron-heading-before/`，配置 `.utmp/iron-heading-setup.cs`。旧370项只证明状态及遮罩，不能单独作为最终朝向正确的证据。

## 2026-10-20 铁卫独立原生动画、解锁送专武、静止射击上半身

覆盖下方“铁卫原装步枪、双手持枪与六枪商店”的通用 IK / 共用武器方案。铁卫恢复原装 AssaultRifle 蒙皮和辅助骨骼，移除 PlayerWeaponPose、BeachWeaponVisuals 与静态换枪挂点；使用独立 IronGuard.controller / IronGuardUpperBody.mask，保留 SciFiWarrior 自身移动、射击、跳跃、换弹和死亡。枪口绑定 ArmPosition_Right，胸部与辅助骨骼同步俯仰。最后按用户指定新增 IdleFire_WalkUpper_AR，上层引用原 WalkFront_Shoot_AR，仅铁卫静止开火使用，底层待机和双腿不变；开火走停自动切换，普通角色动画不变。

专武索引5只供 polyart 使用，其他角色保持前五枪，铁卫自动装备；购买/装备/试用/开发测试/战斗配置均限制。解锁铁卫赠送，已有所有权旧存档自动补送；钱包v10保留货币、原选择与熟练度。基础16伤害、60发、45米、0.1s；震荡压制每3命中追加100%并打断普通敌人0.6s，首领免控；满熟练度72发、换弹-15%、每2命中触发。

370静止射击、3646原生动画/专武/赠送/商店、3993普通角色持枪及24实际场景初始化检查通过；16218组件/30662引用无缺失脚本或破损引用。编译无错误，两条既有CS0414。全程Edit Mode，真实存档未改；未构建/提交/推送，实玩手感未测。预览已查看，证据 `Docs/Testing/IronNative-20261020/README.md`。未新增Assets下Editor脚本；之前IronWeapon文档为历史记录，不要用其六枪共享/铁卫通用IK验证覆盖当前方案。

## 2026-10-20 铁卫原装步枪、双手持枪与六枪商店

铁卫之前没有 PlayerWeaponPose，通用换枪隐藏了原装枪，旧挂点缺少约 14cm 握点补偿，旧验证循环也漏了铁卫。现接入公共双手 IK 并校准，保留原铁卫动画；原装 AssaultRifle 按蒙皮权重派生成 IronGuard.prefab/mesh，第六武器稳定索引 5，700 金币或 4 海晶。专属“震荡压制”连续命中4发额外75%伤害并打断普通敌人0.6秒，首领免控；熟练度 +12 弹匣、换弹 -15%、3发触发。铁卫原有电磁护盾保留，目录说明同步90吸收/8秒/25能量/16秒冷却。

冲锋/霰弹/精确枪恢复现有 Styloo 对应模型，六枪图与实装一致；12个玩家预制体接六枪，两个实际战斗场景默认铁卫显示原装枪，局内仍按商店装备。清理被替换隐藏的旧枪渲染器/LOD引用；场景只剩玩家手上一把可见枪，没有额外游离武器。商店十项改四行，四尺寸无重叠/裁字。钱包v9兼容旧v8五槽，原货币/所有权/选择/熟练度保留。

5220项含铁卫左右手六枪姿势、130项技能/伤害/存档/商店、14867组件/29997引用检查通过，准星600+原Hitscan27及场景启动40回归通过；编译无错，两条既有CS0414。未PlayMode/构建/提交，未新增Editor脚本。持枪及商店图已查看，实玩/真机未验收。证据 `Docs/Testing/IronWeapon-20261020/README.md`，备份 `.utmp/iron-weapon-before-20261020/`。

## 2026-10-20 准星近景视差与当前场景启动

PlayerCombat 相机中心目标查询先投影到枪口深度，再按至少 1m/实际横向视差前移，避免相机前景及略在枪口前的侧面碰撞体把武器拉向后方或横向；原枪口弹道和防穿墙检查保留。BeachEditorStartup 清空 PlayMode 启动覆盖，BeachRunController 在 UNITY_EDITOR 无菜单请求时直接开始当前地图首章（SampleScene=1、KingdomBattle=13），明确章节请求仍优先，发布版菜单流程不改。

555 项准星/五枪伤害/遮挡、27 项原 Hitscan、40 项实际场景初始化、3993 项原持枪瞄准检查通过；编译无错误、两条既有 CS0414。旧 CLI 的持枪检查回执曾 5s 超时，Editor 已完成并写出完整成功报告，Console 留有工具超时日志。全程 Edit Mode，未 PlayMode/构建/提交，未新增 Editor 脚本，未保存场景或修改真实存档。证据和复核步骤：`Docs/Testing/AimStartup-20261020/README.md`。

## 2026-10-20 再次移除 Character0/1/2，指定 Rifle 跳跃

用户最新要求移除前三角色并改用 Rifle_01_v25 的跳跃，覆盖下节“保留当时跳跃”的要求。Arisa/default、Souta/summer、Yong/tide 恢复 Retired，目录 prefab/portrait 清空，菜单卡隐藏禁用；双版本禁选，槽位/库存位保留，旧选择经原入口逻辑回退 Futaba。九个可玩角色的 Jump/Fall 改为 Stand_Aim_Jump 源 0.70～0.96s 的起跳收腿与 0.96s 腾空保持派生片段 PlayerRifleJump/PlayerRifleFall；起跳 .3464102s，不循环，物理根不随动画移动。共享控制器仅两条 Motion 引用变动，PlayerController 源码哈希一致，站立完整射击和持枪方案保留。396 跳跃采样、114 规则、48 实际章节回退、13256 状态、2967 IK、3993 五枪、12576 引用检查通过；Console 无错误/警告。未新增 Editor 脚本，未 PlayMode/构建/提交推送。备份 `.utmp/roster-rifle-jump-20261020-104348/`；证据 `Docs/Testing/RosterRifleJump-20261020/README.md`。

## 2026-10-20 恢复本聊天 10 月 10 日最终动画（覆盖下方 Rifle/双臂方案）

用户要求全部现有角色（含新恢复的 Arisa/Souta/Yong）回到本聊天最后确认的动画，仅保留当前跳跃。已将十一名人类实际 prefab 重新绑定原 UserCharacters/AnimationProfiles 和原 PlayerGameplay/各自 overrideController，校准原持枪 IK 与现有五枪接触；铁卫本已使用原方案未改。站立完整 Shoot_Autoshot_AR、原待机/移动持枪、左右行走/奔跑、蹲下、下落、换弹与移动射击均恢复。十二个角色当前跳跃 GUID/local ID、依赖哈希、速度、循环偏移与参数完全一致；运行时动画、移动物理源码及跳跃资源未改。仅调整验证脚本中 arms-only 测试的适用 profile，完整射击验证覆盖十二角色。17,684 动画状态、2,967 IK、366 发弹、3,993 五枪及 14,934 引用检查通过，Console 无错误/警告。备份 `.utmp/animation-restore-20261020-102841/`；证据 `Docs/Testing/AnimationRestore-20261020/README.md`。未 PlayMode、构建、提交或推送。下方后来 Rifle/双臂资源与手动工具保留，当前角色已不引用；角色、关卡、地图、经济等其他现有修改保留。

## 2026-10-20 双臂射击，恢复独立身体动画（覆盖下节全身 Rifle 配置）

用户反馈歪头/前倾，要求仅用射击手部，身体用角色自身或其他合适动作。11 个人类的 Rifle profile 新增 armsOnlyFire=true，静止射击不再切换 Base StandingFire；专用 RifleArmsOnly.mask 仅含双臂/手指/手 IK。每人独立 overrideController 使用自己的身体 Idle/走跑/跳跃等；无原生走跑的角色复用已有较直立的 NewWalk/NewRun，侧向步伐保留。铁卫、原 PlayerGameplay 和原共享 mask 不改。

BeachArmOnlyAnimationSetup.Apply 已绑定实际预制体并重新校准握枪；Rifle 原生成入口也接此配置以免重建回退。52,715 身体/头/髋骨保护、1,448 铁卫原行为、366 发弹、2,967 IK、3,993 五枪检查通过；16,899 组件引用检查通过。编译成功，Console 检查时 0 errors/0 warnings。全程 Edit Mode，未构建、提交或推送；真机手感未测。证据与预览：`Docs/Testing/ArmsOnly-20261020/README.md`。

## 2026-10-20 恢复三角色、明显射击与小镇疏减

CLI 已连通，当前本机实际安装 `C:/Users/Test/AppData/Local/Unity/bin/unity.exe` 1.0.0-beta.6。显式工程定位使用 Windows 反斜杠，正斜杠会令旧版 status 错判无实例。全程 Edit Mode，未构建、提交或推送。

Character0/1/2 恢复 Arisa/Souta/Yong（稳定 ID default/summer/tide，原槽位 0/1/2），作为现有零价格基础角色直接可选；钱包和库存位不改写，Futaba 仍为默认。分别使用救护/脉冲/超载。11 个人类全部接入 Rifle 控制器和 profile、据枪慢跑及新版持枪待机，站立/移动射击换为更明显的 Rifle 派生后坐片段。铁卫和原 PlayerGameplay 未改。

KingdomBattle 删除 141 个重复小装饰，1975→1834 实例，保留实例数据逐一比较变化为 0；导航重新烘焙。备份 `.utmp/town-before-thinning-20261020.unity`。动画/握枪/即时发弹/五枪/经济/技能/收藏/实际角色章节入口/35 导航点/39 阶段配置检查通过；16899 组件未发现丢失或跨场景引用。Console 当前 0 errors / 3 warnings（25章三个阶段护甲供能物件四周通行空间需设备复核），未实玩或测真机手感。详见 `Docs/Testing/CharacterTown-20261020/README.md`。

## 2026-10-19 护送岸边查询热点与失效敌人引用

用户本轮任务顺序为2卡顿/内存→1清理→3恢复Character0/1/2，明确只做Edit Mode。已将 EnemyHabitat.TryProject 回退循环的距离筛选前置：实际护送坐标投影约77ms→0.24ms，完整寻路158ms→4.4ms，保持合法落点一致、热查询零分配。护送扫描移除死亡/禁用/已销毁攻击者引用，EnemyDirector Tick 剔除已销毁 ownedEnemies。262项落点/完整护送/反复创建销毁/引用清理检查通过，覆盖9/13/16/24章，预热后对象、材质、网格数量稳定。未做PlayMode帧率或运行堆采样，不能宣称实战问题已全部排除。详情 [EscortStall-20261019.md](EscortStall-20261019.md)，证据 `Docs/Testing/EscortStall-20261019/`。

## 2026-10-19 按 Demo 原布局与灯光修正 KingdomBattle

此节覆盖下方初版地图布局。用户不接受重拼版本，要求直接对齐 `Demo Stylized Medieval`，尽量少改。现已以源 Demo 为底本保存 KingdomBattle，所有原环境层级、坐标、比例、网格、材质、TerrainData、水面、城墙、护城河和植被保留，仅替换相机并迁入游戏组件。原示例两处 Volume（全局及相机）均保留/复制；主光方向、颜色、0.5 强度、温度、阴影、Flat 环境光 1.27、天空盒与后处理匹配。新场景 `BeachChapterMission.preserveSceneLighting=true`，防止开局天气覆盖；海岸默认 false。

可玩边界约178×174米，围墙主体约122×113米，外围原环境保留背景。35 个任务点/陆地出生口可达；三条护送航线移至原护城河东侧、玩家走外岸。22章过桥点和24章保护船从 BeachTownLayout 可选场景配置读取，海岸保持原默认坐标。两座吊桥只补不可见碰撞坡面接缝，并用玩家实际 CharacterController 配置验证通行，未动模型。独立 KingdomNavMesh、KingdomEscortRoutes 和 KingdomGateSeams 位于 Gameplay/KingdomTown。

39阶段103项任务检查、35导航点和39901项Demo一致性/引用检查通过，10115组件无丢失或跨场景引用。对照图 Kingdom-*.png 与 Demo-reference-*.png、DemoAlignment.txt 和 BridgeCollision.txt 位于 `Docs/Testing/RifleKingdom-20261019/`。CLI 操作、未PlayMode/构建/提交/推送；实际整章通关与真机性能未测。修改前地图/导航备份在 `.utmp/kingdom-before-demo-20261019-*`。用户其他未提交改动（包括本轮并行出现的 BeachPerformance.cs）保留，未替用户修其格式。详情见 [RifleKingdom-20261019.md](../Design/RifleKingdom-20261019.md)。

## 2026-10-19 新导入 Rifle 动画与旧王国小镇（初版，地图由上节替换）

用户确认 1–12 章现有海岸、13–25 章同岛旧王国围墙小镇，沿补给线登陆并救援居民。已通过 CLI 创建并绑定 `Assets/Scenes/KingdomBattle.unity`，加入 Build Settings，章节入口及跨 12→13 继续按章节选择地图；原 SampleScene、BeachMainMenu 文件未改。小镇约 98×140 米，取材新 Medieval 示例的完整建筑组合，保留港岸、桥、水路及原任务地形高差，使用独立地形/材质层/NavMesh，三地区分别为旧港、市集救护街、内城遗迹广场。

除铁卫外八角色已接入 `Assets/Gameplay/RifleAnimations/RifleGameplay.controller` 与各自配置。来源原先 Generic，选中 18 段已通过 ModelImporter 转为 Humanoid。跳跃截取为 0.65 秒，空中使用腾空保持姿势；五枪、八角色按护木与掌指位置重新校准。铁卫保留自己的动画，原用户 PlayerGameplay 控制器不覆盖。18/20 章的实际巨龙 Boss 长约 8 米，有生命/AI/攻击/任务结算；19/21/22 无 Boss。新地图为大型敌人保留广场，没有删除真正 Boss。

35 导航、103 后半段阶段配置、3993 瞄准握持、2967 动画控制权、366 即时发弹、13256 站立开火及 1919 V2 任务证据通过；八角色新绑定和场景配置核对通过，当前编译完成、Console 0 errors/0 warnings。全程 Edit Mode，未 PlayMode、打包、提交或推送；实际通关、动态避障、异步切换及真机手感未验证。保留 Arisa 层级、Owerview、URP、材质与字体等原用户修改。详情见 [RifleKingdom-20261019.md](../Design/RifleKingdom-20261019.md)，证据在 `Docs/Testing/RifleKingdom-20261019/`。历史预览脚本当前不在文件基线中，不沿用旧预览结论。

## 2026-10-17 螃蟹加载帧动画

用户认可螃蟹搬补给概念图，选择简单帧动画，已通过内置图片生成工具生成透明分件，再在 Unity Edit Mode 烘焙出同一角色的 24 帧。`Assets/UI/Beach/Loading/CrabCrewLoop.anim` + `CrabCrew.controller` 原生 Image Sprite 动画，12 fps / 2 秒循环、Animator UnscaledTime；两侧蹬腿推拉、箱顶挥钳、箱子轻摆和尘土/汗滴都有动作。两个场景加载 UI 已替换旧进度条，原场景激活和声音流程保留。58 帧检查、70 场景 UI、64 文案检查与原生 AnimatorControllerPlayable 循环采样通过，编译成功、当前 Console 0 errors、Edit Mode stopped。GIF 在 `Docs/Design/CrabLoading-20261017/CrabCrewPreview.gif`；来源、再生成、图集模式和验证限制见 [CrabLoading-20261017.md](CrabLoading-20261017.md)。继续官方 CLI、直接改源码、禁止 Play Mode；未做实际异步跳转或真机/打包验证。

## 2026-10-17 电击、设置层级与分散

电击枪命中时传导至目标周围 6 米内的水陆敌人，二次伤害 45%，墙体阻挡，按敌人去重且每发最多叠电一次；Boss 保留护甲与免控。电流使用青白闪动折线，64 条电弧上限。玩家弹道槽普通按需 6 个、霰弹 16 个，敌人原有 3 个不变。设置在激活后独占上层 Canvas，隐藏/禁用下层 UI，关闭恢复；局内与试用共用 Esc 返回优先级。敌人导航入口增加落点预订、分散和待机让位，保留冲撞/技能锁定。详见 [ElectricModalCrowd-20261017.md](ElectricModalCrowd-20261017.md)，证据在 `Docs/Testing/ElectricModalCrowd-20261017/`。继续 CLI、直接改源码、禁止 Play Mode；实际群体走位与真机手感未做运行验证。

## 2026-10-17 Boss 反馈与海岸商店

当前用户要求：使用官方 Unity CLI 控制 Editor，C# 直接改源码，禁止进入 Play Mode。此机 CLI 已安装为 `C:/Users/himawari/AppData/Local/Unity/bin/unity.exe`（1.0.0-beta.13），项目仍为 Unity 2022.3.62f3c1。

第四章第三阶段仅在 Boss 半血时补给一次，取消入场箱；四龙按本地移动方向选择倒退动画。所有龙型技能及旧版 Boss 技能接入八种专用 VFX、火球外观和七种音效；使用新下载的 Kenney CC0 预设/音效与现有外部网格资源，特效池硬上限 73。商店保留原海岸美术，横向分类、三列商品、分离图片/文字/购买操作；修正工具包与浮灯的图集切片。详情、素材来源、验证边界见 [BossShop-20261017.md](BossShop-20261017.md)，证据在 `Docs/Testing/BossShop-20261017/` 与 `Docs/Testing/BossAmmo-20261017/`。禁止用这些 Edit Mode 结果宣称已经进行实战或真机验收。

## 2026-10-14 海晶消费、整章结算与四龙 BOSS

最新规则覆盖下方历史续章/技能广告记录：章节内不存档，退出重新从第一阶段开始；击杀/阶段金币整章成功才入账，失败或未完成退出不发币。护航维修 30 金币/60 船体生命；弹药与医疗箱每阶段各最多 1 个、候选概率 35%/25%。技能消耗 1 海晶恢复 50 能量和 50% 次数向上取整（Dash 3、专属 2）；弹药 1 海晶/60 备用，关闭空弹提示后左下角可重开；所有海晶入口确认，支持作者每日 5 次。精确枪单发、霰弹三连发、其余自动；用户确认 Styloo 三枪已海岸配色接入，原海风枪保留。

FourEvilDragonsHP 四种实际 Generic rig/动画已接入派生 BOSS Prefab，4～6 种贴合龙型的预警技能；9 个 BOSS 章节为 4/10/12/15/18/20/23/24/25，新增 12/18/23，生命 1290～4800。CLI ready，全程 Edit Mode，编译成功/当前错误 0、两个既有 CS0414；四龙 123、章节及维修 55、经济 81、资源 111、商店确认 35、武器物理 15、四枪握点瞄准 3201 检查通过，18 Prefab/2013 组件无丢失脚本或失效引用。未测 PlayMode 实战导航、真机性能和最终平衡；未构建/提交/推送。保留用户原字体修改。详见 [SeaCrystalAndDragons-20261014.md](SeaCrystalAndDragons-20261014.md) 及 `Docs/Testing/SeaCrystalRevision-20261014/`。

## 2026-10-13 战术章节策划与首批改造

用户确定“战术为主，结合动作”，允许增加敌人类型和模型；当前继续 CLI、禁止 PlayMode，不打包/提交。完整 25×3 目标策划为 `Docs/Design/CampaignFunPlan-20261013.md`，修改前实际配置另有 CSV。首批 1/3/6/8 章已接入：通路准备/短自动出口、盾墙换线/可暂放货物、正式港口准备及跨段救护伤损、单份主网干扰与本地终端分离。普通补兵持续，但有限支援不再被普通配方无限复制。前三章分阶段射击倍率1.6/1.45/1.3；普通蟹保持20m/s、13m、.42前摇，起手最少8.5m并重新选位、3m走廊预警/.7收招；盾兵射击时固定朝向窗口。结果页整章免费重开与精确续章/复活分离，次数保持5/3，技能按钮不显示次数。Unity编译无错误、两项已有CS0414；隔离编辑模式任务/资源/UI/经济/GetHit/射击/旧样板/Boss回归通过，实机趣味/手感/运行时导航未测。其余21章和两个新怪种/模型仍为策划目标。实施、验证和发现见 `Docs/Design/CampaignFunImplementation-20261013.md`，新证据 `Docs/Testing/CampaignFun-20261013/`。保留此前变更和用户字体资产，不用历史报告代替当前实现。

## 2026-10-13 冲锋蟹命中反馈与玩家 GetHit

复用项目 UnityChan `DAMAGED00` Humanoid 受击片段，通过 CLI Editor API 给共享玩家控制器增加 GetHit，速度 1.8、约 0.63 秒，九个可玩角色继承。冲锋蟹实际命中新增短推力、池化接触特效和 0.18 秒镜头反馈；受击期间上半身/IK 让权，短暂中断动作，结束恢复。无敌不触发，护盾保留接触反应，致死让死亡优先，重复扫掠不重复命中，重开/禁用清理。

186 项九角色受击验证，原全身射击 13,256、IK 2,967、即时发弹 366，以及 AI、次数/续章/复活和低血量恢复回归通过。全程 CLI、Edit Mode；原生碰撞运动和真机手感未测，未构建或提交/推送。资源、改动与证据见 [CrabImpact-20261013.md](CrabImpact-20261013.md)。长 CLI eval 的命令毫秒预算放在 `--` 后（`-- --timeout 60000`），全局秒数另用 `--timeout 60`。

## 2026-10-13 章节次数、广告恢复与 AI 敏捷度

每章三阶段共用冲刺 5 次、角色专属技能 3 次；次数独立存档，阶段/复活/继续章节不重置。失败后的重新挑战恢复次数、能量和技能冷却，原任务章节阶段检查点仍保留；显式死亡续章保留次数。技能按钮保留名称/冷却，剩余次数只在左下角面板显示。每阶段 HP 低于绝对值 20 自动提示一次，完整观看现有广告且核验成功才满血恢复，可关闭继续，已提示/恢复阶段保留于存档。

敌人修复旧零速配置，加快决策、移动、转向与受击恢复；前期开始共享有限视线记忆、侧翼、错峰攻击、通道让路，后期盾兵护卫与治疗接近伤员。冲锋蟹 20 米/秒、13 米、0.42 秒前摇；合法路径、减速及中断参数恢复共用真实 NavMesh 查询验证。

Unity CLI 编译完成、无错误，两个既有 CS0414 警告保留。1,283 项规则/组件/控制器/四尺寸 UI 检查和 1,945 项 HUD 文字边界检查通过；实际广告 SDK、原生 Agent 运动与实战平衡未测。全程 Edit Mode、未构建或提交/推送。详情及证据见 [ChapterAgility-20261013.md](ChapterAgility-20261013.md)。

## 2026-10-13 Unity Pipeline 嵌入源码适配

用户后续要求通过 Unity CLI 操作本工程，编辑器控制优先走 CLI。已安装 `C:/Users/Test/AppData/Local/Unity/bin/unity.exe`（1.0.0-beta.6）；显式指定 `--project-path "E:/PrivateFile/UnityProject/Beach Tank"`，避免操作其他打开的 Unity 工程。当前版本不支持新版技能文档的 `--caller` / `--skill` 调用标记参数，使用该版本实际支持的命令语法。

从 Unity Registry 下载 `com.unity.pipeline@0.8.0-exp.1` 并校验 SHA-1，嵌入 `Packages/com.unity.pipeline`，适配 Unity `2022.3.62f3c1`。处理 PluginImporter v3/v2 格式、旧输入系统下缺失的固定引用、物理材质类型名称、材质原始渲染队列、控制台统计与不可用的新版遥测 API。UPM 自动新增 Mono.Cecil 1.11.6，原 manifest 未改。

五个包程序集实际编译及加载通过；主工程 Pipeline HTTP 服务 `ready`，控制台 0 errors / 0 warnings，代码求值与材质队列往返通过。隔离验证还检查 160 个命令和四种物理材质名称的 dry-run。临时 Editor 诊断已移除；不进入 Play Mode、不构建，保留用户字体修改，未提交/推送。来源、补丁及验证边界见 [UnityPipeline-2022Compatibility.md](UnityPipeline-2022Compatibility.md)。

## 2026-10-12 25 章玩法重构

基线 `cleanup-branch / eb6a8e0`，开始时干净；实际实现章节卡片单击选择、可达地面技能与采样寒潮、第 22 章抢修/追逐/撤离、统一停战、小队情报与协作、侦察/跃袭兼容原型、九技能平衡、六场首领机制与最终首领准确生命值存档。75 阶段接入 Region、入口、敌人组合和目标点位；新增供电、警报返程、联动、诱敌、战术选择、光束节点与两桥任选。原普通防守/生存上限改为 60/65 秒；旧广告、经济、输入、角色权限与存档兼容规则保留。完整实施、每批证据与未完成美术/真机内容见 [Reconstruction-20261012.md](Reconstruction-20261012.md)。

全程 Edit Mode，不进入 PlayMode；用户最新要求不再打包，由用户自行打包。当前无后台构建，未提交/推送。编译无错误；475 任务/导航/窄屏文字/一次支援续章、20 敌人/首领/存档、34 技能、834 V2 证据和旧经济/资源/续章回归通过；实际通关、平衡与 Android 性能未验证。历史构建报告提示当前 SDK Build Tools 32.0.0 低于目标所需 34.0.0，最终源码没有打包。

## 2026-10-10 站立全身射击与角色 Idle

按用户反馈撤回上一轮的未开火 Idle 持枪关闭和 Base IK 改动，恢复原持枪层与上层 IK 执行方式，仅保留站立开火完整 `Shoot_Autoshot_AR`。Base/UpperBody 的 `StandingFire_AR` 同步使用原始只读 FBX；未开火、停止射击、换弹完成、重新开始恢复原 `Idle_Shoot_Ar` 持枪层。Base IK Pass=false、UpperBody=true，移动/蹲下/空中保持原处理。九角色/三模式 13,256 全身输出/状态/待机持枪/左右行走与侧向奔跑检查、366 即时发弹及 2,967 原 IK 回归通过，编译无错误；不进入 PlayMode、不构建。详见 `StandingFullBodyFire-20261010.md`。本轮基线 58aa97b5，未提交/推送；保留开始前菜单/字体修改。

## 2026-10-09 角色续章、档案和技能表现

修改前备份 `42329cb`，用户要求本轮完成后提交并推送 `origin/cleanup-branch`，冲突以本机版本为准。续章不再用旧存档角色覆盖当前选择，换人保留生命和能量等章节资源，但不继承旧角色临时技能效果；武器恢复经过权限检查。已解锁收藏卡点击即选用保存，未解锁仅预览。新增共享九角色档案面板与简短背景/技能/行动建议，扩大技能按钮并检查四种屏幕比例。Elle 诱饵替换成实际角色/可见武器的半透明网格投影；全部九技能补充对应世界特效，临时网格和材质由技能清理，持续效果暂停冻结、同角色续章恢复。未新增 Editor 脚本，复用既有验证入口。15 续章、34 技能、145 档案/卡片、588 HUD、47 权限、22 流程检查通过，288 档案/1607 HUD/1224 收藏商店文字无溢出；九技能编辑器渲染已检查，原菜单对象未丢失，地形/导航加载正常，新 Shader 无编译信息。仍不进入 PlayMode、不打包。详见 `Docs/Design/CharacterPresentation-20261009.md`。

## 2026-10-09 前期节奏与开发版权限

当前路径 `E:/PrivateFile/UnityProject/Beach Tank`，修改前本地备份 `d699b94`。第一章改为双夺点、双交付、60 秒生存；第二/三章增加任务动作，第三章引入原有盾兵，生存/守点由 60 秒逐步增长至 200 秒。没有增加刷怪上限、预算或每批数量；长任务通过环境危险分段和既有敌人目标重新分配加压。开发版免费开放四武器/九角色/全部章节，测试武器选择跨场景保留但不写永久库存；正式版非赠送武器与角色海晶解锁，金币仍用于熟练度与补给。角色价格继续 2～15，武器 2/4/3；老库存保留。详见 `Docs/Design/CampaignPacing-20261009.md`。编译与编辑模式任务、实际菜单、资源继续、旧特殊章节、经济回归通过；不进入 PlayMode、不打包，本轮调整尚未提交，未推送。

## 2026-10-07 首批章节机制重构

当前 0.4.0 / code 8 开发者 APK 已生成。用户要求不进入 PlayMode、不提交 Git，改动留在工作区供用户检查。按外部设计提示词默认范围，只完整改造 5/6/8/25 共 12 阶段；其余 21 章保持原实现并提供后续蓝图。新增 Operation 状态接入原 Mission/Director/Health/Run/UI：第五章单束诱导与指挥官窗口，第六章药箱和标记破坏者，第八章两种设施后果与核心，第二十五章设施选择、顺序锚点、幼龙窗口与手动信号。保留即时射击/全上半身动作、广告、触控布局和资产。141 项真实场景机制/导航、20 项原机制、128 项流程/存档、172 项手机布局及既有射击/Animator/hitscan/构筑回归通过。构建 0 errors / 4 已有警告；APK CRC、双 ABI、0.4.0 元数据和同前版 v1/v2 签名通过。真机手感、基础枪实战通关和帧率未测。见 `Docs/Design/ChapterOperations-Implementation-20261007.md`、`Docs/Testing/ChapterOperations-PhoneChecklist-20261007.md`；交付目录 `Builds/Android/ChapterOperations-0.4.0/`。

## 2026-10-06 Imported sky beam effects

User-imported Free3DVFXSamplerVol2 has been selectively integrated after inspecting its MeshFxPlayer, geometry and shaders on Unity 2022.3 / URP 14. Artillery and dragon barrage warnings use ground glyphs matching their original damage radii; impact explosions use a short 6m downward LaserBeam derivative. Damage, warning time and barrage schedule remain unchanged. Originals preserved. 78 new Edit Mode checks, semantic VFX validation, 51 threat checks and 20 chapter checks passed; static rendering inspected. No PlayMode. Android 0.3.2 / code 6 built successfully, ~407.7 MB, 0 errors / 4 existing warnings; APK integrity, two IL2CPP ABIs, version and matching v1/v2 signer verified. Local b03986a, no push; generated TMP atlas cache excluded. Waiting for user phone test. See SkyBeamVfx-20261006.md for artifact/hash and phone checks.

## 2026-10-05 构筑循环重构

最新手机反馈修复：0.3.1 / code 5 已生成，约 407 MB，0 errors / 4 warnings，签名/版本/完整性核验通过。结算四按钮分区；XP 不再弹构筑卡，前两阶段各一次付费三选一（10/15/20 金币），最终阶段直接结算；复活只用 2 海晶或视频。Arisa/Souta/Yong 退役，保留历史库存位，免费起始/回退角色为 Futaba（casual，slot 5）。冲锋蟹根朝向始终对齐锁定方向，模型本身 +Z 正面正确。详见 FeedbackFixes-20261005.md；本轮始终未进入 PlayMode，等待用户实机复验。

最新指示：不再进入 PlayMode。完成全部修改、确认编译并打包，等待用户实机测试。第 1/4/5 章机制改动已完成；没有建立完整 PlayMode 通关或手感验收结论。后续不得把 Edit Mode 检查当成真人游玩验证。

- 当前根目录 D:/unityProject/Beach-Tank，基线 cleanup-branch / 493cf6b；Unity 2022.3.62f3c1 / URP 14 / Android，现有 CoplayDev MCP 已连接。保留用户字体资产修改。
- 最初允许短时 PlayMode，最新指示已改为禁止；后续仅 Edit Mode、编译与构建，等待用户测试。
- 审计与阶段记录见 BuildGameplayAudit.md。钱包 v6 只有 Coins/Crystals/稳定库存槽/每枪 Mastery/营地每日奖励配额；旧统一等级按历史价格退款并立即迁移存档。Profile v3 不存角色所有权；旧角色列表先合并到钱包并保存后才移除。
- BeachRewardService 统一 CampCrystal / Revive / BuildReroll / ResultBonus 核验后的奖励。保留现有 TapADN SDK 和核验流程。营地每日 3 海晶（UTC 日界），广告复活/重抽每章一次，结算追加基础收益 50%。金币救援与广告救援独立可选。
- BeachEconomyValidation.Run 已在 Unity Edit Mode 通过 71 项行为检查，全部使用内存存储；Unity 编译通过。重新编译暴露既有 SDK 条件编译 CS0414 警告，未改广告 SDK；没有编译 Error。
- 七个阶段已分别本地提交。最终 Android 开发者 APK 为 0.3.0 / code 4，IL2CPP ARM64 + ARMv7，构建成功（0 errors / 2 warnings），约 500 MB。完整性、版本及与上一版一致的 v1/v2 签名已核验。文件、哈希与用户测试步骤见 BuildReworkUserTest.md。未推送，等待用户测试。

## 2026-10-03 Asian coastal town update

- Baseline `cleanup-branch` HEAD `59dd214`, clean before this task. Official Stylized Asia Demo analyzed read-only before rebuilding the environment in SampleScene. See [AsianCoastalTown.md](AsianCoastalTown.md) for layout, assets, evidence, preserved systems and limitations.
- SampleScene now has arrival / winding streets / raised shrine courtyard / open Boss terrace, two tidal bridges, authored cover and region-specific objective/spawn points. Legacy environment objects remain in a disabled group. Existing UI dimensions and core player/enemy/save systems are retained.
- Shared PlayerGameplay weapon layer uses the new UpperBodyWeaponNoHead derivative; original mask and all character/animation assets are preserved. Edit Mode sampling isolates Head/Neck while retaining foregrip IK across all 11 supplied Humanoids.
- Collider-based NavMesh has short bridge-lip links and a shallow-water navigation exclusion band; deep sea remains navigable for water enemies. No PlayMode, external resource or new plugin. No Graphics/Quality/URP replacement. Device/runtime performance remains unverified.
- The earlier developer APK/WeChat handoff was interrupted and is not evidence of a successful handoff. Current task prioritizes this user's subsequent environment reconstruction and static validation.

## 2026-10-02 current workspace update

- Current root: `D:/unityProject/Beach-Tank`; Unity `2022.3.62f3c1`, URP 14, active Android target.
- 2026-10-03 current repair supersedes the earlier locomotion/BGM policy: native locomotion where supplied, explicit per-avatar profiles/fallbacks, shared existing upper-body IK, cached impact fallback plus improved bounded/prewarmed particles, authored button-scale restoration and existing Lobby/Combat BGM enabled. See [CurrentCombatRepair.md](CurrentCombatRepair.md) for actual clip bindings, evidence and files. No Play Mode; authored controls and the robot are preserved. User authorized a developer Android APK and delivery to their WeChat File Transfer Assistant.
- Current repair baseline: `cleanup-branch`, HEAD `62fdd4b`; clean at start and fetch confirmed 0/0 versus `origin/cleanup-branch`. Current edits belong to this repair. Connection recovered after earlier D3D11 device errors without restarting Editor. Final scene-geometry save audit (1385 checks), AnimeValidation (225) and AttackSchedules (26) passed. Preview callbacks are isolated when preserving scene UI; final PhoneUI repeat passed 172 checks. APK build is in progress; do not enter PlayMode.
- Latest revision restores cartoon sand, enlarges mobile controls and cards, adds optional button visibility / held feedback, fixes victory-to-next-chapter flow, strengthens bosses and allows both landscape directions. See [MobileComfortRevision.md](MobileComfortRevision.md). User explicitly prohibits Play Mode; use isolated Edit Mode validation and static previews.
- Follow-up UI sizing is user-authored: joystick 215, most combat buttons keep their original dimensions with 0.7 scale (left fire 0.8). `BeachControlDefaults.dimensions/scales` are authoritative for gameplay and preview. Preserve the authored Toolbar/Handle in both scenes; do not rerun old styling installers to enlarge them.
- October overhaul: `BeachStageCatalog` defines 25 × 3 distinct stage contracts. Mission rules, new medium-detail characters, prop assets, sand materials, particle pool and bottom-centre HUD are documented in [OctoberGameplayOverhaul.md](OctoberGameplayOverhaul.md).
- `BeachOverhaulSetup.Install()` authors the revision in Edit Mode. Real PlayerPrefs must be backed up before Play Mode QA and restored afterwards with `BeachOverhaulValidation`.
- The older generated section below describes the previous checkout and remains historical context.

<!-- unity-onboarding:generated:start -->

## Project Summary

- Project root: `E:/PrivateFile/UnityProject/Beach Tank` (`Beach Tank`)
- Last analyzed: 2026-09-29
- Last analyzed commit: `f8b50718a863ea1657df39975ceae0baf98a8e1c` (`feat: add paged chapter selection to main menu`)
- Locally known branch: `cleanup-branch`; `origin/cleanup-branch` points to the same commit. It is 9 commits ahead of `origin/main` (`4daa027`). The remote could not be queried because GitHub credentials are unavailable, so remote freshness is unverified.
- Existing uncommitted user changes at analysis time: modified `Assets/Gameplay/FreeArt/Crab_Boss.prefab` and untracked `Assets/PolygonNatureBiomes/`. Preserve these.

## Confirmed Environment

- Unity: `2022.3.62f3c1` (`ProjectVersion.txt` revision `1623fc0bbb97`).
- Render pipeline: URP 14 (`com.unity.render-pipelines.universal` 14.0.12; `ProjectSettings/GraphicsSettings.asset` references a custom render pipeline asset).
- Input: legacy Input Manager plus project `PlayerInputRouter` and touch controls. `activeInputHandler: 0`; no Input System package dependency.
- Editor's current active build target: `StandaloneWindows64`. This is not proof that other platforms are unsupported.

## Important Packages And Frameworks

| Area | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Rendering | URP 14.0.12 | Confirmed | `Packages/manifest.json`, `ProjectSettings/GraphicsSettings.asset` |
| UI | uGUI 1.0.0, TextMeshPro 3.0.7 | Confirmed | `Packages/manifest.json` |
| Navigation | AI Navigation 1.1.7 / NavMesh | Confirmed | `Packages/manifest.json`, `Assets/Scripts/Enemy/EnemyDirector.cs` |
| Editor bridge | CoplayDev MCP for Unity v10.0.0, connected | Confirmed | `Packages/manifest.json`, active MCP instance `Beach Tank@6f5d2dec706e1f15` |
| Tests | Unity Test Framework 1.1.33 | Confirmed | `Packages/manifest.json` |
| Other | Timeline 1.7.7, Visual Scripting 1.9.4 | Confirmed dependency; first-party usage unclear | `Packages/manifest.json` |

## Directory Structure

| Path | Purpose | Confidence | Evidence |
| --- | --- | --- | --- |
| `Assets/Scripts/Gameplay` | Run/session orchestration, run model, progression/profile and persistence, scene flow, supplies | Confirmed | Representative source files |
| `Assets/Scripts/Player`, `Camera`, `Weapon`, `Enemy`, `Environment` | Player movement/combat/input, camera, hitscan/ammo, enemy AI/spawning, arena and water systems | Confirmed | Folder contents and representative scripts |
| `Assets/Scripts/UI`, `Managers`, `Platform` | HUD/menu/touch controls, object pool/UI manager, platform storage and rewarded-ad bridge | Confirmed | Folder contents and representative scripts |
| `Assets/Scripts/Editor` | Editor setup utilities and menu-invoked structural/behavior validation | Confirmed | Seven `*Validation.cs` files plus setup scripts |
| `Assets/Scenes` | `BeachMainMenu.unity`, gameplay `SampleScene.unity`, and NavMesh assets | Confirmed | Files and MCP Build Settings |
| `Assets/Gameplay`, `Prefabs`, `Materials`, `Animations`, `Settings`, `Shaders`, `UI` | Game content and rendering/UI assets | Likely | First-party asset folders |
| `Assets/ThirdParty`, `Plugins`, named art packs | Imported/vendor assets and integrations | Likely | Folder names and imported content |
| `Docs` | Feature notes, release-overhaul baseline and next-session plan | Confirmed | Existing Markdown files |

## Assembly Boundaries

- No `.asmdef` or `.asmref` files were found under `Assets`; scripts use Unity's predefined `Assembly-CSharp` and `Assembly-CSharp-Editor` assemblies (the generated project files also reflect these names).
- Editor-only scripts are separated under `Assets/Scripts/Editor` and `Assets/Editor`.
- Runtime code is a fairly broad predefined assembly; no explicit module-level assembly boundaries are configured.

## Scenes And Startup Flow

- Enabled build scenes, confirmed with Unity MCP: index 0 `Assets/Scenes/BeachMainMenu.unity`; index 1 `Assets/Scenes/SampleScene.unity`.
- Likely player startup: `BeachMainMenu` (build index 0), with menu UI and `BeachMainMenu` / `BeachRewardedAds`; `BeachSceneFlow` loads the battle scene and returns to the menu.
- Current Editor scene: `BeachMainMenu` (loaded, 4 roots, reported dirty). The scene was only inspected; do not save it without an explicit task.
- Menu scene root objects include Main Camera, Lobby Sun, BeachLobbyUI (Canvas/menu/ad components), and EventSystem. Gameplay scene hierarchy was not opened.

## Architecture

| Pattern | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Runtime composition | Scene-wired MonoBehaviours with serialized references; `BeachRunController` coordinates player, combat, enemy director, UI and services | Confirmed | `Assets/Scripts/Gameplay/BeachRunController.cs` |
| Domain state | Plain C# `BeachRunModel` owns run phase/waves/upgrades; progress/profile and save repository separate persistence logic | Confirmed | `BeachRunModel.cs`, `BeachProgressStore.cs`, `BeachProfileStore.cs`, `BeachSaveRepository.cs` |
| Input | `PlayerInputRouter` samples keyboard/mouse and touch into one input snapshot consumed by player/camera/combat | Confirmed | `Assets/Scripts/Player/PlayerInputRouter.cs` |
| Combat/world | Component-based MonoBehaviours; `EnemyDirector` manages encounter spawning and uses NavMesh / object pooling | Confirmed | `PlayerCombat.cs`, `EnemyDirector.cs`, `ObjectPoolManager.cs` |
| Scene routing | Static `BeachSceneFlow` loads menu/gameplay scenes; not a persistent service locator | Confirmed | `Assets/Scripts/Gameplay/BeachSceneFlow.cs` |

## Coding Conventions

- No first-party namespaces found in `Assets/Scripts`; types live in the global namespace.
- C# uses Allman braces and compact method/guard formatting; private serialized fields commonly use `[SerializeField] private camelCase`.
- Unity lifecycle methods are used for component setup and updates; no async framework detected in the first-party code reviewed.
- Follow repository `AGENTS.md` guidance: keep related fields together, preserve neighboring formatting, avoid unrelated reformatting.

## Testing And Validation

- Unity Test Framework 1.1.33 is installed. MCP enumerated two generic entries named “Beach Tank” (EditMode and PlayMode); concrete test names/coverage were not established.
- No test `.asmdef`, test-specific C# files, or NUnit/UnityTest attributes were found in project `Assets` source during this pass.
- Seven editor validation scripts exist under `Assets/Scripts/Editor` (free art, loop, hub, supply, combat, hitscan, island gameplay); these are project-specific editor checks, not confirmed Unity Test Framework fixtures.
- No tests were run. No CI workflow/test command was identified in this pass.

## Available Unity Tooling

| Capability | Status | Evidence |
| --- | --- | --- |
| Unity connection and version | available | MCP instance `Beach Tank@6f5d2dec706e1f15`, Unity 2022.3.62f3c1 |
| Editor/play state | available | Editor idle, not compiling, not in Play Mode |
| Console read | available | MCP read returned 0 error/warning entries at inspection time |
| Build settings / scene listing | available | MCP confirmed both enabled build scenes |
| Active scene / hierarchy inspection | available | MCP read `BeachMainMenu`; scene reports dirty |
| Asset, script, test and build tools | available | MCP exposes CoplayDev tools; only read-only inspection was used |

## Important Constraints

- Preserve the pre-existing dirty Editor scene state and the user’s uncommitted prefab/new-assets changes.
- `Docs/ReleaseOverhaulBaseline.md` and feature docs are important project intent and validation context; consult before implementation.
- Do not infer production mobile readiness from Android/WebGL bridges or project settings; this inspection confirmed the active target is Windows and did not run a build.

## Unknowns And Confidence

- Actual current remote branch tips: unverified because `git ls-remote` failed for missing GitHub credentials; local remote-tracking refs show `cleanup-branch` is ahead of `main` by 9 commits.
- Detailed gameplay scene object wiring and serialized dependencies: not inspected in this read-only overview.
- Test fixture coverage and CI: unknown.
- Android/iOS/WebGL build and runtime support: not validated.

## Source Files Inspected

- `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/EditorBuildSettings.asset`, `ProjectSettings/ProjectSettings.asset`, `ProjectSettings/GraphicsSettings.asset`
- `Packages/manifest.json`, `Packages/packages-lock.json`
- `Assets/Scripts/Gameplay/BeachRunController.cs`, `BeachRunModel.cs`, `BeachSceneFlow.cs`, `BeachSaveRepository.cs`, `BeachProfileStore.cs`, `BeachProgressStore.cs`
- `Assets/Scripts/Player/PlayerInputRouter.cs`, `PlayerController.cs`, `PlayerCombat.cs`; `Assets/Scripts/Enemy/EnemyDirector.cs`
- `Docs/ReleaseOverhaulBaseline.md`, `Docs/BeachGameLoop.md`, `Docs/IslandGameplay.md`
- Unity MCP: instances, editor state, project info, custom tools, tests, build settings, active scene, menu hierarchy, console

<!-- unity-onboarding:generated:end -->

## 2026-10-16 海岸商店、玩法装备与新枪外观

继续10月15日中断实现：海岸商店已是武器工坊/探险装备/工坊委托三页，四个枪械模组、三鞋、三工具、免费隔离试用、固定挑战及1200金币电击枪已实际接入。钱包v8兼容v7四枪熟练度，交易采用副本保存成功后提交。商店按用户新参考图改为左分类/双列商品/右侧大图说明，生成的纸质外框与装备图集在Assets/UI/Beach/Shop；价格文字和按钮仍为原生uGUI。

Low Poly Stylized Gun Demo的Assult Rifel 1/3/2、Sniper Rifel、Assult Rifel 4分别对应步枪/冲锋枪/霰弹枪/精确枪/电击枪，五个游戏派生模型位于Assets/Gameplay/Weapons/CoastalDemo，绑定12个玩家预制体及场景占位玩家。挂点缩放补偿保持右手接触点；机甲独立枪口轴校准。原包保留。默认casual/Futaba收藏卡首位；战斗和两处设置预览的蹲下按钮已物理删除，其余按钮保持用户手摆位置。当前本地Profile旧坐标覆盖已清除，仅布局字段变化，钱包与其余设置等值核对。

70域规则、142原生UI/布局、33实际控制器/战斗、3993 Animator握枪/瞄准、81经济和15弹道回归、43 Ryan回归及4步行通行检查通过。无PlayMode，未打包；真机手感和25章实玩未验收。详见Docs/Testing/CoastShop-20261016/README.md。

## 2026-10-16 安装交互与进度圆环

第二章电池安装、第七章联动、第二十二章抢修改为按住推进、松手或离开时平滑回退。章节1–3/4–15/16–25分别1/1.5/2秒，配置在BeachMissionPacing。BeachInteractionHold处理原交互按钮的指针归属与点击抑制，桌面保持按住E；BeachRunUI显示任务实际进度的非阻挡圆环。暂停立即释放手势，补弹按钮克隆禁用安装输入。战斗场景引用已绑定，操作位置保留。49项编辑模式交互与四分辨率检查通过，未PlayMode/未打包，详见Docs/Testing/InstallationHold-20261016/README.md。

## 2026-10-16 海风轻量战斗界面

用户选择五版中的海风轻量，并要求任务条移回顶部中央，做长且薄。战斗场景已采用深海蓝轻量面板、圆形动作键、底部生命/武器状态和左下三恢复入口，所有战斗弹窗及运行时克隆按钮同步风格。任务横条高112参考单位，长标题自动缩放；4:3默认换弹键会避开弹药卡。Boss和护航血条同时显示时分行，安装环保留真实交互。默认键位与两处操作设置预览同步；自定义坐标仍优先，真实存档未改写。四尺寸真实Canvas编辑模式检查与安装49项回归通过，未PlayMode/未打包。详见Docs/Testing/BreezeHUD-20261016/README.md。

## 2026-10-16 第四关 Boss 弹药与三秒破甲眩晕（最新规则）

全局补弹是100金币购买120发；能量与复活仍用原有海晶规则。用户撤回永久减甲：第四关血量75%/50%/25%各触发一次固定3秒眩晕，期间停攻击、移动和转向，伤害倍率100%；结束恢复原30%受伤倍率与完整同尺寸护甲弧。伤害不刷新眩晕，窗口内跨越下一阈值留待恢复后再次受伤触发，最多三次。实际梦魇龙没有眩晕动画，复用Die原1.9秒动画后定格末帧，3秒结束恢复Idle；不触发死亡奖励、销毁或禁用碰撞，真正致死时先解除动画冻结。暂停冻结计时，新战斗重置，关闭组件恢复Animator。

角撞仍以18m/s冲向最长24m的锁定可达点，继承减速，扫掠判伤；到点后保留1.5秒固定朝向收招，不立刻回头。挥爪、角撞、扑击出手及收招期间，第四关背后120度扇区的枪伤额外乘1.5（有甲30%→45%，眩晕始终100%）；背鳞暖色弧表现机会，无新增提示弹窗。EnemyAI与Agent不能覆盖动作朝向，正常追踪在动作结束后恢复。开场和半血固定两箱，按新临时窗口、射速、换弹与现有弹药预算重算，按60%命中率留10%预算余量；100金币补弹作后备。

详细验证见Docs/Testing/BossStun-20261016/README.md。编辑模式原生Agent不能注册临时网格，冲刺连续移动仍采用真实路径查询加30/60/120帧共用位移规则模拟；不得称已实战通关。未PlayMode/未打包，真实存档未变。
