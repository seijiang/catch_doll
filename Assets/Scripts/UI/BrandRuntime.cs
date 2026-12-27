using System;
using System.Runtime.InteropServices;
using System.Text;
using CatchDoll.Data;
using UnityEngine;
using TMPro;

namespace CatchDoll.UI
{
    /// <summary>
    /// 品牌名同步：配表把稳定键「亿万娃娃屋」的中文/英文改掉后，
    /// 同步场景里的世界文字招牌（后墙主标题、门头品牌字）以及独立窗口的标题栏。
    /// 开始页烘焙 Logo 与结尾主视觉由 HUD / EndingSequenceUI 按 IsBakedLogoCurrent 处理：
    /// brand-logo.txt 记录当前 Marquee.png 所绘品牌文字，匹配时用图片字标，配表再改成别的文字才回退为文字。
    /// </summary>
    public static class BrandRuntime
    {
        public static int AppliedSceneTexts { get; private set; }
        public static int AppliedGoalTexts { get; private set; }
        public static string LastWindowTitle { get; private set; } = "";

        public static void ApplyAll(GameHUDController hud)
        {
            ApplySceneBrand(hud);
            ApplyGoalTexts(hud);
            ApplyWindowTitle();
        }

        /// <summary>预期金额（亿）改后同步场景里的“目标金额”和圆形“一亿/5亿”灯牌（HUD 里的目标文案由 HUD 自己刷新）。</summary>
        public static void ApplyGoalTexts(GameHUDController hud)
        {
            AppliedGoalTexts = 0;
            string money = CollectibleDatabase.FormatMoney(CollectibleDatabase.GoalMoney);
            string sign = CollectibleDatabase.GoalRoundSign;
            Transform hudRoot = hud != null ? hud.transform : null;
            TMP_Text[] all = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t.gameObject == null || !t.gameObject.scene.IsValid()) continue;
                if (hudRoot != null && t.transform.IsChildOf(hudRoot)) continue;
                string want = null;
                if (t.gameObject.name == "目标金额") want = money;
                else if (t.gameObject.name == "圆点灯牌字1") want = sign;
                if (want == null || t.text == want) continue;
                t.text = want;
                AppliedGoalTexts++;
            }
        }

        /// <summary>只替换场景（非 HUD Canvas）中以默认品牌键为文本的 TMP 对象；默认品牌原样时不做任何改动。</summary>
        public static void ApplySceneBrand(GameHUDController hud)
        {
            AppliedSceneTexts = 0;
            string brand = GameLocalization.BrandChinese;
            if (string.IsNullOrEmpty(brand) || brand == GameLocalization.BrandKey) return;
            Transform hudRoot = hud != null ? hud.transform : null;
            TMP_Text[] all = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t.gameObject == null || !t.gameObject.scene.IsValid()) continue;
                if (hudRoot != null && t.transform.IsChildOf(hudRoot)) continue;
                if (t.text != GameLocalization.BrandKey) continue;
                t.text = brand;
                AppliedSceneTexts++;
            }
        }

        public static void ApplyWindowTitle()
        {
            LastWindowTitle = "";
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                string title = GameLocalization.BrandCurrent;
                if (string.IsNullOrEmpty(title)) return;
                uint pid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                EnumWindows((hWnd, lParam) =>
                {
                    uint wpid; GetWindowThreadProcessId(hWnd, out wpid);
                    if (wpid != pid || !IsWindowVisible(hWnd)) return true;
                    int len = GetWindowTextLength(hWnd);
                    if (len <= 0) return true;
                    var sb = new StringBuilder(len + 2);
                    GetWindowText(hWnd, sb, sb.Capacity);
                    string current = sb.ToString();
                    // 只处理本进程可见窗口；跳过输入法/系统辅助小窗，主窗口（产品名或 QA 产品名）标题一并可改。
                    if (current.IndexOf("IME", StringComparison.OrdinalIgnoreCase) >= 0 || current.IndexOf("输入法", StringComparison.Ordinal) >= 0) return true;
                    if (SetWindowText(hWnd, title)) LastWindowTitle = title;
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowText(IntPtr hWnd, string lpString);
#endif
    }
}
