# 轮回online 手机原生原型

## 0.10.1 区服配置

安装包：[LunhuiOnline-Prototype.apk](Builds/Android/LunhuiOnline-Prototype.apk)，Android 8+ / ARM64。APK 为本地构建产物，不再纳入 Git（`Builds/` 已在 `.gitignore` 中），构建方法见下文"Android 构建"。

登录首屏的区服按钮、账号登录页及设置页均可选择区服、修改 WebSocket 地址。IP、端口和路径都可修改，配置保存在手机上，无需重新打包。首次默认公司区服；升级前填写过的其他地址会保留在自定义区服。

| 区服 | 初始地址 |
| --- | --- |
| 公司区服 | `ws://192.168.74.47:9200` |
| 家里区服 | `ws://192.168.31.169:10100/websocket` |
| 自定义 | 自行填写 `ws://` 或 `wss://` 地址 |

家里区服沿用之前的端口与路径，IP 为当前电脑局域网地址；电脑 IP 变化时在页面修改。手机需能访问对应局域网，不能将电脑地址填成 `127.0.0.1`。设置中“保存配置”仅更改下次登录选择，当前连接及自动重连仍使用原地址；“保存并切服登录”退出当前会话并打开新登录页，不会自动向另一个区服发送密码。不同地址是否共用角色由后端数据库决定。

本版验证：52 项区服交互检查、1280×720 与 1920×864 共 8 张截图检查通过；家里地址 WebSocket 握手成功，公司地址在当前家庭网络下超时，待公司网络验证。区服检查入口为 `Lunhui.Prototype.PrototypeValidation.RunBatch -lunhuiServersOnly`。APK 版本码 13，74,916,119 字节，通过 APK v2 签名校验，SHA-256 为 `E1BDD7E2426667D3D4B1AA6FA641F1D091D97406E55662BC1681C13D53081ACC`，尚未进行本版 Android 真机安装验证。

以下为历史版本记录。

## 0.9 ioGame 账号接入版

已接入 ioGame 官方 Unity/C# SDK：真实账号注册、密码登录、服务器角色读取、错误提示、心跳、超时和重新登录。首屏点击“账号登录”；本机后端默认 `ws://192.168.31.169:10100/websocket`，手机需与电脑处于同一局域网，可以修改连接地址。

当前安装包：[LunhuiOnline-Prototype-0.9.0.apk](Builds/Android/LunhuiOnline-Prototype-0.9.0.apk)，Android 8+ / ARM64。已通过 20 项实际联网与账号界面检查，以及原有 136 项交互回归和 52 张横屏截图检查；尚未在实体手机安装验收。

服务器角色与本地冒险缓存隔离。本地战斗和奖励仍为试玩逻辑，尚未实现多人同步或服务器战斗结算。具体路由、协议、连接方法和验收入口见 [SDK 接入说明](../docs/unity-prototype/IOGAME_UNITY_SDK.md)。

## 0.6 历史版本说明

最新安装包：[LunhuiOnline-CustomBossPrototype.apk](Builds/Android/LunhuiOnline-CustomBossPrototype.apk)，Android 8+ / ARM64，版本 0.6.0。上一版 APK 仍单独保留。

这一版加入真实的本地战斗结算：敌人追击、攻击范围预警、普攻与技能伤害、闪避无敌窗口、回春、宠物协战、死亡返回、经验升级及材料奖励。樱花小镇、晚照枫林和晴岚海岸扩展至约 64 x 131 米，沿路有回忆收集、守卫、宝箱和通往下一张地图的出口。前三张地图每张可收集三份回忆，旧三张场景也保留了战斗与收集入口。

手机镜头支持单指拖动旋转、双指缩放、缩放按钮与归位。打开装备、宠物等页面后返回会保留探索位置；地图和弹窗暂停战斗。观景模式隐藏 HUD，可转动和缩放镜头，不保存照片。新增三职业女性外观选择、裙摆与服装配色。樱花与枫叶采用透明枝叶纹理、飘落粒子；海岸有动态水面与泡沫。

为缩短原型前期等待，宠物培养从 1 级开放，装备加品从 3 级开放，附魔从 8 级开放；不再沿用旧网页游戏的 25/35/65 级门槛。装备页与战斗共用基础攻击公式。

