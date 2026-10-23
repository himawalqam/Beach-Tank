# 2026-10-23 左右横屏旋转修正

## 发现与修改

Unity 2022.3.62f3c1 的实际工程设置为 AutoRotation、两种 Landscape 开启、两种 Portrait 关闭，但 Android Auto Rotation Behavior 仍为 User。已有生成 Manifest 使用 userLandscape，因此手机系统旋转锁会影响左右横屏切换。此前只检查了四个允许方向开关，遗漏旋转行为。

已通过 Unity Editor API 将 PlayerSettings.Android.autoRotationBehavior 改为 Sensor 并保存；ProjectSettings 仅该字段从1变2。BeachAndroidBuild.ConfigureAPK 同步指定 Sensor，既有 BeachMobileComfortValidation 增加此项断言。未添加运行时组件、未修改 AndroidManifest 或场景。

## 设置位置

Edit → Project Settings → Player → Android 机器人图标 → Resolution and Presentation → Orientation。

- Default Orientation：Auto Rotation。
- Auto Rotation Behavior：Sensor（先选择 Auto Rotation 才显示）。
- Allowed Orientations for Auto Rotation：开启 Landscape Left、Landscape Right，关闭 Portrait、Portrait Upside Down。

Sensor 根据设备传感器旋转，同时受允许方向约束；User 跟随手机系统旋转设置。参考 [Unity 2022.3 Android Player settings](https://docs.unity3d.com/2022.3/Documentation/Manual/class-PlayerSettingsAndroid.html#Orientation) 与 [AndroidAutoRotationBehavior API](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AndroidAutoRotationBehavior.html)。

## 验证范围

Settings.cs 通过现有 Unity Pipeline 本机服务在 EditMode 求值：修改前5/6，失败项为 Sensor；修改后6/6。编译完成，最终 Console 实时计数0错误/0警告，git diff --check 通过。未进入 PlayMode、未重新构建或安装包；ADB 无已连接设备，无法声称完成真机旋转验证。手机现有包不会随工程设置自动更新，需重新打包安装后验证两种横屏及系统旋转锁开启/关闭的情况。
