using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 「午夜玻璃珍品店」的构建语言：墨绿底、奶油字、黄铜细线、小印章与纸张/玻璃质感。
    /// 标题与按钮用站酷小薇（缺资源时安全回退默认字体），正文继续用 Noto Sans SC。
    /// </summary>
    public static class GalleryUI
    {
        // 色板唯一来源见 GachaVisualStyle（对应设计文档第一节 7 审美与字体）。
        public static readonly Color EmeraldBlack = GachaVisualStyle.EmeraldBlack;
        public static readonly Color Pine = GachaVisualStyle.Pine;
        public static readonly Color Backdrop = GachaVisualStyle.EmeraldBlack;
        public static readonly Color PanelColor = GachaVisualStyle.Pine;
        public static readonly Color Raised = GachaVisualStyle.Raised;
        public static readonly Color Paper = GachaVisualStyle.Cream;
        public static readonly Color Muted = GachaVisualStyle.WarmGray;
        public static readonly Color Gold = GachaVisualStyle.Brass;
        public static readonly Color Ink = CollectibleDatabase.Hex("#1A150D");
        public static readonly Color Line = GachaVisualStyle.Hairline;
        public static readonly Color Wine = GachaVisualStyle.Wine;
        public static readonly Color Brass = GachaVisualStyle.Brass;
        public static readonly Color BrassBright = GachaVisualStyle.BrassBright;
        public static readonly Color Cream = GachaVisualStyle.Cream;
        public static readonly Color WarmGray = GachaVisualStyle.WarmGray;
        public static readonly Color Verdigris = GachaVisualStyle.Verdigris;
        public static readonly Color BloodRed = GachaVisualStyle.BloodRed;
        public static readonly Color WineDeep = CollectibleDatabase.Hex("#34161C");

        // 旧名称保留给既有调用方，含义统一映射到新色板：Pink 用于警示/停止（血红），Cyan/Mint 用于成功（铜绿）。
        public static readonly Color Pink = GachaVisualStyle.BloodRed;
        public static readonly Color Cyan = GachaVisualStyle.Verdigris;
        public static readonly Color Mint = GachaVisualStyle.Verdigris;
        public static readonly Color Purple = CollectibleDatabase.Hex("#9A82B8");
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

        /// <summary>黄铜细线框：覆盖在面板/按钮上，只画 2px 描边，不挡点击。</summary>
        public static Image Frame(Transform parent, string name, Color color, float inset = 0f, bool raycast = false)
        {
            var image = Panel(parent, name, color);
            image.sprite = GachaVisualStyle.Frame;
            image.type = Image.Type.Sliced;
            image.raycastTarget = raycast;
            if (inset > 0f) Stretch(image.rectTransform, inset, inset, inset, inset);
            else Stretch(image.rectTransform);
            return image;
        }

        /// <summary>正文用 Noto；display=true 时仅标题、品牌、金额、按钮等展示文字改用站酷小薇（缺资源时安全回退）。</summary>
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
            colors.highlightedColor = new Color(1.07f, 1.07f, 1.07f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.57f, 0.55f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            // 黄铜细线：主按钮压暗铜线，次按钮用半透明黄铜线，减少发光感。
            Frame(image.transform, "BrassEdge", primary ? A(Ink, 0.32f) : A(Gold, 0.55f));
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

        /// <summary>水平黄铜细线（相对父级比例范围），用于标题下划线/分隔。</summary>
        public static Image RuleBetween(Transform parent, string name, float x0, float y, float x1, Color color, float thickness = 1.5f)
        {
            var line = Panel(parent, name, color);
            line.sprite = null;
            line.type = Image.Type.Simple;
            line.raycastTarget = false;
            Place(line.rectTransform, x0, y, x1, y);
            line.rectTransform.sizeDelta = new Vector2(0, thickness);
            return line;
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

        /// <summary>墨绿滚动区 + 顶锚网格 + 右侧黄铜可拖动滑条（默认 26 逻辑像素，抽卡可传 30）。</summary>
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

            var track = Panel(background.transform, "ScrollTrack", A(Raised, 0.92f), true);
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
            var handle = Panel(slideArea, "Handle", Brass, true);
            handle.sprite = GachaVisualStyle.Pill;
            handle.type = Image.Type.Sliced;
            handle.rectTransform.SetAsLastSibling();
            Frame(handle.transform, "HandleEdge", A(Ink, 0.28f));
            Stretch(handle.rectTransform);
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            var barColors = scrollbar.colors;
            barColors.normalColor = Color.white;
            barColors.highlightedColor = new Color(1.12f, 1.10f, 1.04f, 1f);
            barColors.pressedColor = new Color(0.86f, 0.82f, 0.74f, 1f);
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
