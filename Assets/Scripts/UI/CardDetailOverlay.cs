using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 藏品详情浮层：抽卡卡片落定后点击查看完整描述/形态/加价明细；图鉴里点击藏品也复用它。
    /// 只读展示，不参与结算；点击空白或「关闭」收起。
    /// </summary>
    public class CardDetailOverlay : MonoBehaviour
    {
        public bool IsOpen => gameObject.activeSelf;

        private TMP_Text _title, _rarityText, _formText, _metaText, _descText, _priceText, _newTagText;
        private Image _rarityPill, _formPill, _icon, _artWindow, _artGlow, _newTagBg;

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
            var dimmer = GalleryUI.Panel(root, "Dimmer", GalleryUI.A(GalleryUI.EmeraldBlack, 0.84f), true);
            dimmer.sprite = null; dimmer.type = Image.Type.Simple;
            GalleryUI.Stretch(dimmer.rectTransform);
            var dimButton = dimmer.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.targetGraphic = dimmer;
            dimButton.onClick.AddListener(Hide);

            var sheet = GalleryUI.Panel(dimmer.transform, "Sheet", GalleryUI.Pine, true);
            GalleryUI.Place(sheet.rectTransform, 0.30f, 0.13f, 0.70f, 0.87f);
            // 吞掉落在面板上的点击，只有点空白或「关闭」才收起。
            var sheetButton = sheet.gameObject.AddComponent<Button>();
            sheetButton.transition = Selectable.Transition.None;
            sheetButton.targetGraphic = sheet;
            sheetButton.onClick.AddListener(() => { });
            GalleryUI.Frame(sheet.transform, "SheetEdge", GalleryUI.A(GalleryUI.Brass, 0.75f));

            _title = GalleryUI.Text(sheet.transform, "Title", "", 32, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(_title.rectTransform, 0.07f, 0.885f, 0.93f, 0.952f);
            GalleryUI.RuleBetween(sheet.transform, "TitleRule", 0.07f, 0.878f, 0.93f, GalleryUI.A(GalleryUI.Brass, 0.6f), 1.5f);

            _rarityPill = GalleryUI.Panel(sheet.transform, "RarityPill", GachaVisualStyle.DeepAccent(RarityTier.Rare3));
            GalleryUI.Place(_rarityPill.rectTransform, 0.07f, 0.795f, 0.46f, 0.86f);
            _rarityText = GalleryUI.Text(_rarityPill.transform, "Rarity", "", 14, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_rarityText.rectTransform, 4, 0, 4, 0);

            _formPill = GalleryUI.Panel(sheet.transform, "FormPill", CollectibleDatabase.Hex("#D6C9B2"));
            GalleryUI.Place(_formPill.rectTransform, 0.49f, 0.795f, 0.77f, 0.86f);
            _formText = GalleryUI.Text(_formPill.transform, "FormLabel", "", 12.5f, GalleryUI.Ink, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(_formText.rectTransform, 4, 0, 4, 0);

            _newTagBg = GalleryUI.Panel(sheet.transform, "NewTag", GalleryUI.Wine);
            GalleryUI.Place(_newTagBg.rectTransform, 0.80f, 0.795f, 0.93f, 0.86f);
            _newTagText = GalleryUI.Text(_newTagBg.transform, "NewLabel", "新藏", 11.5f, GalleryUI.Cream, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(_newTagText.rectTransform, 3, 0, 3, 0);

            _artWindow = GalleryUI.Panel(sheet.transform, "ArtworkWindow", CollectibleDatabase.Hex("#0E1B17"));
            GalleryUI.Place(_artWindow.rectTransform, 0.07f, 0.515f, 0.93f, 0.785f);
            _artGlow = GalleryUI.Panel(_artWindow.transform, "ArtGlow", Color.white);
            _artGlow.sprite = GachaVisualStyle.Disc; _artGlow.type = Image.Type.Simple; _artGlow.preserveAspect = true; _artGlow.raycastTarget = false;
            GalleryUI.Place(_artGlow.rectTransform, 0.12f, 0.02f, 0.88f, 0.98f);
            _icon = GalleryUI.Panel(_artWindow.transform, "ItemArtwork", Color.white);
            _icon.type = Image.Type.Simple; _icon.preserveAspect = true; _icon.raycastTarget = false;
            GalleryUI.Stretch(_icon.rectTransform, 12, 8, 12, 8);
            GalleryUI.Frame(_artWindow.transform, "ArtFrame", GalleryUI.A(GalleryUI.Brass, 0.5f));

            _metaText = GalleryUI.Text(sheet.transform, "Meta", "", 15, GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(_metaText.rectTransform, 0.07f, 0.452f, 0.93f, 0.505f);
            _descText = GalleryUI.Text(sheet.transform, "Description", "", 18, GalleryUI.Cream, TextAlignmentOptions.TopLeft, false, true);
            GalleryUI.Place(_descText.rectTransform, 0.07f, 0.245f, 0.93f, 0.44f);
            _descText.enableAutoSizing = true; _descText.fontSizeMin = 11f; _descText.fontSizeMax = 18f; _descText.overflowMode = TextOverflowModes.Ellipsis;
            _priceText = GalleryUI.Text(sheet.transform, "Price", "", 26, GalleryUI.BrassBright, TextAlignmentOptions.TopLeft, true, true);
            GalleryUI.Place(_priceText.rectTransform, 0.07f, 0.135f, 0.93f, 0.235f);
            _priceText.fontSizeMin = 12f; _priceText.fontSizeMax = 26f;

            var hint = GalleryUI.Text(sheet.transform, "Hint", "点击空白处关闭", 13, GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(hint.rectTransform, 0.07f, 0.045f, 0.62f, 0.11f);
            var close = GalleryUI.Button(sheet.transform, "Close", "关闭", false, 17, false, true);
            GalleryUI.Place((RectTransform)close.transform, 0.72f, 0.04f, 0.93f, 0.115f);
            close.onClick.AddListener(Hide);
        }

        private static string StarLabel(RarityVisualConfig cfg)
        {
            string name = cfg.displayName ?? string.Empty;
            int space = name.IndexOf(' ');
            if (space >= 0) name = name.Substring(space + 1);
            return new string('★', (int)cfg.tier) + " " + name;
        }

        private void ApplyHeader(Color accent, RarityTier rarity, int tier, bool showForm, bool isNew)
        {
            _rarityPill.color = GachaVisualStyle.DeepAccent(rarity);
            _rarityText.text = StarLabel(CollectibleDatabase.Rarities[rarity]);
            _rarityText.color = GachaVisualStyle.AccentText(rarity);
            _formPill.gameObject.SetActive(showForm);
            if (showForm)
            {
                _formPill.color = tier == 0 ? CollectibleDatabase.Hex("#D6C9B2") : GachaVisualStyle.FormAccent(tier);
                _formText.text = GachaVisualStyle.FormLabel(tier);
                _formText.color = tier == 2 ? GalleryUI.Cream : GalleryUI.Ink;
            }
            _newTagBg.gameObject.SetActive(isNew);
            _artGlow.color = new Color(GachaVisualStyle.FormGlow(tier).r, GachaVisualStyle.FormGlow(tier).g, GachaVisualStyle.FormGlow(tier).b, 0.32f);
        }

        /// <summary>抽卡卡片详情：展示面价、形态、完整描述与整批加价归属。</summary>
        public void ShowPull(PullResult result)
        {
            if (result == null || result.item == null) return;
            int tier = Mathf.Clamp(result.dollTier, 0, 2);
            ApplyHeader(GachaVisualStyle.Accent(result.rarity), result.rarity, tier, true, result.isNew);
            _title.text = result.item.name;
            _title.color = GalleryUI.Cream;
            _icon.sprite = CollectibleIconFactory.GetIcon(result.item);
            _icon.color = Color.white;
            string condition = result.condition != null ? result.condition.label : string.Empty;
            _metaText.text = (string.IsNullOrEmpty(condition) ? string.Empty : condition + " · ") + result.item.category;
            _descText.text = string.IsNullOrEmpty(result.item.desc) ? "暂无描述" : result.item.desc;
            string priceLine = "成交价 " + CollectibleDatabase.FormatMoney(result.finalPrice, true);
            if (result.isCrit && result.critBonus > 0)
                priceLine += $"\n<size=62%><color=#E4C47E>触发富豪竞价 · 整批加价 +{CollectibleDatabase.FormatMoney(result.critBonus)}（不计入面价）</color></size>";
            _priceText.text = priceLine;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        /// <summary>图鉴藏品详情：完整描述 + 最高成交/收藏次数；未解锁也能读描述。</summary>
        public void ShowCollectible(CollectibleDef item, bool unlocked, CollectionRecord record)
        {
            if (item == null) return;
            ApplyHeader(GachaVisualStyle.Accent(item.rarity), item.rarity, 0, false, false);
            _title.text = unlocked ? item.name : "未发现 · " + item.category;
            _title.color = unlocked ? GalleryUI.Cream : GalleryUI.Muted;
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
