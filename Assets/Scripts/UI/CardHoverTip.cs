using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 翻牌舞台的紧凑悬停介绍（不挡点击、不占大浮层）：鼠标悬停已翻开的卡时在光标旁显示，
    /// 自动避开屏幕边缘（左右翻转 + 上下翻转 + 夹在画布内，留 14 单位安全边距）。
    /// 与 CardDetailOverlay（点击打开的完整详情/图鉴详情）独立。
    /// </summary>
    public sealed class CardHoverTip : MonoBehaviour
    {
        private const float Width = 430f;
        private const float Height = 214f;
        private const float Margin = 14f;
        private const float Offset = 16f;

        private Image _frame, _rarityPill, _icon;
        private TMP_Text _name, _rarityText, _category, _desc, _price;
        private RectTransform _rt;

        public bool IsShown => gameObject.activeSelf;

        public static CardHoverTip Create(Transform parent)
        {
            var root = GalleryUI.Node(parent, "CardHoverTip");
            var rt = (RectTransform)root;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(Width, Height);
            rt.anchoredPosition = Vector2.zero;
            var tip = root.gameObject.AddComponent<CardHoverTip>();
            tip.Build(rt);
            var cg = root.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false; cg.interactable = false;
            root.gameObject.SetActive(false);
            return tip;
        }

        private void Build(RectTransform root)
        {
            _rt = root;
            _frame = GalleryUI.Panel(root, "HoverFrame", GalleryUI.PinkMid, false, true);
            GalleryUI.Stretch(_frame.rectTransform);
            var sheet = GalleryUI.Panel(_frame.transform, "HoverSheet", GalleryUI.CreamWhite, false, true);
            GalleryUI.Stretch(sheet.rectTransform, 2f, 2f, 2f, 2f);
            GalleryUI.ArtLayer(sheet.transform, "HoverGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.97f, 0.93f, 0.55f), 0.01f, 0.55f, 0.99f, 0.995f);
            GalleryUI.ArtLayer(sheet.transform, "HoverShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.10f), 0.01f, 0.01f, 0.99f, 0.26f);
            // 左上角小图窗（不占大图位置）：紧凑展示卡面图标。
            var iconWindow = GalleryUI.Panel(sheet.transform, "HoverIconWindow", GachaVisualStyle.CocoaWindow, false, true);
            GalleryUI.Place(iconWindow.rectTransform, 0.045f, 0.18f, 0.30f, 0.86f);
            _icon = GalleryUI.Panel(iconWindow.transform, "HoverIcon", Color.white);
            _icon.type = Image.Type.Simple; _icon.preserveAspect = true; _icon.raycastTarget = false;
            GalleryUI.Stretch(_icon.rectTransform, 7, 7, 7, 7);
            _name = GalleryUI.Text(sheet.transform, "HoverName", "", 24, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(_name.rectTransform, 0.33f, 0.78f, 0.965f, 0.955f);
            _name.enableAutoSizing = true; _name.fontSizeMin = 18f; _name.fontSizeMax = 24f; _name.overflowMode = TextOverflowModes.Ellipsis; _name.enableWordWrapping = false;
            _rarityPill = GalleryUI.Panel(sheet.transform, "HoverRarityPill", GachaVisualStyle.AccentSoft(RarityTier.Rare3), false, true);
            GalleryUI.Place(_rarityPill.rectTransform, 0.33f, 0.60f, 0.62f, 0.765f);
            _rarityText = GalleryUI.Text(_rarityPill.transform, "HoverRarity", "", 17, GachaVisualStyle.AccentText(RarityTier.Rare3), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_rarityText.rectTransform, 6, 0, 6, 0);
            _category = GalleryUI.Text(sheet.transform, "HoverCategory", "", 16, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(_category.rectTransform, 0.645f, 0.60f, 0.965f, 0.765f);
            _category.overflowMode = TextOverflowModes.Ellipsis; _category.enableWordWrapping = false;
            _desc = GalleryUI.Text(sheet.transform, "HoverDesc", "", 17, GalleryUI.Cocoa, TextAlignmentOptions.TopLeft, false, true);
            GalleryUI.Place(_desc.rectTransform, 0.33f, 0.235f, 0.965f, 0.585f);
            _desc.enableAutoSizing = true; _desc.fontSizeMin = 13f; _desc.fontSizeMax = 17f; _desc.overflowMode = TextOverflowModes.Ellipsis; _desc.enableWordWrapping = true;
            _price = GalleryUI.Number(sheet.transform, "HoverPrice", "", 23, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, true);
            GalleryUI.Place(_price.rectTransform, 0.33f, 0.035f, 0.965f, 0.215f);
            _price.enableAutoSizing = true; _price.fontSizeMin = 14f; _price.fontSizeMax = 23f; _price.overflowMode = TextOverflowModes.Ellipsis; _price.enableWordWrapping = false;
        }

        /// <summary>显示某张卡的悬停信息，并放到鼠标位置（自动避让屏幕四边）。</summary>
        public void Show(PullResult result, Vector2 screenPos)
        {
            if (result == null || result.item == null) return;
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            _name.text = result.item.name;
            _rarityText.text = cfg.displayName ?? string.Empty;
            _rarityPill.color = GachaVisualStyle.AccentSoft(result.rarity);
            _rarityText.color = GachaVisualStyle.AccentText(result.rarity);
            _category.text = result.item.category ?? string.Empty;
            _desc.text = string.IsNullOrEmpty(result.item.desc) ? "暂无描述" : result.item.desc;
            _icon.sprite = CollectibleIconFactory.GetIcon(result.item);
            string priceLine = "成交价 " + CollectibleDatabase.FormatMoney(result.finalPrice, true);
            if (result.isCrit && result.critBonus > 0)
                priceLine += " · 整批加价 +" + CollectibleDatabase.FormatMoney(result.critBonus, true);
            _price.text = priceLine;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            MoveTo(screenPos);
        }

        public void MoveTo(Vector2 screenPos)
        {
            if (_rt == null || _rt.parent == null) return;
            var parent = _rt.parent as RectTransform;
            if (parent == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, null, out var local)) return;
            // 转成父级左下角坐标（root 锚点/轴心在左下，尺寸固定）。
            Vector2 cursor = local + new Vector2(parent.rect.width * parent.pivot.x, parent.rect.height * parent.pivot.y);
            float parentW = parent.rect.width, parentH = parent.rect.height;
            if (parentW <= 1f || parentH <= 1f) { _rt.anchoredPosition = cursor; return; }
            float w = _rt.rect.width > 1f ? _rt.rect.width : Width;
            float h = _rt.rect.height > 1f ? _rt.rect.height : Height;
            float left = cursor.x + Offset;
            if (left + w > parentW - Margin) left = cursor.x - Offset - w;
            left = Mathf.Clamp(left, Margin, Mathf.Max(Margin, parentW - w - Margin));
            // 优先在光标右下；下方放不下则翻到光标上方；最后夹在画布内（含上下边距）。
            float top = cursor.y - Offset;
            if (top - h < Margin) top = cursor.y + Offset + h;
            top = Mathf.Clamp(top, Margin + h, Mathf.Max(Margin + h, parentH - Margin));
            _rt.anchoredPosition = new Vector2(left, top);
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
