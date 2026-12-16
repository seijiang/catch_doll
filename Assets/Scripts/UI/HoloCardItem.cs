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
    /// <summary>
    /// 可重绑的午夜玻璃档案卡：奶油纸面 + 墨绿图窗 + 黄铜箔线，星色/形态色做标签与边框。
    /// 翻开只操作内部视觉层，不干扰网格占位；翻牌时长与弹性按星级 + 形态区分；落定后点击可查看完整详情。
    /// </summary>
    public class HoloCardItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerClickHandler
    {
        public RectTransform cardRoot;
        public Image backFaceImage, backGlowBorder, frontFrameImage, holoFoilOverlay, itemIconImage, rarityBadgeBg;
        public Image formBadgeBg, formAuraImage, artFrameImage;
        public GameObject frontContainer;
        public TMP_Text rarityText, newTagText, nameText, conditionText, priceText, formText, descText;
        public GameObject newTagRoot;
        /// <summary>落定后的卡片被点击时回调（由舞台打开详情）；翻牌由卡片自己处理。</summary>
        public Action<HoloCardItem> onDetailsRequested;
        /// <summary>单开大卡：描述字号略大、尽量完整展示。</summary>
        public bool featureCard;

        public PullResult Result { get; private set; }
        public bool IsRevealed { get; private set; }
        public bool IsFlipping { get; private set; }

        private Action<HoloCardItem> _onRevealed;
        private Material _holoMatInstance;
        private bool _notified, _hovering;
        private Vector2 _targetTilt, _tilt;
        private Coroutine _flip;
        private float _lastWidth = -1f;
        private Image _frontBody, _frontGradient, _innerGlow, _foilLine, _artWindow, _artGlow, _backHalo, _backRing, _backDoll, _newTagBg;
        private TMP_Text _backStars, _backLabel, _backBrand;
        private Color _accent, _formAccent, _formGlow, _innerGlowColor, _backHaloColor;
        private float _innerGlowBase, _glowPulse, _backHaloAlpha;

        public void Bind(PullResult result, Shader holoShader, bool startRevealed, Action<HoloCardItem> onRevealed)
        {
            StopAllCoroutines(); _flip = null;
            ReleaseMaterial();
            Result = result; _onRevealed = onRevealed;
            IsRevealed = startRevealed; IsFlipping = false; _notified = startRevealed;
            _hovering = false; _tilt = _targetTilt = Vector2.zero; _lastWidth = -1f; _glowPulse = 0f;
            ResetPose();
            int tier = Mathf.Clamp(result.dollTier, 0, 2);
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            _accent = GachaVisualStyle.Accent(result.rarity);
            _formAccent = GachaVisualStyle.FormAccent(tier);
            _formGlow = GachaVisualStyle.FormGlow(tier);
            bool strongForm = tier >= 1;

            // 卡背：墨绿漆面 + 星色/形态光晕 + 黄铜边。
            if (backFaceImage != null) { backFaceImage.sprite = GachaVisualStyle.SealedGradient(result.rarity); backFaceImage.type = Image.Type.Sliced; backFaceImage.color = Color.white; }
            if (backGlowBorder != null) backGlowBorder.color = strongForm ? _formAccent : _accent;
            _backHaloAlpha = tier == 2 ? 0.48f : tier == 1 ? 0.42f : 0.36f;
            _backHaloColor = Color.Lerp(_accent, _formGlow, tier == 0 ? 0f : tier == 1 ? 0.25f : 0.4f);
            if (_backHalo != null) _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha);
            if (_backRing != null) _backRing.color = new Color(_accent.r, _accent.g, _accent.b, 0.82f);
            if (_backDoll != null) _backDoll.color = Color.white;
            if (_backStars != null) { _backStars.text = new string('★', (int)result.rarity); _backStars.color = Color.Lerp(_accent, GachaVisualStyle.Cream, 0.28f); }
            if (_backLabel != null) { _backLabel.text = "点击翻开"; _backLabel.color = GachaVisualStyle.Muted; }
            if (formAuraImage != null)
            {
                bool showAura = tier >= 1;
                formAuraImage.gameObject.SetActive(showAura);
                if (showAura) formAuraImage.color = new Color(_formGlow.r, _formGlow.g, _formGlow.b, tier == 2 ? 0.52f : 0.34f);
            }

            // 卡面：奶油档案卡纸 + 墨绿图窗 + 黄铜箔线。
            if (frontFrameImage != null) frontFrameImage.color = strongForm ? Color.Lerp(_accent, _formAccent, 0.55f) : _accent;
            if (_frontBody != null) _frontBody.color = CollectibleDatabase.Hex("#EFE3CC");
            if (_frontGradient != null) { _frontGradient.sprite = GachaVisualStyle.CardGradient(result.rarity); _frontGradient.color = Color.white; }
            if (_foilLine != null) _foilLine.color = tier == 2 ? GachaVisualStyle.A(_formAccent, 0.92f) : tier == 1 ? GachaVisualStyle.A(GachaVisualStyle.Brass, 0.88f) : GachaVisualStyle.A(GachaVisualStyle.Brass, 0.42f);
            _innerGlowColor = Color.Lerp(_accent, _formGlow, tier == 0 ? 0f : 0.55f);
            _innerGlowBase = tier == 2 ? 0.26f : tier == 1 ? 0.18f : 0.10f;
            if (_innerGlow != null) _innerGlow.color = new Color(_innerGlowColor.r, _innerGlowColor.g, _innerGlowColor.b, _innerGlowBase);
            if (_artWindow != null) _artWindow.color = CollectibleDatabase.Hex("#12211D");
            if (artFrameImage != null) artFrameImage.color = tier == 2 ? GachaVisualStyle.A(_formAccent, 0.85f) : tier == 1 ? GachaVisualStyle.A(GachaVisualStyle.Brass, 0.74f) : GachaVisualStyle.A(GachaVisualStyle.Brass, 0.45f);
            if (_artGlow != null) _artGlow.color = new Color(_formGlow.r, _formGlow.g, _formGlow.b, tier == 0 ? 0.26f : 0.36f);

            if (rarityBadgeBg != null) rarityBadgeBg.color = GachaVisualStyle.DeepAccent(result.rarity);
            if (rarityText != null) { rarityText.text = StarLabel(cfg); rarityText.color = GachaVisualStyle.AccentText(result.rarity); }
            if (formBadgeBg != null) formBadgeBg.color = tier == 0 ? CollectibleDatabase.Hex("#D6C9B2") : _formAccent;
            if (formText != null)
            {
                formText.text = GachaVisualStyle.FormLabel(result.dollTier);
                formText.color = tier == 2 ? GachaVisualStyle.Cream : GalleryUI.Ink;
            }
            if (newTagRoot == null && newTagText != null) newTagRoot = newTagText.transform.parent.gameObject;
            if (newTagRoot != null) newTagRoot.SetActive(result.isNew);
            if (_newTagBg != null) _newTagBg.color = GachaVisualStyle.Wine;
            if (newTagText != null) { newTagText.text = "新藏"; newTagText.color = GachaVisualStyle.Cream; newTagText.gameObject.SetActive(result.isNew); }
            if (itemIconImage != null) { itemIconImage.sprite = CollectibleIconFactory.GetIcon(result.item); itemIconImage.color = Color.white; }
            if (nameText != null) { nameText.text = result.item.name; nameText.color = GachaVisualStyle.CardInk; }
            string condition = result.condition != null ? result.condition.label : string.Empty;
            if (conditionText != null)
            {
                conditionText.text = string.IsNullOrEmpty(condition) ? result.item.category : condition + " · " + result.item.category;
                conditionText.color = GachaVisualStyle.CardInkSoft;
            }
            if (descText != null)
            {
                descText.text = string.IsNullOrEmpty(result.item.desc) ? "暂无描述" : result.item.desc;
                descText.color = GachaVisualStyle.CardInkSoft;
            }
            if (priceText != null)
            {
                // 面价（不含整批加价）；暴击加价只在底栏单独展示。
                priceText.text = CollectibleDatabase.FormatMoney(result.finalPrice, true);
                priceText.color = GachaVisualStyle.CardPrice;
            }
            if (holoFoilOverlay != null)
            {
                holoFoilOverlay.raycastTarget = false;
                bool foil = holoShader != null && result.rarity >= RarityTier.Epic4;
                holoFoilOverlay.gameObject.SetActive(foil);
                if (foil)
                {
                    // 黄铜箔膜只盖在图窗内，不压名称/描述/售价。
                    _holoMatInstance = new Material(holoShader) { name = "黄铜箔膜_" + result.item.id };
                    _holoMatInstance.SetColor("_RarityColor", Color.Lerp(_accent, GachaVisualStyle.BrassBright, 0.5f));
                    _holoMatInstance.SetFloat("_HoloIntensity", result.rarity == RarityTier.Mythic6 ? 0.78f : result.rarity == RarityTier.Legend5 ? 0.62f : 0.34f);
                    _holoMatInstance.SetFloat("_ShimmerSpeed", 0.36f);
                    holoFoilOverlay.material = _holoMatInstance;
                    holoFoilOverlay.color = new Color(1f, 1f, 1f, result.rarity >= RarityTier.Legend5 ? 0.42f : 0.26f);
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
            _flip = null; IsFlipping = false; _glowPulse = 0f;
            bool notify = !IsRevealed;
            IsRevealed = true; ApplyFaceVisibility(true); ResetPose();
            if (_innerGlow != null) _innerGlow.color = new Color(_innerGlowColor.r, _innerGlowColor.g, _innerGlowColor.b, _innerGlowBase);
            if (notify) NotifyOnce();
        }

        /// <summary>星级 + 形态决定翻牌时长：3★ 0.30s / 4★ 0.44s / 5★ 0.62s / 6★ 0.82s；优质 +0.08s，稀有 +0.16s。</summary>
        public float FlipDuration()
        {
            if (Result == null) return 0.30f;
            float duration;
            switch (Result.rarity)
            {
                case RarityTier.Epic4: duration = 0.44f; break;
                case RarityTier.Legend5: duration = 0.62f; break;
                case RarityTier.Mythic6: duration = 0.82f; break;
                default: duration = 0.30f; break;
            }
            return duration + Mathf.Clamp(Result.dollTier, 0, 2) * 0.08f;
        }

        public void TriggerFlip(bool playSfx = true)
        {
            if (Result == null || IsRevealed || IsFlipping || !isActiveAndEnabled) return;
            IsFlipping = true;
            _flip = StartCoroutine(FlipRoutine(playSfx));
        }

        private IEnumerator FlipRoutine(bool sound)
        {
            if (sound) ProceduralAudioEngine.Instance?.PlayFlip((int)Result.rarity);
            float duration = FlipDuration();
            int tier = Mathf.Clamp(Result.dollTier, 0, 2);
            bool special = Result.rarity >= RarityTier.Legend5;
            // 翻牌视觉随星级 + 形态增强：抬升更高、弹起更大、落定带轻微回摆。
            float popAmp = (special ? 0.085f : 0.055f) + (Result.rarity == RarityTier.Mythic6 ? 0.02f : 0f) + tier * 0.018f;
            float lift = (special ? 14f : 8f) + tier * 4f;
            float settleBase = (special ? 0.05f : 0.026f) + tier * 0.012f;
            bool pulsed = false;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / duration);
                if (u >= 0.5f && !IsRevealed)
                {
                    IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
                    _glowPulse = 1f; pulsed = true;
                }
                float yaw;
                if (u < 0.5f) { float k = u / 0.5f; yaw = Mathf.Lerp(0f, 90f, 1f - Mathf.Pow(1f - k, 2f)); }
                else { float k = (u - 0.5f) / 0.5f; yaw = Mathf.Lerp(-90f, 0f, 1f - Mathf.Pow(1f - k, 3f)); }
                float arc = Mathf.Sin(u * Mathf.PI);
                float pop = arc * popAmp + (u > 0.55f ? Mathf.Sin(Mathf.Clamp01((u - 0.55f) / 0.45f) * Mathf.PI) * (special ? 0.04f : 0.022f) : 0f);
                if (cardRoot != null)
                {
                    cardRoot.localRotation = Quaternion.Euler(0, yaw, 0);
                    cardRoot.localScale = Vector3.one * (1f + pop);
                    cardRoot.anchoredPosition = new Vector2(0, arc * lift);
                }
                yield return null;
            }
            IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
            if (!pulsed) { _glowPulse = 1f; pulsed = true; }
            // 落定轻弹只作用于卡片内部视觉层，不改外层网格尺寸。
            float settle = 0.07f + (special ? 0.06f : 0f) + tier * 0.025f;
            float settleRoll = (special ? 2.4f : 1.0f) + tier * 0.8f;
            for (float t = 0; t < settle; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / settle);
                if (cardRoot != null)
                {
                    float bounce = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.35f);
                    cardRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(u * Mathf.PI * 2f) * settleRoll * (1f - u));
                    cardRoot.localScale = Vector3.one * (1f + bounce * settleBase);
                    cardRoot.anchoredPosition = new Vector2(0, Mathf.Sin(u * Mathf.PI) * lift * 0.35f);
                }
                yield return null;
            }
            IsFlipping = false; _flip = null; ResetPose();
        }

        private void Update()
        {
            if (_glowPulse > 0f && _innerGlow != null)
            {
                _glowPulse = Mathf.Max(0f, _glowPulse - Time.unscaledDeltaTime / 0.55f);
                _innerGlow.color = new Color(_innerGlowColor.r, _innerGlowColor.g, _innerGlowColor.b, _innerGlowBase + _glowPulse * 0.5f);
            }
            if (IsFlipping || cardRoot == null) return;
            if (!IsRevealed)
            {
                if (_backHalo != null && Result != null && (Result.rarity >= RarityTier.Legend5 || Result.dollTier >= 1))
                    _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.08f);
                return;
            }
            // 百连中静止的卡片不逐帧重写姿态与材质参数。
            if (!_hovering && _tilt == Vector2.zero) return;
            _tilt = Vector2.Lerp(_tilt, _hovering ? _targetTilt : Vector2.zero, Time.unscaledDeltaTime * 10);
            if (!_hovering && _tilt.sqrMagnitude < 0.0001f) _tilt = Vector2.zero;
            cardRoot.localRotation = Quaternion.Euler(-_tilt.y * 3.2f, _tilt.x * 4.2f, 0);
            if (_holoMatInstance != null) _holoMatInstance.SetVector("_Tilt", new Vector4(_tilt.x, _tilt.y, 0, 0));
        }

        private void LateUpdate()
        {
            if (cardRoot == null || Mathf.Abs(_lastWidth - cardRoot.rect.width) < 0.5f) return;
            _lastWidth = cardRoot.rect.width;
            float scale = Mathf.Clamp(_lastWidth / 230f, 0.78f, 1.6f);
            SizeLabel(rarityText, 13f * scale);
            SizeLabel(formText, 11.5f * scale);
            SizeLabel(nameText, 20.5f * scale);
            SizeLabel(conditionText, 12.5f * scale);
            SizeLabel(priceText, 28f * scale);
            SizeLabel(newTagText, 10.5f * scale);
            SizeLabel(_backStars, 22f * scale);
            SizeLabel(_backLabel, 12.5f * scale);
            SizeLabel(_backBrand, 12f * scale);
            SizeDescription(descText, 11.5f * scale * (featureCard ? 1.08f : 1f));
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

        /// <summary>描述：允许换行并自动缩小；实在放不下才省略号，单开大卡尽量完整。</summary>
        private static void SizeDescription(TMP_Text text, float size)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = Mathf.Max(6.5f, size * 0.62f);
            text.fontSizeMax = size; text.fontSize = size;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // 不实现拖拽接口，继续由父 ScrollRect 接管拖动；松手位移也必须在点击阈值内。
            float threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging || !eventData.eligibleForClick ||
                (eventData.position - eventData.pressPosition).sqrMagnitude > threshold * threshold) return;
            if (IsFlipping) return;
            if (!IsRevealed) { TriggerFlip(); return; }
            // 已翻开：点击查看完整描述与成交详情。
            onDetailsRequested?.Invoke(this);
        }
        public void OnPointerEnter(PointerEventData eventData) { _hovering = true; }
        public void OnPointerExit(PointerEventData eventData) { _hovering = false; _targetTilt = Vector2.zero; }
        public void OnPointerMove(PointerEventData eventData)
        {
            if (cardRoot == null || !IsRevealed) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardRoot, eventData.position, eventData.enterEventCamera, out var pos))
                _targetTilt = new Vector2(Mathf.Clamp(pos.x / Mathf.Max(1, cardRoot.rect.width / 2), -1, 1), Mathf.Clamp(pos.y / Mathf.Max(1, cardRoot.rect.height / 2), -1, 1));
        }
        private void ResetPose()
        {
            if (cardRoot == null) return;
            cardRoot.localRotation = Quaternion.identity;
            cardRoot.localScale = Vector3.one;
            cardRoot.anchoredPosition = Vector2.zero;
        }
        private void OnDisable() { StopAllCoroutines(); _flip = null; IsFlipping = false; _hovering = false; _targetTilt = _tilt = Vector2.zero; ResetPose(); }
        private void ReleaseMaterial() { if (holoFoilOverlay != null) holoFoilOverlay.material = null; if (_holoMatInstance != null) Destroy(_holoMatInstance); _holoMatInstance = null; }
        private void OnDestroy() { ReleaseMaterial(); }

        private static Image Panel(Transform parent, string name, Color color, bool blocks = false)
        {
            return GalleryUI.Panel(parent, name, color, blocks);
        }

        public static HoloCardItem Create(Transform parent)
        {
            var slot = GalleryUI.Node(parent, "HoloCard");
            var card = slot.gameObject.AddComponent<HoloCardItem>();
            card.cardRoot = GalleryUI.Node(slot, "CardVisual"); GalleryUI.Stretch(card.cardRoot, 3, 3, 3, 3);

            // 形态光晕（优质/稀有才显示）：放在最底层，不遮卡面内容。
            card.formAuraImage = Panel(card.cardRoot, "FormAura", Color.white);
            card.formAuraImage.sprite = GachaVisualStyle.Disc; card.formAuraImage.type = Image.Type.Simple; card.formAuraImage.raycastTarget = false;
            GalleryUI.Stretch(card.formAuraImage.rectTransform, -14, -14, -14, -14);
            card.formAuraImage.gameObject.SetActive(false);

            // 未翻开：星色/形态色边 + 墨绿漆面渐变背板 + 黄铜环与毛绒公仔徽记。
            card.backGlowBorder = Panel(card.cardRoot, "BackEdge", GachaVisualStyle.Accent(RarityTier.Rare3)); GalleryUI.Stretch(card.backGlowBorder.rectTransform);
            card.backFaceImage = Panel(card.backGlowBorder.transform, "SealedBack", GachaVisualStyle.Backdrop, true);
            card.backFaceImage.sprite = GachaVisualStyle.SealedGradient(RarityTier.Rare3); card.backFaceImage.type = Image.Type.Sliced;
            GalleryUI.Stretch(card.backFaceImage.rectTransform, 3, 3, 3, 3);
            card._backHalo = Panel(card.backFaceImage.transform, "CrestGlow", Color.white);
            card._backHalo.sprite = GachaVisualStyle.Disc; card._backHalo.type = Image.Type.Simple;
            card._backHalo.preserveAspect = true; GalleryUI.Place(card._backHalo.rectTransform, 0.10f, 0.28f, 0.90f, 0.80f);
            card._backRing = Panel(card.backFaceImage.transform, "CrestRing", Color.white);
            card._backRing.sprite = GachaVisualStyle.Ring; card._backRing.type = Image.Type.Simple;
            card._backRing.preserveAspect = true; GalleryUI.Place(card._backRing.rectTransform, 0.22f, 0.34f, 0.78f, 0.75f);
            card._backDoll = Panel(card.backFaceImage.transform, "SealedDoll", Color.white);
            card._backDoll.sprite = CollectibleIconFactory.GetPlushBurstSprite(); card._backDoll.type = Image.Type.Simple;
            card._backDoll.preserveAspect = true; GalleryUI.Place(card._backDoll.rectTransform, 0.30f, 0.385f, 0.70f, 0.685f);
            card._backBrand = GalleryUI.Text(card.backFaceImage.transform, "SealedBrand", "亿万娃娃屋", 12, GachaVisualStyle.Muted, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backBrand.rectTransform, 0.10f, 0.865f, 0.90f, 0.938f);
            GalleryUI.RuleBetween(card.backFaceImage.transform, "SealedRule", 0.36f, 0.845f, 0.64f, GachaVisualStyle.A(GachaVisualStyle.Brass, 0.55f), 1f);
            card._backStars = GalleryUI.Text(card.backFaceImage.transform, "SealedStars", "", 22, GachaVisualStyle.Text, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backStars.rectTransform, 0.06f, 0.235f, 0.94f, 0.33f);
            card._backLabel = GalleryUI.Text(card.backFaceImage.transform, "SealedLabel", "", 12.5f, GachaVisualStyle.Muted, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(card._backLabel.rectTransform, 0.06f, 0.145f, 0.94f, 0.232f);
            for (int i = 0; i < 3; i++)
            {
                var dot = Panel(card.backFaceImage.transform, "SealedDot" + i, i == 1 ? GachaVisualStyle.BrassBright : GachaVisualStyle.A(GachaVisualStyle.Brass, 0.75f));
                dot.sprite = GachaVisualStyle.Circle; dot.type = Image.Type.Simple;
                var rt = dot.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.44f + i * 0.06f, 0.085f);
                rt.sizeDelta = new Vector2(6f, 6f); rt.anchoredPosition = Vector2.zero;
            }

            // 正面：星色/形态边 → 奶油档案纸 → 星色微染纸纹 → 内发光 → 黄铜箔线。
            card.frontFrameImage = Panel(card.cardRoot, "FrontEdge", GachaVisualStyle.Accent(RarityTier.Rare3), true); GalleryUI.Stretch(card.frontFrameImage.rectTransform);
            card.frontContainer = card.frontFrameImage.gameObject;
            card._frontBody = Panel(card.frontContainer.transform, "FrontFace", CollectibleDatabase.Hex("#EFE3CC"));
            GalleryUI.Stretch(card._frontBody.rectTransform, 3, 3, 3, 3);
            card._frontGradient = Panel(card._frontBody.transform, "FrontGradient", Color.white);
            card._frontGradient.sprite = GachaVisualStyle.CardGradient(RarityTier.Rare3); card._frontGradient.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._frontGradient.rectTransform);
            card._innerGlow = Panel(card._frontBody.transform, "InnerGlow", Color.white);
            card._innerGlow.sprite = GachaVisualStyle.InnerGlow; card._innerGlow.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._innerGlow.rectTransform);
            card._foilLine = GalleryUI.Frame(card._frontBody.transform, "FoilLine", GachaVisualStyle.A(GachaVisualStyle.Brass, 0.42f), 6f);

            // 图窗占卡高约 42%；黄铜箔膜只盖图窗，不经过名称/描述/售价。下方给描述留足两到四行。
            card._artWindow = Panel(card.frontContainer.transform, "ArtworkWindow", CollectibleDatabase.Hex("#12211D"));
            GalleryUI.Place(card._artWindow.rectTransform, 0.06f, 0.485f, 0.94f, 0.892f);
            card._artGlow = Panel(card._artWindow.transform, "ArtGlow", Color.white);
            card._artGlow.sprite = GachaVisualStyle.Disc; card._artGlow.type = Image.Type.Simple; card._artGlow.preserveAspect = true;
            GalleryUI.Place(card._artGlow.rectTransform, 0.06f, 0.04f, 0.94f, 0.96f);
            card.itemIconImage = Panel(card._artWindow.transform, "ItemArtwork", Color.white);
            card.itemIconImage.type = Image.Type.Simple; card.itemIconImage.preserveAspect = true;
            GalleryUI.Stretch(card.itemIconImage.rectTransform, 8, 6, 8, 6);
            card.holoFoilOverlay = Panel(card._artWindow.transform, "Foil", Color.white);
            card.holoFoilOverlay.type = Image.Type.Simple; GalleryUI.Stretch(card.holoFoilOverlay.rectTransform);
            card.artFrameImage = GalleryUI.Frame(card._artWindow.transform, "ArtFrame", GachaVisualStyle.A(GachaVisualStyle.Brass, 0.45f), 0f);
            card._newTagBg = Panel(card._artWindow.transform, "NewTag", GachaVisualStyle.Wine);
            GalleryUI.Place(card._newTagBg.rectTransform, 0.03f, 0.80f, 0.30f, 0.96f); card.newTagRoot = card._newTagBg.gameObject;
            card.newTagText = GalleryUI.Text(card._newTagBg.transform, "NewLabel", "新藏", 10.5f, GachaVisualStyle.Cream, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(card.newTagText.rectTransform, 3, 0, 3, 0);

            // 星级药丸（左上）+ 形态标签（右上）。
            card.rarityBadgeBg = Panel(card.frontContainer.transform, "RarityPill", GachaVisualStyle.DeepAccent(RarityTier.Rare3));
            GalleryUI.Place(card.rarityBadgeBg.rectTransform, 0.06f, 0.906f, 0.585f, 0.972f);
            GalleryUI.Frame(card.rarityBadgeBg.transform, "PillEdge", GachaVisualStyle.A(GachaVisualStyle.Brass, 0.42f));
            card.rarityText = GalleryUI.Text(card.rarityBadgeBg.transform, "Rarity", "", 13f, GachaVisualStyle.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.rarityText.rectTransform, 4, 0, 4, 0);

            card.formBadgeBg = Panel(card.frontContainer.transform, "FormPill", CollectibleDatabase.Hex("#D6C9B2"));
            GalleryUI.Place(card.formBadgeBg.rectTransform, 0.615f, 0.906f, 0.94f, 0.972f);
            card.formText = GalleryUI.Text(card.formBadgeBg.transform, "FormLabel", "", 11.5f, GalleryUI.Ink, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(card.formText.rectTransform, 3, 0, 3, 0);

            card.nameText = GalleryUI.Text(card.frontContainer.transform, "Name", "", 20.5f, GachaVisualStyle.CardInk, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(card.nameText.rectTransform, 0.065f, 0.395f, 0.935f, 0.472f);
            card.conditionText = GalleryUI.Text(card.frontContainer.transform, "Condition", "", 12.5f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(card.conditionText.rectTransform, 0.065f, 0.343f, 0.935f, 0.390f);
            card.descText = GalleryUI.Text(card.frontContainer.transform, "Description", "", 11.5f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.TopLeft, false, true);
            GalleryUI.Place(card.descText.rectTransform, 0.065f, 0.150f, 0.935f, 0.338f);
            GalleryUI.RuleBetween(card.frontContainer.transform, "PriceRule", 0.065f, 0.138f, 0.935f, GachaVisualStyle.A(GachaVisualStyle.Brass, 0.55f), 1f);
            card.priceText = GalleryUI.Text(card.frontContainer.transform, "Value", "", 28f, GachaVisualStyle.CardPrice, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(card.priceText.rectTransform, 0.065f, 0.025f, 0.935f, 0.132f);
            return card;
        }
    }
}
