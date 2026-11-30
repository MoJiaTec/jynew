# jynew → Unity 2022.3.62f3c1 适配记录

- 仓库：`/Volumes/SSD/projects/mine/jynew`，分支 `unity-2022.3`（基于 `main` @ 773f3e764），**改动尚未 commit**
- Unity 工程：`jyx2/`；编辑器：`/Volumes/SSD/unity/2022.3.62f3c1`（已装 Mac/iOS/Android 模块）
- 目标：Windows / Android / macOS / iOS 全平台；本阶段只验证 macOS 与 iOS
- 构建产物：`/Volumes/SSD/projects/mine/jynew-builds/`（mac、ios-sim、verify 截图与日志）
- 最后更新：2026-11-30

## 当前进度

| 项 | 状态 | 说明 |
|---|---|---|
| 工程升级到 2022.3 / 编译清零 | ✅ | 0 个 `error CS` |
| xLua 原生库重编 | ✅ | mac 通用（x86_64+arm64）、iOS arm64+模拟器 x86_64、无 bitcode；导出符号 527 个与原库一致；ctypes 实测 lib version 105 / Lua 5.3 |
| 命令行构建入口 | ✅ | `Tools/build/jynew_build.sh`（两步：生成 xLua → 出包） |
| macOS 构建 | ✅ | `jyxOSXBuild-20261130.app` 1.5G，universal；xLua 热补丁注入、IFix 注入成功 |
| macOS 运行 | ✅（部分） | Metal 正常、无异常；自动进入《渡城残魂传》主菜单，Lua 热修复生效；已有 Init/GameStart/MOD 管理器截图，**主菜单截图未拿到**（见待办 1） |
| iOS 模拟器构建 | ✅ | Unity 导出 + `xcodebuild` **BUILD SUCCEEDED**；产物 `jynew-builds/ios-sim/build/Products/Debug-iphonesimulator/ProductName.app`（1.6G，x86_64，min iOS 12.0，xLua 已静态链接） |
| iOS 模拟器运行 | ⏳ 未做 | 见待办 2 |
| iOS 真机 | ⏳ 未做 | 见待办 3 |

## 待完成任务（按优先级）

1. **macOS 主菜单截图复验**：`JynewAutomation.cs` 已把延时改为 `DelayType.Realtime`（主菜单弹窗会把 `timeScale` 置 0，导致旧版计时不走），但**尚未用新包验证**。需重新构建 mac 后运行：
   ```bash
   APP=/Volumes/SSD/projects/mine/jynew-builds/mac/jyxOSXBuild-*.app
   "$APP/Contents/MacOS/群侠传启动" -screen-fullscreen 0 -jynewAutoLaunch sample \
     -jynewScreenshotDir /Volumes/SSD/projects/mine/jynew-builds/verify/mac3 -jynewScreenshotDelay 15 \
     -logFile /Volumes/SSD/projects/mine/jynew-builds/verify/mac3/Player.log
   ```
   注：当前进程没有“屏幕录制”权限，系统 `screencapture` 失败，只能用游戏内截图。
2. **iOS 模拟器安装运行**（2026-11-30 18:35 复核更正：iOS 包是 **Realtime 修复之后** 导出的 —— 修复 17:55:33，导出 `Assembly-CSharp.cpp` 18:27:19、xcodebuild 18:31，**不需要重新构建**；只有 macOS 包是旧代码，见待办 1）：
   ```bash
   xcrun simctl boot "iPhone 15"    # 已有 iOS 17/18/26 运行时
   xcrun simctl install booted <ProductName.app>
   SIMCTL_CHILD_JYNEW_AUTO_LAUNCH=sample xcrun simctl launch --console booted com.xiastart.wuxialaunch
   xcrun simctl io booted screenshot out.png   # 模拟器截图不需要屏幕录制权限
   ```
   重点检查：xLua 加载、StreamingAssets 读取（`UnityWebRequest` + `System.Uri`）、IL2CPP 裁剪（`link.xml`）、热补丁注入在 IL2CPP 下是否生效。
3. **iOS 真机**：本机是免费 Personal Team `NDGM6U9L8W`。工程 Team ID 是占位值 `XiaStart game`，Bundle Id `com.xiastart.wuxialaunch` 不能用于个人团队：
   ```bash
   JYNEW_APPLE_TEAM_ID=NDGM6U9L8W JYNEW_IOS_BUNDLE_ID=com.tianpeng.jynew \
     Tools/build/jynew_build.sh ios <out> --ios-sdk device --xcodebuild
   ```
   脚本的 `--xcodebuild` 目前对 device 是**无签名**编译校验；真机安装需去掉 `CODE_SIGNING_ALLOWED=NO` 并 `-allowProvisioningUpdates`。
