using System;
using System.Collections.Generic;
using CSObjectWrapEditor;
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Jyx2.MOD.ModV2;
using TMPro.EditorUtilities;
#if UNITY_STANDALONE_OSX
using UnityEditor.OSXStandalone;
#endif
using UnityEditor.SceneManagement;
using XNode;
using Tools = Jyx2.Middleware.Tools;


namespace Editor
{
    /// <summary>
    /// 一键打包工具
    ///
    /// 知大虾 20221203 重构代码
    ///
    /// </summary>
    public static class JynewBuildTools
    {
        [MenuItem("一键打包/Windows64")]
        private static void BuildWindows()
        {
            new JynewBuilder().Build(BuildTarget.StandaloneWindows64, "windowsbuild", "wuxia_launch.exe");
        }
        [MenuItem("一键打包/Windows64 Dev", false, 2000)]
        private static void BuildWindowsDev()
        {
            new JynewBuilder().Build(BuildTarget.StandaloneWindows64, "windowsbuild", "wuxia_launch.exe", BuildOptions.Development | BuildOptions.AllowDebugging);
        }
        [MenuItem("一键打包/Android")]
        private static void BuildAndroid()
        {
            string currentDate = DateTime.Now.ToString("yyyyMMdd");
            string apkName = $"jynew-Android-{currentDate}.apk";
            //动态设置keystore的密码
            PlayerSettings.Android.keystorePass = "123456";
            PlayerSettings.Android.keyaliasPass = "123456";
            new JynewBuilder().Build(BuildTarget.Android, "", apkName);
        }
        
        [MenuItem("一键打包/TapTap Android")]
        private static void BuildTapTapAndroid()
        {
            var currentDate = DateTime.Now.ToString("yyyyMMdd");
            var apkName = $"jynew-TapTap-Android-{currentDate}.apk";
            //动态设置keystore的密码
            PlayerSettings.Android.keystorePass = "123456";
            PlayerSettings.Android.keyaliasPass = "123456";
            if (!ReadyForTapBuild())
            {
                return;
            }
            new JynewBuilder().Build(BuildTarget.Android, "", apkName);
            RecoverAfterTapBuild();
        }

        /// 打TapTap包之前，将TapTap Sdk相关文件拷入工程，并进行相应配置
        private static bool ReadyForTapBuild()
        {
            const string paramsFile = "Assets/Resources/TAPTAP_BUILD_PARAMS.txt";
            if (!File.Exists(paramsFile))
            {
                Debug.LogError("Resources目录下没有Tap参数文件TAPTAP_BUILD_PARAMS.txt");
                return false;
            }
            
            const string tapDir = "TapSdkFiles/TapTap";
            if (!Directory.Exists(tapDir))
            {
                Debug.LogError("未找到Tap Sdk的 tap文件夹");
                return false;
            }

            const string pluginsDir = "TapSdkFiles/Plugins";
            if (!Directory.Exists(pluginsDir))
            {
                Debug.LogError("未找到Tap Sdk的 Plugins文件夹");
                return false;
            }
            
            CopyDirectory(tapDir, "Assets/TapTap");
            CopyDirectory(pluginsDir, "Assets/Plugins");
            
            // 增加Tap闪屏
            string[] logos = {"Assets/TapTapSlogan.png"};
            ChangeSplashLogo(logos);
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.backgroundColor = Color.black;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            
            // 增加宏
            PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, out var defines);
            if (!defines.Contains("DEVELOP_TAPTAP"))
            {
                var defineList = defines.ToList();
                defineList.Add("DEVELOP_TAPTAP");
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, defineList.ToArray());
            }
            
            AssetDatabase.Refresh();
            Debug.Log("打Tap包前的准备完成");
            
