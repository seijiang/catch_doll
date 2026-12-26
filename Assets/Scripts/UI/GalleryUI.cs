using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 游园会界面组件。文字与数字分用展示字体和正文字体，图案不阻挡点击。
    /// </summary>
    public static class GalleryUI
    {
        // ===== 新色板（与 GachaVisualStyle 对齐）=====
        public static readonly Color Cream = GachaVisualStyle.Cream;
        public static readonly Color CreamWarm = GachaVisualStyle.CreamWarm;
        public static readonly Color CreamWhite = GachaVisualStyle.CreamWhite;
        public static readonly Color PinkSoft = GachaVisualStyle.PinkSoft;
        public static readonly Color PinkMid = GachaVisualStyle.PinkMid;
        public static readonly Color Line = GachaVisualStyle.Line;
        public static readonly Color Strawberry = GachaVisualStyle.Strawberry;
        public static readonly Color StrawberryDeep = GachaVisualStyle.StrawberryDeep;
        public static readonly Color StrawberryLight = GachaVisualStyle.StrawberryLight;
        public static readonly Color Peach = GachaVisualStyle.Peach;
        public static readonly Color PeachLight = GachaVisualStyle.PeachLight;
        public static readonly Color PeachDeep = GachaVisualStyle.PeachDeep;
        public static readonly Color Butter = GachaVisualStyle.Butter;
        public static readonly Color Mint = GachaVisualStyle.Mint;
        public static readonly Color Sky = GachaVisualStyle.Sky;
        public static readonly Color Cocoa = GachaVisualStyle.Cocoa;
        public static readonly Color CocoaSoft = GachaVisualStyle.CocoaSoft;

        // ===== 旧名称保留给既有调用方，含义映射到新色板 =====
        public static readonly Color EmeraldBlack = GachaVisualStyle.Cocoa;
        public static readonly Color Pine = GachaVisualStyle.Cream;
        public static readonly Color Backdrop = GachaVisualStyle.PinkSoft;
        public static readonly Color PanelColor = GachaVisualStyle.Cream;
        public static readonly Color Raised = GachaVisualStyle.CreamWarm;
        public static readonly Color Paper = GachaVisualStyle.CreamWhite;
        public static readonly Color Muted = GachaVisualStyle.CocoaSoft;
        public static readonly Color Gold = GachaVisualStyle.Strawberry;
        public static readonly Color Ink = GachaVisualStyle.Cocoa;
        public static readonly Color Wine = GachaVisualStyle.StrawberryDeep;
        public static readonly Color Brass = GachaVisualStyle.Peach;
        public static readonly Color BrassBright = GachaVisualStyle.PeachLight;
        public static readonly Color WarmGray = GachaVisualStyle.CocoaSoft;
        public static readonly Color Verdigris = GachaVisualStyle.Mint;
        public static readonly Color BloodRed = GachaVisualStyle.Strawberry;
        public static readonly Color WineDeep = GachaVisualStyle.StrawberryDeep;
        public static readonly Color Pink = GachaVisualStyle.Strawberry;
        public static readonly Color Cyan = GachaVisualStyle.Sky;
        public static readonly Color Purple = CollectibleDatabase.Hex("#9B8CE0");
        public static readonly Color Navy = GachaVisualStyle.PinkSoft;
        public static readonly Color Deep = GachaVisualStyle.PinkSoft;
        public static readonly Color Surface = GachaVisualStyle.CreamWarm;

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
            // 所有圆角九宫格图都挂自适应：按当前最小边与 sprite border 自动设 pixelsPerUnitMultiplier，防止拉伸时圆角被压扁。
            RoundedSliceFitter.Ensure(image);
            return image;
        }

        /// <summary>柔和投影（不挡点击）；调用方自行 Place/Stretch 并外扩。</summary>
        public static Image Shadow(Transform parent, string name, Color color)
        {
            var image = Panel(parent, name, color);
            image.sprite = GachaVisualStyle.Shadow;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>在指定比例矩形外扩后放一块柔和投影（用于面板/入口/卡片的贴纸感）。</summary>
        public static Image PlaceShadow(Transform parent, string name, float x0, float y0, float x1, float y1, float spread = 10f, float down = 6f)
        {
            var image = Shadow(parent, name, A(Cocoa, 0.22f));
            Place(image.rectTransform, x0, y0, x1, y1);
            Expand(image.rectTransform, spread, down);
            return image;
        }

        /// <summary>把已布局的矩形外扩（投影用）。</summary>
        public static void Expand(RectTransform rt, float spread, float down = 0f)
        {
            rt.offsetMin = new Vector2(rt.offsetMin.x - spread, rt.offsetMin.y - spread - down);
            rt.offsetMax = new Vector2(rt.offsetMax.x + spread, rt.offsetMax.y + spread - down);
        }

        /// <summary>浅粉细描边（保留旧名兼容；新主题少用，多数面板直接靠浅色底/投影分层）。</summary>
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

        /// <summary>正文用 Noto；display=true 时标题、品牌、金额、按钮、卡片名称/价格改用站酷快乐体（缺资源时安全回退）。</summary>
        public static TMP_Text Text(Transform parent, string name, string value, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool display = false, bool wrap = true)
        {
            var rt = Node(parent, name);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            // 关键信息不允许缩到 10–12px：展示字体最低 12，正文最低 12.5（且调用方的初始字号整体已放大）。
            text.fontSizeMin = display ? Mathf.Max(12f, size * 0.62f) : Mathf.Max(12.5f, size * 0.82f);
            text.fontSizeMax = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableWordWrapping = wrap;
            if (display) ArcadeFonts.Apply(text);
            text.gameObject.AddComponent<LocalizedText>();
            return text;
        }

        /// <summary>
        /// 金额 / 纯数字 / 计数：Noto Sans SC 粗体（display=false + Bold）。
        /// 站酷快乐体的数字 0 是斜方框，大号金额/计数会像豆腐块，因此所有数字类文本统一走这里；
        /// 中文标签、名称、按钮标题继续用快乐体。
        /// </summary>
        public static TMP_Text Number(Transform parent, string name, string value, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool wrap = false)
        {
            var rt = Node(parent, name);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(12.5f, size * 0.82f);
            text.fontSizeMax = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableWordWrapping = wrap;
            text.fontStyle = FontStyles.Bold;
            text.gameObject.AddComponent<LocalizedText>();
            return text;
        }

        /// <summary>把已创建的正文/混合文本加粗（用于带数字的混合文案）。</summary>
        public static TMP_Text Bold(TMP_Text text)
        {
            if (text != null) text.fontStyle = FontStyles.Bold;
            return text;
        }

        public static Button Button(Transform parent, string name, string label, bool primary = false, float size = 18f, bool pill = false, bool display = true)
        {
            var image = Panel(parent, name, primary ? Strawberry : PeachLight, true, pill);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.84f, 0.82f, 0.82f, 0.62f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            // 糖果质感：按钮面加顶部柔光（糖果高光）+ 底部暖影（糖果底影），非射线、不改布局；Label 画在其上。
            float glossAlpha = primary ? 0.38f : 0.24f, shadeAlpha = primary ? 0.30f : 0.15f;
            image.sprite = FairgroundArt.Load("Key") ?? image.sprite;
            RoundedSliceFitter.Ensure(image);
            var btnGloss = ArtLayer(image.transform, "BtnGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, glossAlpha), 0.012f, 0.46f, 0.988f, 0.985f);
            var btnShade = ArtLayer(image.transform, "BtnShade", GachaVisualStyle.ShadeBand, A(Cocoa, shadeAlpha), 0.055f, 0.035f, 0.945f, 0.46f);
            if (!string.IsNullOrEmpty(label))
            {
                var text = Text(image.transform, "Label", label, size, primary ? CreamWhite : Cocoa, TextAlignmentOptions.Center, display && size >= 15f, false);
                Stretch(text.rectTransform, 12, 8, 12, 4);
            }
            var fx = image.gameObject.AddComponent<CandyButtonFx>();
            fx.gloss = btnGloss; fx.shade = btnShade; fx.baseGlossAlpha = glossAlpha; fx.baseShadeAlpha = shadeAlpha;
            return button;
        }

        /// <summary>装饰性美术层（Simple 精灵 + 纯色/透明度，不接射线、不参与圆角扫描；用于高光/底影/斜光/星芒等）。</summary>
        public static Image ArtLayer(Transform parent, string name, Sprite sprite, Color color, float x0, float y0, float x1, float y1)
        {
            var rt = Node(parent, name);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Simple; image.color = color; image.raycastTarget = false;
            Place(rt, x0, y0, x1, y1);
            return image;
        }

        /// <summary>糖果高光带（上亮下透）：压在卡片/面板/按钮面上做光泽。</summary>
        public static Image Gloss(Transform parent, string name, float x0, float y0, float x1, float y1, float alpha = 0.6f)
        {
            return ArtLayer(parent, name, GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, alpha), x0, y0, x1, y1);
        }

        /// <summary>糖果底影带（上透下暖）：压在卡片/面板/按钮面底部做体积感。</summary>
        public static Image Shade(Transform parent, string name, float x0, float y0, float x1, float y1, float alpha = 0.32f)
        {
            return ArtLayer(parent, name, GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, alpha), x0, y0, x1, y1);
        }

        /// <summary>四角星点缀（非射线、保比例）。</summary>
        public static Image Star(Transform parent, string name, float x0, float y0, float x1, float y1, Color color)
        {
            var image = ArtLayer(parent, name, GachaVisualStyle.Star, color, x0, y0, x1, y1);
            image.preserveAspect = true;
            return image;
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

        /// <summary>水平细线（相对父级比例范围），用于标题下划线/分隔。</summary>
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

        /// <summary>浅粉/奶油滚动区 + 顶锚网格 + 右侧草莓可拖动滑条（默认 26 逻辑像素，抽卡可传 30）。</summary>
        public static ScrollRect ScrollGrid(Transform parent, string name, out RectTransform content, out GridLayoutGroup grid, float barWidth = 26f)
        {
            var background = Panel(parent, name, A(PinkSoft, 0.55f), true);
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

            var track = Panel(background.transform, "ScrollTrack", A(PinkMid, 0.95f), true);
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
            var handle = Panel(slideArea, "Handle", Strawberry, true);
            handle.sprite = GachaVisualStyle.Pill;
            handle.type = Image.Type.Sliced;
            handle.rectTransform.SetAsLastSibling();
            Stretch(handle.rectTransform);
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            var barColors = scrollbar.colors;
            barColors.normalColor = Color.white;
            barColors.highlightedColor = new Color(1.08f, 1.04f, 1.04f, 1f);
            barColors.pressedColor = new Color(0.88f, 0.82f, 0.82f, 1f);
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
