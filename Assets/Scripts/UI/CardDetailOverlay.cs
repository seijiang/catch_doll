using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 藏品详情浮层（抽卡卡片与图鉴共用）：只读展示完整描述/形态/加价明细。
    /// 右上角「关闭」按钮收起；点击空白不关闭（ESC 由 GachaStageUI / GameHUDController 处理）。
    /// </summary>
    public class CardDetailOverlay : MonoBehaviour
    {
        public bool IsOpen => gameObject.activeSelf;

        private TMP_Text _title, _rarityText, _formText, _metaText, _descText, _priceText;
        private Image _rarityPill, _formPill, _icon, _artWindow, _artGlow;

        public static CardDetailOverlay Create(Transform parent)
        {
            var root = GalleryUI.Node(parent, "CardDetailOverlay");
            GalleryUI.Stretch(root);
            var overlay = root.gameObject.AddComponent<CardDetailOverlay>();
            overlay.Build(root);
            root.gameObject.SetActive(false);
            return overlay;
        }

        private void Build(RectTransform root)
        {
            // 只挡点击、不响应点击：点空白处不会关闭详情。
            var dimmer = GalleryUI.Panel(root, "Dimmer", GalleryUI.A(GalleryUI.Cocoa, 0.36f), true);
            dimmer.sprite = null; dimmer.type = Image.Type.Simple;
            GalleryUI.Stretch(dimmer.rectTransform);

            GalleryUI.PlaceShadow(dimmer.transform, "SheetShadow", 0.283f, 0.118f, 0.717f, 0.878f, 14f, 8f);
            var frame = GalleryUI.Panel(dimmer.transform, "SheetFrame", GalleryUI.PinkMid, true);
            GalleryUI.Place(frame.rectTransform, 0.28f, 0.14f, 0.72f, 0.87f);
            var sheet = GalleryUI.Panel(frame.transform, "Sheet", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 3, 3, 3, 3);

            _title = GalleryUI.Text(sheet.transform, "Title", "", 38, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(_title.rectTransform, 0.055f, 0.892f, 0.75f, 0.976f);

            var close = GalleryUI.Button(sheet.transform, "Close", "关闭", false, 20, true, true);
            GalleryUI.Place((RectTransform)close.transform, 0.79f, 0.896f, 0.955f, 0.976f);
            close.onClick.AddListener(Hide);

            GalleryUI.RuleBetween(sheet.transform, "TitleRule", 0.055f, 0.876f, 0.945f, GalleryUI.Line, 2f);

            _rarityPill = GalleryUI.Panel(sheet.transform, "RarityPill", GachaVisualStyle.AccentSoft(RarityTier.Rare3), false, true);
            GalleryUI.Place(_rarityPill.rectTransform, 0.055f, 0.788f, 0.48f, 0.86f);
            _rarityText = GalleryUI.Text(_rarityPill.transform, "Rarity", "", 20, GachaVisualStyle.AccentText(RarityTier.Rare3), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_rarityText.rectTransform, 8, 0, 8, 0);

            _formPill = GalleryUI.Panel(sheet.transform, "FormPill", GachaVisualStyle.FormSoft(0), false, true);
            GalleryUI.Place(_formPill.rectTransform, 0.51f, 0.788f, 0.82f, 0.86f);
            _formText = GalleryUI.Text(_formPill.transform, "FormLabel", "", 19, GachaVisualStyle.FormText(0), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_formText.rectTransform, 8, 0, 8, 0);

            _artWindow = GalleryUI.Panel(sheet.transform, "ArtworkWindow", GachaVisualStyle.CocoaWindow);
            GalleryUI.Place(_artWindow.rectTransform, 0.055f, 0.49f, 0.945f, 0.775f);
            _artGlow = GalleryUI.Panel(_artWindow.transform, "ArtGlow", Color.white);
            _artGlow.sprite = GachaVisualStyle.Disc; _artGlow.type = Image.Type.Simple; _artGlow.preserveAspect = true; _artGlow.raycastTarget = false;
            GalleryUI.Place(_artGlow.rectTransform, 0.10f, 0.00f, 0.90f, 1.00f);
            _icon = GalleryUI.Panel(_artWindow.transform, "ItemArtwork", Color.white);
            _icon.type = Image.Type.Simple; _icon.preserveAspect = true; _icon.raycastTarget = false;
            GalleryUI.Stretch(_icon.rectTransform, 14, 10, 14, 10);

            _metaText = GalleryUI.Text(sheet.transform, "Meta", "", 19, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(_metaText.rectTransform, 0.055f, 0.432f, 0.945f, 0.486f);
            _descText = GalleryUI.Text(sheet.transform, "Description", "", 22, GalleryUI.Cocoa, TextAlignmentOptions.TopLeft, false, true);
            GalleryUI.Place(_descText.rectTransform, 0.055f, 0.222f, 0.945f, 0.424f);
            _descText.enableAutoSizing = true; _descText.fontSizeMin = 15f; _descText.fontSizeMax = 22f; _descText.overflowMode = TextOverflowModes.Ellipsis;
            // 成交价/加价（金额）用 Noto 粗体，避免快乐体的 0 呈现斜方框。
            _priceText = GalleryUI.Number(sheet.transform, "Price", "", 33, GalleryUI.StrawberryDeep, TextAlignmentOptions.TopLeft, true);
            GalleryUI.Place(_priceText.rectTransform, 0.055f, 0.082f, 0.945f, 0.208f);
            _priceText.fontSizeMin = 17f; _priceText.fontSizeMax = 33f;
        }

        private static string StarLabel(RarityVisualConfig cfg)
        {
            string name = cfg.displayName ?? string.Empty;
            int space = name.IndexOf(' ');
            if (space >= 0) name = name.Substring(space + 1);
            return new string('★', (int)cfg.tier) + " " + name;
        }

        private void ApplyHeader(RarityTier rarity, int tier, bool showForm)
        {
            _rarityPill.color = GachaVisualStyle.AccentSoft(rarity);
            _rarityText.text = StarLabel(CollectibleDatabase.Rarities[rarity]);
            _rarityText.color = GachaVisualStyle.AccentText(rarity);
            _formPill.gameObject.SetActive(showForm);
            if (showForm)
            {
                _formPill.color = GachaVisualStyle.FormSoft(tier);
                _formText.text = GachaVisualStyle.FormLabel(tier);
                _formText.color = GachaVisualStyle.FormText(tier);
            }
            Color glow = GachaVisualStyle.FormGlow(tier);
            _artGlow.color = new Color(glow.r, glow.g, glow.b, 0.30f);
        }

        /// <summary>抽卡卡片详情：展示面价、形态、完整描述与整批加价归属。</summary>
        public void ShowPull(PullResult result)
        {
            if (result == null || result.item == null) return;
            int tier = Mathf.Clamp(result.dollTier, 0, 2);
            ApplyHeader(result.rarity, tier, true);
            _title.text = result.item.name;
            _title.color = GalleryUI.Cocoa;
            _icon.sprite = CollectibleIconFactory.GetIcon(result.item);
            _icon.color = Color.white;
            string condition = result.condition != null ? result.condition.label : string.Empty;
            _metaText.text = (string.IsNullOrEmpty(condition) ? string.Empty : condition + " · ") + result.item.category;
            _descText.text = string.IsNullOrEmpty(result.item.desc) ? "暂无描述" : result.item.desc;
            string priceLine = "成交价 " + CollectibleDatabase.FormatMoney(result.finalPrice, true);
            if (result.isCrit && result.critBonus > 0)
                priceLine += $"\n<size=60%><color=#C43A50>触发富豪竞价 · 整批加价 +{CollectibleDatabase.FormatMoney(result.critBonus)}（不计入面价）</color></size>";
            _priceText.text = priceLine;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        /// <summary>图鉴藏品详情：完整描述 + 最高成交/收藏次数；未解锁也能读描述。</summary>
        public void ShowCollectible(CollectibleDef item, bool unlocked, CollectionRecord record)
        {
            if (item == null) return;
            ApplyHeader(item.rarity, 0, false);
            _title.text = unlocked ? item.name : "未发现 · " + item.category;
            _title.color = unlocked ? GalleryUI.Cocoa : GalleryUI.CocoaSoft;
            _icon.sprite = CollectibleIconFactory.GetIcon(item);
            _icon.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.38f);
            _metaText.text = item.category + (unlocked ? " · 已入藏" : " · 尚未入藏，抽到后解锁记录");
            _descText.text = string.IsNullOrEmpty(item.desc) ? "暂无描述" : item.desc;
            _priceText.text = unlocked && record != null
                ? $"最高成交 {CollectibleDatabase.FormatMoney(record.bestPrice, true)} · 已收藏 ×{record.count}"
                : "尚未入藏";
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
