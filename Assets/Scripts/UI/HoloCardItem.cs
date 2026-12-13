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
    /// <summary>可重绑的品质卡片。翻转与弹出只操作内部视觉层，不干扰网格占位。</summary>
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
        private Image _frontBody, _artWindow, _backHalo, _backRing, _newTagBg;
        private TMP_Text _backStars, _backLabel;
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
            if (backFaceImage != null) { backFaceImage.sprite = GachaVisualStyle.RoundedPanel; backFaceImage.type = Image.Type.Sliced; backFaceImage.color = GachaVisualStyle.Backdrop; }
            if (backGlowBorder != null) backGlowBorder.color = _accent;
            if (frontFrameImage != null) frontFrameImage.color = _accent;
            if (_frontBody != null) _frontBody.color = Color.Lerp(GachaVisualStyle.Panel, _accent, 0.08f);
            if (_artWindow != null) _artWindow.color = Color.Lerp(GachaVisualStyle.Backdrop, _accent, 0.14f);
            if (_backHalo != null) _backHalo.color = new Color(_accent.r, _accent.g, _accent.b, 0.28f);
            if (_backRing != null) _backRing.color = new Color(_accent.r, _accent.g, _accent.b, 0.6f);
            if (_backStars != null) { _backStars.text = new string('★', (int)result.rarity); _backStars.color = _accent; }
            if (_backLabel != null) _backLabel.text = cfg.englishTag + " · 点击翻开";
            if (rarityBadgeBg != null) rarityBadgeBg.color = Color.Lerp(GachaVisualStyle.Backdrop, _accent, 0.23f);
            if (rarityText != null) { rarityText.text = new string('★', (int)result.rarity) + "  " + cfg.englishTag; rarityText.color = _accent; }
            if (newTagRoot == null && newTagText != null) newTagRoot = newTagText.transform.parent.gameObject;
            if (newTagRoot != null) newTagRoot.SetActive(result.isNew);
            if (_newTagBg != null) _newTagBg.color = GachaVisualStyle.Accent(RarityTier.Mythic6);
            if (newTagText != null) { newTagText.text = "NEW"; newTagText.color = GachaVisualStyle.Text; newTagText.gameObject.SetActive(result.isNew); }
            if (itemIconImage != null) { itemIconImage.sprite = CollectibleIconFactory.GetIcon(result.item); itemIconImage.color = Color.white; }
            if (nameText != null) { nameText.text = result.item.name; nameText.color = GachaVisualStyle.Text; }
            if (conditionText != null) { conditionText.text = $"{result.condition.label} · {result.item.category}"; conditionText.color = GachaVisualStyle.Muted; }
            if (priceText != null) { priceText.text = CollectibleDatabase.FormatMoney(result.finalPrice, true) + (result.isCrit ? "  ×2" : ""); priceText.color = result.isCrit ? CollectibleDatabase.Hex("#FFE48A") : GachaVisualStyle.Accent(RarityTier.Legend5); }
            if (holoFoilOverlay != null)
            {
                holoFoilOverlay.raycastTarget = false;
                holoFoilOverlay.gameObject.SetActive(holoShader != null && result.rarity >= RarityTier.Epic4);
                if (holoShader != null && result.rarity >= RarityTier.Epic4)
                {
                    _holoMatInstance = new Material(holoShader) { name = "品质箔膜_" + result.item.id };
                    _holoMatInstance.SetColor("_RarityColor", _accent);
                    _holoMatInstance.SetFloat("_HoloIntensity", result.rarity == RarityTier.Mythic6 ? 0.82f : result.rarity == RarityTier.Legend5 ? 0.62f : 0.3f);
                    _holoMatInstance.SetFloat("_ShimmerSpeed", 0.4f);
                    holoFoilOverlay.material = _holoMatInstance;
                    holoFoilOverlay.color = new Color(1, 1, 1, result.rarity >= RarityTier.Legend5 ? 0.48f : 0.28f);
                }
            }
            ApplyFaceVisibility(startRevealed);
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
            const float duration = 0.38f;
            bool special = Result.rarity >= RarityTier.Legend5;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / duration);
                if (u >= 0.5f && !IsRevealed) { IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce(); }
                float yaw = u < 0.5f ? u * 180 : (u - 1) * 180;
                if (cardRoot != null) { cardRoot.localRotation = Quaternion.Euler(0, yaw, 0); cardRoot.localScale = Vector3.one * (1 + Mathf.Sin(u * Mathf.PI) * 0.025f); }
                yield return null;
            }
            IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
            // 仅卡片本身短促弹出；普通牌不触发屏闪，也不改变外层网格尺寸。
            const float settle = 0.18f;
            for (float t = 0; t < settle; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / settle);
                if (cardRoot != null)
                {
                    cardRoot.localRotation = Quaternion.identity;
                    cardRoot.localScale = Vector3.one * (1 + Mathf.Sin(u * Mathf.PI) * (special ? 0.075f : 0.04f));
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
                    _backHalo.color = new Color(_accent.r, _accent.g, _accent.b, 0.28f + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.07f);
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
            float scale = Mathf.Clamp(_lastWidth / 225f, 0.85f, 1.65f);
            SizeLabel(rarityText, 13 * scale); SizeLabel(nameText, 21 * scale);
            SizeLabel(conditionText, 13 * scale); SizeLabel(priceText, 26 * scale); SizeLabel(newTagText, 11 * scale);
            SizeLabel(_backStars, 21 * scale); SizeLabel(_backLabel, 12 * scale);
        }
        private static void SizeLabel(TMP_Text text, float size)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = Mathf.Max(8f, size * 0.6f);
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
            var image = GalleryUI.Node(parent, name).gameObject.AddComponent<Image>();
            image.sprite = GachaVisualStyle.RoundedPanel;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = blocks;
            return image;
        }

        public static HoloCardItem Create(Transform parent)
        {
            var slot = GalleryUI.Node(parent, "HoloCard");
            var card = slot.gameObject.AddComponent<HoloCardItem>();
            card.cardRoot = GalleryUI.Node(slot, "CardVisual"); GalleryUI.Stretch(card.cardRoot, 3, 3, 3, 3);
            card.backGlowBorder = Panel(card.cardRoot, "BackEdge", GachaVisualStyle.Accent(RarityTier.Rare3)); GalleryUI.Stretch(card.backGlowBorder.rectTransform);
            card.backFaceImage = Panel(card.backGlowBorder.transform, "SealedBack", GachaVisualStyle.Backdrop, true); GalleryUI.Stretch(card.backFaceImage.rectTransform, 2, 2, 2, 2);
            card._backHalo = Panel(card.backFaceImage.transform, "CrestGlow", Color.white);
            card._backHalo.sprite = GachaVisualStyle.Disc; card._backHalo.type = Image.Type.Simple;
            card._backHalo.preserveAspect = true; GalleryUI.Place(card._backHalo.rectTransform, 0.05f, 0.2f, 0.95f, 0.84f);
            card._backRing = Panel(card.backFaceImage.transform, "CrestRing", Color.white);
            card._backRing.sprite = GachaVisualStyle.Ring; card._backRing.type = Image.Type.Simple;
            card._backRing.preserveAspect = true; GalleryUI.Place(card._backRing.rectTransform, 0.19f, 0.29f, 0.81f, 0.75f);
            card._backStars = GalleryUI.Text(card.backFaceImage.transform, "SealedStars", "", 21, GachaVisualStyle.Text, TextAlignmentOptions.Center);
            GalleryUI.Place(card._backStars.rectTransform, 0.08f, 0.46f, 0.92f, 0.57f);
            card._backLabel = GalleryUI.Text(card.backFaceImage.transform, "SealedLabel", "", 12, GachaVisualStyle.Muted, TextAlignmentOptions.Center);
            GalleryUI.Place(card._backLabel.rectTransform, 0.08f, 0.17f, 0.92f, 0.25f);

            card.frontFrameImage = Panel(card.cardRoot, "FrontEdge", GachaVisualStyle.Accent(RarityTier.Rare3), true); GalleryUI.Stretch(card.frontFrameImage.rectTransform);
            card.frontContainer = card.frontFrameImage.gameObject;
            card._frontBody = Panel(card.frontContainer.transform, "FrontFace", GachaVisualStyle.Panel);
            GalleryUI.Stretch(card._frontBody.rectTransform, 2, 2, 2, 2);
            card.rarityBadgeBg = Panel(card.frontContainer.transform, "RarityPill", GachaVisualStyle.Panel);
            GalleryUI.Place(card.rarityBadgeBg.rectTransform, 0.055f, 0.918f, 0.945f, 0.978f);
            card.rarityText = GalleryUI.Text(card.rarityBadgeBg.transform, "Rarity", "", 13, GachaVisualStyle.Text, TextAlignmentOptions.Center);
            GalleryUI.Stretch(card.rarityText.rectTransform, 4, 0, 4, 0);

            // 图稿占卡高 58%；箔膜限制在图窗内，不经过名称、品相或售价。
            card._artWindow = Panel(card.frontContainer.transform, "ArtworkWindow", GachaVisualStyle.Backdrop);
            GalleryUI.Place(card._artWindow.rectTransform, 0.055f, 0.32f, 0.945f, 0.90f);
            card.itemIconImage = Panel(card._artWindow.transform, "ItemArtwork", Color.white);
            card.itemIconImage.type = Image.Type.Simple; card.itemIconImage.preserveAspect = true;
            GalleryUI.Stretch(card.itemIconImage.rectTransform, 3, 3, 3, 3);
            card.holoFoilOverlay = Panel(card._artWindow.transform, "Foil", Color.white);
            card.holoFoilOverlay.type = Image.Type.Simple; GalleryUI.Stretch(card.holoFoilOverlay.rectTransform);
            card._newTagBg = Panel(card.frontContainer.transform, "NewTag", GachaVisualStyle.Accent(RarityTier.Mythic6));
            GalleryUI.Place(card._newTagBg.rectTransform, 0.075f, 0.815f, 0.30f, 0.88f); card.newTagRoot = card._newTagBg.gameObject;
            card.newTagText = GalleryUI.Text(card._newTagBg.transform, "NewLabel", "NEW", 11, GachaVisualStyle.Text, TextAlignmentOptions.Center);
            GalleryUI.Stretch(card.newTagText.rectTransform, 3, 0, 3, 0);
            card.nameText = GalleryUI.Text(card.frontContainer.transform, "Name", "", 21, GachaVisualStyle.Text);
            GalleryUI.Place(card.nameText.rectTransform, 0.075f, 0.225f, 0.925f, 0.305f);
            card.conditionText = GalleryUI.Text(card.frontContainer.transform, "Condition", "", 13, GachaVisualStyle.Muted);
            GalleryUI.Place(card.conditionText.rectTransform, 0.075f, 0.15f, 0.925f, 0.21f);
            card.priceText = GalleryUI.Text(card.frontContainer.transform, "Value", "", 26, GachaVisualStyle.Accent(RarityTier.Legend5));
            GalleryUI.Place(card.priceText.rectTransform, 0.075f, 0.035f, 0.925f, 0.135f);
            card.rarityText.fontStyle = card.nameText.fontStyle = card.priceText.fontStyle = card._backStars.fontStyle = FontStyles.Bold;
            return card;
        }
    }
}
