using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 藏品详情浮层（抽卡卡片与图鉴共用）：只读展示完整描述/类别/价格与整批加价明细。
    /// 不再显示形态/品相（PullResult.condition 不读取）；星级药丸加宽占满标题下方一行。
    /// 右上角「关闭」按钮收起；点击空白不关闭（ESC 由 GachaStageUI / GameHUDController 处理）。
    /// </summary>
    public class CardDetailOverlay : MonoBehaviour
    {
        public bool IsOpen => gameObject.activeSelf;

        private TMP_Text _title, _rarityText, _metaText, _descText, _priceText;
        private Image _rarityPill, _icon, _artWindow, _artGlow;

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
            var dimmer = GalleryUI.Panel(root, "Dimmer", GalleryUI.A(GachaVisualStyle.MaskWarm, 0.26f), true);
            dimmer.sprite = null; dimmer.type = Image.Type.Simple;
            GalleryUI.Stretch(dimmer.rectTransform);

            GalleryUI.PlaceShadow(dimmer.transform, "SheetShadow", 0.283f, 0.118f, 0.717f, 0.878f, 14f, 8f);
            var frame = GalleryUI.Panel(dimmer.transform, "SheetFrame", GalleryUI.PinkMid, true);
            { var pop = frame.gameObject.AddComponent<CandyIntro>(); pop.fromScale = 0.94f; pop.duration = 0.15f; }
            GalleryUI.Place(frame.rectTransform, 0.28f, 0.14f, 0.72f, 0.87f);
            var sheet = GalleryUI.Panel(frame.transform, "Sheet", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 3, 3, 3, 3);
            // 详情面板质感：顶部暖光/底部暖影/右上星饰（在内容之下、非射线）。
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.955f, 0.92f, 0.62f), 0.015f, 0.52f, 0.985f, 0.992f);
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.13f), 0.015f, 0.01f, 0.985f, 0.30f);
            GalleryUI.ArtLayer(sheet.transform, "ArtPaper", GachaVisualStyle.Paper, Color.white, 0f, 0f, 1f, 1f);
            GalleryUI.Star(sheet.transform, "ArtSheetStar", 0.742f, 0.895f, 0.782f, 0.965f, GalleryUI.A(GalleryUI.Butter, 0.92f));

            _title = GalleryUI.Text(sheet.transform, "Title", "", 38, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(_title.rectTransform, 0.055f, 0.892f, 0.75f, 0.976f);

            var close = GalleryUI.Button(sheet.transform, "Close", "关闭", false, 20, true, true);
            GalleryUI.Place((RectTransform)close.transform, 0.79f, 0.896f, 0.955f, 0.976f);
            close.onClick.AddListener(Hide);

            GalleryUI.RuleBetween(sheet.transform, "TitleRule", 0.055f, 0.876f, 0.945f, GalleryUI.Line, 2f);

            // 星级药丸加宽（原形态药丸位置已并入）：整行居中。
            _rarityPill = GalleryUI.Panel(sheet.transform, "RarityPill", GachaVisualStyle.AccentSoft(RarityTier.Rare3), false, true);
            GalleryUI.Place(_rarityPill.rectTransform, 0.055f, 0.788f, 0.945f, 0.86f);
            GalleryUI.ArtLayer(_rarityPill.transform, "PillGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.52f), 0.02f, 0.46f, 0.98f, 0.95f);
            _rarityText = GalleryUI.Text(_rarityPill.transform, "Rarity", "", 20, GachaVisualStyle.AccentText(RarityTier.Rare3), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_rarityText.rectTransform, 8, 0, 8, 0);

            _artWindow = GalleryUI.Panel(sheet.transform, "ArtworkWindow", GachaVisualStyle.CocoaWindow);
            GalleryUI.Place(_artWindow.rectTransform, 0.055f, 0.49f, 0.945f, 0.775f);
            _artGlow = GalleryUI.Panel(_artWindow.transform, "ArtGlow", Color.white);
            _artGlow.sprite = GachaVisualStyle.Disc; _artGlow.type = Image.Type.Simple; _artGlow.preserveAspect = true; _artGlow.raycastTarget = false;
            GalleryUI.Place(_artGlow.rectTransform, 0.10f, 0.00f, 0.90f, 1.00f);
            _icon = GalleryUI.Panel(_artWindow.transform, "ItemArtwork", Color.white);
            _icon.type = Image.Type.Simple; _icon.preserveAspect = true; _icon.raycastTarget = false;
            GalleryUI.Stretch(_icon.rectTransform, 14, 10, 14, 10);
            GalleryUI.Frame(_artWindow.transform, "ArtRim", GalleryUI.A(GalleryUI.Butter, 0.50f), 3f);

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

        /// <summary>标题区只按星级：星级药丸 + 星色柔光；不再有形态药丸/标签。</summary>
        private void ApplyHeader(RarityTier rarity)
        {
            _rarityPill.color = GachaVisualStyle.AccentSoft(rarity);
            _rarityText.text = StarLabel(CollectibleDatabase.Rarities[rarity]);
            _rarityText.color = GachaVisualStyle.AccentText(rarity);
            Color glow = Color.Lerp(GachaVisualStyle.Accent(rarity), GachaVisualStyle.Butter, 0.25f);
            _artGlow.color = new Color(glow.r, glow.g, glow.b, 0.30f);
        }

        /// <summary>抽卡卡片详情：展示面价、类别、完整描述与整批加价归属（不读 condition/形态）。</summary>
        public void ShowPull(PullResult result)
        {
            if (result == null || result.item == null) return;
            ApplyHeader(result.rarity);
            _title.text = result.item.name;
            _title.color = GalleryUI.Cocoa;
            _icon.sprite = CollectibleIconFactory.GetIcon(result.item);
            _icon.color = Color.white;
            // Meta 仅显示类别 item.category，不再拼 condition/品相。
            _metaText.text = result.item.category;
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
            ApplyHeader(item.rarity);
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
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            CandyScreenFx.Pulse(); // 详情关闭：全局奶油柔光淡出（不改 active 同步语义）
        }
    }
}
