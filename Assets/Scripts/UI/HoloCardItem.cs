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
    /// 可重绑的奶油草莓卡片：奶油白纸面 + 可可莓图窗 + 星级药丸；卡背草莓粉渐变。
    /// 十连/百连只展示 星级/名称/价格（描述与类别在详情浮层看），单开保留完整描述与类别；
    /// 形态/品相不再展示：翻牌时长、配色/光环/轻震只按星级（同物品同价、无随机成色）。
    /// 支持光柱后从中心飞入（PlayEnter）与逐张翻牌；落定后点击查看完整详情。
    /// </summary>
    public class HoloCardItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerClickHandler
    {
        public RectTransform cardRoot;
        public Image backFaceImage, backGlowBorder, frontFrameImage, holoFoilOverlay, itemIconImage, rarityBadgeBg;
        public Image artFrameImage;
        public GameObject frontContainer;
        public TMP_Text rarityText, newTagText, nameText, conditionText, priceText, descText;
        public GameObject newTagRoot;
        /// <summary>落定后的卡片被点击时回调（由舞台打开详情）；翻牌由卡片自己处理。</summary>
        public Action<HoloCardItem> onDetailsRequested;
        /// <summary>已翻开卡片 hover：屏幕坐标随鼠标移动（由翻牌舞台显示紧凑悬停介绍，靠近光标并避让屏幕边）。</summary>
        public Action<HoloCardItem, Vector2> onHoverMove;
        /// <summary>鼠标离开卡片（隐藏悬停介绍）。</summary>
        public Action<HoloCardItem> onHoverExit;
        /// <summary>单开大卡：保留完整描述与类别，字号更大。</summary>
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
        private Color _accent, _backHaloColor;
        private float _backHaloAlpha;
        // ===== 美术升级：卡面光晕/卡背扫光/星环/星饰/内描边/正面粉霜扫光/价格弹跳 =====
        private Image _aura, _backShine, _sealRing, _frontSheen, _artRim, _cornerStarL, _cornerStarR;
        private RectTransform _sheenClip;
        private float _auraBase, _auraPhase, _sheenT = 1f, _pricePop, _sheenPhase;
        private Material _foilMat;
        private GameObject _cardCrown;
        // 5★/6★ 物品本体“全部发光”：图窗后光晕 + 亮芯 + 星屑（3★/4★ 隐藏）。
        private Image _artHalo, _artHaloGlow, _artSparkA, _artSparkB;
        private Image _rainbowSweep, _cardRainbowGlow;

        public void Bind(PullResult result, Shader holoShader, bool startRevealed, Action<HoloCardItem> onRevealed)
        {
            StopAllCoroutines(); _flip = null; _enter = null;
            Result = result; _onRevealed = onRevealed;
            IsRevealed = startRevealed; IsFlipping = false; IsEntering = false; _notified = startRevealed;
            _hovering = false; _tilt = _targetTilt = Vector2.zero; _lastWidth = -1f;
            _pricePop = 0f; _sheenT = 1f;
            ResetPose();
            if (priceText != null) priceText.rectTransform.localScale = Vector3.one;
            if (_frontSheen != null) { var zc = _frontSheen.color; zc.a = 0f; _frontSheen.color = zc; _frontSheen.rectTransform.anchoredPosition = new Vector2(-9999f, 0f); }
            if (_rainbowSweep != null) { var rw = _rainbowSweep.color; rw.a = 0f; _rainbowSweep.color = rw; _rainbowSweep.rectTransform.anchoredPosition = new Vector2(-9999f, 0f); }
            if (_group != null) _group.alpha = 1f;
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            _accent = GachaVisualStyle.Accent(result.rarity);
            bool highTier = result.rarity >= RarityTier.Legend5;
            _sheenPhase = ((int)result.rarity * 1.37f + (result.item != null && result.item.id != null ? result.item.id.Length : 0) * 0.61f) % 3f;
            _auraBase = highTier ? 0.36f : (result.rarity == RarityTier.Epic4 ? 0.16f : 0.08f);
            _auraPhase = (int)result.rarity * 0.9f + _sheenPhase;
            if (_aura != null) { _aura.color = GachaVisualStyle.A(_accent, 0f); _aura.rectTransform.localScale = featureCard ? Vector3.one * 1.32f : Vector3.one; }
            if (_sealRing != null) _sealRing.color = GachaVisualStyle.A(GalleryUI.Butter, highTier ? 0.88f : 0.55f);
            if (_artRim != null) _artRim.color = GachaVisualStyle.A(Color.Lerp(_accent, GalleryUI.Butter, 0.35f), highTier ? 0.82f : 0.42f);
            if (_cornerStarL != null) { _cornerStarL.gameObject.SetActive(result.rarity >= RarityTier.Epic4); _cornerStarL.color = GachaVisualStyle.A(Color.Lerp(_accent, GalleryUI.Butter, 0.30f), 0.95f); }
            if (_cornerStarR != null) { _cornerStarR.gameObject.SetActive(result.rarity >= RarityTier.Legend5); _cornerStarR.color = GachaVisualStyle.A(Color.Lerp(_accent, GalleryUI.CreamWhite, 0.25f), 0.95f); }
            // 6★ 专属星冠角标（结果页静帧也可见）；其他星级隐藏并复位缩放。
            if (_cardCrown != null)
            {
                bool crownOn = result.rarity == RarityTier.Mythic6;
                if (_cardCrown.activeSelf != crownOn) _cardCrown.SetActive(crownOn);
                _cardCrown.transform.localScale = Vector3.one;
            }

            // 卡背：草莓粉渐变（只按星级）+ 奶油光晕/公仔 + 奶油星与「点击翻开」。
            if (backFaceImage != null) { backFaceImage.sprite = GachaVisualStyle.SealedGradient(result.rarity); backFaceImage.type = Image.Type.Sliced; backFaceImage.color = Color.white; }
            if (backGlowBorder != null) backGlowBorder.color = _accent;
            _backHaloAlpha = highTier ? 0.40f : 0.32f;
            _backHaloColor = Color.Lerp(GachaVisualStyle.CreamWhite, _accent, 0.25f);
            if (_backHalo != null) _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha);
            if (_backDoll != null) _backDoll.color = Color.white;
            if (_backStars != null) { _backStars.text = new string('★', (int)result.rarity); _backStars.color = GachaVisualStyle.CreamWhite; }
            if (_backLabel != null) { _backLabel.text = "点击翻开"; _backLabel.color = GachaVisualStyle.A(GachaVisualStyle.CreamWhite, 0.96f); }

            // 卡面：星色描边 + 奶油白纸面 + 可可莓图窗（配色/光晕只按星级，无形态加成）。
            if (frontFrameImage != null) frontFrameImage.color = _accent;
            if (_frontBody != null) _frontBody.color = GachaVisualStyle.Cream;
            if (_frontGradient != null) { _frontGradient.sprite = GachaVisualStyle.CardGradient(result.rarity); _frontGradient.color = Color.white; }
            if (_artWindow != null) _artWindow.color = GachaVisualStyle.CocoaWindow;
            if (_artGlow != null) _artGlow.color = GachaVisualStyle.A(Color.Lerp(_accent, GalleryUI.Butter, 0.25f), highTier ? (result.rarity == RarityTier.Mythic6 ? 0.52f : 0.40f) : 0.24f);
            // 5★ 金色全发光 / 6★ 红金+虹彩更强；3★/4★ 一律隐藏（不发光，一眼分级）。
            // 光环统一：4★ 紫（轻 aura）/ 5★ 金 / 6★ 彩虹（更强）；3★ 无光环；星屑仅 5★/6★。
            bool haloOn = result.rarity >= RarityTier.Epic4;
            bool sixStar = result.rarity == RarityTier.Mythic6;
            bool fiveStar = result.rarity == RarityTier.Legend5;
            bool fourStar = result.rarity == RarityTier.Epic4;
            bool sparkOn = highTier;
            Color haloCol = sixStar ? new Color(1f, 0.66f, 0.86f) : (fiveStar ? Color.Lerp(GalleryUI.Butter, GalleryUI.CreamWhite, 0.25f) : new Color(0.70f, 0.55f, 0.95f));
            if (_artHalo != null) { if (_artHalo.gameObject.activeSelf != haloOn) _artHalo.gameObject.SetActive(haloOn); _artHalo.color = GachaVisualStyle.A(haloCol, haloOn ? (sixStar ? 0.64f : fiveStar ? 0.46f : 0.30f) : 0f); _artHalo.rectTransform.localScale = Vector3.one; }
            if (_artHaloGlow != null) { if (_artHaloGlow.gameObject.activeSelf != haloOn) _artHaloGlow.gameObject.SetActive(haloOn); _artHaloGlow.color = GachaVisualStyle.A(Color.Lerp(haloCol, GalleryUI.CreamWhite, 0.40f), haloOn ? (sixStar ? 0.52f : fiveStar ? 0.34f : 0.20f) : 0f); _artHaloGlow.rectTransform.localScale = Vector3.one; }
            if (_artSparkA != null) { if (_artSparkA.gameObject.activeSelf != sparkOn) _artSparkA.gameObject.SetActive(sparkOn); _artSparkA.color = GachaVisualStyle.A(Color.Lerp(GalleryUI.Butter, GalleryUI.CreamWhite, 0.30f), 0.9f); _artSparkA.rectTransform.localRotation = Quaternion.identity; _artSparkA.rectTransform.localScale = Vector3.one; }
            if (_artSparkB != null) { if (_artSparkB.gameObject.activeSelf != sparkOn) _artSparkB.gameObject.SetActive(sparkOn); _artSparkB.color = GachaVisualStyle.A(GalleryUI.CreamWhite, 0.9f); _artSparkB.rectTransform.localRotation = Quaternion.identity; _artSparkB.rectTransform.localScale = Vector3.one; }
            if (_artRim != null) _artRim.color = GachaVisualStyle.A(highTier ? Color.Lerp(_accent, GalleryUI.CreamWhite, 0.45f) : Color.Lerp(_accent, GalleryUI.Butter, 0.35f), highTier ? 0.95f : 0.62f);
            if (_cardRainbowGlow != null)
            {
                bool sixGlow = result.rarity == RarityTier.Mythic6;
                if (_cardRainbowGlow.gameObject.activeSelf != sixGlow) _cardRainbowGlow.gameObject.SetActive(sixGlow);
                _cardRainbowGlow.rectTransform.localRotation = Quaternion.identity;
                _cardRainbowGlow.rectTransform.localScale = Vector3.one;
                _cardRainbowGlow.color = new Color(1f, 1f, 1f, sixGlow ? 0.78f : 0f);
            }

            if (rarityBadgeBg != null) rarityBadgeBg.color = GachaVisualStyle.AccentSoft(result.rarity);
            if (rarityText != null) { rarityText.text = CompactLabel(cfg); rarityText.color = GachaVisualStyle.AccentText(result.rarity); }
            if (newTagRoot != null) newTagRoot.SetActive(false);
            // F4 全息：5★ 金箔 / 6★ 虹彩（3★/4★ 不启用）；材质参数按星级设置，6★ 由 Update 做色相循环。
            bool foil = result.rarity >= RarityTier.Legend5;
            if (holoFoilOverlay != null)
            {
                holoFoilOverlay.gameObject.SetActive(foil);
                if (foil)
                {
                    if (holoShader != null && _foilMat == null) _foilMat = new Material(holoShader);
                    if (_foilMat != null)
                    {
                        _foilMat.SetColor("_RarityColor", result.rarity == RarityTier.Mythic6 ? new Color(1f, 0.84f, 0.58f, 1f) : new Color(0.96f, 0.78f, 0.36f, 1f));
                        _foilMat.SetFloat("_HoloIntensity", result.rarity == RarityTier.Mythic6 ? 1.30f : 0.86f);
                        _foilMat.SetFloat("_ShimmerSpeed", result.rarity == RarityTier.Mythic6 ? 0.58f : 0.34f);
                        _foilMat.SetVector("_Tilt", Vector4.zero);
                        holoFoilOverlay.material = _foilMat;
                    }
                    holoFoilOverlay.color = Color.white;
                }
            }
            if (itemIconImage != null) { itemIconImage.sprite = CollectibleIconFactory.GetIcon(result.item); itemIconImage.color = Color.white; }
            if (nameText != null) { nameText.text = result.item.name; nameText.color = GachaVisualStyle.CardInk; }
            // 货架/卡面不再读 PullResult.condition；单开下方只显示类别（item.category），无品相/成色字样。
            if (conditionText != null)
            {
                conditionText.text = result.item.category;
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

        /// <summary>布局：单开保留 类别 + 完整描述；十连/百连只留 星级/名称/价格（更大图窗与价格）。</summary>
        private void ApplyLayout()
        {
            bool feature = featureCard;
            // 形态药丸已移除：星级药丸加宽占满卡面顶部一行。
            if (rarityBadgeBg != null) GalleryUI.Place(rarityBadgeBg.rectTransform, 0.045f, 0.893f, 0.945f, 0.972f);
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
            _sheenT = 1f; _pricePop = 0f;
            if (priceText != null) priceText.rectTransform.localScale = Vector3.one;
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

        /// <summary>翻牌时长只按星级：3★ 0.18s 快带过 / 4★ 0.30s 略停 / 5★ 0.44s 长停+聚光 / 6★ 0.54s 压轴慢镜（与 GachaRevealPacing 统一）。</summary>
        public float FlipDuration() { return FlipDuration(false); }
        /// <summary>quick=true 用于百连第 13 张起的加速逐张（仍可见的翻牌动画，时长约 55–63%）；check/正常仍用 FlipDuration()。</summary>
        public float FlipDuration(bool quick)
        {
            if (Result == null) return GachaRevealPacing.FlipRare3;
            return quick ? GachaRevealPacing.QuickFlip(Result.rarity) : GachaRevealPacing.Flip(Result.rarity);
        }

        public void TriggerFlip(bool playSfx = true, float durationOverride = 0f)
        {
            if (Result == null || IsRevealed || IsFlipping || IsEntering || !isActiveAndEnabled) return;
            IsFlipping = true;
            _flip = StartCoroutine(FlipRoutine(playSfx, durationOverride));
        }

        private IEnumerator FlipRoutine(bool sound, float durationOverride = 0f)
        {
            if (sound) ProceduralAudioEngine.Instance?.PlayFlip((int)Result.rarity);
            float duration = durationOverride > 0f ? durationOverride : FlipDuration();
            bool special = Result.rarity >= RarityTier.Legend5;
            // 翻牌视觉只按星级增强（无形态加成）：高星抬升更高、弹起更大、落定回摆更明显。
            float popAmp = (special ? 0.085f : 0.055f) + (Result.rarity == RarityTier.Mythic6 ? 0.02f : 0f);
            float lift = special ? 14f : 8f;
            float settleBase = special ? 0.05f : 0.026f;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / duration);
                if (u >= 0.5f && !IsRevealed)
                {
                    IsRevealed = true; ApplyFaceVisibility(true); NotifyOnce();
                    _sheenT = 0f; _pricePop = 1f;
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
            // 落定轻弹只作用于卡片内部视觉层，不改外层网格尺寸（只按星级）。
            float settle = 0.07f + (special ? 0.06f : 0f);
            float settleRoll = special ? 2.4f : 1.0f;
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
            if (cardRoot == null || IsFlipping || IsEntering) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float now = Time.unscaledTime;
            // 卡面柔光：5★/6★ 呼吸光晕（未翻开隐藏）；3★/4★ 仅很轻的底光。
            if (_aura != null)
            {
                var ac = _aura.color;
                if (IsRevealed && Result != null && Result.rarity == RarityTier.Mythic6)
                {
                    var rbA = Color.HSVToRGB(Mathf.Repeat(now * 0.22f + _auraPhase, 1f), 0.55f, 1f);
                    ac.r = rbA.r; ac.g = rbA.g; ac.b = rbA.b;
                }
                float target = IsRevealed ? _auraBase * (0.78f + 0.22f * Mathf.Sin(now * 2.1f + _auraPhase)) : 0f;
                ac.a = Mathf.Lerp(ac.a, target, 1f - Mathf.Exp(-8f * dt));
                if (Mathf.Abs(ac.a - target) < 0.002f) ac.a = target;
                _aura.color = ac;
            }
            // 5★/6★ 物品全发光呼吸：光晕/亮芯/星屑脉冲（6★ 更亮更大；CandyMotion.Reduced 时静止常亮）。
            if (IsRevealed && Result != null && Result.rarity >= RarityTier.Epic4 && _artHalo != null)
            {
                bool sixG = Result.rarity == RarityTier.Mythic6;
                bool fourG = Result.rarity == RarityTier.Epic4;
                float gp = CandyMotion.Reduced ? 0.70f : (0.5f + 0.5f * Mathf.Sin(now * (sixG ? 4.2f : fourG ? 2.0f : 3.0f) + _auraPhase));
                Color rbH = sixG ? Color.HSVToRGB(Mathf.Repeat(now * 0.30f + _auraPhase, 1f), 0.58f, 1f) : Color.white;
                var hc = _artHalo.color; if (sixG) { hc.r = rbH.r; hc.g = rbH.g; hc.b = rbH.b; } hc.a = (sixG ? 0.74f : fourG ? 0.32f : 0.48f) * (0.70f + 0.30f * gp); _artHalo.color = hc;
                _artHalo.rectTransform.localScale = Vector3.one * (1f + (sixG ? 0.13f : fourG ? 0.04f : 0.06f) * gp);
                if (_artHaloGlow != null)
                {
                    var gc = _artHaloGlow.color;
                    if (sixG) { var rbG = Color.Lerp(rbH, GalleryUI.CreamWhite, 0.45f); gc.r = rbG.r; gc.g = rbG.g; gc.b = rbG.b; }
                    gc.a = (sixG ? 0.62f : fourG ? 0.22f : 0.36f) * (0.62f + 0.38f * (1f - gp)); _artHaloGlow.color = gc;
                    _artHaloGlow.rectTransform.localScale = Vector3.one * (1f + (sixG ? 0.16f : fourG ? 0.05f : 0.08f) * (1f - gp));
                }
                if (_artSparkA != null)
                {
                    float sa = CandyMotion.Reduced ? 0.80f : (0.50f + 0.50f * Mathf.Sin(now * 3.8f + 0.6f + _auraPhase));
                    _artSparkA.color = GachaVisualStyle.A(sixG ? Color.HSVToRGB(Mathf.Repeat(now * 0.34f + 0.15f, 1f), 0.52f, 1f) : Color.Lerp(GalleryUI.Butter, GalleryUI.CreamWhite, 0.30f), 0.55f + 0.40f * sa);
                    _artSparkA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, CandyMotion.Reduced ? 0f : Mathf.Sin(now * 2.0f + _auraPhase) * 16f);
                    _artSparkA.rectTransform.localScale = Vector3.one * (0.86f + 0.30f * sa);
                }
                if (_artSparkB != null)
                {
                    float sb = CandyMotion.Reduced ? 0.80f : (0.50f + 0.50f * Mathf.Sin(now * 3.4f + 2.1f + _auraPhase));
                    _artSparkB.color = GachaVisualStyle.A(GalleryUI.CreamWhite, 0.55f + 0.40f * sb);
                    _artSparkB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, CandyMotion.Reduced ? 0f : -Mathf.Sin(now * 1.7f + _auraPhase) * 14f);
                    _artSparkB.rectTransform.localScale = Vector3.one * (0.84f + 0.32f * sb);
                }
            }
            if (!IsRevealed)
            {
                if (_backHalo != null && Result != null && Result.rarity >= RarityTier.Legend5)
                    _backHalo.color = new Color(_backHaloColor.r, _backHaloColor.g, _backHaloColor.b, _backHaloAlpha + Mathf.Sin(now * 2.2f) * 0.08f);
                // 卡背斜向扫光：缓慢循环掠过（给未翻开的牌一点活气；很轻不抢点击）。
                if (_backShine != null)
                {
                    float cycle = 3.2f;
                    float u = Mathf.Repeat(now + _sheenPhase, cycle) / cycle;
                    float w = cardRoot.rect.width > 1f ? cardRoot.rect.width : 220f;
                    _backShine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-0.62f, 0.62f, u) * w, 0f);
                    var bc = _backShine.color; bc.a = 0.20f * Mathf.Sin(Mathf.Clamp01(u * 1.25f) * Mathf.PI); _backShine.color = bc;
                }
                return;
            }
            // 翻牌落定后的正面扫光：0.55s 斜向掠过。
            if (_frontSheen != null && _sheenT < 1f)
            {
                _sheenT = Mathf.Min(1f, _sheenT + dt / 0.55f);
                float w = cardRoot.rect.width > 1f ? cardRoot.rect.width : 260f;
                float e = 1f - Mathf.Pow(1f - _sheenT, 2f);
                _frontSheen.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-0.72f, 0.72f, e) * w, 0f);
                var sc = _frontSheen.color; sc.a = 0.72f * Mathf.Sin(Mathf.Clamp01(_sheenT) * Mathf.PI);
                _frontSheen.color = sc;
            }
            // 价格落定弹跳（只缩放，不改字号/文本）。
            if (_pricePop > 0f && priceText != null)
            {
                _pricePop = Mathf.Max(0f, _pricePop - dt / 0.32f);
                float s = 1f + 0.13f * Mathf.Sin(_pricePop * Mathf.PI);
                priceText.rectTransform.localScale = new Vector3(s, s, 1f);
                if (_pricePop <= 0f) priceText.rectTransform.localScale = Vector3.one;
            }
            // 6★：虹彩边框（色相循环）+ 星冠角标呼吸；5★/4★ 保持固定星色。
            if (Result != null && Result.rarity == RarityTier.Mythic6 && frontFrameImage != null)
            {
                float hueF = Mathf.Repeat(now * 0.16f + _auraPhase * 0.08f, 1f);
                Color hc = Color.Lerp(Color.HSVToRGB(hueF, 0.58f, 1f), GalleryUI.CreamWhite, 0.10f);
                frontFrameImage.color = hc;
                if (backGlowBorder != null) backGlowBorder.color = hc;
                if (_cardCrown != null && _cardCrown.activeSelf) _cardCrown.transform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(now * 3.0f + _auraPhase));
                // 彩虹扫光：持续从上到下/横向掠过（彩虹色 + 强于普通粉霜扫光）。
                if (_rainbowSweep != null)
                {
                    float rw = cardRoot.rect.width > 1f ? cardRoot.rect.width : 220f;
                    float cyc = 1.7f; float u = Mathf.Repeat(now + _sheenPhase, cyc) / cyc;
                    _rainbowSweep.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-0.72f, 0.72f, u) * rw, 0f);
                    // 多色彩虹带（粉/金/薄荷/蓝/紫一条带内同时可见）：白色 tint 只改 alpha，色带整体扫过卡面。
                    _rainbowSweep.color = new Color(1f, 1f, 1f, 0.62f * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI));
                }
                // 静态多色彩虹外圈：缓慢旋转 + 呼吸（多色同时可见；不遮文字）。
                if (_cardRainbowGlow != null)
                {
                    float gr = CandyMotion.Reduced ? 0f : now * 12f;
                    _cardRainbowGlow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -gr);
                    _cardRainbowGlow.color = new Color(1f, 1f, 1f, 0.74f + 0.18f * Mathf.Sin(now * 2.8f + _auraPhase));
                    _cardRainbowGlow.rectTransform.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(now * 2.8f + _auraPhase));
                }
            }
            // F4 全息扫光：5★ 金箔（跟手倾斜微动）/ 6★ 虹彩色相循环。
            if (holoFoilOverlay != null && holoFoilOverlay.gameObject.activeSelf && _foilMat != null)
            {
                _foilMat.SetVector("_Tilt", new Vector4(_tilt.x, _tilt.y, 0f, 0f));
                if (Result != null && Result.rarity == RarityTier.Mythic6)
                {
                    float hue = Mathf.Repeat(0.055f + now * 0.055f + _auraPhase * 0.04f, 1f);
                    _foilMat.SetColor("_RarityColor", Color.Lerp(Color.HSVToRGB(hue, 0.52f, 1f), new Color(1f, 0.84f, 0.48f), 0.32f));
                }
            }
            // 高星角标星光闪烁（4★ 左、5★ 左右、6★ 左右更亮）。
            if (_cornerStarL != null && _cornerStarL.gameObject.activeSelf)
            {
                var cl = _cornerStarL.color; cl.a = 0.72f + 0.26f * Mathf.Sin(now * 2.5f + _auraPhase); _cornerStarL.color = cl;
            }
            if (_cornerStarR != null && _cornerStarR.gameObject.activeSelf)
            {
                var cr = _cornerStarR.color; cr.a = 0.72f + 0.26f * Mathf.Sin(now * 2.5f + 1.4f + _auraPhase); _cornerStarR.color = cr;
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
            // 药丸字号：十连/百连 星级≈17.6/21.4；单开 星级≈24（形态药丸已移除）。
            SizeLabel(rarityText, (feature ? 22f : 18f) * (feature ? ss : s));
            SizeLabel(nameText, (feature ? 38f : 27f) * (feature ? ss : s));
            SizeLabel(conditionText, 18f * ss);
            SizeLabel(priceText, (feature ? 46f : 36f) * (feature ? ss : s));
            float bs = Mathf.Clamp(_lastWidth / 230f, 0.98f, 1.35f);
            SizeLabel(_backStars, 28f * bs);
            SizeLabel(_backLabel, 17f * bs);
            SizeDescription(descText, 19f * ss);
            float ch = cardRoot.rect.height;
            if (_frontSheen != null) _frontSheen.rectTransform.sizeDelta = new Vector2(_lastWidth * 0.42f, ch * 1.5f);
            if (_backShine != null) _backShine.rectTransform.sizeDelta = new Vector2(_lastWidth * 0.34f, ch * 1.45f);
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
        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovering = true; UISound.Hover();
            if (IsRevealed && !IsFlipping && !IsEntering) { _sheenT = 0f; onHoverMove?.Invoke(this, eventData.position); }
        }
        public void OnPointerExit(PointerEventData eventData) { _hovering = false; _targetTilt = Vector2.zero; onHoverExit?.Invoke(this); }
        public void OnPointerMove(PointerEventData eventData)
        {
            if (cardRoot == null || !IsRevealed) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardRoot, eventData.position, eventData.enterEventCamera, out var pos))
                _targetTilt = new Vector2(Mathf.Clamp(pos.x / Mathf.Max(1, cardRoot.rect.width / 2), -1, 1), Mathf.Clamp(pos.y / Mathf.Max(1, cardRoot.rect.height / 2), -1, 1));
            if (!IsFlipping && !IsEntering) onHoverMove?.Invoke(this, eventData.position);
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
            _pricePop = 0f; _sheenT = 1f;
            if (priceText != null) priceText.rectTransform.localScale = Vector3.one;
            if (_frontSheen != null) { var zc = _frontSheen.color; zc.a = 0f; _frontSheen.color = zc; _frontSheen.rectTransform.anchoredPosition = new Vector2(-9999f, 0f); }
            if (_aura != null) { var za = _aura.color; za.a = 0f; _aura.color = za; }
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

            // 卡面柔光（最底层，随卡片一起淡入/翻转；Bind 时按星级染色）。
            card._aura = GalleryUI.ArtLayer(card.cardRoot, "CardAura", GachaVisualStyle.Disc, GachaVisualStyle.A(GachaVisualStyle.StrawberryLight, 0f), -0.09f, -0.06f, 1.09f, 1.06f);
            // 6★ UR 静态多色彩虹外圈（CardAura 之上、卡框之下；粉/金/薄荷/蓝/紫同时可见，缓慢旋转+呼吸；5★/3-4★ 隐藏）。
            card._cardRainbowGlow = GalleryUI.ArtLayer(card.cardRoot, "CardRainbowGlow", GachaVisualStyle.RainbowRing, new Color(1f, 1f, 1f, 0f), -0.075f, -0.075f, 1.075f, 1.075f);
            card._cardRainbowGlow.preserveAspect = true; card._cardRainbowGlow.raycastTarget = false; card._cardRainbowGlow.gameObject.SetActive(false);
            // 贴纸感柔和投影（随卡片一起淡入/翻转）。
            var shadow = GalleryUI.Shadow(card.cardRoot, "CardShadow", GachaVisualStyle.A(GachaVisualStyle.Cocoa, 0.22f));
            GalleryUI.Stretch(shadow.rectTransform, -7, -11, -7, -3);

            // 未翻开：星色边 + 草莓粉渐变背板 + 奶油公仔/星/爱心（无形态光环）。
            card.backGlowBorder = Panel(card.cardRoot, "BackEdge", GachaVisualStyle.Accent(RarityTier.Rare3)); GalleryUI.Stretch(card.backGlowBorder.rectTransform);
            card.backFaceImage = Panel(card.backGlowBorder.transform, "SealedBack", Color.white, true);
            card.backFaceImage.sprite = GachaVisualStyle.SealedGradient(RarityTier.Rare3); card.backFaceImage.type = Image.Type.Sliced;
            GalleryUI.Stretch(card.backFaceImage.rectTransform, 3, 3, 3, 3);
            card._backHalo = Panel(card.backFaceImage.transform, "CrestGlow", Color.white);
            card._backHalo.sprite = GachaVisualStyle.Disc; card._backHalo.type = Image.Type.Simple;
            card._backHalo.preserveAspect = true; GalleryUI.Place(card._backHalo.rectTransform, 0.14f, 0.32f, 0.86f, 0.78f);
            // 卡背美术：顶部糖霜高光 + 斜向扫光（Update 循环掠过）+ 奶黄金环（衬托公仔）+ 星屑。
            GalleryUI.ArtLayer(card.backFaceImage.transform, "BackGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.42f), 0.04f, 0.52f, 0.96f, 0.978f);
            var backShine = GalleryUI.ArtLayer(card.backFaceImage.transform, "BackShine", GachaVisualStyle.Sheen, new Color(1f, 1f, 1f, 0f), 0.34f, 0.06f, 0.66f, 0.94f);
            backShine.rectTransform.anchorMin = backShine.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); backShine.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            backShine.rectTransform.sizeDelta = new Vector2(80f, 240f); backShine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 16f);
            card._backShine = backShine;
            var sealRing = GalleryUI.ArtLayer(card.backFaceImage.transform, "SealRing", GachaVisualStyle.Ring, GalleryUI.A(GalleryUI.Butter, 0.55f), 0.205f, 0.30f, 0.795f, 0.81f);
            sealRing.preserveAspect = true; card._sealRing = sealRing;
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
            GalleryUI.Star(card.backFaceImage.transform, "BackSparkA", 0.14f, 0.64f, 0.20f, 0.73f, GalleryUI.A(GalleryUI.CreamWhite, 0.80f));
            GalleryUI.Star(card.backFaceImage.transform, "BackSparkB", 0.79f, 0.80f, 0.85f, 0.89f, GalleryUI.A(GalleryUI.Butter, 0.88f));
            GalleryUI.Star(card.backFaceImage.transform, "BackSparkC", 0.14f, 0.33f, 0.195f, 0.41f, GalleryUI.A(GalleryUI.Butter, 0.72f));

            // 正面：星色描边 → 奶油白纸面 → 奶油渐变纸 → 可可莓图窗（无形态标签/光环）。
            card.frontFrameImage = Panel(card.cardRoot, "FrontEdge", GachaVisualStyle.Accent(RarityTier.Rare3), true); GalleryUI.Stretch(card.frontFrameImage.rectTransform);
            card.frontContainer = card.frontFrameImage.gameObject;
            card._frontBody = Panel(card.frontContainer.transform, "FrontFace", GachaVisualStyle.CreamWhite);
            GalleryUI.Stretch(card._frontBody.rectTransform, 3, 3, 3, 3);
            card._frontGradient = Panel(card._frontBody.transform, "FrontGradient", Color.white);
            card._frontGradient.sprite = GachaVisualStyle.CardGradient(RarityTier.Rare3); card._frontGradient.type = Image.Type.Sliced;
            GalleryUI.Stretch(card._frontGradient.rectTransform);
            // 卡纸顶部糖霜高光（很轻，托出纸面层次）。
            GalleryUI.ArtLayer(card._frontBody.transform, "FrontGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.42f), 0.02f, 0.52f, 0.98f, 0.978f);

            card._artWindow = Panel(card.frontContainer.transform, "ArtworkWindow", GachaVisualStyle.CocoaWindow);
            // 5★/6★ 物品发光（在图标之下、图窗边缘之外透出）：ArtHalo 大光晕 + ArtHaloGlow 亮芯；3★/4★ 隐藏，一眼分级。
            card._artHalo = Panel(card._artWindow.transform, "ArtHalo", Color.white);
            card._artHalo.sprite = GachaVisualStyle.Disc; card._artHalo.type = Image.Type.Simple; card._artHalo.preserveAspect = true; card._artHalo.raycastTarget = false;
            GalleryUI.Place(card._artHalo.rectTransform, 0.0f, -0.06f, 1.0f, 1.06f);
            card._artHaloGlow = Panel(card._artWindow.transform, "ArtHaloGlow", Color.white);
            card._artHaloGlow.sprite = GachaVisualStyle.Disc; card._artHaloGlow.type = Image.Type.Simple; card._artHaloGlow.preserveAspect = true; card._artHaloGlow.raycastTarget = false;
            GalleryUI.Place(card._artHaloGlow.rectTransform, 0.16f, 0.12f, 0.84f, 0.88f);
            card._artHalo.gameObject.SetActive(false); card._artHaloGlow.gameObject.SetActive(false);
            card._artGlow = Panel(card._artWindow.transform, "ArtGlow", Color.white);
            card._artGlow.sprite = GachaVisualStyle.Disc; card._artGlow.type = Image.Type.Simple; card._artGlow.preserveAspect = true;
            GalleryUI.Place(card._artGlow.rectTransform, 0.06f, 0.04f, 0.94f, 0.96f);
            card.itemIconImage = Panel(card._artWindow.transform, "ItemArtwork", Color.white);
            card.itemIconImage.type = Image.Type.Simple; card.itemIconImage.preserveAspect = true;
            GalleryUI.Stretch(card.itemIconImage.rectTransform, 8, 6, 8, 6);
            // 图窗内描边（星色微光）+ 顶部两角星饰（4★ 左、5★/6★ 左右，Bind/Update 按星级染色闪烁）。
            card._artRim = GalleryUI.Frame(card._artWindow.transform, "ArtRim", GalleryUI.A(GalleryUI.Butter, 0.42f), 2.5f);
            card._cornerStarL = GalleryUI.Star(card._artWindow.transform, "ArtStarL", 0.045f, 0.855f, 0.105f, 0.955f, GalleryUI.A(GalleryUI.Butter, 0.9f));
            card._cornerStarR = GalleryUI.Star(card._artWindow.transform, "ArtStarR", 0.895f, 0.855f, 0.955f, 0.955f, GalleryUI.A(GalleryUI.Butter, 0.9f));
            // 5★/6★ 星屑脉冲（图窗两角，随呼吸闪烁/轻转；3★/4★ 隐藏）。
            card._artSparkA = GalleryUI.Star(card._artWindow.transform, "ArtSparkA", 0.070f, 0.095f, 0.145f, 0.245f, GalleryUI.A(GalleryUI.Butter, 0.9f));
            card._artSparkB = GalleryUI.Star(card._artWindow.transform, "ArtSparkB", 0.855f, 0.610f, 0.930f, 0.755f, GalleryUI.A(GalleryUI.CreamWhite, 0.9f));
            card._artSparkA.gameObject.SetActive(false); card._artSparkB.gameObject.SetActive(false);

            // 星级药丸（顶部整行，已无形态药丸）：粉彩底 + 深色字。
            card.rarityBadgeBg = Panel(card.frontContainer.transform, "RarityPill", GachaVisualStyle.AccentSoft(RarityTier.Rare3), false, true);
            card.rarityText = GalleryUI.Text(card.rarityBadgeBg.transform, "Rarity", "", 18f, GachaVisualStyle.AccentText(RarityTier.Rare3), TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(card.rarityText.rectTransform, 6, 0, 6, 0);

            card.nameText = GalleryUI.Text(card.frontContainer.transform, "Name", "", 27f, GachaVisualStyle.CardInk, TextAlignmentOptions.MidlineLeft, true, false);
            // 单开类别（沿用旧字段名 conditionText 兼容外部脚本；只显示 item.category，不读 PullResult.condition）。
            card.conditionText = GalleryUI.Text(card.frontContainer.transform, "Category", "", 18f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.MidlineLeft, false, false);
            card.descText = GalleryUI.Text(card.frontContainer.transform, "Description", "", 18f, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.TopLeft, false, true);
            // 卡面价格（金额）用 Noto 粗体：快乐体的 0 是斜方框，不能用于价格数字。
            card.priceText = GalleryUI.Number(card.frontContainer.transform, "Value", "", 36f, GachaVisualStyle.CardPrice, TextAlignmentOptions.MidlineLeft, false);
            // 6★ 专属星冠角标（右上三连星，默认隐藏；Bind 按星级开启；不接射线、无 TMP）。
            var crown = GalleryUI.Node(card.frontContainer.transform, "CardCrown"); GalleryUI.Place(crown, 0.845f, 0.892f, 0.975f, 0.990f);
            GalleryUI.ArtLayer(crown, "CrownGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.40f), 0.06f, 0.06f, 0.94f, 0.94f);
            GalleryUI.Star(crown, "CrownStarL", 0.02f, 0.36f, 0.34f, 0.92f, GalleryUI.A(GalleryUI.CreamWhite, 0.96f));
            GalleryUI.Star(crown, "CrownStarR", 0.66f, 0.34f, 0.98f, 0.90f, GalleryUI.A(GalleryUI.StrawberryLight, 0.96f));
            GalleryUI.Star(crown, "CrownStarBig", 0.30f, 0.08f, 0.70f, 0.74f, GalleryUI.A(GalleryUI.Butter, 0.98f));
            card._cardCrown = crown.gameObject; crown.gameObject.SetActive(false);
            card.ApplyLayout();
            // 全息箔层（5★/6★ 才激活；覆盖卡面，只输出扫光/描边压纹，不整张盖白；材质在 Bind 里按星级创建）。
            var foil = Panel(card.frontContainer.transform, "HoloFoil", Color.white);
            foil.sprite = null; foil.type = Image.Type.Simple; foil.raycastTarget = false;
            GalleryUI.Stretch(foil.rectTransform, 2f, 2f, 2f, 2f);
            card.holoFoilOverlay = foil; foil.gameObject.SetActive(false);
            // 正面粉霜扫光：RectMask2D 裁剪到卡片矩形，Invisible 起始；翻牌落定/悬停时掠过（不接射线、不改文本）。
            var sheenClip = GalleryUI.Node(card.frontContainer.transform, "SheenClip"); GalleryUI.Stretch(sheenClip);
            sheenClip.gameObject.AddComponent<RectMask2D>();
            var sheen = GalleryUI.ArtLayer(sheenClip, "FrontSheen", GachaVisualStyle.Sheen, new Color(1f, 1f, 1f, 0f), 0.34f, 0.0f, 0.66f, 1.0f);
            sheen.rectTransform.anchorMin = sheen.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); sheen.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            sheen.rectTransform.sizeDelta = new Vector2(110f, 300f); sheen.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 16f);
            sheen.rectTransform.anchoredPosition = new Vector2(-9999f, 0f);
            // 6★ UR 专属彩虹扫光（在 SheenClip 内；平时 alpha 0，6★ 翻开后持续彩虹扫过）。
            var rainbow = GalleryUI.ArtLayer(sheenClip, "RainbowSweep", GachaVisualStyle.RainbowBand, new Color(1f, 1f, 1f, 0f), 0.30f, 0.0f, 0.70f, 1.0f);
            rainbow.rectTransform.anchorMin = rainbow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); rainbow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rainbow.rectTransform.sizeDelta = new Vector2(210f, 360f); rainbow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -16f);
            rainbow.rectTransform.anchoredPosition = new Vector2(-9999f, 0f);
            card._rainbowSweep = rainbow;
            card._sheenClip = sheenClip; card._frontSheen = sheen;
            return card;
        }
    }
}
