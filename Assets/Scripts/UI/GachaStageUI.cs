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
        private long _earned, _critBonus;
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
        private CardDetailOverlay _detail;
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
                if (_detail == null) _detail = CardDetailOverlay.Create(overlayRoot.transform);
                _detail.transform.SetAsLastSibling();
                _detail.Hide();
            }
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
                _detail?.Hide();
                if (burstPanel != null) burstPanel.SetActive(true);
                if (cardsPanel != null) cardsPanel.SetActive(false);
                if (btnSkip != null) { btnSkip.gameObject.SetActive(true); btnSkip.interactable = true; }
                Color accent = GachaVisualStyle.Accent(_max);
                _burstAccent = accent;
                _burstAuraBase = new Color(accent.r, accent.g, accent.b, 0.52f);
                if (burstDollImage != null) { burstDollImage.sprite = CollectibleIconFactory.GetPlushBurstSprite(); burstDollImage.color = Color.white; burstDollImage.rectTransform.localRotation = Quaternion.identity; }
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
                    string mood = _max == RarityTier.Mythic6 ? "<color=#C92F48>草莓奶油下，藏着一件了不得的宝贝！</color>"
                        : _max == RarityTier.Legend5 ? "<color=#B57A12>咦，有件藏品在闪闪发光～</color>"
                        : _max == RarityTier.Epic4 ? "<color=#6A55BD>软乎乎的，好像藏着惊喜。</color>"
                        : "<color=#1E8F7D>拆开看看，里面藏着什么？</color>";
                    burstHintText.text = mood + "\n<color=#4B3630>点击娃娃，拆开这一批</color>";
                    burstHintText.color = Color.white;
                }
                if (flashOverlay != null) { flashOverlay.color = new Color(0, 0, 0, 0); flashOverlay.gameObject.SetActive(false); }
                ProceduralAudioEngine.Instance?.PlayCharge(0.28f);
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
            if (burstPanel != null) burstPanel.SetActive(false);
            if (cardsPanel != null) cardsPanel.SetActive(true);
            Populate(); NotifyReceiptOnce();
            ProceduralAudioEngine.Instance?.PlayBurst((int)_max);
            presentationFX?.Burst(_max, 0); // 形态参数兼容保留、忽略：只按星级
            // 十连/百连：先亮起中心光柱（约 0.70s），结束后卡片从中心飞入归位并逐张翻开。
            if (_batch.Count > 1) presentationFX?.PlayBeam(_max, 0);
            _presentation = StartCoroutine(PresentCards());
        }
        private void Populate()
        {
            ClearCards();
            if (bannerTitleText != null)
            {
                bannerTitleText.text = $"<color=#{Hex(GachaVisualStyle.Cocoa)}>本批藏品</color> <color=#{Hex(GachaVisualStyle.StrawberryDeep)}>×{_batch.Count}</color>";
                bannerTitleText.color = Color.white;
            }
            // 抽卡顶部稀有度统计条已按用户要求删除（summaryCountsText 字段保留为 null，不创建节点）。
            // 金额在全部揭晓后由 RollMoney 滚动展示；未揭晓期间不显示占位文案。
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
                var card = HoloCardItem.Create(cardsContent);
                // 全量生成完整卡面；百连仅前 12 张错峰按顺序翻转，其余立即展示，不用 Top 代替全量。
                card.featureCard = _batch.Count == 1;
                card.onDetailsRequested = ShowCardDetail;
                card.Bind(_batch[i], _shader, _batch.Count > 10 && i >= 12, OnRevealed);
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
        private IEnumerator PresentCards()
        {
            // 单开：短停后直接翻牌。十连/百连：等中心光柱（beam 0.70s）结束，再让卡片从中心飞入并逐张翻开。
            yield return new WaitForSecondsRealtime(_cards.Count > 1 ? GachaPresentationFX.BeamDuration : .12f);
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

                // 逐张 flip：十连每 0.14s 起翻一张；百连前 12 张每 0.075s 起翻一张（其余卡片已正面展示）。
                // 翻牌时长只按星级（3★ 0.30 / 4★ 0.44 / 5★ 0.62 / 6★ 0.82），形态不再加成；开卡顺序不变。
                int limit = _cards.Count > 10 ? Mathf.Min(12, _cards.Count) : _cards.Count;
                float gap = _cards.Count > 10 ? 0.075f : 0.14f;
                for (int i = 0; i < limit; i++)
                {
                    var card = _cards[i];
                    if (card != null && !card.IsRevealed)
                    {
                        bool sfx = i < 3 || (card.Result != null && card.Result.rarity >= RarityTier.Legend5);
                        card.TriggerFlip(sfx);
                    }
                    if (i < limit - 1) yield return new WaitForSecondsRealtime(gap);
                }
                // 等前 limit 张翻牌落定（6★ 最长 0.82s），再为"直接展示"的 5★/6★ 补一次出货横幅（若尚未庆祝）。
                float waited = 0f;
                while (waited < 1.7f)
                {
                    bool anyFlipping = false;
                    for (int i = 0; i < limit; i++)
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
        private void CelebrateRare(HoloCardItem card)
        {
            if (_rareCelebrated || card == null || card.Result == null || !IsCelebratable(card.Result)) return;
            _rareCelebrated = true;
            var result = card.Result;
            var cfg = CollectibleDatabase.Rarities[result.rarity];
            Color headColor = GachaVisualStyle.AccentText(result.rarity);
            Vector2 origin = presentationFX != null ? presentationFX.LocalPoint(card.transform) : new Vector2(0f, 20f);
            presentationFX?.Celebrate(result.rarity, 0, origin);
            if (bannerTitleText != null)
            {
                // 只按星级：不再拼形态名（普通/优质/稀有）。
                string head = $"{cfg.displayName}出货！";
                bannerTitleText.text = $"<color=#{Hex(headColor)}>{head}</color>\n<size=68%><color=#{Hex(GachaVisualStyle.Cocoa)}>{result.item.name}</color></size>";
                bannerTitleText.color = Color.white;
            }
            PlayRareFlash(result.rarity);
        }
        private void PlayRareFlash(RarityTier rarity)
        {
            if (flashOverlay == null || !isActiveAndEnabled) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(RareFlash(rarity));
        }
        private IEnumerator RareFlash(RarityTier rarity)
        {
            // 只做暖光/星色短闪，不做全屏白闪；强度/时长只按星级（6★ 略强；无形态加成）。
            Color accent = GachaVisualStyle.Accent(rarity);
            float peak = 0.14f + (rarity == RarityTier.Mythic6 ? 0.06f : 0f);
            float duration = rarity == RarityTier.Mythic6 ? 0.26f : 0.22f;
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
        private void OnRevealed(HoloCardItem card)
        {
            if (_revealingAll) return;
            if (card == null || card.Result == null) return;
            var result = card.Result;
            Vector2 origin = presentationFX != null ? presentationFX.LocalPoint(card.transform) : Vector2.zero;
            // 单开/十连逐张给翻牌反馈；百连只在翻出的牌是 5★/6★ 时给，避免 12 连爆（只按星级，无形态加成）。
            if (_batch.Count <= 10 || result.rarity >= RarityTier.Legend5)
                presentationFX?.Reveal(result.rarity, 0, origin);
            // 只有本批最高星级（5★/6★）的稀有卡才占用唯一出货横幅；先翻出的5★不能挡住后续6★（同星先到先得）。
            if (!_rareCelebrated && IsCelebratable(result) && RankOf(result) >= _maxRank)
                CelebrateRare(card);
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
            float elapsed = 0;
            while (elapsed < .58f)
            {
                elapsed += Time.unscaledDeltaTime;
                double ease = 1 - Mathf.Pow(1 - Mathf.Clamp01(elapsed / .58f), 3);
                if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney((long)(_earned * ease));
                yield return null;
            }
            if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(_earned);
            _moneyPop = 1f;
            _moneyRoll = null;
        }
        private void ShowCardDetail(HoloCardItem card)
        {
            if (card == null || card.Result == null || _detail == null) return;
            _detail.ShowPull(card.Result);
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
            StopPresentation(); NotifyReceiptOnce(); ClearCards();
            if (overlayRoot != null) overlayRoot.SetActive(false);
            if (notifyClosed) _onClosed?.Invoke();
        }
        private void StopPresentation()
        {
            if (_presentation != null) StopCoroutine(_presentation);
            _presentation = null;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = null;
            if (_moneyRoll != null) { StopCoroutine(_moneyRoll); _moneyRoll = null; if (totalMoneyText != null) totalMoneyText.text = "+ " + CollectibleDatabase.FormatMoney(_earned); }
            _moneyPop = 0f;
            if (totalMoneyText != null) totalMoneyText.rectTransform.localScale = Vector3.one;
            presentationFX?.Clear();
            if (_detail != null) _detail.Hide();
            if (rareFocusRoot != null) rareFocusRoot.SetActive(false);
            if (rareFocusCardHost != null) GalleryUI.Clear(rareFocusCardHost);
            if (flashOverlay != null) flashOverlay.gameObject.SetActive(false);
            if (stageShakeRoot != null) stageShakeRoot.anchoredPosition = Vector2.zero;
            if (burstDollImage != null) burstDollImage.rectTransform.localRotation = Quaternion.identity;
            if (_burstRing != null) _burstRing.rectTransform.localScale = Vector3.one;
        }
        private void ClearCards() { _cards.Clear(); if (cardsContent != null) GalleryUI.Clear(cardsContent); }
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
                if (burstDollImage != null) burstDollImage.rectTransform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.unscaledTime * 1.8f) * 2.4f, 0);
                if (burstAuraImage != null) burstAuraImage.color = new Color(_burstAuraBase.r, _burstAuraBase.g, _burstAuraBase.b, _burstAuraBase.a * (0.78f + 0.22f * pulse));
                if (_burstRing != null)
                {
                    _burstRing.rectTransform.localScale = Vector3.one * (0.94f + 0.08f * pulse);
                    _burstRing.color = new Color(_burstAccent.r, _burstAccent.g, _burstAccent.b, 0.32f + 0.30f * pulse);
                }
            }
            if (_moneyPop > 0f && totalMoneyText != null)
            {
                _moneyPop = Mathf.Max(0f, _moneyPop - Time.unscaledDeltaTime / 0.16f);
                totalMoneyText.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(_moneyPop * Mathf.PI));
                if (_moneyPop <= 0f) totalMoneyText.rectTransform.localScale = Vector3.one;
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
