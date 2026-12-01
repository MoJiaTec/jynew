# jynew → Unity 2022.3.62f3c1 适配记录

- 仓库：`/Volumes/SSD/projects/mine/jynew`，分支 `unity-2022.3`（基于 `main` @ 773f3e764）
- Unity 工程：`jyx2/`；编辑器：`/Volumes/SSD/unity/2022.3.62f3c1`
- 目标：Windows / Android / macOS / iOS 全平台；本阶段重点验证 macOS 与 iOS
- 构建产物：`/Volumes/SSD/projects/mine/jynew-builds/`（mac、ios-sim、ios-sim-jyx2、ios-device、ios-device-jyx2、android、verify 截图与日志）
- 提交：共 4 次，均在 `unity-2022.3` 分支，工作区干净（详见 `git log`）
  - `6ba4a5261` Unity 2022.3 首次导入的自动升级产物
  - `6b7d4d87d` 人工适配（xLua 重编、编译修复、命令行构建、自动化）
  - `7c62ddf87` JYX2 随包、构建脚本修正、Android manifest 修复
  - 第 4 次：iOS 带 JYX2 的模拟器包与真机包验证记录（无新增源码改动）
- 最后更新：2026-12-01 14:15

## 当前进度

| 项 | 状态 | 说明 |
|---|---|---|
| 工程升级到 2022.3 / 编译清零 | ✅ | 0 个 `error CS` |
| xLua 原生库重编 | ✅ | mac 通用（x86_64+arm64）、iOS arm64+模拟器 x86_64、无 bitcode；导出符号与原库一致；ctypes 实测 lib version 105 / Lua 5.3 |
| 命令行构建入口 | ✅ | `Tools/build/jynew_build.sh`（两步：生成 xLua → 出包） |
| macOS 构建 | ✅ | `jyxOSXBuild-20261130.app` 1901MB，universal；xLua / IFix 注入成功 |
| macOS 运行 | ✅ | 自动进入《渡城残魂传》主菜单，主菜单截图已拿到、日志 0 异常；xLua 热修复生效 |
| iOS 模拟器构建 + 运行 | ✅ | `BUILD SUCCEEDED`；iPhone 15 模拟器安装运行，主菜单渲染正常，IL2CPP 下 xLua 热修复生效 |
| iOS device 编译链接校验 | ✅ | Release/arm64，`BUILD SUCCEEDED`，bundle id `com.tianpeng.jynew`，min iOS 12.0，xLua 静态链接 |
| iOS 真机签名安装 + 运行 | ✅ | iPhone 12 Pro Max（iOS 18.7）自动签名成功、已安装并启动；日志无异常，进入 `70_xiaoxiamiju` 游戏场景 |
| iOS 带 JYX2 的模拟器包 | ✅ | `native_mods.txt = jyx2,sample,xiastart_roguelike`，模拟器截图确认 3 个入口 |
| iOS 带 JYX2 的真机包 | ✅ | 真机截图确认 3 个入口、JYX2 高亮可启动 |
| Android APK 构建 | ✅ | 1.1G，arm64-v8a + armeabi-v7a，libxlua.so 64KB 页对齐；Unity keystore 签名有效 |
| Android 实机运行 | ⏳ 未做 | 只做了构建/签名校验，见待办 2 |
| Windows 构建 | ❌ 本机不可行 | 未安装 `WindowsStandaloneSupport` 模块，见待办 1 |
| JYX2 随包参数 | ✅ | `--extra-native-mods JYX2` 已在 mac / iOS 模拟器 / iOS 真机三个包上验证，不改上游 `IsNativeMod: 0` 默认值 |
| 构建脚本产物路径 | ✅ | 已修正为 `$DERIVED/Products`，`--xcodebuild` 不再误报退出码 1 |

## 为什么早期 iOS 包只有 2 个 MOD 入口

