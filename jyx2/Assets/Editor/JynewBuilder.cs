using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CSObjectWrapEditor;
using Jyx2.MOD.ModV2;
using UnityEditor;
using UnityEngine;
using Tools = Jyx2.Middleware.Tools;

namespace Editor
{
    /// <summary>
    /// 打包工具
    ///
    /// 知大虾 2022/12/03 整体重构
    ///
    /// - 所有的ab包临时生成在_tempAbDir目录中，按不同平台区分
    /// - 不同平台的ab包如果没有修改，不会重复进行生成，这样可以提高打包效率
    /// - 所有勾选“原生MOD”的模组，将会随包发布（在Assert/Mods/{Your Mod Id}/ModSetting.asset中进行配置）
    /// 
    /// </summary>
    public class JynewBuilder
    {
        private string _tempAbDir = "ModBuild";
        private const string StreamingAssetsDir = "Assets/StreamingAssets";

        /// <summary>
        /// 额外随包发布的 MOD Id（命令行 -jynewExtraNativeMods / 环境变量 JYNEW_EXTRA_NATIVE_MODS）。
        /// 只对本次打包生效，不修改 ModSetting.asset，因此不会改变上游默认值。
        /// Id 大小写不敏感：ModSetting 里的 ModId 是 "JYX2"，而 AB 生成物文件名是小写 "jyx2_mod"。
        /// </summary>
        public static readonly HashSet<string> ExtraNativeModIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        #region 菜单打包：跨脚本重载的分步任务
        //
        // Unity 2022 起，存在挂起的脚本重载（domain reload）时 BuildPlayer 会直接失败：
        //   "Error building Player: A domain reload is pending."
        // 而切换平台、生成 xLua 绑定代码都会触发重载。2020 版的"一口气做完"流程因此不再可行，
        // 这里把它拆成：切平台 ->(重载)-> 生成xLua ->(重载)-> 打AB+出包，用 SessionState 跨重载续跑。
        //
        private const string PendingJobKey = "Jynew.PendingBuildJob";

        [Serializable]
        private class PendingJob
        {
            public BuildTarget target;
            public string outputDir;
            public string buildFileName;
            public BuildOptions options;
            public bool xluaGenerated;
        }

        /// <summary>
        /// 菜单入口：弹框选择输出目录
        /// </summary>
        public void Build(BuildTarget target, string defaultDirName, string defaultBuildFileName, BuildOptions options = BuildOptions.None)
        {
            string path = EditorUtility.SaveFolderPanel("选择输出目录", "..", defaultDirName);
            if (string.IsNullOrEmpty(path))
                return;
            var job = new PendingJob {target = target, outputDir = path, buildFileName = defaultBuildFileName, options = options};
            ContinueJob(job);
        }

        private static void ContinueJob(PendingJob job)
        {
            if (EditorUserBuildSettings.activeBuildTarget != job.target)
            {
                SaveJob(job);
                Debug.Log($"[JynewBuilder] 切换平台到 {job.target}，脚本重载后自动继续打包");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(job.target), job.target);
                return;
            }

            if (!job.xluaGenerated)
            {
                job.xluaGenerated = true;
                SaveJob(job);
                Debug.Log("[JynewBuilder] 生成 xLua 绑定代码，脚本重载后自动继续打包");
                GenerateXLua();
                EditorUtility.RequestScriptReload();
                return;
            }

            SessionState.EraseString(PendingJobKey);
            new JynewBuilder().BuildTo(job.target, job.outputDir, job.buildFileName, job.options, openFolder: true, generateXLua: false);
        }

        private static void SaveJob(PendingJob job) => SessionState.SetString(PendingJobKey, JsonUtility.ToJson(job));