验证记录：[JourneyValidationFinal2](Artifacts/JourneyValidationFinal2/validation.json)，44 张横屏截图、50 项交互检查通过。编辑器检查包括实时更新路径上的伤害结算、冷却、防御/回血、收集防重、存档、地图边界与双指输入；不代表 Android 真机帧率或联网能力。美术仍为半写实人物和程序化环境，裙摆与装备存在个别动作穿插，水面、面部和战斗表现仍是原型水平；尚未接入多人服务器。

本目录是本地 Unity/Tuanjie 可交互原型工程，用于验证页面、触控布局、场景表现和本地玩法流程。0.6 增加连击回归检查和可替换的 ioGame 网络会话边界；0.5 的连击倍率、成功操作触觉反馈、五种 Boss 专项验证和移动端场景优化继续保留。已生成 Android ARM64 测试 APK，尚未接通 Java/ioGame 多人服务，未生成 iOS 安装包。

0.2 美术版加入了带服装、头发和动画的三职业人物与情花、两只带动画的素材宠物、六个可切换的 3D 环境及世界地图缩略图。宠物页可以拖动旋转查看模型。当前人物偏半写实，宠物与环境仍有明显低面数原型风格，尚未达到最终写实美术标准。资源来源与实现边界见 [美术说明](../docs/unity-prototype/ART_IMPLEMENTATION.md)。

## 当前编辑器

当前机器安装的是团结引擎 `2022.3.62t14`，编辑器路径：

```text
C:/Program Files/Tuanjie/Hub/Editor/2022.3.62t14/Editor/Tuanjie.exe
```

工程暂时采用内置渲染管线和 UGUI，使用现有可运行工具验证原型。设计中的 Unity 6 LTS + URP 是后续正式工程方向，尚未在本工程安装或迁移；不应把本目录描述为已完成的 Unity 6 URP 游戏。

已为该编辑器安装匹配的 Android Build Support。Android 工具链位于本工程 `Artifacts/AndroidToolchain`：OpenJDK 17.0.17、NDK r23b (23.1.7779620)、SDK API 35、Build Tools 34.0.0、Command-line Tools 6.0。该目录不提交 Git，现有 Java 21 后端环境不变。iOS 需要 Mac、Xcode、签名和真实 iPhone 验收。

## 在编辑器运行

1. 用上述编辑器打开 `unity-client`，等待脚本和字体导入完成。
2. 执行 `Lunhui > Setup Mobile Prototype`，生成或更新 `Assets/_Game/Scenes/Boot.unity`。
3. 打开 Boot 场景并进入 Play Mode。运行时由 `PrototypeApp` 创建场景与界面。
4. 使用横屏 Game View 检查交互。1280 x 720 和 1920 x 864 是布局验证尺寸，不是手机性能认证。

设置工具将产品名设为“轮回online”，允许横屏左右旋转，并把 Boot 设为构建场景。已有 Boot 中的 `PrototypeApp` 不会被重复创建。编辑器输入只用于调试；发行目标仍为手机原生客户端。

## 编辑器自动化

从仓库根目录在 PowerShell 运行一次场景设置：

```powershell
& "C:/Program Files/Tuanjie/Hub/Editor/2022.3.62t14/Editor/Tuanjie.exe" -batchmode -quit -projectPath "C:/deye-6.4/agent-mmo/unity-client" -executeMethod Lunhui.Prototype.PrototypeSetup.CreateProject -logFile "C:/deye-6.4/agent-mmo/unity-client/setup.log"
```

自动截图菜单为 `Lunhui > Validate Mobile UI Screenshots`。工具进入 Play Mode，打开八个基础页面、六个场景和两种宠物，在两种横屏尺寸下保存 32 张 PNG 与 `validation.json`。验证还会执行本地交互回归：确认/取消养成、装备等级门槛、宝宝出战与培养、盟会捐献、六宝山预览、摇杆释放、昵称校验、地图切换、模型存在和存档隔离。宠物预览区域单独进行像素检查，防止背景正常但模型不可见。

需要编辑器可用的图形环境；自动化入口会在完成后退出，因此不要传 `-quit` 或 `-nographics`。先关闭已打开的同一工程，避免项目锁冲突。

```powershell
& "C:/Program Files/Tuanjie/Hub/Editor/2022.3.62t14/Editor/Tuanjie.exe" -projectPath "C:/deye-6.4/agent-mmo/unity-client" -executeMethod Lunhui.Prototype.PrototypeValidation.RunBatch -lunhuiValidationOutput "C:/deye-6.4/agent-mmo/unity-client/Artifacts/UIValidation" -logFile "C:/deye-6.4/agent-mmo/unity-client/validation.log"
```

