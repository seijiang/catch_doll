using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CatchDoll.Audio;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>可重绑的品质卡片：饱和品质渐变底、亮边框、内发光、58% 图稿窗与金色大售价。翻转只操作内部视觉层，不干扰网格占位。</summary>
    public class HoloCardItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerClickHandler
    {
        public RectTransform cardRoot;
        public Image backFaceImage, backGlowBorder, frontFrameImage, holoFoilOverlay, itemIconImage, rarityBadgeBg;
        public GameObject frontContainer;
        public TMP_Text rarityText, newTagText, nameText, conditionText, priceText;
        public GameObject newTagRoot;
        public PullResult Result { get; private set; }
        public bool IsRevealed { get; private set; }
        public bool IsFlipping { get; private set; }
        private Action<HoloCardItem> _onRevealed;
        private Material _holoMatInstance;
        private bool _notified, _hovering;
        private Vector2 _targetTilt, _tilt;
        private Coroutine _flip;
        private float _lastWidth;
        private Image _frontBody, _frontGradient, _innerGlow, _artWindow, _artGlow, _backHalo, _backRing, _backDoll, _newTagBg;
        private TMP_Text _backStars, _backLabel, _backBrand;
        private Color _accent;

        public void Bind(PullResult result, Shader holoShader, bool startRevealed, Action<HoloCardItem> onRevealed)
        {
            StopAllCoroutines(); _flip = null;
            ReleaseMaterial();
            Result = result; _onRevealed = onRevealed;
            IsRevealed = startRevealed; IsFlipping = false; _notified = startRevealed;
            _hovering = false; _tilt = _targetTilt = Vector2.zero; _lastWidth = -1;
            ResetPose();
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            _accent = GachaVisualStyle.Accent(result.rarity);
            if (backFaceImage != null) { backFaceImage.sprite = GachaVisualStyle.SealedGradient(result.rarity); backFaceImage.type = Image.Type.Sliced; backFaceImage.color = Color.white; }
            if (backGlowBorder != null) backGlowBorder.color = _accent;
            if (frontFrameImage != null) frontFrameImage.color = _accent;
            if (_frontBody != null) _frontBody.color = DeepBase(result.rarity);
            if (_frontGradient != null) { _frontGradient.sprite = GachaVisualStyle.CardGradient(result.rarity); _frontGradient.color = Color.white; }
            if (_innerGlow != null) _innerGlow.color = new Color(_accent.r, _accent.g, _accent.b, 0.55f);
            if (_artWindow != null) _artWindow.color = new Color(0.04f, 0.05f, 0.11f, 0.34f);
            if (_artGlow != null) _artGlow.color = new Color(_accent.r, _accent.g, _accent.b, 0.38f);
            if (_backHalo != null) _backHalo.color = new Color(_accent.r, _accent.g, _accent.b, 0.42f);
            if (_backRing != null) _backRing.color = new Color(_accent.r, _accent.g, _accent.b, 0.78f);
            if (_backDoll != null) _backDoll.color = Color.white;
            if (_backStars != null) { _backStars.text = new string('★', (int)result.rarity); _backStars.color = Color.Lerp(_accent, Color.white, 0.25f); }
            if (_backLabel != null) { _backLabel.text = cfg.displayName + " · 点击翻开"; _backLabel.color = GachaVisualStyle.Muted; }
            if (rarityBadgeBg != null) rarityBadgeBg.color = Color.Lerp(GachaVisualStyle.Backdrop, _accent, 0.30f);
            if (rarityText != null) { rarityText.text = StarLabel(cfg); rarityText.color = Color.Lerp(_accent, Color.white, 0.45f); }
            if (newTagRoot == null && newTagText != null) newTagRoot = newTagText.transform.parent.gameObject;
            if (newTagRoot != null) newTagRoot.SetActive(result.isNew);
            if (_newTagBg != null) _newTagBg.color = CollectibleDatabase.Hex("#FF4D8D");
            if (newTagText != null) { newTagText.text = "NEW"; newTagText.color = Color.white; newTagText.gameObject.SetActive(result.isNew); }
            if (itemIconImage != null) { itemIconImage.sprite = CollectibleIconFactory.GetIcon(result.item); itemIconImage.color = Color.white; }
            if (nameText != null) { nameText.text = result.item.name; nameText.color = GachaVisualStyle.Text; }
            if (conditionText != null) { conditionText.text = $"{result.condition.label} · {result.item.category}"; conditionText.color = new Color(0.93f, 0.95f, 1f, 0.95f); }
            if (priceText != null)
            {
                string price = CollectibleDatabase.FormatMoney(result.finalPrice, true);
                priceText.text = result.isCrit
                    ? $"<color=#FFD166>{price}</color> <color=#FF8FB6>×2</color>"
                    : $"<color=#FFD166>{price}</color>";
            }
            if (holoFoilOverlay != null)
            {
                holoFoilOverlay.raycastTarget = false;
                holoFoilOverlay.gameObject.SetActive(holoShader != null && result.rarity >= RarityTier.Epic4);
                if (holoShader != null && result.rarity >= RarityTier.Epic4)
                {
                    _holoMatInstance = new Material(holoShader) { name = "品质箔膜_" + result.item.id };
                    _holoMatInstance.SetColor("_RarityColor", _accent);
                    _holoMatInstance.SetFloat("_HoloIntensity", result.rarity == RarityTier.Mythic6 ? 0.80f : result.rarity == RarityTier.Legend5 ? 0.64f : 0.32f);
                    _holoMatInstance.SetFloat("_ShimmerSpeed", 0.4f);
                    holoFoilOverlay.material = _holoMatInstance;
                    holoFoilOverlay.color = new Color(1, 1, 1, result.rarity >= RarityTier.Legend5 ? 0.44f : 0.26f);
                }
            }
            ApplyFaceVisibility(startRevealed);
        }

        /// <summary>"★★★★★ 传说"：星级 + 中文品质名，替代英文眉题。</summary>
        private static string StarLabel(RarityVisualConfig cfg)
        {
            string name = cfg.displayName ?? string.Empty;
            int space = name.IndexOf(' ');
            if (space >= 0) name = name.Substring(space + 1);
            return new string('★', (int)cfg.tier) + " " + name;
        }

        /// <summary>卡面底盘深色：低亮度、带品质倾向，既保证文字对比，也满足旧检查的"深色底"。</summary>
        private static Color DeepBase(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return CollectibleDatabase.Hex("#1B1040");
                case RarityTier.Legend5: return CollectibleDatabase.Hex("#2A1A0A");
                case RarityTier.Mythic6: return CollectibleDatabase.Hex("#2B0A16");
                default: return CollectibleDatabase.Hex("#0A1F44");
            }
        }

        private void ApplyFaceVisibility(bool front)
        {
            if (backFaceImage != null) backFaceImage.gameObject.SetActive(!front);
            if (backGlowBorder != null) backGlowBorder.gameObject.SetActive(!front);
            if (frontContainer != null) frontContainer.SetActive(front);
        }
        private void NotifyOnce() { if (_notified) return; _notified = true; _onRevealed?.Invoke(this); }
        public void RevealImmediate()
        {
            if (_flip != null) StopCoroutine(_flip);
            _flip = null; IsFlipping = false;
            bool notify = !IsRevealed;
            IsRevealed = true; ApplyFaceVisibility(true); ResetPose();
            if (notify) NotifyOnce();
        }
        public void TriggerFlip(bool playSfx = true)
        {
            if (IsRevealed || IsFlipping || !isActiveAndEnabled) return;
            IsFlipping = true;
            _flip = StartCoroutine(FlipRoutine(playSfx));
        }
        private IEnumerator FlipRoutine(bool sound)
        {
            if (sound) ProceduralAudioEngine.Instance?.PlayFlip((int)Result.rarity);
            // 翻牌 0.36 秒 + 落定轻弹 0.08 秒 = 0.44 秒，落在 0.35–0.45 秒区间。
            const float duration = 0.36f;
            bool special = Result.rarity >= RarityTier.Legend5;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / duration);
                if (u >= 0.5f && !IsRevealed) { IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce(); }
                float yaw;
                if (u < 0.5f) { float k = u / 0.5f; yaw = Mathf.Lerp(0f, 90f, 1f - Mathf.Pow(1f - k, 2f)); }
                else { float k = (u - 0.5f) / 0.5f; yaw = Mathf.Lerp(-90f, 0f, 1f - Mathf.Pow(1f - k, 3f)); }
                float pop = Mathf.Sin(u * Mathf.PI) * (special ? 0.075f : 0.05f)
                    + (u > 0.55f ? Mathf.Sin(Mathf.Clamp01((u - 0.55f) / 0.45f) * Mathf.PI) * 0.03f : 0f);
                if (cardRoot != null) { cardRoot.localRotation = Quaternion.Euler(0, yaw, 0); cardRoot.localScale = Vector3.one * (1f + pop); }
                yield return null;
            }
            IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
            // 落定轻弹只作用于卡片内部视觉层，不改外层网格尺寸。
            const float settle = 0.08f;
            for (float t = 0; t < settle; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / settle);
                if (cardRoot != null)
                {
                    cardRoot.localRotation = Quaternion.identity;
                    cardRoot.localScale = Vector3.one * (1f + Mathf.Sin(u * Mathf.PI) * (special ? 0.055f : 0.03f));
                }
                yield return null;
            }
            IsFlipping = false; _flip = null; ResetPose();
        }
        private void Update()
        {
            if (IsFlipping || cardRoot == null) return;
            if (!IsRevealed)
            {
                if (_backHalo != null && Result != null && Result.rarity >= RarityTier.Legend5)
                    _backHalo.color = new Color(_accent.r, _accent.g, _accent.b, 0.42f + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.10f);
                return;
            }
            // 百连中静止的卡片不逐帧重写姿态与材质参数。
            if (!_hovering && _tilt == Vector2.zero) return;
            _tilt = Vector2.Lerp(_tilt, _hovering ? _targetTilt : Vector2.zero, Time.unscaledDeltaTime * 10);
            if (!_hovering && _tilt.sqrMagnitude < 0.0001f) _tilt = Vector2.zero;
            cardRoot.localRotation = Quaternion.Euler(-_tilt.y * 4f, _tilt.x * 5f, 0);
            if (_holoMatInstance != null) _holoMatInstance.SetVector("_Tilt", new Vector4(_tilt.x, _tilt.y, 0, 0));
        }
        private void LateUpdate()
        {
            if (cardRoot == null || Mathf.Abs(_lastWidth - cardRoot.rect.width) < 0.5f) return;
            _lastWidth = cardRoot.rect.width;
            float scale = Mathf.Clamp(_lastWidth / 230f, 0.82f, 1.55f);
            SizeLabel(rarityText, 13.5f * scale); SizeLabel(nameText, 22f * scale);
            SizeLabel(conditionText, 13.5f * scale); SizeLabel(priceText, 29f * scale); SizeLabel(newTagText, 12f * scale);
            SizeLabel(_backStars, 22f * scale); SizeLabel(_backLabel, 13f * scale); SizeLabel(_backBrand, 13f * scale);
        }
        private static void SizeLabel(TMP_Text text, float size)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = Mathf.Max(7f, size * 0.58f);
            text.fontSizeMax = size; text.fontSize = size;
        }
        public void OnPointerClick(PointerEventData eventData)
        {
            // 不实现拖拽接口，继续由父 ScrollRect 接管拖动；松手位移也必须在点击阈值内。
            float threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging || !eventData.eligibleForClick ||
                (eventData.position - eventData.pressPosition).sqrMagnitude > threshold * threshold) return;
            TriggerFlip();
        }
        public void OnPointerEnter(PointerEventData eventData) { _hovering = true; }
        public void OnPointerExit(PointerEventData eventData) { _hovering = false; _targetTilt = Vector2.zero; }
        public void OnPointerMove(PointerEventData eventData)
        {
            if (cardRoot == null || !IsRevealed) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardRoot, eventData.position, eventData.enterEventCamera, out var pos))
                _targetTilt = new Vector2(Mathf.Clamp(pos.x / Mathf.Max(1, cardRoot.rect.width / 2), -1, 1), Mathf.Clamp(pos.y / Mathf.Max(1, cardRoot.rect.height / 2), -1, 1));
        }
        private void ResetPose() { if (cardRoot != null) { cardRoot.localRotation = Quaternion.identity; cardRoot.localScale = Vector3.one; } }
        private void OnDisable() { StopAllCoroutines(); _flip = null; IsFlipping = false; _hovering = false; _targetTilt = _tilt = Vector2.zero; ResetPose(); }
        private void ReleaseMaterial() { if (holoFoilOverlay != null) holoFoilOverlay.material = null; if (_holoMatInstance != null) Destroy(_holoMatInstance); _holoMatInstance = null; }
        private void OnDestroy() { ReleaseMaterial(); }

        private static Image Panel(Transform parent, string name, Color color, bool blocks = false)
        {
            var image = GalleryUI.Panel(parent, name, color, blocks);
            return image;
        }

        public static HoloCardItem Create(Transform parent)
        {
            var slot = GalleryUI.Node(parent, "HoloCard");
            var card = slot.gameObject.AddComponent<HoloCardItem>();
            card.cardRoot = GalleryUI.Node(slot, "CardVisual"); GalleryUI.Stretch(card.cardRoot, 3, 3, 3, 3);

            // 未翻开：品质色亮边框 + 深色品质渐变背板 + 毛绒公仔徽记。
            card.backGlowBorder = Panel(card.cardRoot, "BackEdge", GachaVisualStyle.Accent(RarityTier.Rare3)); GalleryUI.Stretch(card.backGlowBorder.rectTransform);
            card.backFaceImage = Panel(card.backGlowBorder.transform, "SealedBack", GachaVisualStyle.Backdrop, true);
            card.backFaceImage.sprite = GachaVisualStyle.SealedGradient(RarityTier.Rare3); card.backFaceImage.type = Image.Type.Sliced;
            GalleryUI.Stretch(card.backFaceImage.rectTransform, 3, 3, 3, 3);
            card._backHalo = Panel(card.backFaceImage.transform, "CrestGlow", Color.white);
            card._backHalo.sprite = GachaVisualStyle.Disc; card._backHalo.type = Image.Type.Simple;
            card._backHalo.preserveAspect = true; GalleryUI.Place(card._backHalo.rectTransform, 0.12f, 0.28f, 0.88f, 0.80f);
            card._backRing = Panel(card.backFaceImage.transform, "CrestRing", Color.white);
            card._backRing.sprite = GachaVisualStyle.Ring; card._backRing.type = Image.Type.Simple;
            card._backRing.preserveAspect = true; GalleryUI.Place(card._backRing.rectTransform, 0.25f, 0.34f, 0.75f, 0.73f);
            card._backDoll = Panel(card.backFaceImage.transform, "SealedDoll", Color.white);
            card._backDoll.sprite = CollectibleIconFactory.GetPlushBurstSprite(); card._backDoll.type = Image.Type.Simple;
            card._backDoll.preserveAspect = true; GalleryUI.Place(card._backDoll.rectTransform, 0.31f, 0.40f, 0.69f, 0.69f);
            card._backBrand = GalleryUI.Text(card.backFaceImage.transform, "SealedBrand", "亿万娃娃屋", 13, GachaVisualStyle.Muted, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backBrand.rectTransform, 0.10f, 0.865f, 0.90f, 0.94f);
            card._backStars = GalleryUI.Text(card.backFaceImage.transform, "SealedStars", "", 22, GachaVisualStyle.Text, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backStars.rectTransform, 0.08f, 0.255f, 0.92f, 0.355f);
            card._backLabel = GalleryUI.Text(card.backFaceImage.transform, "SealedLabel", "", 13, GachaVisualStyle.Muted, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(card._backLabel.rectTransform, 0.08f, 0.155f, 0.92f, 0.245f);
            for (int i = 0; i < 3; i++)
            {
                var dot = Panel(card.backFaceImage.transform, "SealedDot" + i, i == 1 ? GalleryUI.Gold : new Color(1f, 1f, 1f, 0.75f));
                dot.sprite = GachaVisualStyle.Circle; dot.type = Image.Type.Simple;
                var rt = dot.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.44f + i * 0.06f, 0.085f);
                rt.sizeDelta = new Vector2(7f, 7f); rt.anchoredPosition = Vector2.zero;
            }

            // 正面：品质色边框 → 深色底盘 → 饱和品质渐变 → 内发光。
            card.frontFrameImage = Panel(card.cardRoot, "FrontEdge", GachaVisualStyle.Accent(RarityTier.Rare3), true); GalleryUI.Stretch(card.frontFrameImage.rectTransform);
            card.frontContainer = card.frontFrameImage.gameObject;
            card._frontBody = Panel(card.frontContainer.transform, "FrontFace", GachaVisualStyle.Panel);
            GalleryUI.Stretch(card._frontBody.rectTransform, 3, 3, 3, 3);
            card._frontGradient = Panel(card._frontBody.transform, "FrontGradient", Color.white);
            card._frontGradient.sprite = GachaVisualStyle.CardGradient(RarityTier.Rare3); card._frontGradient.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._frontGradient.rectTransform);
            card._innerGlow = Panel(card._frontBody.transform, "InnerGlow", Color.white);
            card._innerGlow.sprite = GachaVisualStyle.InnerGlow; card._innerGlow.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._innerGlow.rectTransform);

            card.rarityBadgeBg = Panel(card.frontContainer.transform, "RarityPill", GachaVisualStyle.Panel);
            GalleryUI.Place(card.rarityBadgeBg.rectTransform, 0.06f, 0.912f, 0.94f, 0.982f);
            card.rarityText = GalleryUI.Text(card.rarityBadgeBg.transform, "Rarity", "", 13.5f, GachaVisualStyle.Text, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.rarityText.rectTransform, 4, 0, 4, 0);

            // 图稿占卡高 58%；箔膜限制在图窗内，不经过名称、品相或售价。
            card._artWindow = Panel(card.frontContainer.transform, "ArtworkWindow", new Color(0.04f, 0.05f, 0.11f, 0.34f));
            GalleryUI.Place(card._artWindow.rectTransform, 0.055f, 0.322f, 0.945f, 0.902f);
            card._artGlow = Panel(card._artWindow.transform, "ArtGlow", Color.white);
            card._artGlow.sprite = GachaVisualStyle.Disc; card._artGlow.type = Image.Type.Simple; card._artGlow.preserveAspect = true;
            GalleryUI.Place(card._artGlow.rectTransform, 0.06f, 0.08f, 0.94f, 0.94f);
            card.itemIconImage = Panel(card._artWindow.transform, "ItemArtwork", Color.white);
            card.itemIconImage.type = Image.Type.Simple; card.itemIconImage.preserveAspect = true;
            GalleryUI.Stretch(card.itemIconImage.rectTransform, 6, 4, 6, 4);
            card.holoFoilOverlay = Panel(card._artWindow.transform, "Foil", Color.white);
            card.holoFoilOverlay.type = Image.Type.Simple; GalleryUI.Stretch(card.holoFoilOverlay.rectTransform);

            card._newTagBg = Panel(card.frontContainer.transform, "NewTag", CollectibleDatabase.Hex("#FF4D8D"));
            GalleryUI.Place(card._newTagBg.rectTransform, 0.075f, 0.812f, 0.315f, 0.882f); card.newTagRoot = card._newTagBg.gameObject;
            card.newTagText = GalleryUI.Text(card._newTagBg.transform, "NewLabel", "NEW", 12, Color.white, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.newTagText.rectTransform, 3, 0, 3, 0);
            card.nameText = GalleryUI.Text(card.frontContainer.transform, "Name", "", 22, GachaVisualStyle.Text, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(card.nameText.rectTransform, 0.075f, 0.232f, 0.925f, 0.316f);
            card.conditionText = GalleryUI.Text(card.frontContainer.transform, "Condition", "", 13.5f, GachaVisualStyle.Muted, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(card.conditionText.rectTransform, 0.075f, 0.158f, 0.925f, 0.220f);
            card.priceText = GalleryUI.Text(card.frontContainer.transform, "Value", "", 29, GalleryUI.Gold, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(card.priceText.rectTransform, 0.075f, 0.030f, 0.925f, 0.146f);
            card.rarityText.fontStyle = card.nameText.fontStyle = card.priceText.fontStyle = card._backStars.fontStyle = FontStyles.Bold;
            return card;
        }
    }
}
