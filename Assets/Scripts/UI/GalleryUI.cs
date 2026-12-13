using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>收藏展厅的构建语言：细边、暖白纸面与深海蓝底，不用发光描边堆叠。</summary>
    public static class GalleryUI
    {
        public static readonly Color Navy = CollectibleDatabase.Hex("#101F2C");
        public static readonly Color Deep = CollectibleDatabase.Hex("#08131E");
        public static readonly Color Surface = CollectibleDatabase.Hex("#1A3040");
        public static readonly Color Paper = CollectibleDatabase.Hex("#F3EFE5");
        public static readonly Color Gold = CollectibleDatabase.Hex("#D5B782");
        public static readonly Color Muted = CollectibleDatabase.Hex("#9FAFBA");
        public static readonly Color Ink = CollectibleDatabase.Hex("#253C4B");
        public static readonly Color Line = CollectibleDatabase.Hex("#3B4C58");

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Panel(Transform parent, string name, Color color, bool blocks = false)
        {
            var rt = Node(parent, name);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = CollectibleIconFactory.GetRoundedPanelSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = blocks;
            return image;
        }

        public static TMP_Text Text(Transform parent, string name, string value, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var rt = Node(parent, name);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(12f, size);
            text.fontSizeMax = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableWordWrapping = true;
            return text;
        }

        public static Button Button(Transform parent, string name, string label, bool primary = false, float size = 18f)
        {
            var image = Panel(parent, name, primary ? Gold : Surface, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.83f, 0.83f, 0.83f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.55f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            if (!string.IsNullOrEmpty(label))
            {
                var text = Text(image.transform, "Label", label, size, primary ? Deep : Paper, TextAlignmentOptions.Center);
                Stretch(text.rectTransform, 12, 6, 12, 6);
            }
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
            Place(line.rectTransform, 0.035f, y, 0.965f, y);
            line.rectTransform.sizeDelta = new Vector2(0, 1);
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

        public static ScrollRect ScrollGrid(Transform parent, string name, out RectTransform content, out GridLayoutGroup grid)
        {
            var background = Panel(parent, name, Deep, true);
            var scroll = background.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55;
            scroll.decelerationRate = 0.1f;
            var viewport = Panel(background.transform, "Viewport", Color.white, true);
            Stretch(viewport.rectTransform, 8, 8, 30, 8);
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
            grid.spacing = new Vector2(16, 16);
            grid.padding = new RectOffset(16, 16, 16, 20);
            grid.childAlignment = TextAnchor.UpperCenter;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;

            var track = Panel(background.transform, "ScrollTrack", Surface, true);
            track.rectTransform.anchorMin = new Vector2(1, 0);
            track.rectTransform.anchorMax = Vector2.one;
            track.rectTransform.pivot = new Vector2(1, 0.5f);
            track.rectTransform.offsetMin = new Vector2(-20, 14);
            track.rectTransform.offsetMax = new Vector2(-8, -14);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            var slideArea = Node(track.transform, "SlidingArea");
            Stretch(slideArea, 1, 1, 1, 1);
            var handle = Panel(slideArea, "Handle", Gold, true);
            Stretch(handle.rectTransform);
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            var responsive = content.gameObject.AddComponent<GalleryResponsiveGrid>();
            responsive.viewport = viewport.rectTransform;
            responsive.grid = grid;
            return scroll;
        }
    }
}
