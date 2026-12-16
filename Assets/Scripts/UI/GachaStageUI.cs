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
    /// <summary>爆娃、翻牌、完整藏品展列。经济只由 ExecuteGachaPull 结算，展示回调不发钱。</summary>
    public class GachaStageUI : MonoBehaviour
    {
        // 保留旧场景及外部代码使用的字段与公开API。
        public GameObject overlayRoot, burstPanel, cardsPanel;
        public RectTransform stageShakeRoot, particleLayer;
        public Image flashOverlay, burstDollImage, burstAuraImage;
        public Button burstDollButton, btnRevealAll, btnOpenAgain, btnClaimClose;
        public TMP_Text burstBadgeText, burstHintText, bannerTitleText, summaryCountsText, totalMoneyText, critBadgeText;
        public TMP_Text btnOpenAgainText, scrollProgressText;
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

        private GameStore _store;
        private Shader _shader;
        private Action _onClosed;
        private Action<long, bool> _onMoneyAwarded;
        private List<PullResult> _batch = new List<PullResult>();
        private readonly List<HoloCardItem> _cards = new List<HoloCardItem>();
        private long _earned;
        private bool _crit, _opening, _presented, _notified, _syncing, _revealingAll;
        private int _mode;
        private RarityTier _max;
        private Coroutine _presentation, _moneyRoll, _flashRoutine;
        private bool _moneyStarted, _rareCelebrated;
        private GalleryResponsiveGrid _responsive;
        private Image _burstRing;
        private Color _burstAccent = Color.white, _burstAuraBase = Color.white;
        private float _moneyPop;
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
                _batch = new List<PullResult>(receipt.results);
                _batch.Sort(CompareResults);
                _mode = requestedCount; _earned = receipt.totalEarned; _crit = receipt.critApplied;
                _max = RarityTier.Rare3;
                foreach (var result in _batch) if (result.rarity > _max) _max = result.rarity;
                _presented = _notified = _moneyStarted = _rareCelebrated = false;
                _phase = Phase.Sealed;
                overlayRoot.SetActive(true);
                if (burstPanel != null) burstPanel.SetActive(true);
                if (cardsPanel != null) cardsPanel.SetActive(false);
                if (btnSkip != null) { btnSkip.gameObject.SetActive(true); btnSkip.interactable = true; }
                Color accent = GachaVisualStyle.Accent(_max);
                _burstAccent = accent;
                _burstAuraBase = new Color(accent.r, accent.g, accent.b, 0.55f);
                if (burstDollImage != null) { burstDollImage.sprite = CollectibleIconFactory.GetPlushBurstSprite(); burstDollImage.color = Color.white; burstDollImage.rectTransform.localRotation = Quaternion.identity; }
                if (burstAuraImage != null) burstAuraImage.color = _burstAuraBase;
                if (_burstRing != null) { _burstRing.rectTransform.localScale = Vector3.one; _burstRing.color = new Color(accent.r, accent.g, accent.b, 0.5f); }
                if (burstBadgeText != null)
                {
                    burstBadgeText.text = _batch.Count == 1 ? "单开拆娃" : $"超级连拆 ×{_batch.Count}";
                    burstBadgeText.color = Color.Lerp(accent, Color.white, 0.18f);
                }
                if (burstHintText != null)
                {
                    string mood = _max == RarityTier.Mythic6 ? "<color=#FF7C96>绯红神话的气息正在溢出！</color>"
                        : _max == RarityTier.Legend5 ? "<color=#FFD166>耀眼金光从娃娃缝隙里透出来了！</color>"
                        : _max == RarityTier.Epic4 ? "<color=#D6B8FF>紫色惊喜在娃娃里蠢蠢欲动！</color>"
                        : "<color=#7FE7FF>这只娃娃里，会藏着什么宝藏？</color>";
                    burstHintText.text = mood + "\n<color=#FFF6E6>点击娃娃，砰地拆开！</color>";
                    burstHintText.color = Color.white;
                }
                if (flashOverlay != null) flashOverlay.gameObject.SetActive(false);
                ProceduralAudioEngine.Instance?.PlayCharge(0.28f);
                return true;
            }
            finally { _opening = false; }
        }
        public static int CompareResults(PullResult a, PullResult b)
        {
            int value = b.finalPrice.CompareTo(a.finalPrice);
            if (value != 0) return value;
            int rarity = b.rarity.CompareTo(a.rarity);
            return rarity != 0 ? rarity : string.CompareOrdinal(a.item.id, b.item.id);
        }
        public void TriggerDollBurst()
        {
            if (_phase != Phase.Sealed || !IsOpen) return;
            _phase = Phase.Revealing; _presented = true;
            if (burstPanel != null) burstPanel.SetActive(false);
            if (cardsPanel != null) cardsPanel.SetActive(true);
            Populate(); NotifyReceiptOnce();
            ProceduralAudioEngine.Instance?.PlayBurst((int)_max);
            presentationFX?.Burst(_max);
            _presentation = StartCoroutine(PresentCards());
        }
        private void Populate()
        {
            ClearCards();
            if (bannerTitleText != null)
            {
                bannerTitleText.text = $"<color=#FFF6E6>本批战利品</color> <color=#FFD166>×{_batch.Count}</color>";
                bannerTitleText.color = Color.white;
            }
            int[] counts = new int[4]; foreach (var result in _batch) counts[(int)result.rarity - 3]++;
            if (summaryCountsText != null)
                summaryCountsText.text = $"<color=#FF7C96>6★ 神话 ×{counts[3]}</color>   <color=#FBBF24>5★ 传说 ×{counts[2]}</color>   <color=#C084FC>4★ 史诗 ×{counts[1]}</color>   <color=#38BDF8>3★ 精良 ×{counts[0]}</color>";
            // 金额在全部揭晓后由 RollMoney 滚动展示；未揭晓期间不显示占位文案。
            if (totalMoneyText != null) { totalMoneyText.text = string.Empty; totalMoneyText.rectTransform.localScale = Vector3.one; }
            _moneyPop = 0f;
            if (critBadgeText != null) { critBadgeText.gameObject.SetActive(false); critBadgeText.text = "富豪竞价 ×2 已计入对应单件售价"; }
            if (cardsContent == null) return;
            _responsive = cardsContent.GetComponent<GalleryResponsiveGrid>();
            if (_responsive != null)
            {
                // 单开大卡约 360 宽；十连 5 列 2 行且两行必须同时可见（卡宽上限 240、居中，允许两侧留白）；
                // 百连 6 列铺满视口宽度、可滚动看全量 100 张。
                _responsive.preferredWidth = 230f;
                _responsive.maxColumns = 5;
                _responsive.aspect = 0.70f;
                _responsive.singleFeature = true;
                if (_batch.Count == 1) { _responsive.maxCellWidth = 360f; _responsive.fitTwoRows = false; }
                else if (_batch.Count <= 4) { _responsive.maxCellWidth = 330f; _responsive.fitTwoRows = false; }
                else if (_batch.Count <= 10) { _responsive.maxCellWidth = 240f; _responsive.fitTwoRows = true; }
                else { _responsive.maxColumns = 6; _responsive.maxCellWidth = 0f; _responsive.fitTwoRows = false; }
            }
            for (int i = 0; i < _batch.Count; i++)
            {
                var card = HoloCardItem.Create(cardsContent);
                // 全量生成完整卡面；百连仅前两排错峰翻转，其余立即展示，不用Top6代替全量。
                card.Bind(_batch[i], _shader, _batch.Count > 10 && i >= 12, OnRevealed);
                _cards.Add(card);
            }
            Canvas.ForceUpdateCanvases();
            if (_responsive != null) _responsive.Reflow();
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardsContent);
            if (cardsScrollRect != null) { cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 1; }
            if (verticalScrollSlider != null) verticalScrollSlider.SetValueWithoutNotify(0);
            UpdateScrollLabel(); UpdateScrollChrome(); RefreshFooter();
        }
        private IEnumerator PresentCards()
        {
            yield return new WaitForSecondsRealtime(.12f);
            if (_cards.Count == 1) _cards[0].TriggerFlip();
            else if (_cards.Count > 10)
            {
                for (int i = 0; i < Mathf.Min(_cards.Count, 12); i++)
                {
                    if (_cards[i] != null && !_cards[i].IsRevealed) _cards[i].TriggerFlip(i < 3);
                    yield return new WaitForSecondsRealtime(.045f);
                }
                // 等前 12 张翻牌全部落定，再为"直接展示"的高品质卡补一次出货横幅（若尚未庆祝）。
                yield return new WaitForSecondsRealtime(.32f);
                if (!_rareCelebrated && _phase != Phase.Sealed) CelebrateRare(BestRareCard());
            }
            // 十连保留网页点击单翻/一键全翻；百连整批不需要一百次等待。
            _presentation = null; RefreshFooter();
        }
        private HoloCardItem BestRareCard()
        {
            HoloCardItem best = null;
            foreach (var card in _cards)
            {
                if (card == null || card.Result == null || card.Result.rarity < RarityTier.Legend5) continue;
                if (best == null || card.Result.rarity > best.Result.rarity) best = card;
            }
            return best;
        }
        /// <summary>5★/6★ 出货：横幅写"品质 + 出货！ + 物品名"，配短促柔光与轻震。每批只庆祝一次。</summary>
        private void CelebrateRare(HoloCardItem card)
        {
            if (_rareCelebrated || card == null || card.Result == null || card.Result.rarity < RarityTier.Legend5) return;
            _rareCelebrated = true;
            var cfg = CollectibleDatabase.Rarities[card.Result.rarity];
            Color accent = GachaVisualStyle.Accent(card.Result.rarity);
            presentationFX?.Celebrate(card.Result.rarity);
            if (bannerTitleText != null)
            {
                bannerTitleText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(accent)}>{cfg.displayName}出货！</color>\n<size=68%><color=#FFF6E6>{card.Result.item.name}</color></size>";
                bannerTitleText.color = Color.white;
            }
            PlayRareFlash(card.Result.rarity);
        }
        private void PlayRareFlash(RarityTier rarity)
        {
            if (flashOverlay == null || !isActiveAndEnabled) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(RareFlash(rarity));
        }
        private IEnumerator RareFlash(RarityTier rarity)
        {
            Color accent = GachaVisualStyle.Accent(rarity);
            float peak = rarity == RarityTier.Mythic6 ? 0.20f : 0.14f;
            flashOverlay.gameObject.SetActive(true);
            const float duration = 0.20f;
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
            // 只有本批最高品质的稀有卡才占用唯一出货横幅；先翻出的5★不能挡住后续6★。
            if (!_rareCelebrated && card != null && card.Result != null && card.Result.rarity >= RarityTier.Legend5 && card.Result.rarity >= _max)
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
            if (btnOpenAgain != null) btnOpenAgain.interactable = _presented && _phase == Phase.Results && remain > 0;
            if (btnOpenAgainText != null) btnOpenAgainText.text = remain > 0 ? $"再拆 {Mathf.Min(_mode, remain)} 件" : "仓库空了";
        }
        private IEnumerator RollMoney()
        {
            if (critBadgeText != null) critBadgeText.gameObject.SetActive(_crit);
            if (_crit) ProceduralAudioEngine.Instance?.PlayCrit();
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
            if (Input.GetKeyDown(KeyCode.Escape)) { if (_phase != Phase.Results || RevealedCardCount < _cards.Count) SkipPresentation(); else Close(); }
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
                totalMoneyText.rectTransform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(_moneyPop * Mathf.PI));
                if (_moneyPop <= 0f) totalMoneyText.rectTransform.localScale = Vector3.one;
            }
        }
        private void LateUpdate() { if (IsOpen && _presented) { UpdateScrollLabel(); UpdateScrollChrome(); } }
        private void OnDisable() { StopPresentation(); }
        private void OnDestroy() { Unwire(); }

        /// <summary>只检查当前展示，不抽卡、不改钱、不写存档。</summary>
        public string Diagnostic()
        {
            if (!IsOpen) return "SKIP 抽卡舞台未打开";
            var errors = new List<string>();
            if (_presented && _cards.Count != _batch.Count) errors.Add("卡片数不等于批次数");
            for (int i = 1; i < _batch.Count; i++) if (CompareResults(_batch[i - 1], _batch[i]) > 0) errors.Add("价值排序错误");
            foreach (var card in _cards)
            {
                if (card == null) { errors.Add("卡片缺失"); continue; }
                if (card.newTagRoot != null && card.newTagRoot.activeSelf != card.Result.isNew) errors.Add("NEW背景生命周期错误");
            }
            if (_presented && cardsContent != null && cardsGrid != null && cardsScrollRect != null)
            {
                float required = cardsGrid.padding.horizontal + cardsGrid.constraintCount * cardsGrid.cellSize.x + (cardsGrid.constraintCount - 1) * cardsGrid.spacing.x;
                if (required > cardsScrollRect.viewport.rect.width + 2) errors.Add("卡阵超出视口宽度");
                if (_batch.Count >= 100 && cardsScrollRect.verticalScrollbar == null && verticalScrollSlider == null) errors.Add("百连缺显式拖条");
                if (cardsContent.childCount != _cards.Count) errors.Add("延迟销毁对象残留布局");
            }
            return $"{(errors.Count == 0 ? "PASS" : "FAIL")} 展列 phase={_phase} 批次={_batch.Count} 卡片={_cards.Count} 揭晓={RevealedCardCount} receipt={_notified} 顶部位置={(cardsScrollRect != null ? cardsScrollRect.verticalNormalizedPosition : 1):F3}\n" + string.Join("\n", errors);
        }
        public void DiagnosticScrollToEnd()
        {
            if (cardsScrollRect == null || cardsContent == null) return;
            Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(cardsContent);
            cardsScrollRect.StopMovement(); cardsScrollRect.verticalNormalizedPosition = 0; UpdateScrollLabel();
        }
    }
}