模组管理器列表严格由包内 `Data/Raw/native_mods.txt` 驱动（`GameModNative.LoadMods()` 逐个读 `{id}.xml`，无 iOS 平台过滤）。上游 `Assets/Mods/JYX2/ModSetting.asset` 是 `IsNativeMod: 0`，默认只随包 `sample` 与 `xiastart_roguelike`。11-30 的 iOS 包都在这套参数实现之前构建，所以只有 2 项；macOS 与 12-01 的 iOS 包带了 `--extra-native-mods JYX2`，变成 3 项。注意 `ModBuild/iOS` 里其实一直会生成 `jyx2_mod`/`jyx2_maps` 的 AB 包，只是默认没拷进 StreamingAssets。

## 验证产物与证据

| 产物 | 路径 |
|---|---|
| macOS app | `jynew-builds/mac/jyxOSXBuild-20261130.app` |
| macOS 主菜单截图 | `jynew-builds/verify/mac3/04_0_MainMenu.png` |
| iOS 模拟器 app（原始 2 MOD） | `jynew-builds/ios-sim/build/Products/Debug-iphonesimulator/ProductName.app` |
| iOS 模拟器主菜单截图 | `jynew-builds/verify/ios-sim/ios_02_mainmenu.png` |
| iOS 模拟器 app（3 MOD） | `jynew-builds/ios-sim-jyx2/build/Products/Debug-iphonesimulator/ProductName.app`（2.0G） |
| iOS 模拟器模组管理器截图 | `jynew-builds/verify/ios-sim-jyx2/modlist2.png` |
| iOS device app（arm64，无签名） | `jynew-builds/ios-device/build/Products/Release-iphoneos/ProductName.app` |
| iOS 真机 app（已签名，3 MOD） | `jynew-builds/ios-device-jyx2/build/Products/Debug-iphoneos/ProductName.app`（1.8G） |
| 真机模组管理器截图 | `jynew-builds/verify/ios-device-jyx2/shots/01_0_Init_small.jpg` |
| 真机运行日志 | `jynew-builds/verify/ios-device-jyx2/launch.log` |
| Android APK | `jynew-builds/android/jynew-Android-20261130.apk` |
| 构建日志 | `jyx2/Logs/build_{mac,ios,android}_*_*.log` |

关键证据：
- 真机签名：`codesign -dv` → `Identifier=com.tianpeng.jynew`、`TeamIdentifier=NDGM6U9L8W`；`embedded.mobileprovision` 的 `ProvisionedDevices` 含 `00008101-001A6DD81483001E`。
- 真机运行：`Launched application with com.tianpeng.jynew` → `Scene 0_MainMenu is loaded` → `Scene 70_xiaoxiamiju is loaded`，日志 0 异常。
- 真机模组管理器截图可见 3 项：`[原生]金庸群侠传3D重制版(jyx2)`（高亮）、`[原生]渡城残魂传(sample)`、`[原生]无限肉鸽武侠DEMO(xiastart_roguelike)`；右侧详情 `打包平台: iOS`、`匹配客户端版本: 20261201`。
- iOS 模拟器（11-30）：`LUA: lua hot fix 生效：CS.GameMainMenu.OnCreate called!`
- Android APK：`apksigner verify` → `Signer #1 certificate DN: C=CN, O=jynew`
- iPhone 12 Pro Max 上画面为正常横屏；模拟器截图是横屏内容在竖屏 framebuffer 上的旋转显示（工程 `defaultScreenOrientation: 4`、只允许左右横屏），不是缺陷。

## 剩余待办（按优先级）

