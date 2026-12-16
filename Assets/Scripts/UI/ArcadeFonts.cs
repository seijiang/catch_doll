using TMPro;
using UnityEngine;

namespace CatchDoll.UI
{
    /// <summary>展示字体资源入口。仅用于标题、金额和按钮，小号正文继续使用 Noto Sans SC。</summary>
    public static class ArcadeFonts
    {
        private static TMP_FontAsset _display;
        public static TMP_FontAsset Display
        {
            get
            {
                if (_display == null) _display = Resources.Load<TMP_FontAsset>("Fonts/ZCOOLKuaiLe_SDF");
                return _display;
            }
        }

        public static void Apply(TMP_Text text)
        {
            if (text != null && Display != null) text.font = Display;
        }
    }
}
