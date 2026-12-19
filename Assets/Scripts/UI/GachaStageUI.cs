using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Audio;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 拆封、翻牌、完整藏品展列。经济只由 ExecuteGachaPull 结算，展示回调不发钱。
    /// 卡片严格保持 ExecuteGachaPull 的开卡顺序（不按价值排序）；翻牌时长/配色/光环/特效/轻震只按星级（形态不再参与展示与表现）；
    /// 暴击的整批加价单独展示（Result.critBonus），单件只显示面价。
    /// </summary>
    /// <summary>
    /// 逐张翻牌节奏（参考 ani.linxy.dev 抽卡手感）：普通快速带过、4★ 稍停、5★ 长停+聚光、6★ 压轴最长停顿+发光爆发。
    /// Flip=翻牌动画时长（IsRevealed 在 50% 处触发），Hold=翻完后的停顿（秒）；总时长受 PresentCards 严格逐张控制。
    /// </summary>
    public static class GachaRevealPacing
    {
        public const float FlipRare3 = 0.10f, HoldRare3 = 0.015f;
        public const float FlipEpic4 = 0.30f, HoldEpic4 = 0.18f;
        public const float FlipLegend5 = 0.44f, HoldLegend5 = 0.90f;
        public const float FlipMythic6 = 0.54f, HoldMythic6 = 1.42f;
        public static float Flip(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return FlipEpic4;
                case RarityTier.Legend5: return FlipLegend5;
                case RarityTier.Mythic6: return FlipMythic6;
                default: return FlipRare3;
            }
        }
        public static float Hold(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return HoldEpic4;
                case RarityTier.Legend5: return HoldLegend5;
                case RarityTier.Mythic6: return HoldMythic6;
                default: return HoldRare3;
            }
        }
        // 百连第 13 张起：加速但仍可见的逐张翻牌（约 55–63% 时长 + 更短停顿；5/6★ 仍聚光/粒子/闪光）。
        public const float QuickFlipRare3 = 0.08f, QuickHoldRare3 = 0.010f;
        public const float QuickFlipEpic4 = 0.12f, QuickHoldEpic4 = 0.03f;
        public const float QuickFlipLegend5 = 0.24f, QuickHoldLegend5 = 0.30f;
        public const float QuickFlipMythic6 = 0.34f, QuickHoldMythic6 = 0.55f;
        public static float QuickFlip(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return QuickFlipEpic4;
                case RarityTier.Legend5: return QuickFlipLegend5;
                case RarityTier.Mythic6: return QuickFlipMythic6;
                default: return QuickFlipRare3;
            }
        }
        public static float QuickHold(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return QuickHoldEpic4;
                case RarityTier.Legend5: return QuickHoldLegend5;
                case RarityTier.Mythic6: return QuickHoldMythic6;
                default: return QuickHoldRare3;
            }
        }
    }

    public class GachaStageUI : MonoBehaviour
    {
        // 保留旧场景及外部代码使用的字段与公开API。
        public GameObject overlayRoot, burstPanel, cardsPanel;
        public RectTransform stageShakeRoot, particleLayer;
        public Image flashOverlay, burstDollImage, burstAuraImage;
        public Button burstDollButton, btnRevealAll, btnOpenAgain, btnClaimClose;
        public TMP_Text burstBadgeText, burstHintText, bannerTitleText, summaryCountsText, totalMoneyText, critBadgeText;
        public TMP_Text btnOpenAgainText, scrollProgressText;
        /// <summary>「再拆」按钮里的数量（如「10 件」）：Noto 粗体，与中文动作分节点，避免快乐体数字 0 呈斜方框。</summary>
        public TMP_Text btnOpenAgainCount;
        public ScrollRect cardsScrollRect;
        public RectTransform cardsContent;
        public GridLayoutGroup cardsGrid;
        public Slider verticalScrollSlider;
        public Button btnSkip;
        public GameObject rareFocusRoot;
        public RectTransform rareFocusCardHost;
        public TMP_Text rareFocusCaption;
        public GachaPresentationFX presentationFX;
        public bool IsOpen => overlayRoot != null && overlayRoot.activeSelf;
        public int DisplayedCardCount => _cards.Count;
        public int BatchCount => _batch.Count;
        public int RevealedCardCount { get { int count = 0; foreach (var card in _cards) if (card != null && card.IsRevealed) count++; return count; } }
        public IReadOnlyList<HoloCardItem> Cards => _cards;
        /// <summary>本批开卡顺序（与 ExecuteGachaPull 返回一致，只读）。</summary>
        public IReadOnlyList<PullResult> Batch => _batch;
        /// <summary>本批整批加价合计（Result.critBonus 之和）。</summary>
        public long CritBonusTotal => _critBonus;
        public bool CritApplied => _crit;

        private GameStore _store;
        private Shader _shader;
        private Action _onClosed;
        private Action<long, bool> _onMoneyAwarded;
        private List<PullResult> _batch = new List<PullResult>();
        private readonly List<string> _savedOrder = new List<string>();
        private readonly List<HoloCardItem> _cards = new List<HoloCardItem>();
        private long _earned, _critBonus, _moneyLive;
        private bool _crit, _opening, _presented, _notified, _syncing, _revealingAll;
        private int _mode;
        private RarityTier _max;
        private int _maxRank;
        private Coroutine _presentation, _moneyRoll, _flashRoutine;
        private bool _moneyStarted, _rareCelebrated;
        private GalleryResponsiveGrid _responsive;
        private Image _burstRing;
        private Color _burstAccent = Color.white, _burstAuraBase = Color.white;
        private float _moneyPop;
        // ===== 美术升级：舞台星芒/拆封射线/横幅光晕与彩带/金额金币 =====
        public RectTransform stageRaysRt, burstOrbitRt, bannerTitleRt;
        public Image stageRaysImage, burstRaysImage, bannerAuraImage, bannerRibbonImage, bannerStarL, bannerStarR;
        private float _bannerPop, _critPop, _celebrateGlow, _moneyCoinTimer;
        // ===== F2/F3/F6 美术升级：盲盒 CTA、5★/6★ 专属展示（RareFocus）、金币飞顶栏目标 =====
        public Button burstCta;
        public RectTransform moneyTargetRt;
        public RectTransform rareFocusCardRt;
        public Image rareFocusDim, rareFocusGlow, rareFocusRays, rareFocusFrame, rareFocusIcon, rareFocusRarityBg, rareFocusArtGlow;
        public TMP_Text rareFocusRarityText, rareFocusNameText, rareFocusPriceText;
        private bool _rareFocusActive;
        public Image rareFocusRainbowRing;
        private Coroutine _autoScroll;
        private float _rareFocusAge, _rareFocusHold = 1.05f;
        private Color _rareFocusAccent = Color.white;
        // ===== 性能：卡壳预建复用池（100 张 HoloCardItem 在 Initialize 预建，OpenBatch/TriggerDollBurst 只 bind；ClearCards 回收不销毁） =====
        private const int PrewarmCards = 100;
        private readonly List<HoloCardItem> _cardPool = new List<HoloCardItem>();
        private RectTransform _cardsPoolRoot;
        /// <summary>卡池父级（常驻激活的画布根，避免在 inactive 父级下建卡导致 TMP Awake 覆盖属性）。</summary>
        public RectTransform cardPoolParent;
        /// <summary>6★ 专属星冠角标（RareFocus 用）。</summary>
        public GameObject rareFocusCrown;
        private CardDetailOverlay _detail;
        private CardHoverTip _hoverTip;
        private HoloCardItem _hoverCard;
        private HoloCardItem _hoverPendingCard;
        private float _hoverPendingAt;
        private Vector2 _hoverPendingPos;
        private const float HoverDelay = 0.3f;
        private CanvasGroup _overlayGroup;
        private float _sealAge;
        private enum Phase { Closed, Sealed, Revealing, Results }
        private Phase _phase;

        public void Initialize(GameStore store, Action onClosed, Action<long, bool> onMoneyAwarded)
        {
            Unwire(); StopPresentation();
            _store = store; _onClosed = onClosed; _onMoneyAwarded = onMoneyAwarded;
            _shader = Shader.Find("CatchDoll/UIHoloFoil");
            if (burstDollButton != null) burstDollButton.onClick.AddListener(TriggerDollBurst);
            if (btnRevealAll != null) btnRevealAll.onClick.AddListener(RevealAllCards);
            if (btnOpenAgain != null) btnOpenAgain.onClick.AddListener(OpenAgain);
            if (btnClaimClose != null) btnClaimClose.onClick.AddListener(Close);
            if (btnSkip != null) btnSkip.onClick.AddListener(SkipPresentation);
            if (burstCta != null) burstCta.onClick.AddListener(TriggerDollBurst);
            if (verticalScrollSlider != null)
            {
                verticalScrollSlider.minValue = 0; verticalScrollSlider.maxValue = 1;
                verticalScrollSlider.direction = Slider.Direction.TopToBottom;
                verticalScrollSlider.onValueChanged.AddListener(OnSliderChanged);
            }
            if (cardsScrollRect != null) cardsScrollRect.onValueChanged.AddListener(OnScrollChanged);
            _burstRing = ChildImage(burstPanel, "PlushRing");
            if (overlayRoot != null)
            {
                _overlayGroup = overlayRoot.GetComponent<CanvasGroup>();
                if (_overlayGroup == null) _overlayGroup = overlayRoot.AddComponent<CanvasGroup>();
                _overlayGroup.alpha = 1f; _overlayGroup.interactable = true; _overlayGroup.blocksRaycasts = true;
                if (_detail == null) _detail = CardDetailOverlay.Create(overlayRoot.transform);
                _detail.transform.SetAsLastSibling();
                _detail.Hide();
                if (_hoverTip == null) _hoverTip = CardHoverTip.Create(overlayRoot.transform);
                _hoverTip.transform.SetAsLastSibling();
                _hoverTip.Hide();
                _hoverCard = null;
            }
            EnsureCardPoolRoot();
            ClearCards(); _phase = Phase.Closed;
            if (flashOverlay != null) { flashOverlay.gameObject.SetActive(false); }
            if (overlayRoot != null) overlayRoot.SetActive(false);
        }
        private static Image ChildImage(GameObject parent, string name)
        {
            if (parent == null) return null;
            var child = parent.transform.Find(name);
            return child != null ? child.GetComponent<Image>() : null;
        }
        private void Unwire()
        {
            if (burstDollButton != null) burstDollButton.onClick.RemoveListener(TriggerDollBurst);
            if (btnRevealAll != null) btnRevealAll.onClick.RemoveListener(RevealAllCards);
            if (btnOpenAgain != null) btnOpenAgain.onClick.RemoveListener(OpenAgain);
            if (btnClaimClose != null) btnClaimClose.onClick.RemoveListener(Close);
            if (btnSkip != null) btnSkip.onClick.RemoveListener(SkipPresentation);
            if (verticalScrollSlider != null) verticalScrollSlider.onValueChanged.RemoveListener(OnSliderChanged);
            if (cardsScrollRect != null) cardsScrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }
        public bool OpenBatch(int requestedCount)
        {
            if (IsOpen) return false;
            if (_opening || _store == null || requestedCount <= 0 || overlayRoot == null || _store.State.dollStash.Count == 0) return false;
            _opening = true;
            try
            {
                StopPresentation(); ClearCards();
                var receipt = _store.ExecuteGachaPull(Mathf.Min(requestedCount, _store.State.dollStash.Count));
                if (receipt.results == null || receipt.results.Count == 0) return false;
                // 保留 ExecuteGachaPull 的开卡顺序，不按价值/星级重排。
                _batch = new List<PullResult>(receipt.results);
                _savedOrder.Clear();
                foreach (var result in _batch) _savedOrder.Add(OrderKey(result));
                _mode = requestedCount; _earned = receipt.totalEarned; _crit = receipt.critApplied;
                _max = RarityTier.Rare3; _maxRank = int.MinValue;
                int bestRank = int.MinValue;
                _critBonus = 0;
                long faceSum = 0;
                foreach (var result in _batch)
                {
                    if (result.rarity > _max) _max = result.rarity;
                    int rank = RankOf(result);
                    if (rank > bestRank) bestRank = rank;
                    // 出货横幅只给可庆祝的最高档（5★/6★，只看星级）；先翻出的低档不占横幅。
                    if (IsCelebratable(result) && rank > _maxRank) _maxRank = rank;
                    if (result.critBonus > 0) _critBonus += result.critBonus;
                    faceSum += result.finalPrice;
                }
                // 兼容回执口径：totalEarned = Σ面价 + 整批加价。
                if (_critBonus <= 0 && _crit && _earned > faceSum) _critBonus = _earned - faceSum;
                _presented = _notified = _moneyStarted = _rareCelebrated = false;
                _phase = Phase.Sealed;
                overlayRoot.SetActive(true);
                // 开盒过渡：面板收起 → 舞台 0.16s 淡入 + 拆封页入场（礼盒弹入/星芒展开/CTA 回弹）；只做视觉层，按钮保持即时可点。
                _sealAge = 0f;
                if (_overlayGroup != null) _overlayGroup.alpha = 0f;
                if (burstCta != null) burstCta.transform.localScale = Vector3.one * 0.82f;
                if (burstRaysImage != null) burstRaysImage.rectTransform.localScale = Vector3.one * 0.62f;
                if (_burstRing != null) _burstRing.rectTransform.localScale = Vector3.one * 0.62f;
                _detail?.Hide();
                if (burstPanel != null) burstPanel.SetActive(true);
                if (cardsPanel != null) cardsPanel.SetActive(false);
                if (btnSkip != null) { btnSkip.gameObject.SetActive(true); btnSkip.interactable = true; }
                Color accent = GachaVisualStyle.Accent(_max);
                _burstAccent = accent;
                _burstAuraBase = new Color(accent.r, accent.g, accent.b, 0.52f);
                _bannerPop = 0f; _critPop = 0f; _celebrateGlow = 0f; _moneyCoinTimer = 0f;
                ResetBannerArt();
                if (burstRaysImage != null) { burstRaysImage.color = GachaVisualStyle.A(accent, 0.42f); burstRaysImage.rectTransform.localRotation = Quaternion.identity; }
                if (stageRaysImage != null) stageRaysImage.color = GachaVisualStyle.A(Color.Lerp(accent, GachaVisualStyle.CreamWhite, 0.45f), 0.20f);
                // F2 盲盒化：按本批最高星级换四档奶油草莓礼盒（3★ 薄荷 / 4★ 葡萄紫 / 5★ 奶黄金 / 6★ 草莓红），并显示「点击拆开」主 CTA。
                if (burstDollImage != null) { burstDollImage.sprite = GachaVisualStyle.GiftBox(_max); burstDollImage.color = Color.white; burstDollImage.rectTransform.localRotation = Quaternion.identity; burstDollImage.rectTransform.localScale = Vector3.one; }
                if (burstCta != null) burstCta.gameObject.SetActive(true);
                HideRareFocus();
                if (burstAuraImage != null) burstAuraImage.color = _burstAuraBase;
                if (_burstRing != null) { _burstRing.rectTransform.localScale = Vector3.one; _burstRing.color = new Color(accent.r, accent.g, accent.b, 0.5f); }
                if (burstBadgeText != null)
                {
                    burstBadgeText.text = _batch.Count == 1 ? "单抽拆封" : $"整批拆封 ×{_batch.Count}";
                    burstBadgeText.color = GachaVisualStyle.AccentText(_max);
                }
                if (burstHintText != null)
                {
                    // 爪机提示只按最高星级给一句气氛文案；不再出现「普通/优质/稀有形态」。
                    string mood = _max == RarityTier.Mythic6 ? "<color=#A3203A>草莓奶油下，藏着一件了不得的宝贝！</color>"
                        : _max == RarityTier.Legend5 ? "<color=#8A5C08>咦，有件藏品在闪闪发光～</color>"
                        : _max == RarityTier.Epic4 ? "<color=#523CA8>软乎乎的，好像藏着惊喜。</color>"
                        : "<color=#0E6F60>拆开看看，里面藏着什么？</color>";
                    burstHintText.text = mood + "\n<color=#4B3630>点击礼盒或下方按钮，拆开这一批</color>";
                    burstHintText.color = Color.white;
                }
                if (flashOverlay != null) { flashOverlay.color = new Color(0, 0, 0, 0); flashOverlay.gameObject.SetActive(false); }
                ProceduralAudioEngine.Instance?.PlayCharge(0.28f);
                UISound.StageRise(); UISound.Bgm(4);
                return true;
            }
            finally { _opening = false; }
        }
        /// <summary>旧接口保留：按价值比较。展示与诊断已不再用它排序。</summary>
        public static int CompareResults(PullResult a, PullResult b)
        {
            int value = b.finalPrice.CompareTo(a.finalPrice);
            if (value != 0) return value;
            int rarity = b.rarity.CompareTo(a.rarity);
            return rarity != 0 ? rarity : string.CompareOrdinal(a.item.id, b.item.id);
        }
        /// <summary>同批最高档只看星级（形态不再参与排序/庆祝）。</summary>
        private static int RankOf(PullResult result)
        {
            return (int)result.rarity;
        }
        private static string OrderKey(PullResult result)
        {
            string id = result.item != null ? result.item.id : "?";
            return id + ":" + (int)result.rarity + ":" + result.finalPrice;
        }
        /// <summary>可庆祝/出货横幅：只看星级（5★/6★）；形态不再触发。</summary>
        private static bool IsCelebratable(PullResult result)
        {
            return result != null && result.rarity >= RarityTier.Legend5;
        }
        public void TriggerDollBurst()
        {
            if (_phase != Phase.Sealed || !IsOpen) return;
            _phase = Phase.Revealing; _presented = true;
            HideCardHoverTip();
            if (burstPanel != null) burstPanel.SetActive(false);
            if (burstCta != null) { burstCta.transform.localScale = Vector3.one; burstCta.gameObject.SetActive(false); }
            if (burstRaysImage != null) burstRaysImage.rectTransform.localScale = Vector3.one;
            if (_burstRing != null) _burstRing.rectTransform.localScale = Vector3.one;
            if (_overlayGroup != null) _overlayGroup.alpha = 1f;
            if (burstDollImage != null) { burstDollImage.rectTransform.localScale = Vector3.one; burstDollImage.rectTransform.localRotation = Quaternion.identity; }
            HideRareFocus();
            if (cardsPanel != null) cardsPanel.SetActive(true);
            Populate(); NotifyReceiptOnce();
            ProceduralAudioEngine.Instance?.PlayBurst((int)_max);
            presentationFX?.Burst(_max, 0); // 拆封爆开按最高品质分档（N 轻闪/R 轻紫/SSR 金+金雨/UR 彩虹+金+金雨）
            // 拆封瞬间的短闪也按最高品质：仅 5★/6★ 闪屏（6★ 更强）；3★/4★ 只靠光束/粒子区分，不闪屏。
            if (_max >= RarityTier.Legend5) PlayRareFlash(_max);
            if (stageRaysImage != null) stageRaysImage.color = GachaVisualStyle.A(Color.Lerp(_burstAccent, GachaVisualStyle.CreamWhite, 0.35f), 0.28f);
            // F1 四拍统一：单抽也先蓄力亮起中心光柱（时长按最高品质：3★ .22s（单抽）/.36s（多抽）→ 6★ .56s/.90s），随后翻牌/飞入；十连/百连同光柱后飞入归位逐张翻开。
            if (presentationFX != null) presentationFX.ShortBeam = _batch.Count == 1;
            presentationFX?.PlayBeam(_max, 0);
            _presentation = StartCoroutine(PresentCards());
        }
        private void Populate()
        {
            ClearCards();
            _bannerPop = 0f; _critPop = 0f; _celebrateGlow = 0f;
            ResetBannerArt();
            HideRareFocus();
            if (burstDollImage != null) { burstDollImage.sprite = GachaVisualStyle.GiftBox(_max); burstDollImage.color = Color.white; burstDollImage.rectTransform.localScale = Vector3.one; burstDollImage.rectTransform.localRotation = Quaternion.identity; }
            if (burstCta != null) burstCta.gameObject.SetActive(true);
            if (burstHintText != null) burstHintText.text = "<color=#4B3630>点击礼盒或下方按钮，拆开这一批</color>";
            if (bannerTitleText != null)
            {
                bannerTitleText.text = $"<color=#{Hex(GachaVisualStyle.Cocoa)}>本批藏品</color> <color=#{Hex(GachaVisualStyle.StrawberryDeep)}>×{_batch.Count}</color>";
                bannerTitleText.color = Color.white;
            }
            // 抽卡顶部稀有度统计条已按用户要求删除（summaryCountsText 字段保留为 null，不创建节点）。
            // 金额逐张累加：每翻出一张由 OnRevealed/AddRevealedMoney 加上该卡面价；全部揭晓后 RollMoney 只补整批加价并做收尾金币雨。
            _moneyLive = 0;
            if (totalMoneyText != null) { totalMoneyText.text = string.Empty; totalMoneyText.rectTransform.localScale = Vector3.one; }
            _moneyPop = 0f;
            if (critBadgeText != null) { critBadgeText.gameObject.SetActive(false); critBadgeText.text = _critBonus > 0 ? $"整批加价 +{CollectibleDatabase.FormatMoney(_critBonus)}" : string.Empty; }
            if (cardsContent == null) return;
            _responsive = cardsContent.GetComponent<GalleryResponsiveGrid>();
            if (_responsive != null)
            {
                // 单开大卡约 400 宽；十连 5 列 2 行且两行必须同时可见（卡宽上限 246、居中，允许两侧留白）；
                // 百连 6 列铺满视口宽度、可滚动看全量 100 张。
                _responsive.preferredWidth = 228f;
                _responsive.maxColumns = 5;
                _responsive.aspect = 0.72f;
                _responsive.singleFeature = true;
                if (_batch.Count == 1) { _responsive.maxCellWidth = 400f; _responsive.fitTwoRows = false; }
                else if (_batch.Count <= 4) { _responsive.maxCellWidth = 320f; _responsive.fitTwoRows = false; }
                else if (_batch.Count <= 10) { _responsive.maxCellWidth = 246f; _responsive.fitTwoRows = true; }
                else { _responsive.maxColumns = 6; _responsive.maxCellWidth = 0f; _responsive.fitTwoRows = false; }
            }
            for (int i = 0; i < _batch.Count; i++)
            {
                var card = TakeCard();
                // 全量显示完整卡面（卡壳来自预热池，只做 Bind；池不足时才新建）；全部卡片逐张翻开（第 13 张起用加速节奏）。
                card.featureCard = _batch.Count == 1;
                card.onDetailsRequested = ShowCardDetail;
                card.onHoverMove = HandleCardHover;
                card.onHoverExit = HandleCardHoverExit;
                // 所有卡片初始均未翻开（不再预展示第 13 张起；逐张翻完才 IsRevealed=true）。
                card.Bind(_batch[i], _shader, false, OnRevealed);
                // 十连/百连：先隐藏（缩放 0.3、透明），等光柱结束后再统一从中心飞入。
                if (_batch.Count > 1) card.PrepareEnter(i);
                _cards.Add(card);
            }
            Canvas.ForceUpdateCanvases();
            if (_responsive != null) _responsive.Reflow();
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardsContent);
            if (cardsScrollRect != null) { cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 1; }
            if (verticalScrollSlider != null) verticalScrollSlider.SetValueWithoutNotify(0);
            UpdateScrollLabel(); UpdateScrollChrome(); RefreshFooter();
        }
        private static string Hex(Color color) { return ColorUtility.ToHtmlStringRGB(color); }
        /// <summary>翻牌自动滚动：逐张翻牌时把当前卡所在行滚入视口（行底对齐视口底 + 6px 余量，约 0.26s ease；已在视口内不滚）。</summary>
        private void ScrollToCard(HoloCardItem card)
        {
            if (cardsScrollRect == null || cardsScrollRect.viewport == null || card == null) return;
            if (_autoScroll != null) { StopCoroutine(_autoScroll); _autoScroll = null; }
            _autoScroll = StartCoroutine(AutoScrollToCard(card));
        }
        private IEnumerator AutoScrollToCard(HoloCardItem card)
        {
            if (card == null || cardsScrollRect == null || cardsScrollRect.viewport == null || cardsContent == null) { _autoScroll = null; yield break; }
            Canvas.ForceUpdateCanvases();
            var vp = cardsScrollRect.viewport; var vpRect = vp.rect;
            Bounds cb = RectTransformUtility.CalculateRelativeRectTransformBounds(vp, card.transform);
            const float margin = 6f;
            float delta = 0f;
            if (cb.min.y < vpRect.yMin + margin) delta = cb.min.y - (vpRect.yMin + margin);
            else if (cb.max.y > vpRect.yMax - margin) delta = cb.max.y - (vpRect.yMax - margin);
            float viewH = vpRect.height; float contentH = cardsContent.rect.height; float scrollable = contentH - viewH;
            if (Mathf.Abs(delta) < 0.5f || scrollable <= 1f) { _autoScroll = null; yield break; }
            float from = cardsScrollRect.verticalNormalizedPosition;
            float to = Mathf.Clamp01(from + delta / scrollable);
            const float dur = 0.26f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / dur); float e = u * u * (3f - 2f * u);
                cardsScrollRect.verticalNormalizedPosition = Mathf.Lerp(from, to, e);
                yield return null;
            }
            cardsScrollRect.verticalNormalizedPosition = to;
            _autoScroll = null;
        }
        private IEnumerator PresentCards()
        {
            // 单开/多开：拆封光柱时长按本批最高品质分档（3★ .36s / 4★ .54s / 5★ .72s / 6★ .90s；单抽 ×0.62），光柱后单抽直接翻、多抽卡片从中心飞入并逐张翻开。
            yield return new WaitForSecondsRealtime(GachaPresentationFX.OpenDuration(_max, _cards.Count == 1));
            if (_cards.Count == 1)
            {
                _cards[0].TriggerFlip();
            }
            else
            {
                // 卡片从屏幕中心飞入归位：fly≈0.52s、stagger 62ms（按 10 张等比缩放，百连因此更快收束）。
                float stagger = 0.062f * Mathf.Min(1f, 10f / _cards.Count);
                float fly = 0.52f;
                float lastStart = 0f;
                for (int i = 0; i < _cards.Count; i++)
                {
                    var card = _cards[i];
                    if (card == null) continue;
                    Vector2 target = stageShakeRoot != null
                        ? (Vector2)stageShakeRoot.InverseTransformPoint(card.transform.TransformPoint(((RectTransform)card.transform).rect.center))
                        : Vector2.zero;
                    float delay = i * stagger;
                    card.PlayEnter(-target, delay, fly);
                    lastStart = delay;
                }
                yield return new WaitForSecondsRealtime(lastStart + fly + 0.06f);

                // 严格逐张翻牌（用户反馈：按卡片原始顺序拆，不按星级重排；3★ 快带过、4★ 稍停、5★ 长停+聚光、6★ 停最久+发光爆发——
                // 遇到哪张就按哪张的星级节奏停顿/出特效，6★ 不强制压轴；Skip/RevealAll 仍立即取消（StopPresentation + RevealImmediate）。
                // 全部卡片逐张翻开（原始顺序；不再预展示第 13 张起）：前 12 张用完整星级节奏，第 13 张起用加速节奏（3★.10/4★.15/5★.24/6★.34 + 停 .015/.04/.30/.55），仍逐张可见。
                for (int ci = 0; ci < _cards.Count; ci++)
                {
                    var card = _cards[ci];
                    if (card == null || card.IsRevealed) continue;
                    if (_cards.Count > 1) ScrollToCard(card);
                    var rr = card.Result != null ? card.Result.rarity : RarityTier.Rare3;
                    bool tailCard = ci >= 12;
                    float flipDur = tailCard ? GachaRevealPacing.QuickFlip(rr) : 0f;
                    // 每张翻牌都有声：3★/4★ 轻量 PlayFlipSoft（新引擎未落地时回退完整 PlayFlip）；5★/6★ 完整 PlayFlip。
                    bool fullFlip = rr >= RarityTier.Legend5;
                    bool softFlip = !fullFlip && UISound.FlipSoft((int)rr);
                    card.TriggerFlip(fullFlip || !softFlip, flipDur);
                    // 等本张翻完（50% 处 OnRevealed 触发：4★ 柔光/小星屑/轻提示音、5★/6★ 聚光/粒子/闪光/音效），再按星级停留。
                    float waitedFlip = 0f;
                    while (card != null && card.IsFlipping && waitedFlip < 1.2f) { waitedFlip += Mathf.Min(Time.unscaledDeltaTime, 0.05f); yield return null; }
                    float hold = tailCard ? GachaRevealPacing.QuickHold(rr) : GachaRevealPacing.Hold(rr);
                    if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
                }
                // 等所有翻牌落定（理论已全部翻完，兜底）；若仍有未庆祝的 5★/6★（异常路径），补一次出货聚光/横幅。
                float waited = 0f;
                while (waited < 1.8f)
                {
                    bool anyFlipping = false;
                    for (int i = 0; i < _cards.Count; i++)
                        if (_cards[i] != null && (_cards[i].IsFlipping || _cards[i].IsEntering)) { anyFlipping = true; break; }
                    if (!anyFlipping) break;
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (_cards.Count > 10)
                {
                    yield return new WaitForSecondsRealtime(.22f);
                    if (!_rareCelebrated && _phase != Phase.Sealed) CelebrateRare(BestRareCard());
                }
            }
            _presentation = null; RefreshFooter();
        }
        private HoloCardItem BestRareCard()
        {
            HoloCardItem best = null;
            foreach (var card in _cards)
            {
                if (card == null || card.Result == null || !IsCelebratable(card.Result)) continue;
                if (best == null || RankOf(card.Result) > RankOf(best.Result)) best = card;
            }
            return best;
        }
        /// <summary>5★/6★ 出货：横幅只按星级写"品质 + 出货！ + 物品名"（如「6★ 神话出货！」），配短促柔光与轻震；每批只庆祝一次。</summary>
        private void CelebrateRare(HoloCardItem card, bool tail = false)
        {
            if (_rareCelebrated || card == null || card.Result == null || !IsCelebratable(card.Result)) return;
            _rareCelebrated = true;
            var result = card.Result;
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            bool sixB = result.rarity == RarityTier.Mythic6;
            bool fiveB = result.rarity == RarityTier.Legend5;
            // 5★ 金系 / 6★ 粉紫金彩虹 / 4★ 淡紫：按稀有度换横幅色。
            Color headColor = sixB ? Color.Lerp(GalleryUI.StrawberryDeep, new Color(0.58f, 0.24f, 0.62f), 0.45f) : (fiveB ? GachaVisualStyle.AccentText(RarityTier.Legend5) : GachaVisualStyle.AccentText(result.rarity));
            Vector2 origin = presentationFX != null ? presentationFX.LocalPoint(card.transform) : new Vector2(0f, 20f);
            presentationFX?.Celebrate(result.rarity, 0, origin);
            UISound.RareStinger((int)result.rarity);
            _bannerPop = 1f; _celebrateGlow = 1f;
            if (bannerTitleRt != null) bannerTitleRt.localScale = Vector3.one;
            if (bannerAuraImage != null) bannerAuraImage.color = GachaVisualStyle.A(Color.Lerp(GachaVisualStyle.Accent(result.rarity), GachaVisualStyle.Butter, 0.35f), 0f);
            Color ribbonCol = sixB ? Color.Lerp(GalleryUI.CreamWhite, new Color(1f, 0.86f, 0.94f), 0.92f) : (fiveB ? Color.Lerp(GalleryUI.CreamWhite, GalleryUI.Butter, 0.85f) : Color.Lerp(GalleryUI.CreamWhite, GachaVisualStyle.AccentSoft(result.rarity), 0.88f));
if (bannerRibbonImage != null) bannerRibbonImage.color = ribbonCol;
            if (bannerStarL != null) bannerStarL.color = GachaVisualStyle.A(GachaVisualStyle.Accent(result.rarity), 0.95f);
            if (bannerStarR != null) bannerStarR.color = GachaVisualStyle.A(GachaVisualStyle.Accent(result.rarity), 0.95f);
            if (bannerTitleText != null)
            {
                // 只按星级：不再拼形态名（普通/优质/稀有）。
                string head = $"{cfg.displayName}出货！";
                bannerTitleText.text = $"<color=#{Hex(headColor)}>{head}</color>\n<size=68%><color=#{Hex(GachaVisualStyle.Cocoa)}>{result.item.name}</color></size>";
                bannerTitleText.color = Color.white;
            }
            PlayRareFlash(result.rarity);
            // F3 5★/6★ 专属出货：压暗舞台 + 该卡放大居中（专属框/放射光/星环/标题弹入）；6★ 略长停留 + 更亮金粉（FX 层已发）。
            if (result.rarity >= RarityTier.Legend5) ShowRareFocus(card, result, tail);
        }
        private void PlayRareFlash(RarityTier rarity)
        {
            if (CandyMotion.Reduced) return; // 动效减弱：不闪屏（保留 RareFocus/粒子缩减）
            if (flashOverlay == null || !isActiveAndEnabled) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(RareFlash(rarity));
        }
        private IEnumerator RareFlash(RarityTier rarity)
        {
            // 只做暖光/星色短闪，不做全屏白闪；强度/时长只按星级（6★ 略强；无形态加成）。
            Color accent = GachaVisualStyle.Accent(rarity);
            float peak = 0.15f + (rarity == RarityTier.Mythic6 ? 0.07f : 0f); // 6★ 峰值 0.22 ≤ 闪屏上限（每批 1 次）
            float duration = rarity == RarityTier.Mythic6 ? 0.32f : 0.26f;
            flashOverlay.gameObject.SetActive(true);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Clamp01(t / duration);
                flashOverlay.color = new Color(accent.r, accent.g, accent.b, peak * k * k);
                yield return null;
            }
            flashOverlay.color = new Color(accent.r, accent.g, accent.b, 0f);
            flashOverlay.gameObject.SetActive(false);
            _flashRoutine = null;
        }
        /// <summary>翻出一张卡：左下角金额立即累加该卡面价 + 弹跳 + 一小簇金币（整批加价留到全部揭晓后的 RollMoney 收尾）。</summary>
        private void AddRevealedMoney(PullResult result)
        {
            if (result == null) return;
            _moneyLive += result.finalPrice;
            if (_moneyLive > _earned) _moneyLive = _earned;
            if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(_moneyLive);
            _moneyPop = 1f;
            Vector2 origin = presentationFX != null && totalMoneyText != null ? presentationFX.LocalPoint(totalMoneyText.transform) : new Vector2(-700f, -460f);
            bool high = result.rarity >= RarityTier.Legend5;
            presentationFX?.MoneyBurst(origin, high ? 6 : (result.rarity == RarityTier.Epic4 ? 3 : 2), high);
        }
        private void OnRevealed(HoloCardItem card)
        {
            if (_revealingAll) return;
            if (card == null || card.Result == null) return;
            var result = card.Result;
            // 翻出一张就把这张的面价累加到左下角金额（不等到最后统一滚动）。
            AddRevealedMoney(result);
            Vector2 origin = presentationFX != null ? presentationFX.LocalPoint(card.transform) : Vector2.zero;
            bool high = result.rarity >= RarityTier.Legend5;
            bool tailCard = _cards.IndexOf(card) >= 12;
            // 单开/十连逐张给翻牌反馈；百连只在翻出的牌是 5★/6★ 时给，避免 12 连爆（只按星级，无形态加成）。
            if (_batch.Count <= 10 || high)
                presentationFX?.Reveal(result.rarity, 0, origin);
            // 4★：柔光/小星屑（Reveal 已发）+ 轻提示音，不闪屏。
            if (result.rarity == RarityTier.Epic4) UISound.CoinTick();
            if (high)
            {
                // 每张 5★/6★ 都有自己的停顿/聚光/粒子/音效/闪光（不吞第二张 5★）；出货横幅仍每批只一次：
                // 6★ 压轴优先占横幅；同批多张 5★ 时先翻出的占横幅，其余走“不占横幅但有聚光/粒子/音效”分支。
                if (!_rareCelebrated && IsCelebratable(result) && RankOf(result) >= _maxRank)
                {
                    CelebrateRare(card, tailCard);
                }
                else
                {
                    presentationFX?.Celebrate(result.rarity, 0, origin);
                    UISound.RareStinger((int)result.rarity);
                    _celebrateGlow = 1f;
                    PlayRareFlash(result.rarity);
                    ShowRareFocus(card, result, tailCard);
                }
            }
            RefreshFooter();
        }
        public void RevealAllCards()
        {
            if (!IsOpen) return;
            if (_phase == Phase.Sealed) { SkipPresentation(); return; }
            StopPresentation(); _revealingAll = true;
            foreach (var card in _cards) if (card != null) card.RevealImmediate();
            _revealingAll = false;
            if (_presented && _phase != Phase.Sealed) CelebrateRare(BestRareCard());
            if (cardsScrollRect != null && _cards.Count > 10)
            {
                // Skip/RevealAll：停止自动滚动并回到顶部，全量卡片可从头查看。
                cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 1f;
                if (verticalScrollSlider != null) verticalScrollSlider.SetValueWithoutNotify(0);
                UpdateScrollLabel(); UpdateScrollChrome();
            }
            _phase = Phase.Results; RefreshFooter();
        }
        public void SkipPresentation()
        {
            if (!IsOpen) return;
            if (_phase == Phase.Sealed) TriggerDollBurst();
            RevealAllCards();
        }
        private void NotifyReceiptOnce()
        {
            if (_notified) return;
            _notified = true;
            _onMoneyAwarded?.Invoke(_earned, _crit);
        }
        private void RefreshFooter()
        {
            bool hidden = RevealedCardCount < _cards.Count;
            if (!hidden && _presented)
            {
                _phase = Phase.Results;
                if (!_moneyStarted) { _moneyStarted = true; _moneyRoll = StartCoroutine(RollMoney()); }
            }
            if (btnClaimClose != null) btnClaimClose.interactable = !hidden;
            if (btnRevealAll != null)
            {
                btnRevealAll.interactable = hidden;
                // 全部揭晓后“一键全翻”没有意义，直接收起，底栏只留收款/再拆。
                if (btnRevealAll.gameObject.activeSelf != hidden) btnRevealAll.gameObject.SetActive(hidden);
            }
            if (btnSkip != null) btnSkip.gameObject.SetActive(hidden || _phase == Phase.Sealed);
            int remain = _store != null ? _store.State.dollStash.Count : 0;
            bool canOpenAgain = remain > 0;
            // 仓库空了：不再显示「再拆」或「仓库空了」文案，直接隐藏按钮；收钱离场加宽补位（见下）。
            if (btnOpenAgain != null)
            {
                btnOpenAgain.interactable = _presented && _phase == Phase.Results && canOpenAgain;
                if (btnOpenAgain.gameObject.activeSelf != canOpenAgain) btnOpenAgain.gameObject.SetActive(canOpenAgain);
            }
            if (btnOpenAgainCount != null)
            {
                if (btnOpenAgainCount.gameObject.activeSelf != canOpenAgain) btnOpenAgainCount.gameObject.SetActive(canOpenAgain);
                if (canOpenAgain) btnOpenAgainCount.text = Mathf.Min(_mode, remain) + " 件";
                else btnOpenAgainCount.text = string.Empty;
            }
            if (btnOpenAgainText != null)
            {
                if (canOpenAgain)
                {
                    // 中文动作「再拆」快乐体 + 数量「N 件」Noto 粗体，并排居中。
                    btnOpenAgainText.text = "再拆";
                    btnOpenAgainText.alignment = TextAlignmentOptions.MidlineRight;
                    GalleryUI.Place(btnOpenAgainText.rectTransform, 0.06f, 0.12f, 0.46f, 0.88f);
                }
                else
                {
                    // 按钮整体隐藏；复位布局，避免下次有娃娃时残留旧的对齐。
                    btnOpenAgainText.text = "再拆";
                    btnOpenAgainText.alignment = TextAlignmentOptions.MidlineRight;
                    GalleryUI.Place(btnOpenAgainText.rectTransform, 0.06f, 0.12f, 0.46f, 0.88f);
                }
            }
            // 底栏布局：仓库还有娃娃 → [再拆][收钱离场]（.57–.76 / .78–.975）；
            // 仓库空了 → 隐藏「再拆」，「收钱离场」从原再拆位置起加宽（.57–.975）补位，不留空/不错位。
            if (btnClaimClose != null)
                GalleryUI.Place((RectTransform)btnClaimClose.transform, canOpenAgain ? 0.78f : 0.57f, 0.14f, 0.975f, 0.75f);
        }
        /// <summary>把横幅光晕/彩带/星饰恢复为常驻态（未出货：奶油彩带 + 奶黄星饰 + 光晕隐藏）。</summary>
        private void ResetBannerArt()
        {
            if (bannerTitleRt != null) bannerTitleRt.localScale = Vector3.one;
            if (bannerAuraImage != null) { var c = bannerAuraImage.color; c.a = 0f; bannerAuraImage.color = c; }
            if (bannerRibbonImage != null) bannerRibbonImage.color = GachaVisualStyle.A(GachaVisualStyle.CreamWhite, 0.86f);
            if (bannerStarL != null) bannerStarL.color = GachaVisualStyle.A(GachaVisualStyle.Butter, 0.95f);
            if (bannerStarR != null) bannerStarR.color = GachaVisualStyle.A(GachaVisualStyle.Butter, 0.95f);
            if (critBadgeText != null) critBadgeText.rectTransform.localScale = Vector3.one;
        }
        private IEnumerator RollMoney()
        {
            bool hasCritBonus = _critBonus > 0;
            if (critBadgeText != null)
            {
                critBadgeText.gameObject.SetActive(hasCritBonus);
                if (hasCritBonus) critBadgeText.text = $"整批加价 +{CollectibleDatabase.FormatMoney(_critBonus)}";
            }
            if (hasCritBonus || _crit) ProceduralAudioEngine.Instance?.PlayCrit();
            else ProceduralAudioEngine.Instance?.PlayUpgrade();
            Vector2 payoutOrigin = presentationFX != null && totalMoneyText != null ? presentationFX.LocalPoint(totalMoneyText.transform) : new Vector2(-700f, -460f);
            Vector2 moneyTarget = presentationFX != null && moneyTargetRt != null ? presentationFX.LocalPoint(moneyTargetRt) : new Vector2(-830f, 430f);
            bool rich = hasCritBonus || _crit;
            _moneyCoinTimer = 0f;
            _moneyPop = 1f;
            _critPop = hasCritBonus ? 1f : 0f;
            presentationFX?.MoneyBurst(payoutOrigin, rich ? 8 : 5, rich);
            // F6：金币沿弧线飞向顶栏资金（每 3 枚一发），到账瞬间顶部金额弹跳（OnReceipt 触发 _hudMoneyPop）。
            presentationFX?.MoneyFly(payoutOrigin, moneyTarget, rich ? 6 : 4, rich);
            // 逐张累加后：起点是已显示的金额（= 已翻出面价之和），这里只把整批加价（若有）滚出来；没有加价时保持总额只做收尾金币雨。
            long start = _moneyLive < 0 ? 0 : (_moneyLive > _earned ? _earned : _moneyLive);
            UISound.Coin();
            float elapsed = 0;
            while (elapsed < .58f)
            {
                elapsed += Time.unscaledDeltaTime;
                UISound.CountTick();
                _moneyCoinTimer -= Time.unscaledDeltaTime;
                if (_moneyCoinTimer <= 0f)
                {
                    _moneyCoinTimer = 0.075f;
                    presentationFX?.MoneyBurst(payoutOrigin, rich ? 3 : 2, rich);
                    presentationFX?.MoneyFly(payoutOrigin, moneyTarget, rich ? 3 : 2, rich);
                    UISound.CoinTick();
                }
                double ease = 1 - Mathf.Pow(1 - Mathf.Clamp01(elapsed / .58f), 3);
                long shown = start + (long)((_earned - start) * ease);
                _moneyLive = shown;
                if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(shown);
                yield return null;
            }
            _moneyLive = _earned;
            if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(_earned);
            _moneyPop = 1f;
            presentationFX?.MoneyBurst(payoutOrigin, rich ? 8 : 5, rich);
            presentationFX?.MoneyFly(payoutOrigin, moneyTarget, rich ? 8 : 5, rich);
            UISound.Coin();
            _moneyRoll = null;
        }
        private void ShowCardDetail(HoloCardItem card)
        {
            if (card == null || card.Result == null || _detail == null) return;
            HideCardHoverTip();
            _detail.ShowPull(card.Result);
        }
        /// <summary>已翻开卡片 hover：停留 0.3s 后靠近鼠标显示紧凑介绍（随鼠标移动）；未翻开/翻牌中/聚光/未开始不显示。</summary>
        private void HandleCardHover(HoloCardItem card, Vector2 screenPos)
        {
            if (_hoverTip == null || card == null || card.Result == null) return;
            if (_phase == Phase.Sealed || _phase == Phase.Closed) return;
            if (_rareFocusActive || !card.IsRevealed || card.IsFlipping || card.IsEntering)
            {
                if (_hoverPendingCard == card) _hoverPendingCard = null;
                return;
            }
            if (_hoverCard == card)
            {
                _hoverPendingCard = null;
                _hoverTip.MoveTo(screenPos);
                return;
            }
            if (_hoverPendingCard == card) { _hoverPendingPos = screenPos; return; }
            // 换卡：正在显示旧卡的提示先收起；新卡进入 0.3s 等待，期间鼠标移动只更新位置。
            if (_hoverTip.IsShown) _hoverTip.Hide();
            _hoverCard = null;
            _hoverPendingCard = card;
            _hoverPendingPos = screenPos;
            _hoverPendingAt = Time.unscaledTime;
        }
        private void HandleCardHoverExit(HoloCardItem card)
        {
            if (card != null && _hoverCard != card && _hoverPendingCard != card) return;
            _hoverCard = null;
            _hoverPendingCard = null;
            if (_hoverTip != null) _hoverTip.Hide();
        }
        private void HideCardHoverTip()
        {
            _hoverCard = null;
            _hoverPendingCard = null;
            if (_hoverTip != null) _hoverTip.Hide();
        }
        private void OpenAgain()
        {
            if (_phase != Phase.Results || _opening) return;
            int mode = _mode;
            CloseInternal(false);
            if (!OpenBatch(mode)) _onClosed?.Invoke();
        }
        public void Close() { CloseInternal(true); }
        private void CloseInternal(bool notifyClosed)
        {
            if (_phase == Phase.Closed) return;
            _phase = Phase.Closed;
            _sealAge = 0f;
            if (_overlayGroup != null) _overlayGroup.alpha = 1f;
            if (burstCta != null) burstCta.transform.localScale = Vector3.one;
            if (burstRaysImage != null) burstRaysImage.rectTransform.localScale = Vector3.one;
            if (_burstRing != null) _burstRing.rectTransform.localScale = Vector3.one;
            StopPresentation(); NotifyReceiptOnce(); ClearCards();
            if (overlayRoot != null) overlayRoot.SetActive(false);
            if (notifyClosed) _onClosed?.Invoke();
        }
        private void StopPresentation()
        {
            if (_presentation != null) StopCoroutine(_presentation);
            _presentation = null;
            if (_autoScroll != null) { StopCoroutine(_autoScroll); _autoScroll = null; }
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = null;
            if (_moneyRoll != null) { StopCoroutine(_moneyRoll); _moneyRoll = null; }
            // 跳过/全翻/关闭：金额直接补到最终总额（整批加价也一并显示）。
            _moneyLive = _earned;
            if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(_earned);
            _moneyPop = 0f; _critPop = 0f; _bannerPop = 0f; _celebrateGlow = 0f;
            if (totalMoneyText != null) totalMoneyText.rectTransform.localScale = Vector3.one;
            if (critBadgeText != null) critBadgeText.rectTransform.localScale = Vector3.one;
            ResetBannerArt();
            if (stageRaysImage != null) stageRaysImage.color = GachaVisualStyle.A(GalleryUI.CreamWhite, 0.20f);
            presentationFX?.Clear();
            HideRareFocus();
            if (burstCta != null) burstCta.gameObject.SetActive(false);
            if (_detail != null) _detail.Hide();
            HideCardHoverTip();
            if (rareFocusRoot != null) rareFocusRoot.SetActive(false);
            if (rareFocusCardHost != null) GalleryUI.Clear(rareFocusCardHost);
            if (flashOverlay != null) flashOverlay.gameObject.SetActive(false);
            if (stageShakeRoot != null) stageShakeRoot.anchoredPosition = Vector2.zero;
            if (burstDollImage != null) { burstDollImage.rectTransform.localRotation = Quaternion.identity; burstDollImage.rectTransform.localScale = Vector3.one; }
            if (_burstRing != null) _burstRing.rectTransform.localScale = Vector3.one;
        }
        /// <summary>F3 5★/6★ 专属出货展示：把该卡内容放大居中到 RareFocus（压暗其余/放射光/专属框），停留 1.0–1.4s 后自动收起。</summary>
        private void ShowRareFocus(HoloCardItem card, PullResult result, bool tail = false)
        {
            if (rareFocusRoot == null || result == null) return;
            HideCardHoverTip();
            Color accent = GachaVisualStyle.Accent(result.rarity);
            _rareFocusAccent = accent;
            _rareFocusActive = true; _rareFocusAge = 0f;
            // 尾部（百连第 13 张起）聚光用较短停留（5★ .55s / 6★ .75s），避免遮住后续逐张翻牌；常规/跳过仍 1.06/1.36。
            _rareFocusHold = result.rarity == RarityTier.Mythic6 ? (tail ? 0.75f : 1.36f) : (tail ? 0.55f : 1.06f);
            rareFocusRoot.SetActive(true);
            // 6★ UR：静态多色彩虹环（粉/金/薄荷/蓝/紫同时可见，缓慢旋转+呼吸）；5★ 隐藏保持金。
            if (rareFocusRainbowRing != null)
            {
                bool sixRing = result.rarity == RarityTier.Mythic6;
                if (rareFocusRainbowRing.gameObject.activeSelf != sixRing) rareFocusRainbowRing.gameObject.SetActive(sixRing);
                rareFocusRainbowRing.rectTransform.localRotation = Quaternion.identity;
                rareFocusRainbowRing.rectTransform.localScale = Vector3.one;
                rareFocusRainbowRing.color = new Color(1f, 1f, 1f, sixRing ? 0.86f : 0f);
            }
            if (rareFocusCrown != null) rareFocusCrown.SetActive(result.rarity == RarityTier.Mythic6);
            if (rareFocusDim != null) rareFocusDim.color = GachaVisualStyle.A(GachaVisualStyle.MaskWarm, 0f);
            if (rareFocusGlow != null) rareFocusGlow.color = GachaVisualStyle.A(Color.Lerp(accent, GachaVisualStyle.Butter, 0.35f), 0.55f);
            if (rareFocusRays != null) { rareFocusRays.color = GachaVisualStyle.A(Color.Lerp(accent, GachaVisualStyle.CreamWhite, 0.25f), 0.58f); rareFocusRays.rectTransform.localRotation = Quaternion.identity; }
            if (rareFocusFrame != null) rareFocusFrame.color = accent;
            if (rareFocusIcon != null) { rareFocusIcon.sprite = CollectibleIconFactory.GetIcon(result.item); rareFocusIcon.color = Color.white; }
            bool sixFocus = result.rarity == RarityTier.Mythic6;
            if (rareFocusArtGlow != null) rareFocusArtGlow.color = GachaVisualStyle.A(Color.Lerp(accent, GachaVisualStyle.Butter, 0.25f), sixFocus ? 0.60f : 0.44f);
            if (rareFocusRarityBg != null) rareFocusRarityBg.color = GachaVisualStyle.AccentSoft(result.rarity);
            if (rareFocusRarityText != null)
            {
                rareFocusRarityText.text = card != null && card.rarityText != null ? card.rarityText.text : string.Empty;
                rareFocusRarityText.color = GachaVisualStyle.AccentText(result.rarity);
            }
            if (rareFocusNameText != null) { rareFocusNameText.text = result.item.name; rareFocusNameText.color = GalleryUI.Cocoa; }
            if (rareFocusPriceText != null) { rareFocusPriceText.text = CollectibleDatabase.FormatMoney(result.finalPrice, true); rareFocusPriceText.color = GalleryUI.StrawberryDeep; }
            if (rareFocusCardRt != null) { rareFocusCardRt.localScale = Vector3.one * 0.84f; rareFocusCardRt.localRotation = Quaternion.identity; }
        }
        private void AnimateRareFocus()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _rareFocusAge += dt;
            float t = _rareFocusAge;
            // 6★ 专属 0.15s 舞台停顿/慢镜感（5★ 立即展开）；之后 back-out 放大 + 呼吸。
            float pause = _rareFocusHold > 1.2f ? 0.15f : 0f;
            float appear = Mathf.Clamp01((t - pause) / 0.22f);
            float gone = Mathf.Clamp01((_rareFocusHold - t) / 0.26f);
            float fade = Mathf.Clamp01(appear) * gone;
            float ease = 1f - Mathf.Pow(1f - appear, 3f);
            float settle = 1f + 0.05f * Mathf.Sin(Mathf.Clamp01((t - pause - 0.24f) / 0.36f) * Mathf.PI);
            float breathe = 1f + 0.018f * Mathf.Sin(t * 3.4f) * Mathf.Clamp01((t - pause - 0.4f) / 0.3f);
            if (rareFocusCardRt != null)
            {
                rareFocusCardRt.localScale = Vector3.one * (Mathf.Lerp(0.80f, 1f, ease) * settle * breathe);
                rareFocusCardRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.0f) * 1.2f * Mathf.Clamp01((t - pause - 0.3f) / 0.3f));
            }
            if (rareFocusDim != null) rareFocusDim.color = GachaVisualStyle.A(GachaVisualStyle.MaskWarm, 0.34f * fade);
            if (rareFocusRays != null)
            {
                rareFocusRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 24f);
                var rc = rareFocusRays.color; rc.a = 0.58f * fade; rareFocusRays.color = rc;
            }
            if (rareFocusGlow != null)
            {
                var gc = rareFocusGlow.color; gc.a = (0.48f + 0.10f * Mathf.Sin(t * 3.2f)) * fade; rareFocusGlow.color = gc;
            }
            if (rareFocusArtGlow != null)
            {
                // 5★/6★ 聚焦图窗发光呼吸（6★ 更强；CandyMotion.Reduced 静止常亮）。
                bool sixG = _rareFocusHold > 1.2f;
                float gp = CandyMotion.Reduced ? 0.7f : (0.5f + 0.5f * Mathf.Sin(t * 4.0f));
                var ac = rareFocusArtGlow.color; ac.a = (sixG ? 0.64f : 0.46f) * (0.72f + 0.28f * gp) * fade; rareFocusArtGlow.color = ac;
            }
            // 6★ UR：底光/星环/外框/图窗光全部彩虹渐变循环（粉→金→薄荷→蓝→紫），呼吸更强；5★ 保持金色。
            if (_rareFocusHold > 1.2f)
            {
                Color rb = Color.HSVToRGB(Mathf.Repeat(t * 0.30f, 1f), 0.55f, 1f);
                Color rb2 = Color.HSVToRGB(Mathf.Repeat(t * 0.30f + 0.34f, 1f), 0.55f, 1f);
                if (rareFocusFrame != null) rareFocusFrame.color = Color.Lerp(rb, GalleryUI.CreamWhite, 0.10f);
                if (rareFocusGlow != null) rareFocusGlow.color = GachaVisualStyle.A(Color.Lerp(rb2, GalleryUI.Butter, 0.22f), (0.52f + 0.10f * Mathf.Sin(t * 3.2f)) * fade);
                if (rareFocusRays != null) rareFocusRays.color = GachaVisualStyle.A(Color.Lerp(rb, GalleryUI.CreamWhite, 0.22f), 0.62f * fade);
                if (rareFocusArtGlow != null) rareFocusArtGlow.color = GachaVisualStyle.A(rb2, (0.66f + 0.10f * Mathf.Sin(t * 4.0f)) * fade);
            }
            // 6★ 静态彩虹环：缓慢旋转 + 呼吸（多色同时可见；5★ 不显示）。
            if (rareFocusRainbowRing != null && rareFocusRainbowRing.gameObject.activeSelf)
            {
                bool sixRing = _rareFocusHold > 1.2f;
                if (sixRing)
                {
                    float rr = CandyMotion.Reduced ? 0f : t * 14f;
                    rareFocusRainbowRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -rr);
                    rareFocusRainbowRing.color = new Color(1f, 1f, 1f, (0.82f + 0.14f * Mathf.Sin(t * 2.6f)) * fade);
                    rareFocusRainbowRing.rectTransform.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(t * 2.6f + 0.6f));
                }
            }
            if (t >= _rareFocusHold) HideRareFocus();
        }
        private void HideRareFocus()
        {
            _rareFocusActive = false; _rareFocusAge = 0f;
            if (rareFocusRoot != null && rareFocusRoot.activeSelf) rareFocusRoot.SetActive(false);
            if (rareFocusCardRt != null) { rareFocusCardRt.localScale = Vector3.one; rareFocusCardRt.localRotation = Quaternion.identity; }
            if (rareFocusDim != null) rareFocusDim.color = GachaVisualStyle.A(GachaVisualStyle.MaskWarm, 0f);
        }
        /// <summary>回收/清空卡阵：HoloCardItem 回收到隐藏卡池（不销毁、不重建），非卡节点才销毁。</summary>
        private void ClearCards()
        {
            _cards.Clear();
            if (cardsContent == null) return;
            for (int i = cardsContent.childCount - 1; i >= 0; i--)
            {
                var t = cardsContent.GetChild(i);
                var card = t.GetComponent<HoloCardItem>();
                if (card != null && _cardsPoolRoot != null)
                {
                    card.gameObject.SetActive(false);
                    t.SetParent(_cardsPoolRoot, false);
                    if (!_cardPool.Contains(card)) _cardPool.Add(card);
                }
                else Destroy(t.gameObject);
            }
        }
        /// <summary>仅准备卡池根节点（不建卡，避免 Initialize 同步建 100 张卡卡住启动）；卡壳由 HUD.Update 调 PrewarmStep 分帧预热。</summary>
        private void EnsureCardPoolRoot()
        {
            if (_cardsPoolRoot != null) return;
            var parent = cardPoolParent != null ? cardPoolParent : (overlayRoot != null ? overlayRoot.transform as RectTransform : stageShakeRoot);
            if (parent == null) return;
            _cardsPoolRoot = GalleryUI.Node(parent, "CardsPool"); GalleryUI.Stretch(_cardsPoolRoot);
            _cardsPoolRoot.SetAsLastSibling();
            // 池父级常驻激活（位于画布根、不在开卡遮罩内）；池内卡壳一律 inactive，不渲染、不参与 active 扫描。
        }
        /// <summary>分帧预热（由 HUD.Update 每帧调用，unscaled 节奏）：每帧最多建 6 个卡壳，约 0.3–0.5s 建满 100 个；开卡中/已满则跳过。</summary>
        public void PrewarmStep()
        {
            if (IsOpen || _cardPool.Count >= PrewarmCards) return;
            if (_cardsPoolRoot == null) EnsureCardPoolRoot();
            if (_cardsPoolRoot == null) return;
            int budget = Mathf.Min(6, PrewarmCards - _cardPool.Count);
            for (int i = 0; i < budget; i++)
            {
                // 父级常驻激活 → 创建时 TMP Awake 正常执行；建完立刻 SetActive(false)（隐藏、不渲染）。
                var card = HoloCardItem.Create(_cardsPoolRoot);
                card.gameObject.SetActive(false);
                _cardPool.Add(card);
            }
        }
        /// <summary>从卡池取一张卡：挂到 cardsContent 尾部并激活；池空时按原路径新建（例如 140 张全开超过预热数）。</summary>
        private HoloCardItem TakeCard()
        {
            while (_cardPool.Count > 0)
            {
                int last = _cardPool.Count - 1;
                var pooled = _cardPool[last];
                _cardPool.RemoveAt(last);
                if (pooled == null) continue;
                pooled.transform.SetParent(cardsContent, false);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
            return HoloCardItem.Create(cardsContent);
        }
        private void OnSliderChanged(float value)
        {
            if (_syncing || cardsScrollRect == null) return;
            _syncing = true; cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 1 - value; UpdateScrollLabel(); _syncing = false;
        }
        private void OnScrollChanged(Vector2 position)
        {
            if (_syncing) return;
            _syncing = true;
            if (verticalScrollSlider != null) verticalScrollSlider.SetValueWithoutNotify(Mathf.Clamp01(1 - position.y));
            UpdateScrollLabel(); _syncing = false;
        }
        private void UpdateScrollLabel()
        {
            if (scrollProgressText == null || cardsGrid == null || cardsContent == null || cardsScrollRect == null) return;
            int columns = Mathf.Max(1, cardsGrid.constraintCount);
            float rowHeight = cardsGrid.cellSize.y + cardsGrid.spacing.y;
            int firstRow = Mathf.Max(0, Mathf.FloorToInt((cardsContent.anchoredPosition.y - cardsGrid.padding.top) / Mathf.Max(1, rowHeight)));
            int lastRow = Mathf.Max(firstRow, Mathf.CeilToInt((cardsContent.anchoredPosition.y + cardsScrollRect.viewport.rect.height - cardsGrid.padding.top) / Mathf.Max(1, rowHeight)) - 1);
            int first = Mathf.Min(_batch.Count, firstRow * columns + 1), last = Mathf.Min(_batch.Count, (lastRow + 1) * columns);
            scrollProgressText.text = $"{first:D2}–{last:D2} / {_batch.Count:D2}";
        }
        /// <summary>只有当前批次真的超出视口时才显示滑条和进度，单开/十连不挂一条无用的亮条。</summary>
        private void UpdateScrollChrome()
        {
            if (cardsScrollRect == null || cardsContent == null) return;
            bool needsScroll = cardsContent.rect.height > cardsScrollRect.viewport.rect.height + 1f;
            if (cardsScrollRect.verticalScrollbar != null && cardsScrollRect.verticalScrollbar.gameObject.activeSelf != needsScroll)
                cardsScrollRect.verticalScrollbar.gameObject.SetActive(needsScroll);
            if (scrollProgressText != null && scrollProgressText.gameObject.activeSelf != needsScroll)
                scrollProgressText.gameObject.SetActive(needsScroll);
        }
        private void Update()
        {
            if (!IsOpen) return;
            _sealAge += Time.unscaledDeltaTime;
            if (_overlayGroup != null) _overlayGroup.alpha = _phase == Phase.Sealed ? Mathf.Clamp01(_sealAge / 0.16f) : 1f;
            // 翻牌舞台悬停卡：0.3s 延迟到点后显示；期间卡被翻走/聚光/阶段变化则取消。
            if (_hoverPendingCard != null)
            {
                var pc = _hoverPendingCard;
                bool valid = pc != null && pc.Result != null && pc.IsRevealed && !pc.IsFlipping && !pc.IsEntering && _phase != Phase.Sealed && _phase != Phase.Closed && !_rareFocusActive;
                if (!valid) _hoverPendingCard = null;
                else if (Time.unscaledTime - _hoverPendingAt >= HoverDelay)
                {
                    _hoverPendingCard = null;
                    _hoverCard = pc;
                    _hoverTip?.Show(pc.Result, _hoverPendingPos);
                }
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_detail != null && _detail.IsOpen) { _detail.Hide(); return; }
                if (_phase != Phase.Results || RevealedCardCount < _cards.Count) SkipPresentation(); else Close();
            }
            if (_detail != null && _detail.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.Return) && _phase == Phase.Sealed) TriggerDollBurst();
            if (_phase == Phase.Sealed && burstPanel != null && burstPanel.activeSelf)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);
                // 开盒入场：舞台淡入后，礼盒从 0.6 弹入（0.36s 三次缓出+过冲）、星芒/光环由 0.6 展开、CTA 0.82→1 回弹；随后接原有待机呼吸。
                float intro = Mathf.Clamp01(_sealAge / 0.36f);
                float introE = 1f - Mathf.Pow(1f - intro, 3f);
                float introFade = Mathf.Clamp01(_sealAge / 0.22f);
                float idleW = Mathf.Clamp01((_sealAge - 0.18f) / 0.30f);
                float ctaIn = Mathf.Clamp01((_sealAge - 0.06f) / 0.24f);
                float ctaE = 1f - Mathf.Pow(1f - ctaIn, 3f);
                float ctaOver = 1f + 0.10f * Mathf.Sin(ctaIn * Mathf.PI);
                float rayIn = Mathf.Clamp01(_sealAge / 0.30f);
                if (burstDollImage != null) burstDollImage.rectTransform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.unscaledTime * 1.8f) * 2.4f * idleW, 0);
                if (burstAuraImage != null) burstAuraImage.color = new Color(_burstAuraBase.r, _burstAuraBase.g, _burstAuraBase.b, _burstAuraBase.a * (0.78f + 0.22f * pulse) * introFade);
                if (_burstRing != null)
                {
                    _burstRing.rectTransform.localScale = Vector3.one * (0.94f + 0.08f * pulse) * Mathf.Lerp(0.55f, 1f, introE);
                    _burstRing.color = new Color(_burstAccent.r, _burstAccent.g, _burstAccent.b, (0.32f + 0.30f * pulse) * introFade);
                }
                // 拆封待机：星芒慢转 + 星光环绕 + 光晕呼吸（只按最高星级染色）。
                if (burstRaysImage != null)
                {
                    burstRaysImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 10f);
                    burstRaysImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.62f, 1f, introE);
                    var rc = burstRaysImage.color; rc.a = (0.34f + 0.16f * pulse) * rayIn; burstRaysImage.color = rc;
                }
                if (burstOrbitRt != null) burstOrbitRt.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 26f);
                // F2 待机：礼盒呼吸弹跳 + 轻微摇摆（只动拆封按钮视觉，不改布局尺寸）；入场时从 0.6 弹入。
                if (burstDollImage != null)
                {
                    float b = 1f + 0.022f * Mathf.Sin(Time.unscaledTime * 2.5f) * idleW;
                    float pop = Mathf.Lerp(0.60f, 1f, introE) + 0.10f * Mathf.Sin(intro * Mathf.PI);
                    burstDollImage.rectTransform.localScale = new Vector3(b * 0.99f * pop, (1f + 0.034f * Mathf.Sin(Time.unscaledTime * 2.5f + 0.4f) * idleW) * pop, 1f);
                    burstDollImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.35f) * 2.4f * idleW);
                }
                if (burstCta != null)
                {
                    if (!burstCta.gameObject.activeSelf) burstCta.gameObject.SetActive(true);
                    burstCta.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, ctaE) * ctaOver;
                }
            }
            // F3 稀有展示（压暗 + 该卡放大居中 + 专属框/放射光/星环；停留 5★≈1.05s / 6★≈1.35s 后自动淡出）。
            if (_rareFocusActive) AnimateRareFocus();
            // 舞台星芒缓慢旋转（全程有一点呼吸感，不抢卡面）。
            if (stageRaysRt != null) stageRaysRt.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 4.2f);
            if (_bannerPop > 0f)
            {
                _bannerPop = Mathf.Max(0f, _bannerPop - Time.unscaledDeltaTime / 0.48f);
                float u = 1f - _bannerPop;
                float pop = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * (1f - 0.35f * u);
                if (bannerTitleRt != null) bannerTitleRt.localScale = Vector3.one * (1f + 0.10f * pop);
                if (_bannerPop <= 0f && bannerTitleRt != null) bannerTitleRt.localScale = Vector3.one;
            }
            if (_celebrateGlow > 0f)
            {
                _celebrateGlow = Mathf.Max(0f, _celebrateGlow - Time.unscaledDeltaTime / 1.35f);
                if (bannerAuraImage != null)
                {
                    var gc = bannerAuraImage.color;
                    gc.a = Mathf.Clamp01(_celebrateGlow * 2.2f) * (0.30f + 0.08f * Mathf.Sin(Time.unscaledTime * 3.2f));
                    bannerAuraImage.color = gc;
                }
            }
            if (_moneyPop > 0f && totalMoneyText != null)
            {
                _moneyPop = Mathf.Max(0f, _moneyPop - Time.unscaledDeltaTime / 0.16f);
                totalMoneyText.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(_moneyPop * Mathf.PI));
                if (_moneyPop <= 0f) totalMoneyText.rectTransform.localScale = Vector3.one;
            }
            if (_critPop > 0f && critBadgeText != null)
            {
                _critPop = Mathf.Max(0f, _critPop - Time.unscaledDeltaTime / 0.34f);
                critBadgeText.rectTransform.localScale = Vector3.one * (1f + 0.16f * Mathf.Sin(_critPop * Mathf.PI));
                if (_critPop <= 0f) critBadgeText.rectTransform.localScale = Vector3.one;
            }
        }
        private void LateUpdate() { if (IsOpen && _presented) { UpdateScrollLabel(); UpdateScrollChrome(); } }
        private void OnDisable() { StopPresentation(); }
        private void OnDestroy() { Unwire(); }

        /// <summary>只检查当前展示，不抽卡、不改钱、不写存档。开卡顺序与 ExecuteGachaPull 回执一致；不再检查价值排序。</summary>
        public string Diagnostic()
        {
            if (!IsOpen) return "SKIP 抽卡舞台未打开";
            var errors = new List<string>();
            if (_presented && _cards.Count != _batch.Count) errors.Add("卡片数不等于批次数");
            long faceSum = 0; foreach (var result in _batch) faceSum += result.finalPrice;
            if (faceSum + _critBonus != _earned) errors.Add($"总金额与面价+整批加价不一致（面价{faceSum}+加价{_critBonus}≠{_earned}）");
            if (_presented)
            {
                if (_cards.Count != _savedOrder.Count) errors.Add("卡片数与开卡顺序记录不一致");
                for (int i = 0; i < _cards.Count && i < _savedOrder.Count; i++)
                {
                    var card = _cards[i];
                    if (card == null || card.Result == null) { errors.Add("卡片缺失"); continue; }
                    if (OrderKey(card.Result) != _savedOrder[i]) errors.Add("开卡顺序与抽卡回执不一致 @" + i);
                    if (card.Result.item == null || string.IsNullOrEmpty(card.Result.item.desc)) errors.Add("卡片缺少描述 @" + i);
                    // 形态/品相已移除：卡面不得再出现 FormPill/FormLabel/FormAura；类别只显示 item.category。
                    if (card.transform.Find("CardVisual/FrontEdge/FormPill") != null || card.transform.Find("CardVisual/FrontEdge/FormLabel") != null || card.transform.Find("CardVisual/FormAura") != null)
                        errors.Add("卡面仍有形态/品相节点 @" + i);
                    if (card.descText == null || string.IsNullOrEmpty(card.descText.text)) errors.Add("卡片描述节点为空 @" + i);
                    if (card.nameText == null || string.IsNullOrEmpty(card.nameText.text)) errors.Add("卡片缺少名称 @" + i);
                    if (card.priceText == null || string.IsNullOrEmpty(card.priceText.text)) errors.Add("卡片缺少价格 @" + i);
                    if (card.rarityText == null || string.IsNullOrEmpty(card.rarityText.text)) errors.Add("卡片缺少星级标签 @" + i);
                    // 十连/百连只留 星级/名称/价格（类别/描述隐藏，点开详情看）；单开保留完整描述与类别（仅 item.category，无品相）。
                    if (card.newTagRoot != null) errors.Add("卡面仍存在已废弃的 NEW 标签 @" + i);
                    if (card.conditionText == null) errors.Add("卡片缺少类别节点 @" + i);
                    else
                    {
                        string expectCategory = card.Result.item.category ?? string.Empty;
                        if (card.conditionText.text != expectCategory) errors.Add("卡片类别文案异常（应仅 item.category）@" + i);
                        if (card.conditionText.text.Contains("品相") || card.conditionText.text.Contains("成色") || card.conditionText.text.Contains("全新品")) errors.Add("卡面仍显示品相/成色字样 @" + i);
                    }
                    if (_batch.Count == 1)
                    {
                        if (card.descText == null || !card.descText.gameObject.activeSelf) errors.Add("单抽卡未显示完整描述 @" + i);
                        if (card.conditionText == null || !card.conditionText.gameObject.activeSelf) errors.Add("单抽卡未显示类别 @" + i);
                    }
                    else
                    {
                        if (card.descText != null && card.descText.gameObject.activeSelf) errors.Add("十连/全开卡仍显示描述 @" + i);
                        if (card.conditionText != null && card.conditionText.gameObject.activeSelf) errors.Add("十连/全开卡仍显示类别 @" + i);
                    }
                }
            }
            if (_presented && cardsContent != null && cardsGrid != null && cardsScrollRect != null)
            {
                float required = cardsGrid.padding.horizontal + cardsGrid.constraintCount * cardsGrid.cellSize.x + (cardsGrid.constraintCount - 1) * cardsGrid.spacing.x;
                if (required > cardsScrollRect.viewport.rect.width + 2) errors.Add("卡阵超出视口宽度");
                if (_batch.Count >= 100 && cardsScrollRect.verticalScrollbar == null && verticalScrollSlider == null) errors.Add("全开/大批缺显式拖条");
                if (cardsContent.childCount != _cards.Count) errors.Add("延迟销毁对象残留布局");
            }
            return $"{(errors.Count == 0 ? "PASS" : "FAIL")} 展列 phase={_phase} 批次={_batch.Count} 卡片={_cards.Count} 揭晓={RevealedCardCount} receipt={_notified} 整批加价={_critBonus} 顶部位置={(cardsScrollRect != null ? cardsScrollRect.verticalNormalizedPosition : 1):F3} 统计条={(summaryCountsText != null ? "有" : "无")} 精简卡={(summaryCountsText != null && _batch.Count > 1 ? "未验证" : (_batch.Count > 1 ? "星级/名称/价格" : "单抽完整"))}\n" + string.Join("\n", errors);
        }
        public void DiagnosticScrollToEnd()
        {
            if (cardsScrollRect == null || cardsContent == null) return;
            Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(cardsContent);
            cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 0; UpdateScrollLabel();
        }
    }
}
