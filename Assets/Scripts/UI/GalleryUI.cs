using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>糖果霓虹游乐厅的构建语言：夜色底、圆角浮层、胶囊糖果按钮、展示字体与清晰中文直白命名。</summary>
    public static class GalleryUI
    {
        // 色板唯一来源见 docs/ART_DIRECTION.md。
        public static readonly Color Backdrop = CollectibleDatabase.Hex("#090D1C");
        public static readonly Color PanelColor = CollectibleDatabase.Hex("#161B36");
        public static readonly Color Raised = CollectibleDatabase.Hex("#232A4D");
        public static readonly Color Paper = CollectibleDatabase.Hex("#FFF6E6");
        public static readonly Color Muted = CollectibleDatabase.Hex("#B8C1E0");
        public static readonly Color Gold = CollectibleDatabase.Hex("#FFD166");
        public static readonly Color Ink = CollectibleDatabase.Hex("#241A08");
        public static readonly Color Line = CollectibleDatabase.Hex("#3A4470");
        public static readonly Color Pink = CollectibleDatabase.Hex("#FF4D8D");
        public static readonly Color Cyan = CollectibleDatabase.Hex("#45D7FF");
        public static readonly Color Mint = CollectibleDatabase.Hex("#42E3B0");
        public static readonly Color Purple = CollectibleDatabase.Hex("#B78CFF");

        // 旧名称保留给既有调用方，含义统一映射到新色板。
        public static readonly Color Navy = PanelColor;
        public static readonly Color Deep = Backdrop;
        public static readonly Color Surface = Raised;

        public static Color A(Color color, float alpha) { color.a = alpha; return color; }

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Panel(Transform parent, string name, Color color, bool blocks = false, bool pill = false)
        {
            var rt = Node(parent, name);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = pill ? GachaVisualStyle.Pill : GachaVisualStyle.RoundedPanel;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = blocks;
            return image;
        }

        /// <summary>正文用 Noto；display=true 时仅标题、金额、按钮等展示文字改用站酷快乐体（缺资源时安全回退）。</summary>
        public static TMP_Text Text(Transform parent, string name, string value, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool display = false, bool wrap = true)
        {
            var rt = Node(parent, name);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = display ? Mathf.Max(9f, size * 0.52f) : Mathf.Max(9f, size * 0.72f);
            text.fontSizeMax = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableWordWrapping = wrap;
            if (display) ArcadeFonts.Apply(text);
            return text;
        }

        public static Button Button(Transform parent, string name, string label, bool primary = false, float size = 18f, bool pill = false, bool display = true)
        {
            var image = Panel(parent, name, primary ? Gold : Surface, true, pill);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.56f, 0.64f, 0.55f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (!string.IsNullOrEmpty(label))
            {
                // 小号按钮保留 Noto；15 以上用展示字体。
                var text = Text(image.transform, "Label", label, size, primary ? Ink : Paper, TextAlignmentOptions.Center, display && size >= 15f, false);
                Stretch(text.rectTransform, 10, 5, 10, 5);
            }
            image.gameObject.AddComponent<CandyButtonFx>();
            return button;
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void Rule(Transform parent, float y, Color color)
        {
            var line = Panel(parent, "Hairline", color);
            line.sprite = null;
            line.type = Image.Type.Simple;
            Place(line.rectTransform, 0.035f, y, 0.965f, y);
            line.rectTransform.sizeDelta = new Vector2(0, 1.5f);
        }

        // Destroy 延迟到帧末，先移出布局，避免同帧重建时旧格子仍参与排版。
        public static void Clear(Transform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
        }

        /// <summary>深色滚动区 + 顶锚网格 + 右侧明亮可拖动滑条（默认 26 逻辑像素，抽卡可传 30）。</summary>
        public static ScrollRect ScrollGrid(Transform parent, string name, out RectTransform content, out GridLayoutGroup grid, float barWidth = 26f)
        {
            var background = Panel(parent, name, A(Deep, 0.5f), true);
            var scroll = background.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 70f;
            scroll.decelerationRate = 0.06f;
            scroll.inertia = true;
            var viewport = Panel(background.transform, "Viewport", Color.white, true);
            Stretch(viewport.rectTransform, 0, 0, barWidth + 12f, 0);
            var mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            content = Node(viewport.transform, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 1;
            grid.cellSize = new Vector2(200, 280);
            grid.spacing = new Vector2(12, 12);
            grid.padding = new RectOffset(14, 14, 14, 18);
            grid.childAlignment = TextAnchor.UpperCenter;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;

            var track = Panel(background.transform, "ScrollTrack", A(Raised, 0.85f), true);
            track.sprite = GachaVisualStyle.Pill;
            track.type = Image.Type.Sliced;
            var trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(1, 0);
            trackRect.anchorMax = Vector2.one;
            trackRect.pivot = new Vector2(1, 0.5f);
            trackRect.offsetMin = new Vector2(-(barWidth + 6f), 10f);
            trackRect.offsetMax = new Vector2(-6f, -10f);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            var slideArea = Node(track.transform, "SlidingArea");
            Stretch(slideArea, 2, 4, 2, 4);
            var handle = Panel(slideArea, "Handle", Cyan, true);
            handle.sprite = GachaVisualStyle.Pill;
            handle.type = Image.Type.Sliced;
            Stretch(handle.rectTransform);
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            var barColors = scrollbar.colors;
            barColors.normalColor = Color.white;
            barColors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
            barColors.pressedColor = new Color(0.86f, 0.9f, 0.96f, 1f);
            barColors.selectedColor = Color.white;
            barColors.fadeDuration = 0.08f;
            scrollbar.colors = barColors;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scroll.verticalScrollbarSpacing = 0;
            var responsive = content.gameObject.AddComponent<GalleryResponsiveGrid>();
            responsive.viewport = viewport.rectTransform;
            responsive.grid = grid;
            return scroll;
        }
    }
}
