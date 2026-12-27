using System;
using UnityEngine;

namespace CatchDoll.UI
{
    /// <summary>
    /// 分辨率/全屏偏好。设置页为下拉：默认「全屏」，其余为常见窗口分辨率（1920×1080 等）。
    /// 新键 CatchDoll_Resolution 记录选项（fullscreen / 1920x1080 ...）；旧键 CatchDoll_Fullscreen 保留同步（全屏=1，窗口=0）用于兼容。
    /// 首次启动保持 ProjectSettings 的 FullScreenWindow；手动选择写入 PlayerPrefs 并在下次启动应用；显示文本读取真实窗口模式。
    /// </summary>
    public static class GameSettings
    {
        public const string FullscreenPrefKey = "CatchDoll_Fullscreen";
        public const string ResolutionPrefKey = "CatchDoll_Resolution";
        public static bool DefaultFullscreen = true;
        private static bool _initialized;

        public struct ResolutionOption
        {
            public readonly string Label;
            public readonly int Width;
            public readonly int Height;
            public ResolutionOption(string label, int width, int height) { Label = label; Width = width; Height = height; }
            public bool IsFullscreen { get { return Width <= 0 || Height <= 0; } }
        }

        /// <summary>下拉选项顺序：全屏默认置顶，其余按分辨率从大到小；1920×1080 是第一个窗口选项。</summary>
        public static readonly ResolutionOption[] ResolutionOptions =
        {
            new ResolutionOption("全屏", 0, 0),
            new ResolutionOption("1920×1080", 1920, 1080),
            new ResolutionOption("1600×900", 1600, 900),
            new ResolutionOption("1366×768", 1366, 768),
            new ResolutionOption("1280×720", 1280, 720),
            new ResolutionOption("1024×768", 1024, 768),
        };

        /// <summary>窗口模式下旧「全屏：关」迁移到的默认窗口尺寸。</summary>
        private const int LegacyWindowedWidth = 1600;
        private const int LegacyWindowedHeight = 900;

        private static string KeyFor(int index)
        {
            if (index < 0 || index >= ResolutionOptions.Length) index = 0;
            var opt = ResolutionOptions[index];
            return opt.IsFullscreen ? "fullscreen" : opt.Width.ToString() + "x" + opt.Height.ToString();
        }

        private static int IndexForStored(string key)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            if (string.Equals(key, "fullscreen", StringComparison.OrdinalIgnoreCase)) return 0;
            for (int i = 0; i < ResolutionOptions.Length; i++)
            {
                if (ResolutionOptions[i].IsFullscreen) continue;
                if (string.Equals(key, KeyFor(i), StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        private static int IndexForSize(int width, int height)
        {
            for (int i = 0; i < ResolutionOptions.Length; i++)
                if (!ResolutionOptions[i].IsFullscreen && ResolutionOptions[i].Width == width && ResolutionOptions[i].Height == height) return i;
            return -1;
        }

        /// <summary>已保存的选项下标（不读取实际 Screen）。新键缺失时：旧键「关」迁移到 1600×900 窗口，否则全屏。</summary>
        public static int SavedResolutionIndex()
        {
            int index = IndexForStored(PlayerPrefs.GetString(ResolutionPrefKey, ""));
            if (index >= 0) return index;
            if (PlayerPrefs.HasKey(FullscreenPrefKey) && PlayerPrefs.GetInt(FullscreenPrefKey, DefaultFullscreen ? 1 : 0) == 0)
            {
                int legacy = IndexForSize(LegacyWindowedWidth, LegacyWindowedHeight);
                if (legacy >= 0) return legacy;
            }
            return 0;
        }

        /// <summary>
        /// 当前下拉应显示的选项：以真实窗口为准（全屏 → 全屏；窗口宽高匹配 → 对应选项；否则回退已保存项）。
        /// 编辑器下只读偏好（不依赖 Game 视图尺寸）。
        /// </summary>
        public static int CurrentResolutionIndex
        {
            get
            {
                if (Application.isEditor) return SavedResolutionIndex();
                if (Screen.fullScreen && Screen.fullScreenMode != FullScreenMode.Windowed) return 0;
                int matched = IndexForSize(Screen.width, Screen.height);
                if (matched >= 0) return matched;
                return SavedResolutionIndex();
            }
        }

        public static string CurrentResolutionLabel
        {
            get
            {
                int index = CurrentResolutionIndex;
                if (index < 0 || index >= ResolutionOptions.Length) index = 0;
                return ResolutionOptions[index].Label;
            }
        }

        public static bool IsFullscreen
        {
            get
            {
                if (Application.isEditor) return SavedResolutionIndex() == 0;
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
            bool hasNew = PlayerPrefs.HasKey(ResolutionPrefKey);
            int saved = SavedResolutionIndex();
            if (!hasNew)
            {
                PlayerPrefs.SetString(ResolutionPrefKey, KeyFor(saved));
                PlayerPrefs.SetInt(FullscreenPrefKey, ResolutionOptions[saved].IsFullscreen ? 1 : 0);
                PlayerPrefs.Save();
            }
            else
            {
                int wantFull = ResolutionOptions[saved].IsFullscreen ? 1 : 0;
                if (PlayerPrefs.GetInt(FullscreenPrefKey, wantFull) != wantFull)
                {
                    PlayerPrefs.SetInt(FullscreenPrefKey, wantFull);
                    PlayerPrefs.Save();
                }
            }
            if (Application.isEditor) return;
            // 自动化与带 -screen-fullscreen 0 的快捷方式必须继续保持窗口模式。
            if (HasExplicitWindowedArgument()) return;
            ApplyResolution(ResolutionOptions[saved]);
        }

        private static void ApplyResolution(ResolutionOption option)
        {
            if (option.IsFullscreen)
            {
                Resolution native = Screen.currentResolution;
                int w = native.width > 0 ? native.width : Screen.width;
                int h = native.height > 0 ? native.height : Screen.height;
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(option.Width, option.Height, FullScreenMode.Windowed);
            }
        }

        /// <summary>下拉选择分辨率：写偏好并立即切换窗口模式；下次启动由 Initialize 应用。</summary>
        public static void SelectResolution(int index)
        {
            if (index < 0 || index >= ResolutionOptions.Length) index = 0;
            var option = ResolutionOptions[index];
            PlayerPrefs.SetString(ResolutionPrefKey, KeyFor(index));
            PlayerPrefs.SetInt(FullscreenPrefKey, option.IsFullscreen ? 1 : 0);
            PlayerPrefs.Save();
            if (Application.isEditor) return;
            ApplyResolution(option);
        }

        /// <summary>旧接口保留：全屏 ↔ 1600×900 窗口（不再有界面按钮；新界面走 SelectResolution）。</summary>
        public static void ToggleFullscreen()
        {
            bool next = !IsFullscreen;
            SelectResolution(next ? 0 : Mathf.Max(0, IndexForSize(LegacyWindowedWidth, LegacyWindowedHeight)));
        }

        /// <summary>验收隔离用：只重新读取模式（不写磁盘）。</summary>
        public static void ResetInitializedForTests() { _initialized = false; }
    }
}
