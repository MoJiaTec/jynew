using System;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Jyx2.MOD.ModV2;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jyx2
{
    /// <summary>
    /// 构建验证用的自动化钩子（CI / 无人值守冒烟测试）。默认完全不启用，只有显式传参才生效：
    ///
    ///   -jynewAutoLaunch &lt;modId&gt;      在 MOD 选择场景自动启动指定原生 MOD（如 sample）进入主菜单
    ///   -jynewScreenshotDir &lt;dir&gt;     每次加载场景后延时截图到该目录（相对路径基于 persistentDataPath）
    ///   -jynewScreenshotDelay &lt;秒&gt;    截图延时，默认 8 秒
    ///
    /// iOS 模拟器可用环境变量代替（simctl launch 时以 SIMCTL_CHILD_ 前缀传入）：
    ///   JYNEW_AUTO_LAUNCH / JYNEW_SCREENSHOT_DIR / JYNEW_SCREENSHOT_DELAY
    /// </summary>
    public static class JynewAutomation
    {
        private static string _autoLaunchMod;
        private static string _screenshotDir;
        private static float _screenshotDelay = 8f;
        private static int _shotIndex;
        private static bool _launched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _autoLaunchMod = GetOption("-jynewAutoLaunch", "JYNEW_AUTO_LAUNCH");
            _screenshotDir = GetOption("-jynewScreenshotDir", "JYNEW_SCREENSHOT_DIR");
            if (float.TryParse(GetOption("-jynewScreenshotDelay", "JYNEW_SCREENSHOT_DELAY"), out var delay))
                _screenshotDelay = delay;

            if (string.IsNullOrEmpty(_autoLaunchMod) && string.IsNullOrEmpty(_screenshotDir))
                return;

            if (!string.IsNullOrEmpty(_screenshotDir))
            {
                if (!Path.IsPathRooted(_screenshotDir))
                    _screenshotDir = Path.Combine(Application.persistentDataPath, _screenshotDir);
                Directory.CreateDirectory(_screenshotDir);
            }

            Debug.Log($"[JynewAutomation] enabled autoLaunch={_autoLaunchMod} screenshotDir={_screenshotDir} delay={_screenshotDelay}");
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Debug.Log($"[JynewAutomation] scene loaded: {scene.name}");
            if (!string.IsNullOrEmpty(_screenshotDir))
                CaptureLater(scene.name).Forget();

            if (!_launched && !string.IsNullOrEmpty(_autoLaunchMod) && scene.name == "0_MODLoaderScene")
            {
                _launched = true;
                AutoLaunch().Forget();
            }
        }

        private static async UniTaskVoid AutoLaunch()
        {
            // 留出时间让 MOD 面板完成刷新（并被截图）；用真实时间，游戏内弹窗会把 timeScale 置 0
            await UniTask.Delay(TimeSpan.FromSeconds(_screenshotDelay + 2f), DelayType.Realtime);
            var mods = await new GameModNativeLoader().LoadMods();
            var mod = mods.FirstOrDefault(m => string.Equals(m.Id, _autoLaunchMod, StringComparison.OrdinalIgnoreCase));
            if (mod == null)
            {
                Debug.LogError($"[JynewAutomation] 未找到原生MOD {_autoLaunchMod}，可用: {string.Join(",", mods.Select(m => m.Id))}");
                return;
            }

            Debug.Log($"[JynewAutomation] auto launch mod {mod.Id}");
            if (Jyx2_UIManager.Instance != null) Jyx2_UIManager.Instance.CloseAllUI();
            RuntimeEnvSetup.ForceClear();
            RuntimeEnvSetup.SetCurrentMod(mod);
            SceneManager.LoadScene("0_MainMenu");
        }

        private static async UniTaskVoid CaptureLater(string sceneName)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_screenshotDelay), DelayType.Realtime);
            var file = Path.Combine(_screenshotDir, $"{++_shotIndex:00}_{sceneName}.png");
            Runner.Instance.StartCoroutine(CaptureAtEndOfFrame(file));
        }

        // 必须在真正的帧末（渲染完成后）读回帧缓冲
        private static System.Collections.IEnumerator CaptureAtEndOfFrame(string file)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            Debug.Log($"[JynewAutomation] screenshot saved: {file}");
        }

        private class Runner : MonoBehaviour
        {
            private static Runner _instance;
            public static Runner Instance
            {
                get
                {
                    if (_instance == null)
                    {
                        var go = new GameObject("[JynewAutomation]") {hideFlags = HideFlags.HideAndDontSave};
                        UnityEngine.Object.DontDestroyOnLoad(go);
                        _instance = go.AddComponent<Runner>();
                    }
                    return _instance;
                }
            }
        }

        private static string GetOption(string arg, string env)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == arg) return args[i + 1];
            }
            var v = Environment.GetEnvironmentVariable(env);
            return string.IsNullOrEmpty(v) ? null : v;
        }
    }
}