            return true;
        }

        /// 打TapTap包之后，将TapTap Sdk相关文件移出工程
        private static void RecoverAfterTapBuild()
        {
            // 删除宏
            PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, out var defines);
            if (defines.Contains("DEVELOP_TAPTAP"))
            {
                var defineList = defines.ToList();
                defineList.Remove("DEVELOP_TAPTAP");
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, defineList.ToArray());
            }
            // 删除文件
            const string paramsFile = "Assets/Resources/TAPTAP_BUILD_PARAMS.txt";
            if (File.Exists(paramsFile)) File.Delete(paramsFile);
            
            const string tapDir = "Assets/TapTap";
            if (Directory.Exists(tapDir)) Directory.Delete(tapDir, true);
            
            const string pluginsDir = "TapSdkFiles/Plugins";
            var files = Directory.GetFiles(pluginsDir);
            foreach (var file in files)
            {
                var dFile = $"Assets/Plugins/{Path.GetFileName(file)}";
                if (File.Exists(dFile)) File.Delete(dFile);
            }
            // 删除闪屏及文件
            PlayerSettings.SplashScreen.logos = null;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            
            AssetDatabase.Refresh();
            Debug.Log("Tap打包后工程恢复完成");
        }
        
        /// 文件夹拷贝
        private static void CopyDirectory(string sourceDirPath, string saveDirPath)
        {
            try
            {
                if (!Directory.Exists(saveDirPath))
                {
                    Directory.CreateDirectory(saveDirPath);
                }
                var files = Directory.GetFiles(sourceDirPath);
                foreach (var file in files)
                {
                    var pFilePath = Path.Combine(saveDirPath, Path.GetFileName(file));
                    File.Copy(file, pFilePath, true);
                }

                var dirs = Directory.GetDirectories(sourceDirPath);
                foreach (var dir in dirs)
                {
                    CopyDirectory(dir, Path.Combine(saveDirPath, Path.GetFileName(dir)));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("拷贝文件出错：" + ex);
            }
        }
        
        // 改闪屏，将闪屏图片按顺序组成数组，然后传入
        private static void ChangeSplashLogo(string[] logos)
        {
            PlayerSettings.SplashScreen.show = true;
            
            var size = logos.Length;
            var newLogos = new PlayerSettings.SplashScreenLogo[size];
            for (var i = 0; i < size; i++)
            {
                newLogos[i].duration = 2f;
                newLogos[i].logo = AssetDatabase.LoadAssetAtPath<Sprite>(logos[i]);
            }
            PlayerSettings.SplashScreen.logos = newLogos;
        }
        
        [MenuItem("一键打包/Android Dev", false, 2000)]
        private static void BuildAndroidDev()
        {
            string currentDate = DateTime.Now.ToString("yyyyMMdd");
            string apkName = $"jynew-Android-{currentDate}-dev.apk";
            //动态设置keystore的密码
            PlayerSettings.Android.keystorePass = "123456";
            PlayerSettings.Android.keyaliasPass = "123456";
            new JynewBuilder().Build(BuildTarget.Android, "", apkName, BuildOptions.Development);
        }

        [MenuItem("一键打包/MacOS")]
        private static void BuildMac()
        {
#if UNITY_STANDALONE_OSX
            //支持m1芯片
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
#endif
            string currentDate = DateTime.Now.ToString("yyyyMMdd");
            string outputName = $"jyxOSXBuild-{currentDate}.app";
            new JynewBuilder().Build(BuildTarget.StandaloneOSX, "", outputName);
        }
        
        [MenuItem("一键打包/MacOS Dev", false, 2000)]
        private static void BuildMacDev()
        {
#if UNITY_STANDALONE_OSX
            //支持m1芯片
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
#endif
            string currentDate = DateTime.Now.ToString("yyyyMMdd");
            string outputName = $"jyxOSXBuild-{currentDate}.app";
            new JynewBuilder().Build(BuildTarget.StandaloneOSX, "", outputName, BuildOptions.Development);
        }
        
        [MenuItem("一键打包/iOS")]
        private static void BuildIOS()
        {
            new JynewBuilder().Build(BuildTarget.iOS, "iOSBuild", "");
        }
        
        [MenuItem("一键打包/iOS Dev", false, 2000)]
        private static void BuildIOSDev()
        {
            new JynewBuilder().Build(BuildTarget.iOS, "iOSBuild", "", BuildOptions.Development);
        }
        
        [MenuItem("一键打包/Linux")]
        private static void BuildLinux()
        {
            new JynewBuilder().Build(BuildTarget.StandaloneLinux64, "LinuxBuild", "");
        }
        
        [MenuItem("一键打包/Linux Dev", false, 2000)]
        private static void BuildLinuxDev()
        {
            new JynewBuilder().Build(BuildTarget.StandaloneLinux64, "LinuxBuild", "", BuildOptions.Development);
        }

        /// <summary>
        /// 命令行第 1 步：生成 xLua 绑定代码后退出。
        /// 生成的 .cs 需要下一次启动编译进编辑器域，所以必须与出包分成两个 Unity 进程
        /// （Unity 2022 在脚本重载挂起时拒绝出包）。推荐直接使用 Tools/build/jynew_build.sh。
        /// </summary>
        public static void GenerateXLuaFromCommandLine()
        {
            try
            {
                JynewBuilder.GenerateXLua();
                Debug.Log("[JynewCLI] xLua 代码生成完成");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[JynewCLI] xLua 代码生成失败：" + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// 命令行第 2 步：出包（batchmode）。用法：
        ///   Unity -batchmode -quit -projectPath jyx2 -buildTarget OSXUniversal \
        ///     -executeMethod Editor.JynewBuildTools.GenerateXLuaFromCommandLine
        ///   Unity -batchmode -quit -projectPath jyx2 -buildTarget OSXUniversal \
        ///     -executeMethod Editor.JynewBuildTools.BuildFromCommandLine \
        ///     -jynewPlatform mac -jynewOutput /abs/out [-jynewDev] [-jynewIosSdk simulator|device]
        ///
        /// 两步的 -buildTarget 必须与 jynewPlatform 一致（Win64 / Android / OSXUniversal / iOS / Linux64）。
        /// jynewPlatform: windows | android | mac | ios | linux
        /// iOS 输出为 Xcode 工程目录；jynewIosSdk 默认 device，simulator 用于模拟器验证（不需要签名）
        /// 失败时以非 0 退出码结束，便于 CI 判断
        /// </summary>
        public static void BuildFromCommandLine()
        {
            var platform = GetArg("-jynewPlatform")?.ToLowerInvariant();
            var output = GetArg("-jynewOutput");
            var dev = HasArg("-jynewDev");
            var options = dev ? BuildOptions.Development | BuildOptions.AllowDebugging : BuildOptions.None;
            var date = DateTime.Now.ToString("yyyyMMdd");

            // 额外随包 MOD（逗号/分号分隔），只对本次命令行打包生效，不改上游 ModSetting.asset
            var extraMods = GetArg("-jynewExtraNativeMods") ?? Environment.GetEnvironmentVariable("JYNEW_EXTRA_NATIVE_MODS");
            if (!string.IsNullOrEmpty(extraMods))
            {
                foreach (var id in extraMods.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    JynewBuilder.ExtraNativeModIds.Add(id.Trim());
                Debug.Log($"[JynewCLI] extra native mods: {string.Join(",", JynewBuilder.ExtraNativeModIds)}");
            }

            if (string.IsNullOrEmpty(platform) || string.IsNullOrEmpty(output))
            {
                Debug.LogError("[JynewCLI] 需要参数 -jynewPlatform <windows|android|mac|ios|linux> -jynewOutput <dir>");
                EditorApplication.Exit(2);
                return;
            }

            BuildTarget target;
            string fileName;
            switch (platform)
            {
                case "windows":
                    target = BuildTarget.StandaloneWindows64;
                    fileName = "wuxia_launch.exe";
                    break;
                case "android":
                    target = BuildTarget.Android;
                    fileName = $"jynew-Android-{date}{(dev ? "-dev" : "")}.apk";
                    PlayerSettings.Android.keystorePass = "123456";
                    PlayerSettings.Android.keyaliasPass = "123456";
                    break;
                case "mac":
                    target = BuildTarget.StandaloneOSX;
                    fileName = $"jyxOSXBuild-{date}.app";
                    break;
                case "ios":
                    target = BuildTarget.iOS;
                    fileName = "";
                    var sdk = GetArg("-jynewIosSdk")?.ToLowerInvariant() ?? "device";
                    PlayerSettings.iOS.sdkVersion = sdk == "simulator" ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
                    // 工程里的 appleDeveloperTeamID 为占位值（"XiaStart game"，非合法 Team ID）。
                    // 真机签名时通过 -jynewTeamId 或环境变量 JYNEW_APPLE_TEAM_ID 指定本机 Team，并开启自动签名；不传则保持工程设置不变
                    var teamId = GetArg("-jynewTeamId") ?? Environment.GetEnvironmentVariable("JYNEW_APPLE_TEAM_ID");
                    if (!string.IsNullOrEmpty(teamId))
                    {
                        PlayerSettings.iOS.appleDeveloperTeamID = teamId;
                        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
                    }
                    // Bundle Id 可覆盖（免费 Personal Team 无法使用他人已注册的 com.xiastart.wuxialaunch）
                    var bundleId = GetArg("-jynewBundleId") ?? Environment.GetEnvironmentVariable("JYNEW_IOS_BUNDLE_ID");
                    if (!string.IsNullOrEmpty(bundleId))
                    {
                        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, bundleId);
                    }
                    break;
                case "linux":
                    target = BuildTarget.StandaloneLinux64;
                    fileName = "wuxia_launch";
                    break;
                default:
                    Debug.LogError($"[JynewCLI] 不支持的平台: {platform}");
                    EditorApplication.Exit(2);
                    return;
            }

#if UNITY_STANDALONE_OSX
            if (target == BuildTarget.StandaloneOSX)
            {
                // 同时支持 Intel 与 Apple Silicon（需以 -buildTarget OSXUniversal 启动，否则保持工程设置）
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
            }
#endif

            Debug.Log($"[JynewCLI] platform={platform} target={target} output={output} dev={dev}");
            var ok = new JynewBuilder().BuildTo(target, output, fileName, options);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }

        private static bool HasArg(string name) => Environment.GetCommandLineArgs().Contains(name);
    }
}