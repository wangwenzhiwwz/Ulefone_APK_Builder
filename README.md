# Ulefone_APK_Builder

一款面向门店展示设备的 Windows 批量 APK 生成工具。导入产品图片后，可以为每个型号自动生成独立名称、品牌图标、安装包名和屏幕方向的 Android 展示应用。

![主界面](docs/interface.png)

## 主要功能

- 一次选择多张图片，或导入整个文件夹
- 支持把图片直接拖入窗口
- 从常见设计文件名中识别产品名称和图片分辨率
- 切换图片时同步更新 APP 名称和设备预览
- 每个产品可独立选择 Ulefone 或 RugOne 品牌图标
- 手机图片锁定竖屏，平板横屏并支持 180° 翻转
- 按原始图片比例模拟手机或平板最终显示效果
- 批量校验名称、品牌、方向和输出目录
- 精简操作栏，仅保留能够直接完成任务的有效按钮
- 单个任务失败不会中断其他 APK 的生成
- 实时显示总体进度、当前产品、已用时间和预计剩余时间
- 生成的展示应用保持常亮、沉浸式全屏且不申请网络权限
- Windows 11 风格界面，支持窗口缩放、拖动和高分辨率显示

### 生成进度

![生成进度与预计剩余时间](docs/build-progress.png)

倒计时会在生成开始时给出初始估算，并在每个 APK 完成后根据当前电脑的实际构建速度自动校准。

## 文件名识别

工具支持设计团队常用的命名方式，例如：

```text
1.Xever 8-1080×2352.jpg
2.RugKing 5 Pro-1080×2412.jpg
6.Tab A12 Pro-2400×1552.jpg
13.Armor 27T Pro+-1080×2412.jpg
```

序号、分辨率和扩展名会被自动移除，APP 名称分别识别为 `Xever 8`、`RugKing 5 Pro`、`Tab A12 Pro` 和 `Armor 27T Pro+`。

## 编译 Windows 程序

要求：

- Windows 10/11 x64
- .NET 8 SDK

```powershell
dotnet publish .\ApkBuilder.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true
```

发布目录会自动包含 `logos` 和 `template`。正式应用图标已嵌入 EXE 和程序界面。

## 生成 Android APK 所需环境

运行时需要在程序旁放置以下目录：

```text
Ulefone_APK_Builder.exe
android-tools/
  gradle/
  jdk/
  sdk/
logos/
template/
```

推荐使用：

- JDK 17
- Gradle 8.9
- Android SDK Platform 35
- Android Build Tools 35.0.0

第三方 Android SDK、JDK 和 Gradle 二进制文件不提交到仓库。程序也支持通过 `ULEFONE_MAVEN_REPO` 环境变量指定离线 Maven 仓库。

## 生成应用说明

Android 模板只包含一个展示页面和一张产品图片。默认 APK 使用 Android 调试证书签名，适合门店展示机侧载安装；如果要分发到应用商店，请改用私有正式签名。

## 开源协议

源代码采用 [MIT License](LICENSE)。Ulefone 和 RugOne 的名称及品牌标志归各自权利人所有，仓库中的品牌资源仅作为本工具的预设素材使用。