1. **Windows 构建**：本机只装了 `AndroidPlayer` 与 `iOSSupport`。需先用 Unity Hub 给 2022.3.62f3c1 安装 Windows Standalone Build Support，再跑 `Tools/build/jynew_build.sh windows <out>`。注意 `Assets/Plugins/x86/xlua.dll`、`x86_64/xlua.dll` 仍是上游二进制，未像 mac/iOS 那样重编。
2. **Android 实机运行**：目前只验证到出包+签名；arm64 `libxlua.so` 的 PT_LOAD `p_align=0x10000`（64KB），满足 Android 15+ 的 16KB 页要求，无需重编。
3. **清理备份**：`/Volumes/SSD/projects/mine/jynew-trash/XLuaGen-*` 是历次构建前移走的旧 xLua 绑定，可删除。
4. **非阻塞遗留（上游即存在，非本次升级引入）**：`GPUInstancer` 付费插件不在仓库导致相关 shader 报错；`MTE/URP` shader 在内置管线下无效；Steam 创意工坊仅 Standalone 可用；Lua 日志 `Jyx2Configs/*Helper载入失败` 待确认是否上游正常现象；Gradle 提示 AGP 7.4.2 对 compileSdk 35 未经测试（仅警告）。
5. **免费 Personal Team 签名有效期**：描述文件 7 天、设备数量受限，过期后重新跑一次带 `-allowProvisioningUpdates` 的 xcodebuild 即可。

## 本次改动清单

**依赖/设置**
- `Packages/manifest.json`：升级到 2022.3 兼容版本；移除未使用的 ads、analytics、purchasing、quicksearch、collab-proxy。
- `ProjectSettings`：编辑器自动升级（iOS 最低版本 11.0→12.0），以及构建时写入的 Team / Bundle Id / SDK / keystore。

**编译修复**
- 删除 `BagUIPanel.cs` 的 `using UnityEngine.Purchasing`、`Jyx2ItemUI.cs` 的 `using Steamworks.Ugc`（iOS/Android 下 Facepunch dll 不可用）。
- `Jyx2ModTool.cs` 的 `ToHashSet` 与 Odin 扩展冲突 → `new HashSet<string>(...)`。
- API Updater 自动修改：`ES3Prefab.cs`、`ES3Type_RenderTexture.cs`、`XLua/Src/Editor/Hotfix.cs`、`JynewBuildTools.cs`（`OSArchitecture`）。
- `New UI Widgets` 的 `StyleText.cs`、`StyleFast.cs`：2022.2+ 改用 `LegacyRuntime.ttf`。

**xLua**
- `XLua/Src/Editor/Generator.cs`：生成绑定时过滤 ref struct（`Span<T>`）参数/返回值/字段/属性。
- `Plugins/xlua.bundle`、`Plugins/iOS/libxlua.a`：用 `Tools/xlua-native/build_apple.sh` 从 Tencent/xLua 源码重编（需 `XLUA_SRC`；cmake/ninja 装在 `/Volumes/SSD/projects/mine/.buildtools`）。

**IFix**
- `IFix/Editor/Configure.cs`：`GetTypes()` → 容错的 `GetLoadableTypes()`。

**Android**
- `Plugins/Android/AndroidManifest.xml`：给 `PrivacyActivity` / `UnityPlayerActivity` 补 `android:exported="true"`（targetSdk 35 下 manifest merger 强制要求，否则 `processReleaseManifest` 失败）。

**构建流程**
- `Editor/JynewBuilder.cs`：Unity 2022 在脚本重载挂起时拒绝出包 → 菜单打包改为跨重载分步（`SessionState` 续跑）；新增 `BuildTo()`、`GenerateXLua()`；首次 clone 自动创建 `StreamingAssets`；构建失败返回 false。新增静态 `ExtraNativeModIds`，让命令行可把上游 `IsNativeMod=0` 的 MOD（如 JYX2）按需随包，**不改上游 asset 默认值**。
- `Editor/JynewBuildTools.cs`：新增 `GenerateXLuaFromCommandLine`、`BuildFromCommandLine`（`-jynewPlatform/-jynewOutput/-jynewDev/-jynewIosSdk/-jynewTeamId/-jynewBundleId/-jynewExtraNativeMods`）。
- `Tools/build/jynew_build.sh`：两步命令行构建；`--dev`、`--ios-sdk`、`--xcodebuild`、`--extra-native-mods`；`JYNEW_PROJECT` 覆盖工程路径；adb watchdog 覆盖所有平台；device 带 Team ID 时改用自动签名，否则无签名编译校验；产物路径 `$DERIVED/Products`。
- **每次构建前清理生成缓存**：移走 `Assets/XLua/Gen` 到同盘 `jynew-trash/`，并删除 `Library/ScriptAssemblies/Assembly-CSharp.dll` 强制从源码重编译。原因见下方。

