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
    /// 可重绑的奶油草莓卡片：奶油白纸面 + 可可莓图窗 + 粉彩星/形态标签；卡背草莓粉渐变。
    /// 十连/百连只展示 星级/形态/名称/价格（描述与品相在详情浮层看），单开保留完整描述；
    /// 支持光柱后从中心飞入（PlayEnter）与逐张翻牌；落定后点击查看完整详情。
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
        /// <summary>单开大卡：保留完整描述与品相，字号更大。</summary>
        public bool featureCard;

        public PullResult Result { get; private set; }
        public bool IsRevealed { get; private set; }
        public bool IsFlipping { get; private set; }
        /// <summary>十连/百连光柱后的中心飞入过程中为 true（此时不响应翻牌/详情/悬停）。</summary>
        public bool IsEntering { get; private set; }

        private Action<HoloCardItem> _onRevealed;
        private bool _notified, _hovering;
        private Vector2 _targetTilt, _tilt;
        private Coroutine _flip, _enter;
        private float _lastWidth = -1f, _enterTurn;
        private CanvasGroup _group;
        private Image _frontBody, _frontGradient, _artWindow, _artGlow, _backHalo, _backDoll;
        private TMP_Text _backStars, _backLabel;
        private Color _accent, _formAccent, _formGlow, _backHaloColor;
        private float _backHaloAlpha;

        public void Bind(PullResult result, Shader holoShader, bool startRevealed, Action<HoloCardItem> onRevealed)
        {
            StopAllCoroutines(); _flip = null; _enter = null;
            Result = result; _onRevealed = onRevealed;
            IsRevealed = startRevealed; IsFlipping = false; IsEntering = false; _notified = startRevealed;
            _hovering = false; _tilt = _targetTilt = Vector2.zero; _lastWidth = -1f;
            ResetPose();
            if (_group != null) _group.alpha = 1f;
            int tier = Mathf.Clamp(result.dollTier, 0, 2);
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            _accent = GachaVisualStyle.Accent(result.rarity);
            _formAccent = GachaVisualStyle.FormAccent(tier);
            _formGlow = GachaVisualStyle.FormGlow(tier);
            bool strongForm = tier >= 1;

            // 卡背：草莓粉渐变 + 奶油光晕/公仔 + 奶油星与「点击翻开」。
            if (backFaceImage != null) { backFaceImage.sprite = GachaVisualStyle.SealedGradient(result.rarity); backFaceImage.type = Image.Type.Sliced; backFaceImage.color = Color.white; }
            if (backGlowBorder != null) backGlowBorder.color = strongForm ? _formAccent : _accent;
            _backHaloAlpha = tier == 2 ? 0.44f : tier == 1 ? 0.36f : 0.30f;
            _backHaloColor = Color.Lerp(GachaVisualStyle.CreamWhite, _formGlow, tier == 0 ? 0.15f : 0.35f);
            if (_backHalo != null) _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha);
            if (_backDoll != null) _backDoll.color = Color.white;
            if (_backStars != null) { _backStars.text = new string('★', (int)result.rarity); _backStars.color = GachaVisualStyle.CreamWhite; }
            if (_backLabel != null) { _backLabel.text = "点击翻开"; _backLabel.color = GachaVisualStyle.A(GachaVisualStyle.CreamWhite, 0.96f); }
            if (formAuraImage != null)
            {
                bool showAura = tier >= 1;
                formAuraImage.gameObject.SetActive(showAura);
                if (showAura) formAuraImage.color = new Color(_formGlow.r, _formGlow.g, _formGlow.b, tier == 2 ? 0.55f : 0.40f);
            }

            // 卡面：浅粉/星色/形态色描边 + 奶油白纸面 + 可可莓图窗。
            if (frontFrameImage != null) frontFrameImage.color = strongForm ? _formAccent : _accent;
            if (_frontBody != null) _frontBody.color = GachaVisualStyle.Cream;
            if (_frontGradient != null) { _frontGradient.sprite = GachaVisualStyle.CardGradient(result.rarity); _frontGradient.color = Color.white; }
            if (_artWindow != null) _artWindow.color = GachaVisualStyle.CocoaWindow;
            if (_artGlow != null) _artGlow.color = GachaVisualStyle.A(Color.Lerp(_formGlow, GachaVisualStyle.Butter, 0.25f), tier == 0 ? 0.26f : 0.36f);

            if (rarityBadgeBg != null) rarityBadgeBg.color = GachaVisualStyle.AccentSoft(result.rarity);
            if (rarityText != null) { rarityText.text = CompactLabel(cfg); rarityText.color = GachaVisualStyle.AccentText(result.rarity); }
            if (formBadgeBg != null) formBadgeBg.color = GachaVisualStyle.FormSoft(tier);
            if (formText != null)
            {
                formText.text = GachaVisualStyle.FormLabel(result.dollTier);
                formText.color = GachaVisualStyle.FormText(tier);
            }
            if (newTagRoot != null) newTagRoot.SetActive(false);
            if (holoFoilOverlay != null) holoFoilOverlay.gameObject.SetActive(false);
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
                // 面价（不含整批加价）；暴击加价只在底栏/详情展示。
                priceText.text = CollectibleDatabase.FormatMoney(result.finalPrice, true);
                priceText.color = GachaVisualStyle.CardPrice;
            }
            ApplyLayout();
            ApplyFaceVisibility(startRevealed);
        }

        /// <summary>卡面药丸文案：「5★ 传说」——星级 + 中文品质名，紧凑可放大字号。</summary>
        private static string CompactLabel(RarityVisualConfig cfg)
        {
            string name = cfg.displayName ?? string.Empty;
            int space = name.IndexOf(' ');
            if (space >= 0) name = name.Substring(space + 1);
            return (int)cfg.tier + "★ " + name;
        }

        /// <summary>布局：单开保留 品相 + 完整描述；十连/百连只留 星级/形态/名称/价格（更大图窗与价格）。</summary>
        private void ApplyLayout()
        {
            bool feature = featureCard;
            if (rarityBadgeBg != null) GalleryUI.Place(rarityBadgeBg.rectTransform, 0.045f, 0.893f, 0.53f, 0.972f);
            if (formBadgeBg != null) GalleryUI.Place(formBadgeBg.rectTransform, 0.545f, 0.893f, 0.945f, 0.972f);
            if (_artWindow != null) GalleryUI.Place(_artWindow.rectTransform, 0.06f, feature ? 0.445f : 0.405f, 0.94f, feature ? 0.882f : 0.878f);
            if (nameText != null) GalleryUI.Place(nameText.rectTransform, 0.062f, feature ? 0.335f : 0.255f, 0.938f, feature ? 0.432f : 0.375f);
            if (conditionText != null) { GalleryUI.Place(conditionText.rectTransform, 0.062f, 0.282f, 0.938f, 0.330f); conditionText.gameObject.SetActive(feature); }
            if (descText != null) { GalleryUI.Place(descText.rectTransform, 0.062f, 0.135f, 0.938f, 0.278f); descText.gameObject.SetActive(feature); }
            if (priceText != null) GalleryUI.Place(priceText.rectTransform, 0.062f, feature ? 0.022f : 0.055f, 0.938f, feature ? 0.128f : 0.225f);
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
            if (_enter != null) StopCoroutine(_enter);
            _flip = null; _enter = null; IsFlipping = false; IsEntering = false;
            if (_group != null) _group.alpha = 1f;
            bool notify = !IsRevealed;
            IsRevealed = true; ApplyFaceVisibility(true); ResetPose();
            if (notify) NotifyOnce();
        }

        /// <summary>十连/百连光柱后：卡片从屏幕中心飞入归位前的隐藏态（缩放 0.3、旋转、透明）。</summary>
        public void PrepareEnter(int index)
        {
            if (_flip != null) { StopCoroutine(_flip); _flip = null; }
            if (_enter != null) { StopCoroutine(_enter); _enter = null; }
            IsFlipping = false; IsEntering = true;
            _enterTurn = ((index % 5) - 2) * 9f;
            if (cardRoot != null)
            {
                cardRoot.anchoredPosition = Vector2.zero;
                cardRoot.localScale = Vector3.one * 0.3f;
                cardRoot.localRotation = Quaternion.Euler(0f, 0f, _enterTurn);
            }
            if (_group != null) _group.alpha = 0f;
        }

        /// <summary>从屏幕中心飞入（fromOffset 为相对落位的初始偏移、delay 错峰、duration 约 0.52s）。</summary>
        public void PlayEnter(Vector2 fromOffset, float delay, float duration)
        {
            if (!isActiveAndEnabled || cardRoot == null) { FinishEnter(); return; }
            if (_enter != null) StopCoroutine(_enter);
            _enter = StartCoroutine(EnterRoutine(fromOffset, delay, duration));
        }

        private IEnumerator EnterRoutine(Vector2 fromOffset, float delay, float duration)
        {
            IsEntering = true;
            SetEnterPose(fromOffset, 0f);
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                SetEnterPose(fromOffset, Mathf.Clamp01(t / duration));
                yield return null;
            }
            _enter = null;
            FinishEnter();
        }

        private void SetEnterPose(Vector2 fromOffset, float u)
        {
            if (cardRoot == null) return;
            float ease = 1f - Mathf.Pow(1f - u, 3f);
            float scale;
            if (u < 0.72f) scale = Mathf.Lerp(0.30f, 1.07f, Mathf.SmoothStep(0f, 1f, u / 0.72f));
            else if (u < 0.88f) scale = Mathf.Lerp(1.07f, 0.97f, (u - 0.72f) / 0.16f);
            else scale = Mathf.Lerp(0.97f, 1.00f, (u - 0.88f) / 0.12f);
            cardRoot.anchoredPosition = Vector2.LerpUnclamped(fromOffset, Vector2.zero, ease);
            cardRoot.localScale = new Vector3(scale, scale, 1f);
            cardRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(_enterTurn, 0f, ease));
            if (_group != null) _group.alpha = Mathf.Clamp01(u / 0.18f);
        }

        private void FinishEnter()
        {
            IsEntering = false;
            ResetPose();
            if (_group != null) _group.alpha = 1f;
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
            if (Result == null || IsRevealed || IsFlipping || IsEntering || !isActiveAndEnabled) return;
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
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / duration);
                if (u >= 0.5f && !IsRevealed)
                {
                    IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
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
            if (IsFlipping || IsEntering || cardRoot == null) return;
            if (!IsRevealed)
            {
                if (_backHalo != null && Result != null && (Result.rarity >= RarityTier.Legend5 || Result.dollTier >= 1))
                    _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.08f);
                return;
            }
            // 百连中静止的卡片不逐帧重写姿态。
            if (!_hovering && _tilt == Vector2.zero) return;
            _tilt = Vector2.Lerp(_tilt, _hovering ? _targetTilt : Vector2.zero, Time.unscaledDeltaTime * 10);
            if (!_hovering && _tilt.sqrMagnitude < 0.0001f) _tilt = Vector2.zero;
            cardRoot.localRotation = Quaternion.Euler(-_tilt.y * 2.6f, _tilt.x * 3.4f, 0);
        }

        private void LateUpdate()
        {
            if (cardRoot == null || Mathf.Abs(_lastWidth - cardRoot.rect.width) < 0.5f) return;
            _lastWidth = cardRoot.rect.width;
            bool feature = featureCard;
            float s = Mathf.Clamp(_lastWidth / 230f, 0.98f, 1.4f);
            float ss = Mathf.Clamp(_lastWidth / 360f, 0.9f, 1.25f);
            // 药丸字号加一档：十连/百连 星级≈17.6/21.4、形态≈16.2/19.6（100 连也不低于 15）；单开 星级≈24、形态≈21.8。
            SizeLabel(rarityText, (feature ? 22f : 18f) * (feature ? ss : s));
            SizeLabel(formText, (feature ? 20f : 16.5f) * (feature ? ss : s));
            SizeLabel(nameText, (feature ? 38f : 27f) * (feature ? ss : s));
            SizeLabel(conditionText, 18f * ss);
            SizeLabel(priceText, (feature ? 46f : 36f) * (feature ? ss : s));
            float bs = Mathf.Clamp(_lastWidth / 230f, 0.98f, 1.35f);
            SizeLabel(_backStars, 28f * bs);
            SizeLabel(_backLabel, 17f * bs);
            SizeDescription(descText, 19f * ss);
        }

        private static void SizeLabel(TMP_Text text, float size)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = Mathf.Max(12.5f, size * 0.66f);
            text.fontSizeMax = size; text.fontSize = size;
        }

        /// <summary>描述：允许换行并自动缩小；实在放不下才省略号，单开大卡尽量完整（最小 14px）。</summary>
        private static void SizeDescription(TMP_Text text, float size)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = Mathf.Max(14f, size * 0.70f);
            text.fontSizeMax = size; text.fontSize = size;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // 不实现拖拽接口，继续由父 ScrollRect 接管拖动；松手位移也必须在点击阈值内。
            float threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging || !eventData.eligibleForClick ||
                (eventData.position - eventData.pressPosition).sqrMagnitude > threshold * threshold) return;
            if (IsFlipping || IsEntering) return;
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
        private void OnDisable()
        {
            StopAllCoroutines(); _flip = null; _enter = null; IsFlipping = false; IsEntering = false;
            _hovering = false; _targetTilt = _tilt = Vector2.zero;
            if (_group != null) _group.alpha = 1f;
            ResetPose();
        }

        private static Image Panel(Transform parent, string name, Color color, bool blocks = false, bool pill = false)
        {
            return GalleryUI.Panel(parent, name, color, blocks, pill);
        }

        public static HoloCardItem Create(Transform parent)
        {
            var slot = GalleryUI.Node(parent, "HoloCard");
            var card = slot.gameObject.AddComponent<HoloCardItem>();
            card.cardRoot = GalleryUI.Node(slot, "CardVisual"); GalleryUI.Stretch(card.cardRoot, 3, 3, 3, 3);
            card._group = card.cardRoot.gameObject.AddComponent<CanvasGroup>();
            card._group.alpha = 1f; card._group.interactable = true; card._group.blocksRaycasts = true;

            // 贴纸感柔和投影（最底层，随卡片一起淡入/翻转）。
            var shadow = GalleryUI.Shadow(card.cardRoot, "CardShadow", GachaVisualStyle.A(GachaVisualStyle.Cocoa, 0.22f));
            GalleryUI.Stretch(shadow.rectTransform, -7, -11, -7, -3);

            // 形态光晕（优质/稀有才显示）。
            card.formAuraImage = Panel(card.cardRoot, "FormAura", Color.white);
            card.formAuraImage.sprite = GachaVisualStyle.Disc; card.formAuraImage.type = Image.Type.Simple; card.formAuraImage.raycastTarget = false;
            GalleryUI.Stretch(card.formAuraImage.rectTransform, -14, -14, -14, -14);
            card.formAuraImage.gameObject.SetActive(false);

            // 未翻开：星色/形态色边 + 草莓粉渐变背板 + 奶油公仔/星/爱心。
            card.backGlowBorder = Panel(card.cardRoot, "BackEdge", GachaVisualStyle.Accent(RarityTier.Rare3)); GalleryUI.Stretch(card.backGlowBorder.rectTransform);
            card.backFaceImage = Panel(card.backGlowBorder.transform, "SealedBack", Color.white, true);
            card.backFaceImage.sprite = GachaVisualStyle.SealedGradient(RarityTier.Rare3); card.backFaceImage.type = Image.Type.Sliced;
            GalleryUI.Stretch(card.backFaceImage.rectTransform, 3, 3, 3, 3);
            card._backHalo = Panel(card.backFaceImage.transform, "CrestGlow", Color.white);
            card._backHalo.sprite = GachaVisualStyle.Disc; card._backHalo.type = Image.Type.Simple;
            card._backHalo.preserveAspect = true; GalleryUI.Place(card._backHalo.rectTransform, 0.14f, 0.32f, 0.86f, 0.78f);
            card._backDoll = Panel(card.backFaceImage.transform, "SealedDoll", Color.white);
            card._backDoll.sprite = CollectibleIconFactory.GetPlushBurstSprite(); card._backDoll.type = Image.Type.Simple;
            card._backDoll.preserveAspect = true; GalleryUI.Place(card._backDoll.rectTransform, 0.29f, 0.375f, 0.71f, 0.685f);
            card._backStars = GalleryUI.Text(card.backFaceImage.transform, "SealedStars", "", 26, GachaVisualStyle.CreamWhite, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backStars.rectTransform, 0.06f, 0.725f, 0.94f, 0.835f);
            card._backLabel = GalleryUI.Text(card.backFaceImage.transform, "SealedLabel", "", 16, GachaVisualStyle.CreamWhite, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(card._backLabel.rectTransform, 0.06f, 0.185f, 0.94f, 0.295f);
            for (int i = 0; i < 2; i++)
            {
                var heart = Panel(card.backFaceImage.transform, "SealedHeart" + i, GachaVisualStyle.A(GachaVisualStyle.CreamWhite, 0.78f));
                heart.sprite = GachaVisualStyle.Heart; heart.type = Image.Type.Simple; heart.preserveAspect = true;
                if (i == 0) GalleryUI.Place(heart.rectTransform, 0.11f, 0.16f, 0.21f, 0.27f);
                else GalleryUI.Place(heart.rectTransform, 0.80f, 0.63f, 0.90f, 0.74f);
            }

            // 正面：星色/形态色描边 → 奶油白纸面 → 奶油渐变纸 → 可可莓图窗。
            card.frontFrameImage = Panel(card.cardRoot, "FrontEdge", GachaVisualStyle.Accent(RarityTier.Rare3), true); GalleryUI.Stretch(card.frontFrameImage.rectTransform);
            card.frontContainer = card.frontFrameImage.gameObject;
            card._frontBody = Panel(card.frontContainer.transform, "FrontFace", GachaVisualStyle.CreamWhite);
            GalleryUI.Stretch(card._frontBody.rectTransform, 3, 3, 3, 3);
            card._frontGradient = Panel(card._frontBody.transform, "FrontGradient", Color.white);
            card._frontGradient.sprite = GachaVisualStyle.CardGradient(RarityTier.Rare3); card._frontGradient.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._frontGradient.rectTransform);

            card._artWindow = Panel(card.frontContainer.transform, "ArtworkWindow", GachaVisualStyle.CocoaWindow);
            card._artGlow = Panel(card._artWindow.transform, "ArtGlow", Color.white);
            card._artGlow.sprite = GachaVisualStyle.Disc; card._artGlow.type = Image.Type.Simple; card._artGlow.preserveAspect = true;
            GalleryUI.Place(card._artGlow.rectTransform, 0.06f, 0.04f, 0.94f, 0.96f);
            card.itemIconImage = Panel(card._artWindow.transform, "ItemArtwork", Color.white);
            card.itemIconImage.type = Image.Type.Simple; card.itemIconImage.preserveAspect = true;
            GalleryUI.Stretch(card.itemIconImage.rectTransform, 8, 6, 8, 6);

            // 星级药丸（左上）+ 形态药丸（右上）：粉彩底 + 深色字。
            card.rarityBadgeBg = Panel(card.frontContainer.transform, "RarityPill", GachaVisualStyle.AccentSoft(RarityTier.Rare3), false, true);
            card.rarityText = GalleryUI.Text(card.rarityBadgeBg.transform, "Rarity", "", 18f, GachaVisualStyle.AccentText(RarityTier.Rare3), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.rarityText.rectTransform, 6, 0, 6, 0);

            card.formBadgeBg = Panel(card.frontContainer.transform, "FormPill", GachaVisualStyle.FormSoft(0), false, true);
            card.formText = GalleryUI.Text(card.formBadgeBg.transform, "FormLabel", "", 16.5f, GachaVisualStyle.FormText(0), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.formText.rectTransform, 6, 0, 6, 0);

            card.nameText = GalleryUI.Text(card.frontContainer.transform, "Name", "", 27f, GachaVisualStyle.CardInk, TextAlignmentOptions.MidlineLeft, true, false);
            card.conditionText = GalleryUI.Text(card.frontContainer.transform, "Condition", "", 17f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.MidlineLeft, false, false);
            card.descText = GalleryUI.Text(card.frontContainer.transform, "Description", "", 18f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.TopLeft, false, true);
            // 卡面价格（金额）用 Noto 粗体：快乐体的 0 是斜方框，不能用于价格数字。
            card.priceText = GalleryUI.Number(card.frontContainer.transform, "Value", "", 36f, GachaVisualStyle.CardPrice, TextAlignmentOptions.MidlineLeft, false);
            card.ApplyLayout();
            return card;
        }
    }
}
