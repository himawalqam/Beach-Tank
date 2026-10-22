# 战役UI修整验证

Unity 2022.3，EditMode。将`Validate.cs`、`ValidateDefense.cs`、`References.cs`完整内容交给现有MCP execute_code即可复跑；文件不位于Assets，不新增Editor程序集。

- `Checks.txt`：1,501项通过，含四种分辨率和进度状态、字形在九宫格内框内、暂停运行时换肤、独立指导行、指引标记避让，以及4份真实玩家存档未改变。
- `Defense.txt`：90通过、0失败，7/3真实中继38秒、300耐久，并复查2/2、9/3、17/2。
- `References.txt`：三场景组件、引用和75阶段配置检查；只允许7/3两个字段偏离旧快照。
- `StageBaseline.txt`：改动前历史配置，验证脚本明确应用38秒/300耐久的唯一允许差异。
- `Hub.png`、`HUD.png`、`HUDMemory.png`、`Pause.png`及其他PNG：真实Canvas的EditMode预览。
- `Render.cs`：复跑`Hub-1920.png`、`HUD-Chapter8-1920.png`、`Pause-Chapter8-1920.png`，对应玩家截图的1920×1080比例和第8章说明；战斗预览包含实际指引标记定位。

新档介绍测试显式重置内存夹具里的标记，不依赖玩家是否已看过介绍。所有存取使用现有隔离存储范围，未修改真实玩家档。

没有PlayMode、构建、真机或触控实玩结论。旧套件中的陈旧断言不包含在本轮通过项中。
