# Coastal Adventure Implementation Plan

> **For agentic workers:** Use superpowers:subagent-driven-development or superpowers:executing-plans. User authorized direct implementation; no intermediate approval gate.

**Goal:** 在原战役中提供连续故事、安全自由走访、按任务区分的压力与无广告首通成长。

**Architecture:** 保留RunModel/ChapterMission/EnemyDirector权威。走访插在目标完成与ClearWave之间，剧情为纯目录，首通支持加入既有胜利保存事务。

**Tech Stack:** Unity 2022.3.62f3c1、C#、uGUI/TMP、现有NavMesh与广告桥接。

**Spec:** [CoastalAdventure-20261030.md](CoastalAdventure-20261030.md)

## Global Constraints

- 不进入PlayMode；不改用户已有字体/ProjectSettings修改；不改Scene/Prefab YAML。
- 不新增依赖，不提交或推送；C# Allman，每语句一行。
- 当前Editor绑定本目录，直接在当前工作区局部修改，避免新worktree与运行Editor内容不一致。

## Review Focus

- 重复目标完成回调不能多开走访或多发补给。
- 暂停恢复不能重启敌人/危险；走访时无空弹广告邀请。
- 无可达支线点时仍能继续，不能依赖海员模型加载成功。
- 存储失败不能消耗首通资格；重刷与旧存档不会重复领海晶。
- 25章连续首领、训练和原型保留原推进语义。

## Task 1：故事（独立代理）

- [x] 新建BeachStoryCatalog及规则验证，先证明缺功能，再实现25章Briefing/StageLine/Aftermath/Resolution/HubStatus。
- [x] 修改CampaignCatalog、ChapterDefinition.Story、CampaignPresentation，复用现有UI引用。
- [x] 检查任务对齐、中文长度、边界及真实UI尺寸。

## Task 2：安全走访（独立代理）

- [x] 新建BeachFieldRest与Editor验证，先运行缺类断言。
- [x] 在RunController的统一目标完成回调拦截前两波；NPC/箱/出口点绑定原互动。
- [x] 验证跳过、互斥支持、无危险、暂停/重开/退出清理及可达点回退。

## Task 3：首通支持（独立代理）

- [x] 用隔离内存钱包验证旧结算缺少首通海晶。
- [x] 在RewardService胜利事务与Progress中加入防重复首通支持，显式策略参数用于正式/开发版。
- [x] 验证25章30枚、重复结算、保存失败/重试及旧ChapterMask。

## Task 4：任务压力与整合（主代理）

- [x] 新建纯BeachEncounterRhythm与行为验证，先验证当前缺少节奏规则。
- [x] 修改EnemyDirector重复增援门控与间隔，保留特殊首领/原型与初始敌群。
- [x] 接首通结果文案；统一刷新/编译，运行专项和相关经济/战斗回归。
- [x] 独立代码审查并修复；编辑模式真实UI预览、最终Console与git diff核对。

## 进度

2026-10-30：四项实现与独立审查完成。修复审查发现的胜利保存失败漏首通资格、真实UI透明通信和大厅长文溢出。1452项有计数检查与走访状态/真实控制器/两场景导航通过。验证证据与未PlayMode/真机/完整实战等限制见Docs/Testing/CoastalAdventure-20261030/README.md。未提交/推送。