**验证辅助**
- `Scripts/GameCore/JynewAutomation.cs`：仅在显式传参或环境变量时启用；自动进入指定原生 MOD，用 `DelayType.Realtime` 计时（主菜单弹窗会把 `timeScale` 置 0），游戏内截图。iOS 真机通过 `DEVICECTL_CHILD_JYNEW_SCREENSHOT_DIR` 传参，截图落在 app 沙盒 `Documents/`，用 `devicectl device copy from` 取回。

## 已知机制与本机环境坑

- **IFix 注入污染 xLua 绑定（已用构建脚本规避）**：IFix 在每次构建后往 `Assembly-CSharp.dll` 注入 `IFix.ILFixDynamicMethodWrapper` 等类型；xLua 生成器扫描程序集会把它写进 `DelegatesGensBridge.cs`，而下次从源码重编译时该类型不存在 → `error CS0234`。只在**连续多次构建 / 切换平台**后出现。不要手动保留旧的 `Assets/XLua/Gen`。
- **iOS 自动签名必须用具体设备 destination**：用 `-destination 'generic/platform=iOS'` 会报 `No Accounts` / `No profiles for 'com.tianpeng.jynew'`（11-30 失败）。改成 `-destination 'platform=iOS,id=<UDID>' -allowProvisioningUpdates DEVELOPMENT_TEAM=NDGM6U9L8W CODE_SIGN_STYLE=Automatic` 后 Xcode 会针对该设备生成描述文件并成功签名。Xcode 账号 `zilong_pifu@hotmail.com`（免费 Personal Team）已在 `~/Library/Preferences/com.apple.dt.Xcode.plist` 的 `IDEProvisioningTeams` 中，无需 GUI 登录。
- **真机部署（Xcode 15+ CoreDevice）**：`xcrun devicectl device install app --device <UDID> <.app>`；`xcrun devicectl device process launch --device <UDID> --console --terminate-existing <bundleId>`（环境变量用 `DEVICECTL_CHILD_` 前缀）；`xcrun devicectl device copy from --device <UDID> --domain-type appDataContainer --domain-identifier <bundleId> --source Documents/shots --destination <local>`。命令每次会打印 `No provider was found`，那是 devicectl 的无害警告。
- **Android Gradle**：`AndroidTargetSdkVersion: 0`（取最高，实际 compileSdk 35）；AGP 7.4.2；keystore 为工程内 `jyx2.keystore`，密码 `123456`；`AndroidTargetArchitectures: 3`（ARMv7+ARM64）。
- **Unity 启动时 Android 模块会拉起自带 adb 做设备探测**，该 adb 可能永远起不来并挂住编辑器主线程。watchdog 会清理"Unity 自带 SDK 路径下、且未监听 5037"的 adb。
- **截图权限**：macOS 无屏幕录制权限，系统 `screencapture` 失败 → 用游戏内截图。iOS 模拟器的 `simctl io screenshot` 只能写 `/tmp` 或 `~/Library/Caches`（写 `/Volumes/SSD` 报 NSCocoaErrorDomain 513），截图后 `cp` 回产物目录。真机直接用 app 内截图 + `devicectl copy from`。
- **不要直接把 macOS 包的 `jyx2_*` AB 文件拷进 iOS 包**：AssetBundle 平台相关（iOS 用 ASTC 纹理压缩），跨拷会加载失败；必须用 iOS target 重新构建。
- **安全删除机制**会拦截一次删除 50 个以上文件的操作；跨卷 `mv` 失败（`/tmp` 与 SSD 不同卷），所以 Gen 备份放在同盘 `jynew-trash`。
- **不要在构建运行时编辑仓库内的 `jynew_build.sh`**（bash 边读边执行）；需要时复制到 `/tmp` 再运行，并设置 `JYNEW_PROJECT`。
- 首次切换到 iOS / Android 平台需重新导入全部纹理（约 20 分钟）；之后增量构建：mac 约 7 分钟、Android 约 8 分钟、iOS 导出约 3–12 分钟、xcodebuild 约 6–11 分钟。