自动检查覆盖页面能打开、Canvas 存在、截图非单色、输出尺寸正确、交互状态正确，以及捕获运行时错误日志。美术版完整结果位于 `Artifacts/ArtValidationFinal/validation.json`；宠物朝向的补充验证位于 `Artifacts/PetValidationFinal/validation.json`。仍需在真实 Android 手机上查看触控、文字、发热和性能；截图成功不能代替真机测试。工具使用编辑器内部 Game View API，升级编辑器后须重新验证。

## Android 构建

当前机器直接在 PowerShell 执行：

```powershell
& .\unity-client\Build-Android.ps1
```

脚本支持 `-EditorPath`、`-SdkPath`、`-NdkPath`、`-JdkPath`、`-BuildProjectPath` 参数，默认使用上述本机编辑器及工程工具目录。通过 `LUNHUI_ANDROID_SDK`、`LUNHUI_ANDROID_NDK`、`LUNHUI_ANDROID_JDK` 将路径传给构建入口，只等待本次编辑器进程结束，并拒绝把之前生成的 APK 报为本次成功。主工程正打开时可先执行 `Prepare-ArtBuild.ps1`，再指定 `-BuildProjectPath .\unity-client\Artifacts\ArtBuildWorkspace` 使用独立工程构建。

也可执行菜单 `Lunhui > Build Android APK`，或使用 batch 入口：

```text
Lunhui.Prototype.PrototypeSetup.BuildAndroid
```

输出为 `Builds/Android/LunhuiOnline-Prototype.apk`，ARM64/IL2CPP 开发包，最低 Android 8.0 (API 26)，目标 API 35，包名 `com.lunhui.prototype`。采用 Android debug 签名，供本地安装测试；发行签名、AAB、商店提交、热更新与正式服务器连接均另行处理。

旧美术版安装包为 [LunhuiOnline-ArtPrototype.apk](Builds/Android/LunhuiOnline-ArtPrototype.apk)，版本 `0.2.0`（versionCode `2`），大小 51.3 MiB（53,825,881 字节）。包含人物、两只动画宠物和六个可切换环境。该旧版通过 APK v2 签名与 ZIP 对齐校验，以及编辑器 32 张完整截图、4 张宠物补充截图和 28 项交互检查。完整哈希与构建信息见 [0.2 构建记录](Builds/Android/LunhuiOnline-ArtPrototype.build.json)。旧 0.1 几何体原型包仍保留为 `LunhuiOnline-Prototype.apk`。

工具链下载时已用 Google 官方 `repository2-1.xml` 核验三个腾讯镜像压缩包的 SHA-1：NDK `6e3fb50022c611a2b13d02f5de5c21cc7206a298`，Command-line Tools `3098050fb2bdc7cc8a07bdef4dd13035f9f78d2a`，Build Tools `62cfde1b6fcc3ad12a4d2ba1b537e752768bfd47`。OpenJDK 压缩包的 SHA-256 与团结官方文件名中的哈希一致。

官方 Maven 源在本机出现 TLS 中断，因此 `Assets/Plugins/Android/settingsTemplate.gradle` 优先使用阿里云 Google/Public 镜像，并保留官方源回退。`PrototypeShaderVariants` 已为美术版保留法线贴图与头发透明裁切，以及阴影、雾、自发光和预乘透明；增加其他材质贴图功能时仍须同步检查该裁剪列表。

## 真机验收边界

Android 中档参考骁龙 778G 级 6 GB，目标 30 FPS、P95 不高于 40 ms；高档参考骁龙 8 Gen 2 级 8 GB，可选 60 FPS、P95 不高于 20 ms。iPhone 13 独立验收。

这些是拟议目标，没有已通过的性能数据。至少测 30 分钟热稳定、四指输入与焦点取消、来电、切后台、杀进程、Wi-Fi/蜂窝切换和屏幕安全区。编辑器截图不能证明真机性能或四台手机联网能力。

产品和技术设计见 [原型设计](../docs/unity-prototype/PROTOTYPE_DESIGN.md)、[实施方案](../docs/unity-prototype/UNITY_IMPLEMENTATION.md) 与 [ioGame 对接路线](../docs/unity-prototype/IOGAME_INTEGRATION_ROADMAP.md)。字体授权见 [OFL.txt](Assets/_Game/Resources/Fonts/OFL.txt)。
