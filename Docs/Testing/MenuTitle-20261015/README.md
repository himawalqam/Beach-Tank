# 海岸行动图片标题与正式版主页清理

2026-10-15。使用内置 image_gen 生成一张透明 PNG，文字为“海岸行动”，采用暖白字面、金色边光、深海蓝轮廓和少量浪线/罗盘装饰。完整生成提示词见 GenerationPrompt.txt。

- 项目资源：Assets/Branding/CoastalActionTitle-v1.png，PNG 原图 2172×724；使用 Sprite 导入、保留 alpha、关闭 mipmap，最大尺寸 2048。
- 主页 Home/Title 保留原文字组件但关闭其渲染，使用 TitleArtwork 图片子对象显示标题；保持长宽比，关闭图像射线检测。
- 移除原英文季节副标题。
- BeachMainMenu 根据现有 DeveloperVersion 判断，仅在开发构建显示版本/解锁说明；正式构建隐藏整条版本说明。
- 主页原本存在未保存编辑；修改前已通过 Unity SaveScene(saveAsCopy=true) 备份当前完整状态至 BeachMainMenu-BeforeTitle.unity，再保留原编辑应用标题变更。此副本不在 Assets 中，不会加入构建。

验证：在隔离内存存档的编辑模式夹具中，分别模拟 Development Build 开/关，并在 960×540、1600×900、2400×1080、1440×1080 下检查。32 项图片引用、比例/射线、正式/开发版显示、安全区、导航避让及刷新检查通过，生成八张预览，Release-1600.png 为正式版效果。Development Build 标记在 finally 中恢复为原值 true。

Unity 编译成功，当前 Console 0 errors / 2 个既有 CS0414 警告；未进入 PlayMode、未构建或部署。TMP 在菜单预览渲染过程中继续更新原有动态字体缓存，未替换字体或修改字体设计。正式构建内的实际设备表现未测试。
