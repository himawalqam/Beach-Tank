# 按 Figma 原稿复刻角色档案

本轮由用户明确要求“一比一复刻”，取代此前近似的暖纸实现。

## 视觉基准

- 原稿：https://www.figma.com/design/lYXVpmDHmteKFmLcJ8CIqM?node-id=5-13
- 16:9：节点5:13，1600×900。
- 4:3：节点5:73，1200×900。
- figma-geometry.json 保存直接读取的实际图层坐标、文字、字体、字号和字形边界。
- Unity 使用相同字体：Noto Sans SC Regular 400 / Bold 700，以及 Nunito ExtraBold 800。
- 字体字重在本地实例化；Noto 只保留当前页面与九角色需要的字符，并保留已有完整中文 fallback。字体许可证随资源保存。
- Mona 正式展示图改用已确认 Figma 稿中的同一张图片。其他角色保留上轮原模型无枪待机立绘。没有改变实战 Prefab 或动画。
- 图标、水纹使用 get_design_context 已返回的原始 SVG，保留原素材比例并按高分辨率栅格化导入。返回箭头直接使用 Figma 导出。

## 实现

- Assets/Resources/BeachDossier/layout.json 是原稿测量数据，运行时在两套已确认画幅间插值，保持所有元素的设计尺寸与位置。
- 去掉档案旧纸纹和旧按钮贴图，使用纯色纸底、准确圆角/描边、独立柔和阴影与原稿素材。
- 所有文案仍为 TextMeshPro，角色、技能、能量、冷却和背景来自现有真实数据；返回按钮保留真实交互及扩大的触控区域。
- 原字段及 Open/Close 接口保留；资源自动加载，无需手动绑定 Inspector。
- 阴影在 BeachFullScreenModal 更新后跟随卡片，覆盖同尺寸安全区偏移和过渡位移。

## 验证

- Unity 实际完成编译，无错误，仍有2条既有警告；未进入 PlayMode。
- 308项编辑模式检查通过、0失败：56项原稿元素边界核对；九角色、四画幅的切换、重复打开、可见字形在页面内、返回中心/扩大边缘命中、真实 pointerClick 关闭和阴影跟随。
- 56项坐标使用独立的 Figma 导出数据比对真实屏幕位置，容差0.02像素。
- 同尺寸截图逐像素比较：16:9 平均单通道绝对差1.302/255；4:3为1.595/255。这是实际图像差异，不代表逐像素完全相同；字体抗锯齿、UI色彩量化和阴影渲染仍有细小差别。
- 未构建 APK，未做真机或 PlayMode 验证。

## 结果文件

- Unity-1600x900.png、Unity-1200x900.png：真实 Unity 渲染。
- Figma-left-Unity-right-1600.png、Figma-left-Unity-right-1200.png：左 Figma、右 Unity 的并排对照。
- Difference-1600.png、Difference-1200.png：放大3倍的像素差异图。
- pixel-comparison.json：像素误差统计。
- unity-geometry.txt：坐标和交互检查记录。
- import-assets.cs、verify-figma.cs：通过项目现有 Pipeline run_script 执行的资源导入与验证脚本。

Figma正式画稿未改动；文件右侧保留了名为“Unity export / Paper only”的独立纸底导出辅助层（14:2）。随后工具额度耗尽，后续素材来自已返回且已授权的原始素材地址。
