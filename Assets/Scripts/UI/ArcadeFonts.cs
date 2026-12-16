using TMPro;
using UnityEngine;

namespace CatchDoll.UI
{
    /// <summary>展示字体资源入口：站酷小薇（OFL）只用于标题、品牌、金额与按钮；正文继续使用 Noto Sans SC。</summary>
    public static class ArcadeFonts
    {
        public const string DisplayResourcePath = "Fonts/ZCOOLXiaoWei_SDF";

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