        [InitializeOnLoadMethod]
        private static void ResumePendingJob()
        {
            var json = SessionState.GetString(PendingJobKey, "");
            if (string.IsNullOrEmpty(json) || Application.isBatchMode) return;
            var job = JsonUtility.FromJson<PendingJob>(json);
            // 等编辑器完全就绪再继续
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    ResumePendingJob();
                    return;
                }
                ContinueJob(job);
            };
        }

        [MenuItem("一键打包/取消挂起的打包任务", false, 3000)]
        private static void CancelPendingJob()
        {
            SessionState.EraseString(PendingJobKey);
            Debug.Log("[JynewBuilder] 已取消挂起的打包任务");
        }
        #endregion

        /// <summary>
        /// 生成 xLua 绑定代码（会产生新的 .cs，需要脚本重载后才能出包）
        /// </summary>
        public static void GenerateXLua()
        {
            Generator.GenAll();
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 无界面入口（命令行 / CI 使用）
        /// 注意：调用前活动平台必须已是 target，且 xLua 代码已生成并编译（generateXLua=false），
        /// 否则 Unity 2022 会因挂起的脚本重载拒绝出包。
        /// </summary>
        /// <param name="outputDir">输出目录</param>
        /// <param name="buildFileName">产物名（iOS 为空，表示直接输出 Xcode 工程到 outputDir）</param>
        public bool BuildTo(BuildTarget target, string outputDir, string buildFileName, BuildOptions options, bool openFolder = false, bool generateXLua = false)
        {
            _tempAbDir = Path.Combine("ModBuild", target.ToString());
            if (!Directory.Exists(_tempAbDir))
            {
                Directory.CreateDirectory(_tempAbDir);
            }
            
            string path = outputDir;
            try
            {
                Directory.CreateDirectory(path);
                
                if (EditorUserBuildSettings.activeBuildTarget != target)
                {
                    Debug.LogError($"打包失败：当前平台 {EditorUserBuildSettings.activeBuildTarget} 与目标 {target} 不一致，请先切换平台（命令行请使用匹配的 -buildTarget 启动）");
                    return false;
                }
                
                //设置版本号
                string currentDate = DateTime.Now.ToString("yyyyMMdd");
                PlayerSettings.bundleVersion = currentDate;

                //清空StreamingAssets目录（全新 clone 时该目录不存在，也要创建）
                if (Directory.Exists(StreamingAssetsDir))
                {
                    Directory.Delete(StreamingAssetsDir, true);
                }
                Directory.CreateDirectory(StreamingAssetsDir);
                
                //生成原生MOD的索引文件
                var nativeMods = BuildNativeModsIndexFiles(target);

                //生成xlua（仅在调用方保证之后会重载的场景使用）
                if (generateXLua)
                {
                    GenerateXLua();
                }

                //在临时目录生成ab包
                GenerateAssetBundlesInTempDirectory(target);

                //拷贝主文件
                DoCopyCoreAssetBundles();
                
                //拷贝MOD文件
                DoCopyNativeModFiles(nativeMods);
                
                //打包
                string buildPath = string.IsNullOrEmpty(buildFileName) ? path : Path.Combine(path, buildFileName);
                var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, buildPath, target, options);
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    Debug.LogError($"打包失败：目标平台={target} result={report.summary.result} errors={report.summary.totalErrors}");
                    return false;
                }

                //输出
                Debug.Log($"<color=green>打包完成！目标平台={target} 生成位置={buildPath} 大小={report.summary.totalSize / (1024 * 1024)}MB</color>");
                if (openFolder) Tools.openURL(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("打包失败：" + e.ToString());
                return false;
            }
        }

        private List<string> BuildNativeModsIndexFiles(BuildTarget target)
        {
            List<string> nativeMods = new List<string>();
            var editorModLoader = new GameModEditorLoader();
            var modList = editorModLoader.LoadModsSync();
            foreach (var mod in modList)
            {
                var editorMod = (GameModEditor) mod;
                if (editorMod == null) continue;
                var modConfig = editorMod.RootConfig;

                if (modConfig == null) continue;
                
                //生成配置表
                modConfig.GenerateConfigs();
                
                var modInfo = CreateModInfo(modConfig, target);

                var xmlContent = Tools.SerializeXML(modInfo);
                
                //给临时目录也写一份
                string tempDirPath = Path.Combine(_tempAbDir, modInfo.Id + ".xml");
                File.WriteAllText(tempDirPath, xmlContent);
                
                if (modConfig.IsNativeMod || ExtraNativeModIds.Contains(modInfo.Id))
                {
                    string targetXmlPath = Path.Combine(StreamingAssetsDir, modInfo.Id + ".xml");
                    File.WriteAllText(targetXmlPath, xmlContent);    
                    nativeMods.Add(modInfo.Id);
                }
            }

            if (nativeMods.Count > 0)
            {
                string nativeModListFilePath = Path.Combine(StreamingAssetsDir, "native_mods.txt");
                File.WriteAllText(nativeModListFilePath, string.Join(",", nativeMods.ToList()));
            }
            else
            {
                Debug.LogError("没有找到任何一个原生MOD，请检查MOD下是否至少有一个勾选了原生MOD标签");
            }

            return nativeMods;
        }

        public static GameModInfo CreateModInfo(MODRootConfig config, BuildTarget target)
        {
            var modInfo = config.CreateModInfo();
            switch (target)
            {
                case BuildTarget.Android:
                    modInfo.Platform = GameModBuildPlatform.Android;
                    break;
                case BuildTarget.StandaloneWindows64:
                    modInfo.Platform = GameModBuildPlatform.Windows;
                    break;
                case BuildTarget.StandaloneOSX:
                    modInfo.Platform = GameModBuildPlatform.MacOS;
                    break;
                case BuildTarget.iOS:
                    modInfo.Platform = GameModBuildPlatform.IOS;
                    break;
                default:
                    modInfo.Platform = GameModBuildPlatform.Unknown;
                    break;
            }

            return modInfo;
        }

        private void DoCopyCoreAssetBundles()
        {
            var abPath = Path.Combine(_tempAbDir, $"base_assets");
            var abDestPath = Path.Combine(StreamingAssetsDir, $"base_assets");
            File.Copy(abPath, abDestPath);
        }
        
        private void DoCopyNativeModFiles(List<string> nativeMods)
        {
            foreach (var mod in nativeMods)
            {
                //拷贝相关文件到StreamingAssets下
                var abPath = Path.Combine(_tempAbDir, $"{mod}_mod");
                var abDestPath = Path.Combine(StreamingAssetsDir, $"{mod}_mod");
                File.Copy(abPath, abDestPath);

                var mapPath = Path.Combine(_tempAbDir, $"{mod}_maps");
                var mapDestPath = Path.Combine(StreamingAssetsDir, $"{mod}_maps");
                File.Copy(mapPath, mapDestPath);
            }
        }

        private void GenerateAssetBundlesInTempDirectory(BuildTarget target)
        {
            DirectoryInfo dirInfo = new DirectoryInfo(_tempAbDir);
            if (!dirInfo.Exists)
                dirInfo.Create();

            BuildPipeline.BuildAssetBundles(_tempAbDir, BuildAssetBundleOptions.ChunkBasedCompression, target);
        }
    }
}