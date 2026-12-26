using System;
using UnityEngine;

namespace CatchDoll.UI
{
    /// <summary>
    /// 全屏偏好。默认开启；首次启动保持 ProjectSettings 的 FullScreenWindow，
    /// 手动切换写入 PlayerPrefs；显示文本始终读取真实窗口模式。
    /// </summary>
    public static class GameSettings
    {
        public const string FullscreenPrefKey = "CatchDoll_Fullscreen";
        public static bool DefaultFullscreen = true;
        private static bool _initialized;

        public static bool IsFullscreen
        {
            get
            {
                if (Application.isEditor)
                    return PlayerPrefs.GetInt(FullscreenPrefKey, DefaultFullscreen ? 1 : 0) == 1;
                return Screen.fullScreen && Screen.fullScreenMode != FullScreenMode.Windowed;
            }
        }

        private static bool HasExplicitWindowedArgument()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (string.Equals(args[i], "-screen-fullscreen", StringComparison.OrdinalIgnoreCase) && args[i + 1] == "0") return true;
            }
            catch { }
            return false;
        }

        /// <summary>在 GameBootstrap.Awake 最早调用：只决定初始模式，不碰任何存档。</summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            bool hasPref = PlayerPrefs.HasKey(FullscreenPrefKey);
            bool want = hasPref ? PlayerPrefs.GetInt(FullscreenPrefKey, DefaultFullscreen ? 1 : 0) == 1 : DefaultFullscreen;
            if (!hasPref)
            {
                PlayerPrefs.SetInt(FullscreenPrefKey, DefaultFullscreen ? 1 : 0);
                PlayerPrefs.Save();
            }
            if (Application.isEditor) return;
            // 自动化与带 -screen-fullscreen 0 的快捷方式必须继续保持窗口模式。
            if (HasExplicitWindowedArgument()) return;
            FullScreenMode mode = want ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
        }

        public static void ToggleFullscreen()
        {
            bool next = !IsFullscreen;
            PlayerPrefs.SetInt(FullscreenPrefKey, next ? 1 : 0);
            PlayerPrefs.Save();
            if (Application.isEditor) return;
            Screen.fullScreenMode = next ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        /// <summary>验收隔离用：只重新读取模式（不写磁盘）。</summary>
        public static void ResetInitializedForTests() { _initialized = false; }
    }
}