## 常用命令

```bash
cd /Volumes/SSD/projects/mine/jynew/jyx2

# 各平台（单独跑，Unity 工程不能并发）
Tools/build/jynew_build.sh mac     /Volumes/SSD/projects/mine/jynew-builds/mac
Tools/build/jynew_build.sh android /Volumes/SSD/projects/mine/jynew-builds/android
Tools/build/jynew_build.sh ios     /Volumes/SSD/projects/mine/jynew-builds/ios-sim --ios-sdk simulator --dev --xcodebuild
Tools/build/jynew_build.sh windows /Volumes/SSD/projects/mine/jynew-builds/win64   # 需先装模块

# 把上游默认不随包的 JYX2 也打进去（不改 asset）
Tools/build/jynew_build.sh ios /Volumes/SSD/projects/mine/jynew-builds/ios-sim-jyx2 \
  --ios-sdk simulator --dev --xcodebuild --extra-native-mods JYX2

# 真机：Unity 导出 device 工程（带 JYX2），再用具体设备 UDID 自动签名编译
JYNEW_APPLE_TEAM_ID=NDGM6U9L8W JYNEW_IOS_BUNDLE_ID=com.tianpeng.jynew \
  Tools/build/jynew_build.sh ios /Volumes/SSD/projects/mine/jynew-builds/ios-device-jyx2 \
  --ios-sdk device --extra-native-mods JYX2
cd /Volumes/SSD/projects/mine/jynew-builds/ios-device-jyx2
xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug \
  -destination 'platform=iOS,id=00008101-001A6DD81483001E' -derivedDataPath build \
  -allowProvisioningUpdates DEVELOPMENT_TEAM=NDGM6U9L8W CODE_SIGN_STYLE=Automatic build
xcrun devicectl device install app --device 00008101-001A6DD81483001E \
  build/Products/Debug-iphoneos/ProductName.app
DEVICECTL_CHILD_JYNEW_SCREENSHOT_DIR=shots DEVICECTL_CHILD_JYNEW_SCREENSHOT_DELAY=25 \
  xcrun devicectl device process launch --device 00008101-001A6DD81483001E \
  --console --terminate-existing com.tianpeng.jynew

# macOS 自动进入 MOD 并截图
APP=/Volumes/SSD/projects/mine/jynew-builds/mac/jyxOSXBuild-20261130.app
"$APP/Contents/MacOS/群侠传启动" -screen-fullscreen 0 -jynewAutoLaunch sample \
  -jynewScreenshotDir /path/to/shots -jynewScreenshotDelay 18 -logFile /path/to/shots/Player.log

# iOS 模拟器运行与截图
xcrun simctl boot DF5899AD-1DB0-4B73-A6B4-0F469E2750D9
xcrun simctl install booted <ProductName.app>
SIMCTL_CHILD_JYNEW_AUTO_LAUNCH=sample xcrun simctl launch --console booted com.tianpeng.jynew
xcrun simctl io booted screenshot /tmp/shot.png && cp /tmp/shot.png /path/to/verify/
```