4. **修复 `jynew_build.sh` 末尾产物路径**：`--derivedDataPath` 下实际是 `build/Products/...`（不是 `build/Build/Products`），导致脚本最后 `find` 报错、退出码为 1（构建本身成功）。
5. **JYX2（金庸群侠传 3D 重制版）随包**：上游 `Mods/JYX2/ModSetting.asset` 为 `IsNativeMod: 0`，默认包只含《渡城残魂传》和《无限肉鸽武侠》。计划加构建参数（如 `-jynewExtraNativeMods JYX2`），不改上游默认值。
6. **Windows / Android 验证**（本阶段未做）：Android 需确认 Unity 自带 SDK/NDK、keystore（密码在代码里是 123456）、`libxlua.so` 架构（arm64-v8a / 16KB page）；Windows 的 `xlua.dll` 未重编。
7. **提交改动**：确认后在 `unity-2022.3` 分支 commit。约 1300 个 `.meta`/`.mat` 是 Unity 2022 自动升级产生的序列化变化，建议单独一个 commit。
8. **非阻塞遗留**（上游即存在，非升级引入）：`GPUInstancer` 付费插件不在仓库导致相关 shader 报错；`MTE/URP` shader 在内置管线下无效；Steam 创意工坊仅 Standalone 可用；Lua 日志 `Jyx2Configs/*Helper载入失败` 待确认是否上游正常现象。

## 本次改动清单

**依赖/设置**
- `Packages/manifest.json`：升级到 2022.3 兼容版本（cinemachine 2.10.3、postprocessing 3.4.0、timeline 1.7.6、textmeshpro 3.0.9、newtonsoft 3.2.1 等）；移除未使用的 ads、analytics、purchasing、quicksearch、collab-proxy。
- `ProjectSettings`：编辑器自动升级（iOS 最低版本 11.0→12.0）。

**编译修复**
- `Scripts/UI/BagUIPanel.cs`：删除未使用的 `using UnityEngine.Purchasing`。
- `Scripts/UI/Jyx2ItemUI.cs`：删除未使用的 `using Steamworks.Ugc`（iOS/Android 下 Facepunch dll 不可用，会编译失败）。
- `Editor/BuildTools/Jyx2ModTool.cs`：`ToHashSet` 与 Odin 扩展冲突，改为 `new HashSet<string>(...)`。
- API Updater 自动修改：`ES3Prefab.cs`、`ES3Type_RenderTexture.cs`、`XLua/Src/Editor/Hotfix.cs`、`JynewBuildTools.cs`（`OSArchitecture`）。
- `New UI Widgets` 的 `StyleText.cs`、`StyleFast.cs`：2022.2+ 改用 `LegacyRuntime.ttf`（`Arial.ttf` 已不是内置字体）。

**xLua**
- `XLua/Src/Editor/Generator.cs`：生成绑定时过滤 ref struct（`Span<T>`/`ReadOnlySpan<T>`）参数、返回值、字段和属性（Unity 2022 的 `Object.InstantiateAsync`、`Transform`、`Resources` 等新增重载）。
- `Plugins/xlua.bundle`、`Plugins/iOS/libxlua.a`：用 `Tools/xlua-native/build_apple.sh` 从 Tencent/xLua 源码重编（需 `XLUA_SRC`；cmake/ninja 通过 pip 装在 `/Volumes/SSD/projects/mine/.buildtools`，因为 Intel + macOS 26 下 Homebrew 不可用）。

**IFix**
- `IFix/Editor/Configure.cs`：`GetTypes()` 改为容错的 `GetLoadableTypes()`，避免个别程序集 `ReflectionTypeLoadException` 导致整次注入中止。

**构建流程**
- `Editor/JynewBuilder.cs`：Unity 2022 在脚本重载挂起时拒绝出包（`A domain reload is pending`）。菜单打包改成跨重载的分步任务：切平台 → 生成 xLua → 出包（`SessionState` 续跑，菜单“取消挂起的打包任务”可中止）；新增 `BuildTo()`、`GenerateXLua()`；首次 clone 时自动创建 `StreamingAssets`；构建失败返回 false。
- `Editor/JynewBuildTools.cs`：新增 `GenerateXLuaFromCommandLine`、`BuildFromCommandLine`（参数 `-jynewPlatform/-jynewOutput/-jynewDev/-jynewIosSdk/-jynewTeamId/-jynewBundleId`）。
- `Tools/build/jynew_build.sh`：两步命令行构建，可选 `--xcodebuild`；内置 adb watchdog。

**验证辅助**
- `Scripts/GameCore/JynewAutomation.cs`：仅在显式传参（`-jynewAutoLaunch`、`-jynewScreenshotDir`、`-jynewScreenshotDelay`）或设置环境变量（`JYNEW_AUTO_LAUNCH` 等）时启用；自动进入指定原生 MOD，并在游戏内截图。

## 已知环境坑（本机）

- Unity 启动时 Android 模块会调用自带 `adb`，这个 adb 可能一直起不来，编辑器主线程会无限等待（日志停在 `Native extension for Android target not found`）。杀掉 adb 后立即恢复；`jynew_build.sh` 的 watchdog 会自动处理。
- 安全删除机制会拦截一次删除 50 个以上文件的操作；跨卷 `mv` 失败（`/tmp` 与 SSD 不在同一卷）。生成物 `Assets/XLua/Gen` 的旧版本已移到 `/Volumes/SSD/projects/mine/jynew-trash/`，可以删除。
- 不要在构建运行时编辑仓库内的 `jynew_build.sh`（bash 边读边执行）；需要时复制到 `/tmp` 再运行，并设置 `JYNEW_PROJECT`。
- 首次切换到 iOS 平台需要重新导入全部纹理，单次构建约 20 分钟。
