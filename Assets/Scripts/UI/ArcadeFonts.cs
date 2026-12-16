using TMPro;
using UnityEngine;

namespace CatchDoll.UI
{
    /// <summary>展示字体资源入口：站酷快乐体（OFL）用于标题、品牌、金额、按钮、卡片名称与价格；正文继续使用 Noto Sans SC。</summary>
    public static class ArcadeFonts
    {
        public const string DisplayResourcePath = "Fonts/ZCOOLKuaiLe_SDF";

        private static TMP_FontAsset _display;

        public static TMP_FontAsset Display
        {
            get
            {
                if (_display == null) _display = Resources.Load<TMP_FontAsset>(DisplayResourcePath);
                return _display;
            }
        }

        public static void Apply(TMP_Text text)
        {
            if (text != null && Display != null) text.font = Display;
        }
    }
}
