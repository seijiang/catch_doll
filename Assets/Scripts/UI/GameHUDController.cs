using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Audio;
using CatchDoll.Data;
using CatchDoll.World;

namespace CatchDoll.UI
{
    /// <summary>
    /// 「可爱简约 · 奶油草莓」HUD：奶油白/浅粉底、草莓红/蜜桃主按钮、薄荷/天蓝/奶黄点缀、圆角少装饰。
    /// 顶部只留品牌/资金/目标进度（+达标开启金库）；右下角单入口 BoxEntry（礼盒；标签「按Tab打开商店」，点击打开「打开娃娃」Tab、Tab 键打开/关闭面板且默认「打开娃娃」Tab），
    /// 各自打开共享双 Tab 面板并定位到对应 Tab；待开启徽标/高亮/入仓飞入 token 挂在 BoxEntry 上；
    /// 图鉴与音效收进暂停菜单。品牌统一「亿万娃娃屋」。
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private GameStore _store;
        private GiantDollRoom _room;
        private CraneController _crane;
        private OrbitCameraController _cameraCtrl;
        private GachaStageUI _gachaStage;
        private CardDetailOverlay _collectionDetail;
        private RectTransform _canvasRoot, _safeRoot, _menuRoot, _roamRoot, _topRoot, _flyLayer;
        private GameObject _roamPrompt;
        private TMP_Text _roamPromptText;
        private TMP_Text _moneyText, _escapePctText, _stashCount, _status, _collectionCount, _feverText;
        private GameObject _stashEmpty;
        // 嵌套「音效设置」面板（开始页设置 / 暂停菜单共用同一模态 + 同一引擎音量）
        private TMP_Text _audioVolumeLabel;
        private Slider _audioVolumeSlider;
        private GameObject _audioModal;
        private Button _settingsHelpButton, _settingsAudioButton;
        private Button _settingsLanguageButton, _settingsResolutionButton, _pauseSettingsButton;
        private TMP_Text _settingsLanguageLabel, _settingsResolutionLabel, _settingsResolutionArrow;
        private Button[] _settingsResolutionOptions;
        private GameObject _settingsResolutionList;
        private bool _resolutionDropdownOpen;
        private int _settingsSyncFrames;
        private Button _startGameButton, _startSettingsButton, _startQuitButton;
        private GameObject _settingsModal;
        private GameObject _startMenu, _pauseMenu, _dropKeyCap;
        private Button _dropButton;
        private TMP_Text _dropLabel, _dropKeyHint;
        private Image _dropKeyCapImage;
        private CraneState _shownCraneState = (CraneState)(-1);
        private bool _shownOverChute;
        private bool _started = true, _paused, _menuOwnsTimeScale, _clawMode = true;
        private float _timeScaleBeforeMenu = 1f;
        private OpeningSequenceUI _opening;
        public bool IsOpeningActive => _opening != null && _opening.IsPlaying;
        private EndingSequenceUI _ending;
        public bool IsEndingActive => _ending != null;
        private ConsoleTutorialUI _clawTutorial;
        /// <summary>首次进入操控台的三步教学是否正在显示；显示时锁住操控台输入与所有弹层。</summary>
        public bool IsClawTutorialActive => _clawTutorial != null && _clawTutorial.IsPlaying;
        /// <summary>本次启动读到的存档已通关：开始按钮显示自由模式，进入后无目标只显示金额。</summary>
        private bool _freeModeAtStart;
        public bool IsFreeMode => _freeModeAtStart && _store != null && _store.State.escaped;
        public bool IsNextGoalActive => false; // 旧验收脚本的只读接口，片尾不再切到下一目标。
        public bool IsGoalPanelVisible => _goalTargetPanel != null && _goalTargetPanel.activeSelf;
        public bool SuppressEndingAutoStartForTests { get; set; }
        public bool IsStartScreenVisible => !_started;
        public bool IsPaused => _paused;
        public bool IsClawMode => _clawMode;
        /// <summary>开盒/商店双 Tab 面板是否打开。</summary>
        public bool IsBoxShopOpen => Active(_boxShopModal);
        /// <summary>当前 Tab：0 开盒 / 1 商店。</summary>
        public int BoxShopTab => _boxShopTab;
        /// <summary>当前在飞的入仓 token 数（只读，验收用）。</summary>
        public int PendingTokenCount => _flyTokens.Count;
        public bool IsBlockingOverlayOpen => IsOpeningActive || IsEndingActive || IsClawTutorialActive || Active(_boxShopModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_victoryModal) || Active(_confirmModal) || Active(_settingsModal) || _gateSequence || (_gachaStage != null && _gachaStage.IsOpen) || (_collectionDetail != null && _collectionDetail.IsOpen);
        /// <summary>左下角钥匙槽当前是否可见（验收/测试用）。</summary>
        public bool IsKeyBadgeVisible => _keyBadge != null && _keyBadge.activeInHierarchy;
        private Image _escapeFill;
        private Button _open1, _open10, _open100, _pauseCollectionButton;
        private CanvasGroup _open1Group, _open10Group, _open100Group;
        private TMP_Text _tenReason;
        private TenHoverTip _tenHoverTip;
        private Image _open1Border, _open100Border;
        private TMP_Text _qualityText, _recentText;
        private TMP_Text _rareCountText, _treasureCountText, _shopGrabHint;
        private RectTransform _hoverTipLayer;
        private Image _screenFade;
        private float _screenFadeAlpha;
        private float _hudMoneyPop;
        private Image _boxLabelBg;
        private GameObject _boxShopModal, _collectionModal, _helpModal, _victoryModal, _confirmModal, _feverBadge;
        private GameObject _goalTargetPanel;
        private GameObject _goalShadowPanel;
        private TMP_Text _startGameLabel;
        private Image _startLogoArt;
        private TMP_Text _startLogoFallback;
        private TMP_Text _startTagline;
        // 抓取专用控件（仅抓取区显示；自由区隐藏，但顶栏/入口/钥匙槽保留）
        private GameObject _movementDock, _dropDock;
        // 1 亿钥匙槽 + 飞入动画 + 大门开启序列（世界侧大门由 GameFlow 驱动，这里只负责 HUD 状态）
        private GameObject _keyBadge;
        private RectTransform _keyBadgeRt, _keyFlightLayer, _keyFlightToken;
        private Image _keyBadgeGlow, _keyBadgeRing, _keyIconImage, _keyFlightGlow, _keyFlightCoin, _keyFlightKey;
        private TMP_Text _keyBadgeLabel, _keyFlightStar;
        private bool _keyShown, _keyFlightActive, _keyFlightSwapped, _gateSequence;
        private float _keyBadgePulse = -1f, _keyFlightAge, _keyFlightDuration = 1.2f;
        private Vector2 _keyFlightFrom, _keyFlightTo;
        private TMP_Text _shopMoney, _collectionStat, _victoryStats, _confirmText;
        private Image _collectionFill;
        private RectTransform _shopContent, _collectionContent, _toastRoot;
        private ScrollRect _shopScroll, _collectionScroll;
        private readonly List<Button> _filterButtons = new List<Button>();
        // 商店行缓存（只构建一次；升级/购买/Notify 后只原地刷新，不销毁/不重建；消除其他按钮闪烁）。
        private sealed class ShopRow
        {
            public bool Consumable;
            public UpgradeDef Upgrade;
            public ConsumableDef Item;
            public TMP_Text Tag, Effect, BuyLabel, Price;
            public GameObject PriceGo;
            public Button Buy;
            public Image[] Pips;
        }
        private readonly List<ShopRow> _shopRows = new List<ShopRow>();
        private int _filter;
        private float _saveTimer;
        private Action _confirmAction;
        private bool _subscribed;
        private VirtualJoystick _joystick;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;
        // 右下角单入口 + 共享双 Tab 面板（打开娃娃 / 能力强化）
        private Button _boxEntryButton, _tabOpenButton, _tabShopButton, _boxShopCloseButton;
        private RectTransform _entryDock, _boxEntryRt;
        private Image _boxGlow, _boxRing, _boxRingOuter, _boxMedallion, _boxIcon, _boxBadgeBg;
        private TMP_Text _boxBadgeText, _boxLabel, _tabOpenText, _tabShopText;
        private RectTransform _openTabContent, _shopTabContent;
        private int _boxShopTab, _pendingDolls;
        private float _entryPulse, _entryPulseSeconds = 0.55f;
        private int _pulseTier;
        private bool _entryHovered;
        private float _entryHover;
        private bool _entryHoverForced;
        public bool IsEntryHovered => _entryHovered;
        // 入仓品质（只读状态，供 check/诊断）：0=普通 1=优质 2=稀有；Title=最近一条入仓提示；Accent=最近 Toast accent；TokenCount=飞入 token 数；PulseDuration=最近脉冲时长。
        public int LastCollectTier { get; private set; }
        public string LastCollectTitle { get; private set; } = string.Empty;
        public Color LastCollectAccent { get; private set; } = GalleryUI.Mint;
        public int LastCollectTokenCount { get; private set; }
        public float LastCollectPulseDuration { get; private set; } = 0.55f;
        // 入仓飞行动效
        private sealed class FlyToken
        {
            public RectTransform rt;
            public CanvasGroup group;
            public Vector2 p0, p1, p2, p3;
            public float age, delay, duration, spin;
            public int tier;
        }
        private readonly List<FlyToken> _flyTokens = new List<FlyToken>();
        private Transform _portalTransform;
        public GachaStageUI GachaStage => _gachaStage;

        public void Initialize(GameStore store, GiantDollRoom room, CraneController crane, OrbitCameraController camCtrl)
        {
            Unsubscribe();
            _store = store; _room = room; _crane = crane; _cameraCtrl = camCtrl;
            _started = true; _paused = false; _menuOwnsTimeScale = false; _shownCraneState = (CraneState)(-1); _shownOverChute = false;
            _clawMode = true;
            _keyShown = false; _gateSequence = false; _keyFlightActive = false; _keyFlightSwapped = false; _keyBadgePulse = -1f;
            _ending = null; _freeModeAtStart = _store != null && _store.State.escaped;
            _entryHovered = false; _entryHover = 0f;
            CancelKeyFlight();
            if (_canvasRoot == null) BuildEntireUI();
            else
            {
                _gachaStage.Initialize(_store, OnStageClosed, OnReceipt);
                if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
                if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
                if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
                if (_roamPrompt != null) _roamPrompt.SetActive(false);
                if (_startMenu != null) _startMenu.SetActive(false);
                if (_pauseMenu != null) _pauseMenu.SetActive(false);
                if (_boxShopModal != null) _boxShopModal.SetActive(false);
                if (_collectionModal != null) _collectionModal.SetActive(false);
                if (_helpModal != null) _helpModal.SetActive(false);
                if (_audioModal != null) _audioModal.SetActive(false);
                if (_settingsModal != null) _settingsModal.SetActive(false);
                SetStartButtonsInteractable(true);
                if (_confirmModal != null) _confirmModal.SetActive(false);
                if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
                if (_collectionDetail != null) _collectionDetail.Hide();
                ClearFlyTokens();
            }
            _portalTransform = null; _entryPulse = 0f; _entryPulseSeconds = 0.55f; _pulseTier = 0;
            if (_store != null) _store.OnStateChanged += RefreshHUD;
            if (_crane != null) { _crane.OnDollsCollected += OnDollsCollected; _crane.OnStatusChanged += OnStatusChanged; }
            GameLocalization.LanguageChanged += OnLanguageChanged;
            _subscribed = true;
            RefreshHUD(); UpdateSafeArea(); UpdateDropButtonState(); RefreshEntryVisual(); SyncAudioFromEngine();
        }
        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (_store != null) _store.OnStateChanged -= RefreshHUD;
            if (_crane != null) { _crane.OnDollsCollected -= OnDollsCollected; _crane.OnStatusChanged -= OnStatusChanged; }
            GameLocalization.LanguageChanged -= OnLanguageChanged;
            _subscribed = false;
        }
        private void OnLanguageChanged()
        {
            RefreshBrandVisuals();
            BrandRuntime.ApplyWindowTitle();
        }
        /// <summary>烘焙 Marquee 字标与当前配表品牌一致时显示图片标题；若配表又改成别的文字，才回退为可本地化文字标题。</summary>
        private void RefreshBrandVisuals()
        {
            bool useFallback = !GameLocalization.IsBakedLogoCurrent;
            if (_startLogoArt != null && _startLogoArt.gameObject.activeSelf == useFallback) _startLogoArt.gameObject.SetActive(!useFallback);
            if (_startLogoFallback != null && _startLogoFallback.gameObject.activeSelf != useFallback) _startLogoFallback.gameObject.SetActive(useFallback);
        }
        private void OnDestroy() { Unsubscribe(); }
        private void OnDisable()
        {
            if (_crane != null) { _crane.SetExternalMoveInput(Vector2.zero); _crane.SetInputLocked(false); }
            if (_cameraCtrl != null) _cameraCtrl.SetInputLocked(false);
            ClearFlyTokens();
            // HUD被测试或场景切换禁用时，不能把菜单暂停的 timeScale=0 留在编辑器/测试里。
            if (_menuOwnsTimeScale) { Time.timeScale = _timeScaleBeforeMenu > 0f ? _timeScaleBeforeMenu : 1f; _menuOwnsTimeScale = false; }
        }
        private void OnStatusChanged(string value) { UpdateDropButtonState(); }
        private void OnDollsCollected(List<StashedDoll> dolls)
        {
            if (_store == null || dolls == null || dolls.Count == 0) return;
            _store.AddCaughtDolls(dolls);
            // 按批次品质区分文案/配色/动效：取批次内最高 tier（0 普通 / 1 优质 / 2 稀有）；混批按最高品质做动效。
            int maxTier = 0; bool hasTier1 = false, hasTier2 = false;
            foreach (var d in dolls)
            {
                if (d == null) continue;
                int t = Mathf.Clamp(d.tier, 0, 2);
                if (t > maxTier) maxTier = t;
                if (t == 1) hasTier1 = true; else if (t == 2) hasTier2 = true;
            }
            string suffix = hasTier1 && hasTier2 ? "（含优质、稀有娃娃）" : hasTier2 ? "（含稀有娃娃）" : hasTier1 ? "（含优质娃娃）" : string.Empty;
            string title = $"入仓 +{dolls.Count} 只{suffix}";
            Color accent = maxTier >= 2 ? GalleryUI.Strawberry : maxTier == 1 ? GalleryUI.Sky : GalleryUI.Mint;
            LastCollectTier = maxTier; LastCollectTitle = title; LastCollectAccent = accent;
            _pulseTier = maxTier;
            _entryPulseSeconds = maxTier >= 2 ? 0.90f : maxTier == 1 ? 0.72f : 0.55f;
            LastCollectPulseDuration = _entryPulseSeconds;
            ShowToast(title, accent, maxTier);
            // 徽标/高亮随 RefreshHUD 更新；同时从传送门飞 token 到右下角 BoxEntry 并触发脉冲（普通/优质/稀有在 SpawnFlyTokens/RefreshEntryVisual 中区分）。
            TriggerEntryPulse(1f);
            int spawned = _safeRoot != null && _safeRoot.gameObject.activeInHierarchy ? SpawnFlyTokens(dolls.Count, maxTier) : 0;
            LastCollectTokenCount = spawned;
            RefreshEntryVisual();
        }
        /// <summary>测试入口：按真实入仓路径（OnDollsCollected）模拟一批娃娃入仓，用于验证品质文案/Toast/飞入 token/入口光环脉冲/仓库徽标。</summary>
        public void NotifyDollsCollectedForTests(List<StashedDoll> dolls) { OnDollsCollected(dolls); }
        private void Update()
        {
            if (_store == null) return;
            if (IsEndingActive) return;
            TryStartEndingSequence();
            if (IsEndingActive) return;
            // 卡壳分帧预热（每帧 ≤6 张、约 0.3–0.5s 建满 100；在建 Start 前就绪，不阻塞 Initialize/StartMenu）。
            if (_gachaStage != null) _gachaStage.PrewarmStep();
            if (_started && !_paused)
            {
                _store.AddPlayTime(Time.deltaTime); _saveTimer += Time.deltaTime;
                if (_saveTimer > 15) { _saveTimer = 0; _store.Save(); }
            }
            if (_lastSafeArea != Screen.safeArea || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) UpdateSafeArea();
            if (Active(_settingsModal) && _settingsSyncFrames > 0) { _settingsSyncFrames--; SyncSettingsLabels(); }
            if (!Active(_settingsModal) && _resolutionDropdownOpen) CloseResolutionDropdown();
            if (Input.GetKeyDown(KeyCode.Escape) && !(_gachaStage != null && _gachaStage.IsOpen)) HandleEscape();
            if (Input.GetKeyDown(KeyCode.Tab)) HandleTabShortcut();
            if (_screenFadeAlpha > 0f && _screenFade != null)
            {
                _screenFadeAlpha = Mathf.Max(0f, _screenFadeAlpha - Time.unscaledDeltaTime / 0.14f);
                var sfc = _screenFade.color; sfc.a = 0.26f * _screenFadeAlpha; _screenFade.color = sfc;
            }
            if (_shopGrabHint != null)
            {
                bool grabbingNow = _crane != null && _crane.CurrentState != CraneState.Idle;
                if (_shopGrabHint.gameObject.activeSelf != grabbingNow) _shopGrabHint.gameObject.SetActive(grabbingNow);
            }
            if (_hudMoneyPop > 0f && _moneyText != null)
            {
                _hudMoneyPop = Mathf.Max(0f, _hudMoneyPop - Time.unscaledDeltaTime / 0.32f);
                float hs = 1f + 0.10f * Mathf.Sin(_hudMoneyPop * Mathf.PI);
                _moneyText.rectTransform.localScale = new Vector3(hs, hs, 1f);
                if (_hudMoneyPop <= 0f) _moneyText.rectTransform.localScale = Vector3.one;
            }
            UpdateEntryAnimation();
            UpdateFlyTokens();
            UpdateKeyAnimation();
            UpdateKeyFlight();
            if (SuppressEndingAutoStartForTests) TryStartKeyPresentation();
            LockInputs();
            UpdateDropButtonState();
        }
        /// <summary>
        /// Tab 快捷键（开关）：面板未开（且允许）→ 打开共享面板并定位「打开娃娃」Tab；面板已开（无论当前是「打开娃娃」还是「能力强化」）→ 关闭面板；不再切换 Tab。
        /// 仅进行中（_started）且非暂停、非大门开启序列、非 GachaStage、无 confirm/collection/help/audio/victory/settings/藏品详情 等可阻塞弹层时生效；
        /// 开始页/暂停/大门/其它弹层/gacha 打开时忽略；自由区、抓取区、通关后都可用。Esc/关闭按钮仍按原逻辑关闭面板。
        /// </summary>
        public void HandleTabShortcut()
        {
            if (_boxShopModal == null || !_started || _paused || _gateSequence || IsOpeningActive || IsClawTutorialActive) return;
            if (_gachaStage != null && _gachaStage.IsOpen) return;
            if (Active(_confirmModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_victoryModal) || Active(_settingsModal)) return;
            if (_collectionDetail != null && _collectionDetail.IsOpen) return;
            if (Active(_boxShopModal)) { SetBoxShopOpen(false); return; }
            SetBoxShopOpen(true, 0);
        }
        /// <summary>
        /// ESC 键（真实键盘与验收脚本共用）：按弹层优先级关闭最上层，否则暂停/继续。
        /// 顺序：藏品详情 → 重置确认 → 开盒/商店面板 → 音效设置 → 操作说明 → 图鉴 → 开始页设置 → 胜利结算 → 暂停/继续。
        /// 嵌套层级：音效设置盖在最上；操作说明关闭后回它打开前的面板（暂停或设置）；开始页 ESC：音效设置 → 操作说明 → 设置 → 无操作；
        /// 大门开启序列（_gateSequence）期间忽略 ESC；胜利结算打开时 ESC 可关（继续收集）。
        /// </summary>
        public void HandleEscape()
        {
            if (_gateSequence || IsEndingActive) return;
            if (IsClawTutorialActive) return; // 教学必须点「下一步 / 知道了 / 再看一遍」，ESC 不关闭也不暂停
            if (IsOpeningActive) { if (_opening != null) _opening.Skip(); return; }
            if (_resolutionDropdownOpen) { CloseResolutionDropdown(true); return; }
            if (_collectionDetail != null && _collectionDetail.IsOpen) _collectionDetail.Hide();
            else if (Active(_confirmModal)) CancelConfirmation();
            else if (Active(_boxShopModal)) SetBoxShopOpen(false);
            else if (Active(_audioModal)) CloseAudioSettings();
            else if (Active(_helpModal)) SetHelpOpen(false);
            else if (Active(_collectionModal)) SetCollectionOpen(false);
            else if (Active(_settingsModal)) SetSettingsOpen(false);
            else if (Active(_victoryModal)) { _victoryModal.SetActive(false); LockInputs(); }
            else if (_started) { if (_paused) ResumeGame(); else PauseGame(); }
        }
        private static bool Active(GameObject go) => go != null && go.activeSelf;
        private void LockInputs()
        {
            bool locked = !_started || _paused || !_clawMode || _gateSequence || IsClawTutorialActive || Active(_boxShopModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_victoryModal) || Active(_confirmModal) || Active(_settingsModal) || (_gachaStage != null && _gachaStage.IsOpen);
            if (_crane != null) _crane.SetInputLocked(locked);
            if (_cameraCtrl != null) _cameraCtrl.SetInputLocked(locked);
            if (locked && _joystick != null && _joystick.Direction != Vector2.zero) _joystick.ResetInput();
        }
        private void UpdateSafeArea()
        {
            if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            _safeRoot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _safeRoot.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _safeRoot.offsetMin = _safeRoot.offsetMax = Vector2.zero;
            _lastSafeArea = safe; _lastScreen = new Vector2Int(Screen.width, Screen.height);
        }
        /// <summary>
        /// 用锚点保持实际比例，轨道的圆角遮罩同时裁切填充和高光。
        /// </summary>
        private void UpdateGoalFill(float progress)
        {
            if (_escapeFill == null) return;
            progress = Mathf.Clamp01(progress);
            bool show = progress > 0f;
            if (_escapeFill.gameObject.activeSelf != show) _escapeFill.gameObject.SetActive(show);
            if (!show) return;
            GalleryUI.Place(_escapeFill.rectTransform, 0f, 0f, progress, 1f);
        }
        private void PulseScreenFade() { if (this != null) FlashScreen(); }
        /// <summary>配表热重载后刷新 UI 缓存：重建商店行；活动中的图鉴/HUD 用新目录重算；不重启 Play。</summary>
        public void RefreshAfterConfigHotReload()
        {
            if (_store == null) return;
            if (_collectionDetail != null && _collectionDetail.IsOpen) _collectionDetail.Hide();
            if (_shopContent != null)
            {
                GalleryUI.Clear(_shopContent);
                _shopRows.Clear();
            }
            RefreshBrandVisuals();
            if (_startTagline != null) _startTagline.text = CollectibleDatabase.GoalTagline;
            RefreshHUD();
            if (Active(_boxShopModal) && _boxShopTab == 1)
            {
                EnsureShopContent();
                RefreshShopContentInPlace();
            }
        }
        public void RefreshHUD()
        {
            CandyScreenFx.OnPulse = PulseScreenFade;
            if (_store == null) return;
            var state = _store.State;
            if (_moneyText != null) _moneyText.text = CollectibleDatabase.FormatMoney(state.money);
            bool hideGoal = IsFreeMode || IsEndingActive;
            if (_goalTargetPanel != null && _goalTargetPanel.activeSelf == hideGoal) _goalTargetPanel.SetActive(!hideGoal);
            if (_goalShadowPanel != null && _goalShadowPanel.activeSelf == hideGoal) _goalShadowPanel.SetActive(!hideGoal);
            if (hideGoal)
            {
                UpdateGoalFill(0f);
            }
            else
            {
                long goalMoney = CollectibleDatabase.GoalMoney;
                double progress = Math.Max(0d, Math.Min(1d, (double)state.money / goalMoney));
                // 最后一元到手前不能因显示精度提前报达标。
                double percent = progress >= 1d ? 100d : Math.Min(99.99d, progress * 100d);
                if (_escapePctText != null) _escapePctText.text = $"逃离目标 {CollectibleDatabase.FormatMoney(goalMoney)}  ·  {percent:F2}%";
                UpdateGoalFill((float)progress);
            }
            RefreshStartButtonLabel();
            // 顶栏不再有「目标达成 · 开启金库」按钮；达标后改为钥匙飞入左下 KeyBadge（见 UpdateKeyFlight / TryStartKeyPresentation）。
            // 钥匙持有条件：money≥1亿 且未 escaped；未达标/通关/重开后隐藏并复位 _keyShown。
            bool hasKey = state.money >= CollectibleDatabase.GoalMoney && !state.escaped;
            if (!hasKey) { _keyShown = false; CancelKeyFlight(); }
            RefreshHudChrome();
            int pending = state.dollStash.Count;
            _pendingDolls = pending;
            bool hasDolls = pending > 0;
            // 票面极简：娃娃图标 + 「× N」+ 下方「稀有娃娃 × a　珍品娃娃 × b」计数行（空仓也显示 ×0）；徽标仍按有无待开启显隐。
            if (_stashCount != null)
            {
                string stashText = "× " + pending;
                if (_stashCount.text != stashText) _stashCount.text = stashText;
                if (!_stashCount.gameObject.activeSelf) _stashCount.gameObject.SetActive(true);
            }
            if (_rareCountText != null || _treasureCountText != null)
            {
                int rareN = 0, treasureN = 0;
                if (state.dollStash != null) foreach (var sd in state.dollStash) { if (sd == null) continue; if (sd.tier == 1) rareN++; else if (sd.tier >= 2) treasureN++; }
                if (_rareCountText != null) { string rt = "稀有娃娃 × " + rareN; if (_rareCountText.text != rt) _rareCountText.text = rt; }
                if (_treasureCountText != null) { string tt = "珍品娃娃 × " + treasureN; if (_treasureCountText.text != tt) _treasureCountText.text = tt; }
            }
            // 保底提示已按用户要求从界面移除（5★/6★ 保底机制与计数仍由 GameStore 在抽卡时维护，不在任何界面显示）。
            if (_feverText != null) _feverText.text = $"幸运加成剩余 {state.feverCharges} 抽";
            if (_feverBadge != null) _feverBadge.SetActive(state.feverCharges > 0);
            // 音量标签/滑条由嵌套 AudioSettingsModal 负责（见 SyncAudioFromEngine / OnAudioVolumeChanged），这里不再更新旧开关文案。
            // 暂停菜单「图鉴」按钮：中文标签用快乐体、数量（N/48）用 Noto 粗体（两节点并排）。
            if (_collectionCount != null) _collectionCount.text = $"{_store.UnlockedCollectionCount}/{CollectibleDatabase.AllItems.Count}";
            if (_boxBadgeText != null) _boxBadgeText.text = pending.ToString();
            if (_boxBadgeBg != null) _boxBadgeBg.gameObject.SetActive(hasDolls);
            // 单抽/十连/全开：自由区与抓取区都可用（不再要求 _clawMode）；空仓、暂停、大门序列时全部禁用并明显变暗。
            // 十连需要仓库至少有 10 只：pending<10 时禁用+变暗，pending>=10 恢复亮/可点；单抽/全开在 pending>=1 时可用。
            bool available = pending > 0 && _started && !_paused && !_gateSequence;
            bool canTen = available && pending >= 10;
            ApplyOpenButtonState(_open1, _open1Group, available);
            ApplyOpenButtonState(_open10, _open10Group, canTen);
            ApplyOpenButtonState(_open100, _open100Group, available);
            StyleOpenButtons(available, canTen);
            if (_qualityText != null || _recentText != null)
            {
                int q0 = 0, q1 = 0, q2 = 0;
                if (_store != null)
                {
                    var stash = _store.State.dollStash;
                    if (stash != null) foreach (var sd in stash) { if (sd == null) continue; int t = Mathf.Clamp(sd.tier, 0, 2); if (t == 1) q1++; else if (t == 2) q2++; else q0++; }
                }
                if (_qualityText != null) _qualityText.text = $"在仓品质 · 普通×{q0} 优质×{q1} 稀有×{q2}";
                if (_recentText != null) _recentText.text = string.IsNullOrEmpty(LastCollectTitle) ? "最近获得：还没有入仓记录" : "最近获得：" + LastCollectTitle;
            }
            // 十连不足提示不再常驻：默认隐藏，仅悬停禁用十连按钮时由 TenHoverTip 显示；按钮恢复可用/离开面板即收起。
            if (_tenHoverTip != null && !_tenHoverTip.CanShow) _tenHoverTip.HideTip();
            if (Active(_boxShopModal) && _boxShopTab == 1) RefreshShopContentInPlace();
            if (Active(_collectionModal)) RebuildCollectionContent();
            RefreshEntryVisual();
        }
        /// <summary>开盒按钮可用/禁用态：interactable + CanvasGroup alpha（禁用 0.45 明显变暗，可用 1 恢复）；返回可用态。</summary>
        private static bool ApplyOpenButtonState(Button button, CanvasGroup group, bool enabled)
        {
            if (button != null) button.interactable = enabled;
            // 禁用态整体置暗 0.74；组 interactable/blocksRaycasts 保持 true（仅 Button.interactable=false），确保真实鼠标悬停仍能触发提示气泡。
            if (group != null) { group.alpha = enabled ? 1f : 0.74f; group.interactable = true; group.blocksRaycasts = true; }
            return enabled;
        }
        /// <summary>开盒三按钮动态主焦点：库存≥10 十连=主按钮（草莓红）；1–9 只 全开=主按钮；空仓全为弱态。禁用按钮文字转深可可保持可读。</summary>
        private void StyleOpenButtons(bool available, bool canTen)
        {
            // 红主逻辑（用户反馈）：全开只要可用就红主；十连可买时也红主（≥10 十连+全开双红）；单抽始终幽灵；禁用统一粉底+深可可字、无描边。
            Color ghost = GalleryUI.A(GalleryUI.Cream, 0.92f);
            StyleOpenButton(_open1, available, available ? ghost : GalleryUI.PinkMid, available ? GalleryUI.Cocoa : GalleryUI.Cocoa);
            StyleOpenButton(_open10, canTen, canTen ? GalleryUI.Strawberry : GalleryUI.PinkMid, canTen ? GalleryUI.CreamWhite : GalleryUI.Cocoa);
            StyleOpenButton(_open100, available, available ? GalleryUI.Strawberry : GalleryUI.PinkMid, available ? GalleryUI.CreamWhite : GalleryUI.Cocoa);
            // 禁用态去掉描边/边框：单抽描边仅可用时显示；全开红主/禁用均不显示描边。
            if (_open1Border != null) _open1Border.gameObject.SetActive(available);
            if (_open100Border != null) _open100Border.gameObject.SetActive(false);
        }
        private static void StyleOpenButton(Button button, bool enabled, Color background, Color labelColor)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>(); if (image != null) image.color = background;
            var label = button.GetComponentInChildren<TMP_Text>(true); if (label != null) label.color = labelColor;
        }
        public void OpenGacha(int count)
        {
            // 自由区也能开盒/抽卡（去掉 _clawMode 限制）；大门开启序列/暂停/其他弹层时拒绝。
            if (!_started || _paused || _gateSequence || IsClawTutorialActive || _gachaStage == null || Active(_confirmModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_victoryModal)) return;
            int pendingNow = _store != null ? _store.State.dollStash.Count : 0;
            if (count <= 0) return;
            // 十连门槛：不足 10 只时十连按钮禁用+变暗，真实点击不会触发；即使直接调用 OpenGacha(10) 也不放行（含空仓，直接忽略不弹错）。
            // （全开传的是当前 pending：pending 恰为 10 时与十连同样满足 ≥10；pending<10 时传的是实际数量，不走十连门槛。）
            if (count == 10 && pendingNow < 10) return;
            if (pendingNow <= 0)
            {
                ShowToast("还没有娃娃，先去抓一只", GalleryUI.Mint);
                return;
            }
            // 从双 Tab 面板的开盒按钮进入：先收起面板，再走既有全屏抽卡舞台。
            if (Active(_boxShopModal)) SetBoxShopOpen(false);
            if (_gachaStage.OpenBatch(count))
            {
                ProceduralAudioEngine.Instance?.PlayClick();
                // 抽卡全屏舞台盖在游戏HUD上；入仓toast不能让“欢迎”之类盖住出货横幅。
                if (_toastRoot != null) _toastRoot.gameObject.SetActive(false);
                LockInputs();
            }
            else if (!_gachaStage.IsOpen) ShowToast("还没有娃娃，先去抓一只", GalleryUI.Mint);
        }
        /// <summary>全屏奶油/浅粉柔光淡出（B6 转场）：不拦截点击、不改任何弹层 active 语义；峰值 α0.26、约 0.14s 淡出。</summary>
        private void EnsureScreenFade()
        {
            if (_screenFade != null || _canvasRoot == null) return;
            var sf = GalleryUI.Panel(_canvasRoot, "ScreenFade", new Color(1f, 0.965f, 0.94f, 0f));
            sf.sprite = null; sf.type = Image.Type.Simple; sf.raycastTarget = false;
            GalleryUI.Stretch(sf.rectTransform);
            _screenFade = sf;
        }
        private void FlashScreen()
        {
            EnsureScreenFade();
            if (_screenFade == null) return;
            _screenFade.color = new Color(1f, 0.965f, 0.94f, 0.26f);
            _screenFadeAlpha = 1f;
        }
        /// <summary>BGM 场景跟随界面：0 Off / 1 Title / 2 Roam / 3 Claw / 4 Gacha（引擎未升级时 UISound 自动静默）。</summary>
        private void RefreshBgm()
        {
            if (!_started) UISound.Bgm(1);
            else if (_gachaStage != null && _gachaStage.IsOpen) UISound.Bgm(4);
            else if (_clawMode) UISound.Bgm(3);
            else UISound.Bgm(2);
        }
        private void OnStageClosed()
        {
            if (IsEndingActive) return;
            RefreshBgm(); FlashScreen();
            RefreshHUD(); LockInputs();
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
            TryStartEndingSequence(); // 收钱离场关闭舞台后才检查结尾（开盒/翻牌期间不抢触发）
        }
        /// <summary>开局标题页：仅由 GameBootstrap 调用；测试中直接 Initialize 的 HUD 默认已开始。</summary>
        public void ShowStartScreen()
        {
            if (_menuRoot == null || _startMenu == null) return;
            _started = false; _paused = false; _clawMode = false; _gateSequence = false;
            UISound.Bgm(1); FlashScreen();
            CancelKeyFlight();
            if (!_menuOwnsTimeScale) { _timeScaleBeforeMenu = Time.timeScale; _menuOwnsTimeScale = true; }
            Time.timeScale = 0f;
            CloseTransientOverlays();
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            _menuRoot.gameObject.SetActive(true);
            _startMenu.SetActive(true);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            RefreshHUD(); // started=false → 开盒按钮全部禁用+变暗（available 含 started）
            SetStartButtonsInteractable(true);
            LockInputs();
        }
        /// <summary>
        /// 由 GameFlow 在离开开始页/退出操控台时调用：自由区保留顶栏（资金/进度/幸运）、右下入口、FlyTokens 与 KeyBadge，
        /// 只隐藏抓取专用控件 MovementDock（WASD 摇杆）与 DropDock（下爪/空格/状态）；显示 RoamRoot 准星与交互提示。
        /// </summary>
        public void EnterFreeRoam()
        {
            _started = true; _paused = false; _clawMode = false; _gateSequence = false;
            if (_clawTutorial != null) { _clawTutorial.Cancel(); _clawTutorial = null; }
            UISound.Bgm(2); FlashScreen();
            CloseTransientOverlays();
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(true);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            RefreshHudChrome();
            LockInputs(); RefreshHUD();
        }
        /// <summary>由 GameFlow 按 F 接管操控台后调用：显示抓取 HUD（含摇杆/下爪），隐藏自由区准星与提示。</summary>
        public void EnterClawMode()
        {
            _started = true; _paused = false; _clawMode = true; _gateSequence = false;
            if (_settingsModal != null) _settingsModal.SetActive(false);
            SetStartButtonsInteractable(true);
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
            RefreshHudChrome();
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
        }
        /// <summary>
        /// 第一次按 F 进入操控台时创建三步教学；已看过的存档（clawTutorialSeen=true）直接返回 false。
        /// 点击「知道了」才写入已看标记；「再看一遍」在层内从第 1 步重新播放。
        /// </summary>
        public bool TryShowClawTutorial()
        {
            if (_store == null || _store.State.clawTutorialSeen) return false;
            if (IsClawTutorialActive) return true;
            if (!_clawMode || _canvasRoot == null || _movementDock == null || _dropButton == null || _boxEntryRt == null) return false;
            var go = new GameObject("ConsoleTutorial", typeof(RectTransform));
            go.transform.SetParent(_canvasRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tutorial = go.AddComponent<ConsoleTutorialUI>();
            _clawTutorial = tutorial;
            tutorial.Begin(_canvasRoot,
                _movementDock.transform as RectTransform,
                _dropButton.transform as RectTransform,
                _boxEntryRt,
                OnClawTutorialClosed);
            if (_dropButton != null) _dropButton.interactable = false;
            LockInputs();
            return true;
        }
        private void OnClawTutorialClosed(bool completed)
        {
            _clawTutorial = null;
            if (completed && _store != null) _store.MarkClawTutorialSeen();
            _shownCraneState = (CraneState)(-1);
            _shownOverChute = false;
            LockInputs();
            UpdateDropButtonState();
        }
        /// <summary>
        /// 自由区交互提示：null/空 = 默认「F  接管操控台」；有钥匙靠近大门时 GameFlow 传「F  用钥匙打开大门」。
        /// 显示条件：_roamRoot 激活、非暂停、无阻塞弹层、不在大门开启序列。
        /// </summary>
        public void SetRoamPrompt(bool visible, string text = null)
        {
            if (_roamPrompt == null) return;
            if (_roamPromptText != null) _roamPromptText.text = string.IsNullOrEmpty(text) ? "F  接管操控台" : text;
            bool show = visible && !_gateSequence && _roamRoot != null && _roamRoot.gameObject.activeSelf && !_paused && !IsBlockingOverlayOpen;
            if (_roamPrompt.activeSelf != show) _roamPrompt.SetActive(show);
        }
        public void BeginGame() { if (!_started) StartGameFromMenu(); }
        private void StartGameFromMenu()
        {
            if (OpeningSequenceUI.ShouldPlay(_store))
            {
                StartOpeningSequence();
                return;
            }
            _started = true; _paused = false; _clawMode = true; _gateSequence = false;
            UISound.Bgm(3); FlashScreen();
            RestoreMenuTimeScale();
            if (_settingsModal != null) _settingsModal.SetActive(false);
            if (_helpModal != null) _helpModal.SetActive(false);
            if (_audioModal != null) _audioModal.SetActive(false);
            SetStartButtonsInteractable(true);
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
            RefreshHudChrome();
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
            UISound.Start(); FlashScreen();
        }
        private void StartOpeningSequence()
        {
            _started = true; _paused = false; _clawMode = false; _gateSequence = false;
            RestoreMenuTimeScale();
            if (_settingsModal != null) _settingsModal.SetActive(false);
            if (_helpModal != null) _helpModal.SetActive(false);
            if (_audioModal != null) _audioModal.SetActive(false);
            SetStartButtonsInteractable(true);
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(false);
            RefreshHudChrome(); LockInputs(); RefreshHUD();
            OpeningSequenceUI.MarkSeen();
            GameBootstrap.Instance?.Flow?.BeginOpening();
            _opening = _canvasRoot.gameObject.AddComponent<OpeningSequenceUI>();
            _opening.Begin(_canvasRoot, OnOpeningFinished);
            UISound.Bgm(2);
        }
        private void OnOpeningFinished()
        {
            var seq = _opening; _opening = null;
            if (seq != null) Destroy(seq);
            GameBootstrap.Instance?.Flow?.CompleteOpening();
        }
        public void PauseGame()
        {
            if (IsOpeningActive || IsClawTutorialActive || !_started || _paused || _gateSequence || Active(_confirmModal) || Active(_boxShopModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_settingsModal) || Active(_victoryModal) || (_gachaStage != null && _gachaStage.IsOpen)) return;
            _paused = true;
            _timeScaleBeforeMenu = Time.timeScale;
            _menuOwnsTimeScale = true;
            Time.timeScale = 0f;
            ProceduralAudioEngine.Instance?.SetMotorHum(0f);
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(true);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_collectionModal != null) _collectionModal.SetActive(false);
            if (_helpModal != null) _helpModal.SetActive(false);
            if (_audioModal != null) _audioModal.SetActive(false);
            if (_collectionDetail != null) _collectionDetail.Hide();
            if (_pauseMenu != null) _pauseMenu.SetActive(true);
            // 每次打开暂停菜单都把嵌套音效面板的滑条/标签同步到引擎当前 MasterVolume（引擎负责持久化，可能被外部改变）。
            SyncAudioFromEngine();
            RefreshHUD();
            LockInputs();
        }
        public void ResumeGame()
        {
            if (!_paused) return;
            _paused = false;
            RestoreMenuTimeScale();
            if (_collectionDetail != null) _collectionDetail.Hide();
            if (_collectionModal != null) _collectionModal.SetActive(false);
            if (_helpModal != null) _helpModal.SetActive(false);
            if (_audioModal != null) _audioModal.SetActive(false);
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            CandyScreenFx.Pulse(); // 暂停/嵌套面板关闭：柔光淡出（不延迟隐藏）
            if (_clawMode)
            {
                if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
                if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            }
            else
            {
                // 自由区恢复：顶栏/入口/钥匙槽（SafeArea）与 RoamRoot 都显示，抓取控件仍隐藏（由 RefreshHudChrome 控制）。
                if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
                if (_roamRoot != null) _roamRoot.gameObject.SetActive(true);
                if (_roamPrompt != null) _roamPrompt.SetActive(false);
            }
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
            RefreshHudChrome();
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
        }
        /// <summary>收起所有临时弹层（开始页/进自由区/暂停时调用），不改变暂停/时间倍率。</summary>
        private void CloseTransientOverlays()
        {
            if (_boxShopModal != null) _boxShopModal.SetActive(false);
            if (_collectionModal != null) _collectionModal.SetActive(false);
            if (_helpModal != null) _helpModal.SetActive(false);
            if (_audioModal != null) _audioModal.SetActive(false);
            if (_settingsModal != null) _settingsModal.SetActive(false);
            SetStartButtonsInteractable(true);
            if (_confirmModal != null) _confirmModal.SetActive(false);
            if (_confirmAction != null) _confirmAction = null;
            if (_collectionDetail != null) _collectionDetail.Hide();
            ClearFlyTokens();
            _entryPulse = 0f;
        }
        private void RestoreMenuTimeScale()
        {
            if (!_menuOwnsTimeScale) return;
            Time.timeScale = _timeScaleBeforeMenu > 0f ? _timeScaleBeforeMenu : 1f;
            _menuOwnsTimeScale = false;
        }
        private void RestartFromMenu()
        {
            if (_paused) ResumeGame();
            RequestReset();
        }
        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void UpdateDropButtonState()
        {
            if (_dropButton == null || _dropLabel == null || _crane == null) return;
            if (IsClawTutorialActive) { _dropButton.interactable = false; return; }
            CraneState state = _crane.CurrentState;
            bool overChute = state == CraneState.Idle && _crane.IsOverChute;
            if (state == _shownCraneState && overChute == _shownOverChute) return;
            _shownCraneState = state; _shownOverChute = overChute;
            string label; Color background; Color labelColor; bool interactable = true; bool showKey = false;
            if (overChute)
            {
                // 出口禁夹：爪在出口禁夹区上方时按钮深草莓警示并禁用，离开后自动恢复「下爪」；空格由 CraneController 拒绝。
                label = "出口禁夹"; background = GalleryUI.StrawberryDeep; labelColor = GalleryUI.CreamWhite; interactable = false; showKey = false;
            }
            else
            {
                switch (state)
                {
                    case CraneState.Descending:
                        label = "停止"; background = GalleryUI.Butter; labelColor = GalleryUI.Cocoa; showKey = true; break;
                    case CraneState.Closing:
                        label = "夹紧中"; background = GalleryUI.PinkMid; labelColor = GalleryUI.CocoaSoft; interactable = false; break;
                    case CraneState.Ascending:
                        label = "上升中"; background = GalleryUI.PinkMid; labelColor = GalleryUI.CocoaSoft; interactable = false; break;
                    case CraneState.ReturningToChute:
                        label = "送往出口"; background = GalleryUI.PinkMid; labelColor = GalleryUI.CocoaSoft; interactable = false; break;
                    case CraneState.Releasing:
                        label = "放下中"; background = GalleryUI.Mint; labelColor = GalleryUI.Cocoa; interactable = false; break;
                    default:
                        label = "下爪"; background = GalleryUI.Strawberry; labelColor = GalleryUI.CreamWhite; showKey = true; break;
                }
            }
            _dropLabel.text = label;
            _dropLabel.color = labelColor;
            var image = _dropButton.GetComponent<Image>();
            if (image != null) image.color = background;
            _dropButton.interactable = interactable;
            if (_dropKeyCap != null) _dropKeyCap.SetActive(showKey);
            bool lightCap = state == CraneState.Idle && !overChute;
            if (_dropKeyCapImage != null) _dropKeyCapImage.color = lightCap ? GalleryUI.A(GalleryUI.CreamWhite, 0.26f) : GalleryUI.A(GalleryUI.Cocoa, 0.16f);
            if (_dropKeyHint != null) _dropKeyHint.color = lightCap ? GalleryUI.A(GalleryUI.CreamWhite, 0.94f) : GalleryUI.A(GalleryUI.Cocoa, 0.80f);
            if (_status != null) _status.gameObject.SetActive(false);
        }
        private void OnReceipt(long earned, bool crit)
        {
            RefreshHUD();
            _hudMoneyPop = 1f;
            // 达标提示改由钥匙飞入完成时一次性弹出（见 CompleteKeyPresentation）；这里不再提示旧的「开启金库」按钮。
        }
        /// <summary>打开/关闭共享双 Tab 面板；open 时可指定定位 Tab（0 开盒 / 1 商店）。</summary>
        private void SetBoxShopOpen(bool open, int tab = 0)
        {
            if (_boxShopModal == null) return;
            if (open)
            {
                // 开盒/商店在自由区与抓取区都可用（去掉 _clawMode 限制）；大门开启序列/暂停/其他弹层时拒绝。
                if (!_started || _paused || _gateSequence || IsClawTutorialActive || (_gachaStage != null && _gachaStage.IsOpen) || Active(_confirmModal) || Active(_collectionModal) || Active(_victoryModal) || Active(_helpModal) || Active(_audioModal)) return;
                if (_collectionDetail != null) _collectionDetail.Hide();
                _boxShopModal.SetActive(true);
                SetBoxShopTab(tab);
                // 面板打开时 Toast 移到屏幕底部安全区（面板下沿外）：不遮 Tab、不遮可用余额/商店内容。
                if (_toastRoot != null) GalleryUI.Place(_toastRoot, 0.28f, 0.020f, 0.72f, 0.122f);
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else
            {
                if (_boxShopModal.activeSelf) _boxShopModal.SetActive(false);
                UISound.ButtonBack(); FlashScreen();
                if (_toastRoot != null) GalleryUI.Place(_toastRoot, 0.27f, 0.78f, 0.73f, 0.88f);
            }
            LockInputs();
        }
        /// <summary>切换双 Tab 面板：0 开盒 / 1 商店；商店沿用原有强化商店内容。</summary>
        private void SetBoxShopTab(int tab)
        {
            _boxShopTab = Mathf.Clamp(tab, 0, 1);
            if (_openTabContent != null) _openTabContent.gameObject.SetActive(_boxShopTab == 0);
            if (_shopTabContent != null) _shopTabContent.gameObject.SetActive(_boxShopTab == 1);
            StyleTab(_tabOpenButton, _tabOpenText, _boxShopTab == 0);
            StyleTab(_tabShopButton, _tabShopText, _boxShopTab == 1);
            if (_boxShopTab == 1)
            {
                // 商店行只构建一次：首次打开（或内容缺失）才 Rebuild；之后切回商店 Tab 也仅原地刷新并保留滚动位置。
                bool builtNow = EnsureShopContent();
                RefreshShopContentInPlace();
                if (builtNow && _shopScroll != null) _shopScroll.verticalNormalizedPosition = 1f;
            }
            else RefreshHUD();
        }
        private static void StyleTab(Button button, TMP_Text label, bool selected)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = selected ? GalleryUI.Strawberry : GalleryUI.PinkSoft;
            if (label != null) label.color = selected ? GalleryUI.CreamWhite : GalleryUI.CocoaSoft;
            var mark = button.transform.Find("TabMark");
            if (mark != null) mark.gameObject.SetActive(selected);
        }
        /// <summary>由暂停菜单打开图鉴：暂停菜单留在下层，timeScale 保持 0；关闭后回到暂停菜单。</summary>
        private void SetCollectionOpen(bool open)
        {
            if (_collectionModal == null) return;
            if (open)
            {
                if (!_paused || (_gachaStage != null && _gachaStage.IsOpen) || Active(_boxShopModal) || Active(_helpModal) || Active(_audioModal)) return;
                if (_collectionDetail != null) _collectionDetail.Hide();
                _collectionModal.SetActive(true);
                RebuildCollectionContent();
                if (_collectionScroll != null) _collectionScroll.verticalNormalizedPosition = 1;
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else
            {
                if (_collectionDetail != null) _collectionDetail.Hide();
                if (_collectionModal.activeSelf) { _collectionModal.SetActive(false); CandyScreenFx.Pulse(); }
            }
            LockInputs();
        }
        private void ShowCollectibleDetail(CollectibleDef item)
        {
            if (item == null || _store == null || _collectionDetail == null) return;
            var record = _store.GetCollectionRecord(item.id);
            _collectionDetail.ShowCollectible(item, record != null, record);
        }
        /// <summary>
        /// 供 GameFlow 在「大门开启动画播完」后调用：公开化的原 TriggerEscapeVictory。
        /// MarkEscaped → PlayVictory → 填充结算 stats → 显示胜利结算 modal → _gateSequence=false → RefreshHUD；
        /// 钥匙/提示随 escaped 隐藏；结算沿用现有「成功逃离娃娃屋！」+ 继续收集。
        /// </summary>
        public void ShowEscapeVictory()
        {
            _gateSequence = false;
            if (_store == null || _store.State.money < CollectibleDatabase.GoalMoney || _store.State.escaped) { RefreshHUD(); return; }
            _store.MarkEscaped(); ProceduralAudioEngine.Instance?.PlayVictory();
            var s = _store.State;
            _victoryStats.text =
                $"<color=#8C7169>累计成交</color>   {CollectibleDatabase.FormatMoney(s.totalEarned)}\n" +
                $"<color=#8C7169>收藏旅程</color>   {Mathf.FloorToInt(s.playTimeSeconds / 60)} 分 {Mathf.FloorToInt(s.playTimeSeconds % 60)} 秒\n" +
                $"<color=#8C7169>抓获</color> {s.totalCaught:N0} 只    <color=#8C7169>开启</color> {s.totalOpened:N0} 件\n\n" +
                $"<color=#8C7169>最高单件</color>\n<size=112%><color=#4B3630>{s.bestPullName}</color></size>\n<size=132%><color=#C43A50>{CollectibleDatabase.FormatMoney(s.bestPullPrice)}</color></size>";
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            CancelKeyFlight();
            _keyShown = false;
            _victoryModal.SetActive(true);
            RefreshHUD();
            LockInputs();
        }
        /// <summary>
        /// 供 GameFlow 在自由区有钥匙靠近大门按 F 时调用：进入大门开启序列。
        /// 隐藏 RoamPrompt/EntryDock/KeyBadge、收起开盒/商店/图鉴等弹层；IsBlockingOverlayOpen 含它；
        /// HandleEscape 直接忽略；PauseGame/SetBoxShopOpen/OpenGacha/SetRoamPrompt 守卫；不暂停、不改 timeScale。
        /// </summary>
        public void BeginGateOpenSequence()
        {
            if (_gateSequence) return;
            _gateSequence = true;
            CloseTransientOverlays();
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            CancelKeyFlight();
            RefreshHudChrome();
            RefreshHUD();
            LockInputs();
        }
        /// <summary>HUD 常驻部件的显示规则（自由区/抓取区共用）：摇杆/下爪仅抓取区；入口/钥匙槽由大门序列隐藏；KeyBadge 仅达标并已展示。</summary>
        private void RefreshHudChrome()
        {
            bool gate = _gateSequence;
            bool showClawControls = _clawMode && !gate;
            if (_movementDock != null && _movementDock.activeSelf != showClawControls) _movementDock.SetActive(showClawControls);
            if (_dropDock != null && _dropDock.activeSelf != showClawControls) _dropDock.SetActive(showClawControls);
            if (_entryDock != null && _entryDock.gameObject.activeSelf != !gate) _entryDock.gameObject.SetActive(!gate);
            bool hasKey = _store != null && _store.State.money >= CollectibleDatabase.GoalMoney && !_store.State.escaped;
            bool showBadge = hasKey && _keyShown && !gate && !_keyFlightActive;
            if (_keyBadge != null && _keyBadge.activeSelf != showBadge) _keyBadge.SetActive(showBadge);
            if (!showBadge)
            {
                _keyBadgePulse = -1f;
                if (_keyBadgeRt != null) _keyBadgeRt.localScale = Vector3.one;
                if (_keyBadgeRing != null) { var rc = _keyBadgeRing.color; rc.a = 0f; _keyBadgeRing.color = rc; _keyBadgeRing.rectTransform.localScale = Vector3.one; }
                if (_keyBadgeGlow != null) { var gc = _keyBadgeGlow.color; gc.a = 0.55f; _keyBadgeGlow.color = gc; }
            }
        }
        /// <summary>达标后等开盒/翻牌/结果页等弹层正常关闭再接管（旧流程：收钱离场后才触发，不跳过翻牌）。</summary>
        private void TryStartEndingSequence()
        {
            if (SuppressEndingAutoStartForTests || IsEndingActive || _store == null) return;
            var state = _store.State;
            if (state.escaped || state.money < CollectibleDatabase.GoalMoney) return;
            if (!_started || _paused || _gateSequence || IsOpeningActive || IsClawTutorialActive) return;
            if (Active(_confirmModal) || Active(_victoryModal) || Active(_boxShopModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_settingsModal)) return;
            if (_collectionDetail != null && _collectionDetail.IsOpen) return;
            if (_gachaStage != null && _gachaStage.IsOpen) return;
            BeginEndingSequence();
        }
        public void BeginEndingSequence()
        {
            if (IsEndingActive || _store == null) return;
            var state = _store.State;
            if (state.escaped || state.money < CollectibleDatabase.GoalMoney) return;
            _gateSequence = true;
            _ending = _canvasRoot.gameObject.AddComponent<EndingSequenceUI>();
            CloseTransientOverlays();
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(false);
            CancelKeyFlight(); _keyShown = false;
            _store.MarkEscaped(); // 立即写入存档：下次启动为自由模式
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_screenFade != null) _screenFade.gameObject.SetActive(false);
            RefreshHUD(); LockInputs();
            GameBootstrap.Instance?.Flow?.BeginEnding();
            Cursor.visible = false;
            UISound.Bgm(0);
            StartCoroutine(PlayEnding());
        }
        private System.Collections.IEnumerator PlayEnding()
        {
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
            _ending.Begin(_canvasRoot, QuitGame);
            yield break;
        }
        private void RefreshStartButtonLabel()
        {
            if (_startGameLabel == null || _store == null) return;
            string source = _store.State.escaped ? "自由模式" : "开始游戏";
            var loc = _startGameLabel.GetComponent<LocalizedText>();
            if (loc != null) { if (loc.SourceText != source) loc.SetSource(source); }
            else if (_startGameLabel.text != source) _startGameLabel.text = source;
        }
        /// <summary>首次达标/读档达标/开卡舞台关闭后：条件满足时开始一次钥匙飞入（只播一次，_keyShown 标记已展示）。</summary>
        private void TryStartKeyPresentation()
        {
            if (_keyFlightActive || _keyShown || _store == null || _keyBadge == null || _keyFlightLayer == null) return;
            if (IsEndingActive) return;
            if (!_started || _paused || _gateSequence) return;
            if (_safeRoot == null || !_safeRoot.gameObject.activeInHierarchy) return;
            if (_gachaStage != null && _gachaStage.IsOpen) return;
            var state = _store.State;
            if (state.money < CollectibleDatabase.GoalMoney || state.escaped) return;
            StartKeyFlight();
        }
        private void StartKeyFlight()
        {
            if (_keyFlightLayer == null || _keyBadgeRt == null || _safeRoot == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform goalRt = _escapePctText != null ? _escapePctText.rectTransform : null;
            Vector3 fromWorld = goalRt != null ? goalRt.TransformPoint(goalRt.rect.center) : _safeRoot.position;
            _keyFlightFrom = _keyFlightLayer.InverseTransformPoint(fromWorld);
            // 落点用锚点几何直接算（KeyBadge 飞行期间处于隐藏态，不依赖其 TransformPoint）：与 SafeArea/KeyFlightLayer 同坐标系。
            _keyFlightTo = new Vector2((_keyBadgeRt.anchorMin.x - 0.5f) * _keyFlightLayer.rect.width + _keyBadgeRt.rect.width * 0.5f,
                                       (_keyBadgeRt.anchorMin.y - 0.5f) * _keyFlightLayer.rect.height + _keyBadgeRt.rect.height * 0.5f);
            _keyFlightActive = true; _keyFlightSwapped = false; _keyFlightAge = 0f;
            _keyFlightDuration = 1.2f;
            var rt = GalleryUI.Node(_keyFlightLayer, "KeyFlightToken");
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(48f, 48f); rt.anchoredPosition = _keyFlightFrom;
            var glow = GalleryUI.Panel(rt, "KeyFlightGlow", GalleryUI.A(GalleryUI.Butter, 0.72f)); glow.sprite = GachaVisualStyle.Disc; glow.type = Image.Type.Simple; glow.raycastTarget = false;
            GalleryUI.Stretch(glow.rectTransform, -16, -16, -16, -16);
            var coin = GalleryUI.Panel(rt, "KeyFlightCoin", GalleryUI.Butter); coin.sprite = GachaVisualStyle.Circle; coin.type = Image.Type.Simple; coin.preserveAspect = true; coin.raycastTarget = false;
            GalleryUI.Stretch(coin.rectTransform, 4, 4, 4, 4);
            var star = GalleryUI.Text(rt, "KeyFlightStar", "★", 20, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(star.rectTransform); star.raycastTarget = false;
            var key = GalleryUI.Panel(rt, "KeyFlightKey", Color.white); key.sprite = GachaVisualStyle.KeyIcon; key.type = Image.Type.Simple; key.preserveAspect = true; key.raycastTarget = false;
            GalleryUI.Stretch(key.rectTransform, -8, -8, -8, -8); key.gameObject.SetActive(false);
            _keyFlightToken = rt; _keyFlightGlow = glow; _keyFlightCoin = coin; _keyFlightStar = star; _keyFlightKey = key;
            RefreshHudChrome(); // 飞行中先隐藏 KeyBadge
        }
        /// <summary>钥匙飞入：从顶栏 Goal 位置沿弧线飞向 KeyBadge；过半时金色星币变为 KeyIcon，落地触发 KeyBadge 弹出/光环/脉冲/音效/Toast（1.2s unscaled）。</summary>
        private void UpdateKeyFlight()
        {
            if (!_keyFlightActive || _keyFlightToken == null) return;
            if (_paused || _gateSequence || (_gachaStage != null && _gachaStage.IsOpen)) return; // 暂停/开卡时冻结
            _keyFlightAge += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(_keyFlightAge / Mathf.Max(0.01f, _keyFlightDuration));
            float u = Mathf.SmoothStep(0f, 1f, t);
            Vector2 c1 = _keyFlightFrom + new Vector2(-36f, 140f);
            Vector2 c2 = _keyFlightTo + new Vector2(-70f, 110f);
            _keyFlightToken.anchoredPosition = CubicBezier(_keyFlightFrom, c1, c2, _keyFlightTo, u);
            _keyFlightToken.localScale = Vector3.one * Mathf.Lerp(1.12f, 0.78f, u);
            _keyFlightToken.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 14f);
            if (!_keyFlightSwapped && t >= 0.5f)
            {
                _keyFlightSwapped = true;
                if (_keyFlightCoin != null) _keyFlightCoin.gameObject.SetActive(false);
                if (_keyFlightStar != null) _keyFlightStar.gameObject.SetActive(false);
                if (_keyFlightKey != null) _keyFlightKey.gameObject.SetActive(true);
            }
            if (t >= 1f) CompleteKeyPresentation(true);
        }
        private void CompleteKeyPresentation(bool playFeedback)
        {
            DestroyKeyFlightToken();
            _keyFlightActive = false;
            bool hasKey = _store != null && _store.State.money >= CollectibleDatabase.GoalMoney && !_store.State.escaped;
            _keyShown = hasKey && !_gateSequence;
            if (_keyShown && playFeedback)
            {
                _keyBadgePulse = 0f;
                ProceduralAudioEngine.Instance?.PlayUpgrade();
                ShowToast(CollectibleDatabase.GoalReachedToast, GalleryUI.Strawberry);
            }
            RefreshHudChrome();
        }
        private void DestroyKeyFlightToken()
        {
            if (_keyFlightToken != null)
            {
                _keyFlightToken.gameObject.SetActive(false);
                _keyFlightToken.SetParent(null, false);
                Destroy(_keyFlightToken.gameObject);
            }
            _keyFlightToken = null; _keyFlightGlow = null; _keyFlightCoin = null; _keyFlightKey = null; _keyFlightStar = null;
            _keyFlightSwapped = false;
        }
        private void CancelKeyFlight()
        {
            if (!_keyFlightActive && _keyFlightToken == null) return;
            DestroyKeyFlightToken();
            _keyFlightActive = false;
        }
        /// <summary>测试/截图用：立即跳过飞入动画并显示钥匙（不播音频/不弹 Toast；仍受 _gateSequence/持有条件约束）。</summary>
        public void SkipKeyFlightImmediate()
        {
            if (_store == null) return;
            DestroyKeyFlightToken();
            _keyFlightActive = false;
            bool hasKey = _store.State.money >= CollectibleDatabase.GoalMoney && !_store.State.escaped;
            _keyShown = hasKey && !_gateSequence;
            _keyBadgePulse = -1f;
            if (_keyBadgeRt != null)
            {
                _keyBadgeRt.localScale = Vector3.one;
                if (_keyBadgeRing != null) { var rc = _keyBadgeRing.color; rc.a = 0f; _keyBadgeRing.color = rc; _keyBadgeRing.rectTransform.localScale = Vector3.one; }
                if (_keyBadgeGlow != null) { var gc = _keyBadgeGlow.color; gc.a = 0.55f; _keyBadgeGlow.color = gc; }
            }
            RefreshHudChrome();
        }
        /// <summary>钥匙落点：KeyBadge 弹出 + 光环扩散 + 柔光脉冲（约 0.6s，unscaled）。</summary>
        private void UpdateKeyAnimation()
        {
            if (_keyBadgePulse < 0f || _keyBadgeRt == null || _keyBadge == null || !_keyBadge.activeInHierarchy) return;
            _keyBadgePulse += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(_keyBadgePulse / 0.6f);
            float pop = Mathf.Sin(t * Mathf.PI);
            _keyBadgeRt.localScale = Vector3.one * (1f + 0.2f * pop);
            if (_keyBadgeRing != null)
            {
                var rc = _keyBadgeRing.color; rc.a = 0.85f * (1f - t); _keyBadgeRing.color = rc;
                _keyBadgeRing.rectTransform.localScale = Vector3.one * (1f + 0.45f * t);
            }
            if (_keyBadgeGlow != null)
            {
                var gc = _keyBadgeGlow.color; gc.a = 0.55f + 0.35f * pop; _keyBadgeGlow.color = gc;
            }
            if (t >= 1f)
            {
                _keyBadgePulse = -1f;
                _keyBadgeRt.localScale = Vector3.one;
                if (_keyBadgeRing != null) { var rc = _keyBadgeRing.color; rc.a = 0f; _keyBadgeRing.color = rc; _keyBadgeRing.rectTransform.localScale = Vector3.one; }
                if (_keyBadgeGlow != null) { var gc = _keyBadgeGlow.color; gc.a = 0.55f; _keyBadgeGlow.color = gc; }
            }
        }
        private void RequestReset()
        {
            if (Active(_confirmModal)) return;
            if (_collectionDetail != null) _collectionDetail.Hide();
            bool keepFreeMode = IsFreeMode;
            _confirmText.text = keepFreeMode
                ? "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，并继续留在自由模式。\n\n确定要重新开始吗？"
                : "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，将从新档继续游戏。\n\n确定要重新开始吗？";
            _confirmAction = () =>
            {
                if (_boxShopModal != null) _boxShopModal.SetActive(false);
                _collectionModal.SetActive(false); _victoryModal.SetActive(false);
                _store.RestartProgress(keepFreeMode); // 只保留图鉴；自由模式重新开始仍保持自由模式
                if (_room != null)
                {
                    _room.SpawnInitialSandpile();
                }
                ShowToast(keepFreeMode ? "自由模式重新开始：资金与强化已重置，图鉴保留" : CollectibleDatabase.RestartToast, GalleryUI.Strawberry);
            };
            _confirmModal.SetActive(true); LockInputs();
        }
        private void CancelConfirmation() { _confirmAction = null; _confirmModal.SetActive(false); LockInputs(); UISound.ButtonBack(); CandyScreenFx.Pulse(); }
        private void ConfirmReset()
        {
            if (!Active(_confirmModal) || _confirmAction == null) return;
            Action action = _confirmAction; _confirmAction = null; _confirmModal.SetActive(false); action(); LockInputs();
        }
        public void ShowToast(string message, Color accent, int tier = 0)
        {
            if (_toastRoot != null && _toastRoot.gameObject.activeInHierarchy && isActiveAndEnabled) StartCoroutine(Toast(message, accent, tier));
        }
        private IEnumerator Toast(string message, Color accent, int tier = 0)
        {
            while (_toastRoot.childCount >= 2)
            {
                var child = _toastRoot.GetChild(0); child.gameObject.SetActive(false); child.SetParent(null, false); Destroy(child.gameObject);
            }
            var notice = BuildNotice(message, accent, tier);
            // 上浮淡入（0.14s）/ 末段淡出（0.16s），总存活仍为 2.6s（不改变自动销毁时序与结构/几何）。
            UnityEngine.CanvasGroup cg = null;
            if (notice != null) { cg = notice.GetComponent<UnityEngine.CanvasGroup>(); if (cg == null) cg = notice.AddComponent<UnityEngine.CanvasGroup>(); cg.alpha = 0f; }
            for (float fi = 0f; notice != null && fi < 0.14f; fi += Time.unscaledDeltaTime) { if (cg != null) cg.alpha = Mathf.Clamp01(fi / 0.14f); yield return null; }
            if (cg != null) cg.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.30f);
            for (float fo = 0f; notice != null && fo < 0.16f; fo += Time.unscaledDeltaTime) { if (cg != null) cg.alpha = 1f - Mathf.Clamp01(fo / 0.16f); yield return null; }
            if (notice != null) { notice.SetActive(false); notice.transform.SetParent(null, false); Destroy(notice); }
        }
        /// <summary>
        /// 高对比实体提示卡：Notice(高58, 不接射线) → NoticeShadow(柔和投影 Cocoa α0.28, 外扩8/下移5, 最底层)
        /// → NoticeFrame(深可可 Pill 边框, Sliced+适配) → NoticeBody(奶油白实底, 四边 inset 2.5 → 露出 2.5px 深边)
        /// → Accent(左侧色条 Pill) + Message(Noto 19 可可字, 原消息不变；Noto 缺字时回退快乐体避免缺字框)。
        /// 在奶油/粉/白/木/暗背景上都有深边+实底+投影，不再与浅色背景糊在一起；全部不接射线。
        /// </summary>
        private GameObject BuildNotice(string message, Color accent, int tier = 0)
        {
            var root = GalleryUI.Node(_toastRoot, "Notice");
            var layout = root.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight = 58f;
            // 优质/稀有入仓提示发光层（普通 tier=0 保持原结构，不新增节点；check-shop 默认提示断言不受影响）。
            if (tier > 0)
            {
                var glow = GalleryUI.ArtLayer(root, "NoticeGlow", GachaVisualStyle.Disc, tier >= 2 ? GalleryUI.A(GalleryUI.Butter, 0.72f) : GalleryUI.A(GalleryUI.Sky, 0.62f), -0.04f, -0.28f, 1.04f, 1.28f);
                glow.raycastTarget = false;
                GalleryUI.Star(root, "NoticeStarL", -0.012f, 0.42f, 0.016f, 0.62f, GalleryUI.A(tier >= 2 ? GalleryUI.Butter : GalleryUI.CreamWhite, 0.96f));
                GalleryUI.Star(root, "NoticeStarR", 0.984f, 0.58f, 1.012f, 0.78f, GalleryUI.A(tier >= 2 ? GalleryUI.StrawberryLight : GalleryUI.Mint, 0.96f));
            }
            var shadow = GalleryUI.Shadow(root, "NoticeShadow", GalleryUI.A(GalleryUI.Cocoa, 0.28f));
            GalleryUI.Stretch(shadow.rectTransform);
            GalleryUI.Expand(shadow.rectTransform, 8f, 5f);
            var frame = GalleryUI.Panel(root, "NoticeFrame", tier >= 2 ? Color.Lerp(GalleryUI.Cocoa, GalleryUI.Strawberry, 0.42f) : tier == 1 ? Color.Lerp(GalleryUI.Cocoa, GalleryUI.Sky, 0.38f) : GalleryUI.Cocoa, false, true);
            GalleryUI.Stretch(frame.rectTransform);
            var bodyColor = tier >= 2 ? Color.Lerp(GalleryUI.CreamWhite, GalleryUI.Butter, 0.16f) : tier == 1 ? Color.Lerp(GalleryUI.CreamWhite, GalleryUI.Sky, 0.12f) : GalleryUI.CreamWhite;
            var body = GalleryUI.Panel(frame.transform, "NoticeBody", bodyColor, false, true);
            GalleryUI.Stretch(body.rectTransform, 2.5f, 2.5f, 2.5f, 2.5f);
            var mark = GalleryUI.Panel(body.transform, "Accent", tier >= 2 ? GalleryUI.Butter : accent, false, true);
            GalleryUI.Place(mark.rectTransform, 0.016f, 0.22f, 0.030f, 0.78f);
            // 提示可能含数量/金额（如「入仓 +2 只」）→ Noto 粗体；优质/稀有加大一号并加深色增强存在感（普通保持 19）。
            var text = GalleryUI.Number(body.transform, "Message", message, tier > 0 ? 21 : 19, tier >= 2 ? Color.Lerp(GalleryUI.Cocoa, GalleryUI.StrawberryDeep, 0.45f) : GalleryUI.Cocoa, TextAlignmentOptions.Center, false);
            GalleryUI.Stretch(text.rectTransform, 32, 4, 24, 4);
            // 字体兜底：Noto 静态子集缺个别汉字（如旧提示里的「去/还/了/战/挑」）时改用快乐体，避免新提示卡上出现缺字框（不改文案）。
            if (text.font != null)
            {
                string parsed = text.GetParsedText();
                bool missing = false;
                for (int i = 0; i < parsed.Length; i++)
                {
                    char c = parsed[i];
                    if (!char.IsWhiteSpace(c) && c != '\u200B' && !text.font.HasCharacter(c, true, false)) { missing = true; break; }
                }
                if (missing && ArcadeFonts.Display != null) { text.font = ArcadeFonts.Display; text.fontStyle = FontStyles.Normal; }
            }
            return root.gameObject;
        }
        /// <summary>诊断/截图预览用：在当前提示层构建一张隐藏的提示卡（不显示、不入 2 条队列），返回 Notice 节点；调用方用完自行 Destroy。</summary>
        public GameObject CreateNoticePreview(string message, Color accent)
        {
            if (_toastRoot == null) return null;
            var notice = BuildNotice(message, accent);
            notice.SetActive(false);
            return notice;
        }
        private static void StyleButton(Button button, Color background, Color labelColor)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = background;
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = labelColor;
        }

        // ============================ 右下角单入口 & 入仓飞入 ============================

        /// <summary>居中锚定的小图标（可复用于入口光晕/星屑/token）。</summary>
        private static Image FlyImage(Transform parent, string name, Sprite sprite, Color color, float size)
        {
            var image = GalleryUI.Panel(parent, name, color);
            image.sprite = sprite; image.type = Image.Type.Simple; image.raycastTarget = false;
            var rt = image.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = Vector2.zero;
            return image;
        }
        private void TriggerEntryPulse(float strength)
        {
            _entryPulse = Mathf.Max(_entryPulse, Mathf.Clamp01(strength));
            RefreshEntryVisual();
        }
        /// <summary>
        /// BoxEntry 常驻态：有待开启 → 奶黄/蜜桃高亮呼吸 + 亮徽标；入仓/到达时脉冲放大、光环扩散，并按最近一批品质变色（仅脉冲期间）：
        /// 普通=光晕 Peach/光环 StrawberryLight/放大 0.12；优质=光晕 Sky/光环 Sky/放大 0.16；稀有=光晕 Strawberry/光环 Butter/放大 0.20 + 外圈 StrawberryLight 扩散。
        /// 脉冲结束（_entryPulse→0）回常驻（Peach/StrawberryLight）；入口只保留礼盒一个（ShopEntry 已合并）。
        /// </summary>
        private void RefreshEntryVisual()
        {
            bool hot = _pendingDolls > 0;
            float breath = hot ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0f;
            float pulse = _entryPulse;
            float hover = _entryHover;
            int pt = _pulseTier;
            bool pulsing = pulse > 0.001f;
            Color glowCol = pulsing && pt == 2 ? GalleryUI.Strawberry : (pulsing && pt == 1 ? GalleryUI.Sky : GalleryUI.Peach);
            Color ringCol = pulsing && pt == 2 ? GalleryUI.Butter : (pulsing && pt == 1 ? GalleryUI.Sky : GalleryUI.StrawberryLight);
            float glowPulse = pt == 2 ? 0.64f : pt == 1 ? 0.56f : 0.48f;
            float scaleGain = pt == 2 ? 0.20f : pt == 1 ? 0.16f : 0.12f;
            if (_boxGlow != null)
                _boxGlow.color = new Color(glowCol.r, glowCol.g, glowCol.b, hot ? Mathf.Clamp01(0.34f + 0.12f * breath + glowPulse * pulse + 0.18f * hover) : 0.26f * hover);
            if (_boxRing != null)
            {
                _boxRing.color = new Color(ringCol.r, ringCol.g, ringCol.b, Mathf.Clamp01((pt == 2 ? 0.92f : 0.82f) * pulse + 0.46f * hover));
                // 待机只轻微外扩（1.22x）；入仓脉冲时回到 1x 再收束（稀有扩得更开）。
                _boxRing.rectTransform.localScale = Vector3.one * (1f + (1f - pulse) * (pt == 2 ? 0.30f : 0.22f) + 0.06f * hover);
            }
            if (_boxRingOuter != null)
            {
                // 稀有多一圈外扩光环（普通/优质/常驻 alpha=0）。
                bool rarePulse = pt == 2 && pulsing;
                _boxRingOuter.color = new Color(GalleryUI.StrawberryLight.r, GalleryUI.StrawberryLight.g, GalleryUI.StrawberryLight.b, rarePulse ? 0.55f * pulse : 0f);
                _boxRingOuter.rectTransform.localScale = Vector3.one * (1f + (1f - pulse) * 0.45f);
            }
            if (_boxEntryRt != null)
            {
                float s = (1f + scaleGain * pulse) * (1f + 0.065f * hover);
                _boxEntryRt.localScale = new Vector3(s, s, 1f);
            }
            if (_boxMedallion != null) _boxMedallion.color = Color.Lerp(hot ? Color.Lerp(GalleryUI.CreamWhite, GalleryUI.Butter, 0.52f + 0.28f * breath) : GalleryUI.CreamWhite, GalleryUI.Butter, 0.18f * hover);
            if (_boxBadgeBg != null) _boxBadgeBg.color = hot ? GalleryUI.Strawberry : GalleryUI.PinkMid;
            if (_boxBadgeText != null) _boxBadgeText.color = hot ? GalleryUI.CreamWhite : GalleryUI.CocoaSoft;
            // 入口标签统一奶油白字（深可可胶囊底上的浅色字；待开启/脉冲只改徽标/图标底/光晕/光环，不改字色，保证对比度恒定）。
            if (_boxLabel != null) _boxLabel.color = GalleryUI.Cream;
            if (_boxLabelBg != null) _boxLabelBg.color = Color.Lerp(GalleryUI.A(GalleryUI.Cocoa, 0.90f), GalleryUI.A(GalleryUI.Strawberry, 0.96f), 0.78f * hover);
        }
        private void UpdateEntryAnimation()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool canHover = _entryDock != null && _entryDock.gameObject.activeInHierarchy && _started && !_paused && !IsBlockingOverlayOpen;
            if (!_entryHoverForced) _entryHovered = canHover && RectTransformUtility.RectangleContainsScreenPoint(_entryDock, Input.mousePosition, null);
            _entryHover = Mathf.MoveTowards(_entryHover, _entryHovered ? 1f : 0f, dt * 6.5f);
            if (_entryPulse > 0f)
            {
                _entryPulse = Mathf.Max(0f, _entryPulse - dt / Mathf.Max(0.01f, _entryPulseSeconds));
                if (_entryPulse <= 0f) _pulseTier = 0;
            }
            RefreshEntryVisual();
        }
        /// <summary>验收/截图用：直接切换入口 hover 视觉状态，不改布局与点击。</summary>
        public void SetEntryHoverForTests(bool hovered)
        {
            _entryHoverForced = hovered; _entryHovered = hovered; _entryHover = hovered ? 1f : 0f; RefreshEntryVisual();
        }
        /// <summary>传送门世界点 → 画布坐标；无相机/无传送门/离屏时 fallback 画布中心。</summary>
        private Vector2 ResolveTokenStart()
        {
            if (_flyLayer == null) return Vector2.zero;
            var cam = Camera.main;
            if (cam != null)
            {
                Transform portal = ResolvePortalTransform();
                if (portal != null)
                {
                    Vector3 world = portal.position + Vector3.up * 1.8f;
                    Vector3 vp = cam.WorldToViewportPoint(world);
                    if (vp.z > 0.05f && vp.x >= 0.02f && vp.x <= 0.98f && vp.y >= 0.02f && vp.y <= 0.98f)
                    {
                        Vector3 screen = cam.WorldToScreenPoint(world);
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_flyLayer, screen, null, out var local)) return local;
                    }
                }
            }
            return Vector2.zero;
        }
        private Transform ResolvePortalTransform()
        {
            if (_portalTransform != null) return _portalTransform;
            var portal = FindObjectOfType<PortalVisualController>();
            if (portal != null) _portalTransform = portal.transform;
            else
            {
                var go = GameObject.Find("Portal");
                if (go != null) _portalTransform = go.transform;
            }
            return _portalTransform;
        }
        /// <summary>
        /// 入仓飞入 token（返回实际生成数量）：从传送门（或画布中心 fallback）飞向 BoxEntry；按品质区分：
        /// 普通=奶油金币(34,圆)+Butter 光晕 76，数量 clamp(1..4)，44px 根，delay .07/时长 .72+i*.04；
        /// 优质=暖金金币(38)+Sky 光晕 86，数量 clamp(count+1, 2..5)，48px 根，略快略大；
        /// 稀有=金色星形(46)+草莓内星(32)+Butter/Cream 星光(TokenSparkle/TokenSparkle2)+StrawberryLight 光晕 100，数量 clamp(count+3, 5..6)，52px 根，最慢最盛大。
        /// </summary>
        private int SpawnFlyTokens(int count, int tier)
        {
            if (_flyLayer == null || _boxEntryRt == null) return 0;
            Vector2 start = ResolveTokenStart();
            // 入口图标中心：BoxEntry 以中心为 pivot，位置不受脉冲缩放影响。
            Vector2 target = _flyLayer.InverseTransformPoint(_boxEntryRt.position);
            int n = tier == 2 ? Mathf.Clamp(count + 3, 5, 6) : tier == 1 ? Mathf.Clamp(count + 1, 2, 5) : Mathf.Clamp(count, 1, 4);
            float rootSize = tier == 2 ? 52f : tier == 1 ? 48f : 44f;
            float glowSize = tier == 2 ? 100f : tier == 1 ? 86f : 76f;
            float coinSize = tier == 2 ? 46f : tier == 1 ? 38f : 34f;
            float innerSize = tier == 2 ? 32f : tier == 1 ? 27f : 25f;
            float starFont = tier == 2 ? 20f : tier == 1 ? 17f : 16f;
            float starBox = tier == 2 ? 38f : tier == 1 ? 34f : 30f;
            Color glowCol = tier == 2 ? GalleryUI.A(GalleryUI.StrawberryLight, 0.78f) : tier == 1 ? GalleryUI.A(GalleryUI.Sky, 0.74f) : GalleryUI.A(GalleryUI.Butter, 0.70f);
            Sprite coinSprite = tier == 2 ? GachaVisualStyle.Star : GachaVisualStyle.Circle;
            Sprite innerSprite = tier == 2 ? GachaVisualStyle.Star : GachaVisualStyle.Circle;
            Color innerCol = tier == 2 ? GalleryUI.Strawberry : GalleryUI.CreamWhite;
            Color starCol = tier == 2 ? GalleryUI.CreamWhite : tier == 1 ? GalleryUI.Sky : GalleryUI.StrawberryDeep;
            float spreadStep = tier == 2 ? 30f : tier == 1 ? 28f : 26f;
            float delayStep = tier == 2 ? 0.055f : tier == 1 ? 0.06f : 0.07f;
            float baseDur = tier == 2 ? 0.82f : tier == 1 ? 0.78f : 0.72f;
            for (int i = 0; i < n; i++)
            {
                var rt = GalleryUI.Node(_flyLayer, "FlyToken");
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(rootSize, rootSize); rt.anchoredPosition = start;
                var group = rt.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
                FlyImage(rt, "TokenGlow", GachaVisualStyle.Disc, glowCol, glowSize);
                FlyImage(rt, "TokenCoin", coinSprite, GalleryUI.Butter, coinSize);
                FlyImage(rt, "TokenInner", innerSprite, innerCol, innerSize);
                if (tier == 2)
                {
                    var sparkle = FlyImage(rt, "TokenSparkle", GachaVisualStyle.Star, GalleryUI.Butter, 22f);
                    sparkle.rectTransform.anchoredPosition = new Vector2(20f, 17f);
                    var sparkle2 = FlyImage(rt, "TokenSparkle2", GachaVisualStyle.Star, GalleryUI.CreamWhite, 14f);
                    sparkle2.rectTransform.anchoredPosition = new Vector2(-19f, -15f);
                }
                var star = GalleryUI.Text(rt, "TokenStar", "★", starFont, starCol, TextAlignmentOptions.Center, false, false);
                var srt = star.rectTransform; srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f); srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(starBox, starBox); srt.anchoredPosition = new Vector2(0f, 1f);
                float spread = i - (n - 1) * 0.5f;
                Vector2 p0 = start + new Vector2(spread * spreadStep, (i % 2) * (tier == 2 ? 18f : 16f));
                Vector2 p3 = target;
                float lift = Mathf.Clamp(Mathf.Abs(p3.x - p0.x) * 0.22f, 80f, 200f);
                Vector2 p1 = new Vector2(Mathf.Lerp(p0.x, p3.x, 0.22f) + spread * (tier == 2 ? 52f : 44f), p0.y + lift);
                Vector2 p2 = new Vector2(Mathf.Lerp(p0.x, p3.x, 0.78f) - spread * 30f, p3.y + lift * 0.42f);
                _flyTokens.Add(new FlyToken { rt = rt, group = group, p0 = p0, p1 = p1, p2 = p2, p3 = p3, age = 0f, delay = i * delayStep, duration = baseDur + i * (tier == 2 ? 0.035f : 0.04f), spin = i % 2 == 0 ? 1f : -1f, tier = tier });
            }
            return n;
        }
        private void UpdateFlyTokens()
        {
            if (_flyTokens.Count == 0) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = _flyTokens.Count - 1; i >= 0; i--)
            {
                var token = _flyTokens[i];
                if (token.rt == null) { _flyTokens.RemoveAt(i); continue; }
                token.age += dt;
                float t = (token.age - token.delay) / Mathf.Max(0.01f, token.duration);
                if (t < 0f) { token.group.alpha = 0f; continue; }
                float u = Mathf.Clamp01(t);
                token.rt.anchoredPosition = CubicBezier(token.p0, token.p1, token.p2, token.p3, Mathf.SmoothStep(0f, 1f, u));
                float scale = Mathf.Lerp(1.12f, 0.5f, u);
                token.rt.localScale = new Vector3(scale, scale, 1f);
                token.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 16f * token.spin);
                token.group.alpha = u < 0.82f ? 1f : Mathf.Clamp01((1f - u) / 0.18f);
                if (u >= 1f)
                {
                    Destroy(token.rt.gameObject);
                    _flyTokens.RemoveAt(i);
                    // 到点脉冲按该 token 的品质：普通沿用 0.9，优质/稀有更强（1.0）；脉冲时长/配色按品质。
                    if (token.tier > _pulseTier) _pulseTier = token.tier;
                    _entryPulseSeconds = token.tier >= 2 ? 0.90f : token.tier == 1 ? 0.72f : 0.55f;
                    TriggerEntryPulse(token.tier == 0 ? 0.9f : 1f);
                }
            }
        }
        private static Vector2 CubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }
        private void ClearFlyTokens()
        {
            foreach (var token in _flyTokens) if (token.rt != null) Destroy(token.rt.gameObject);
            _flyTokens.Clear();
        }

        // ============================ 商店 / 图鉴内容 ============================

        /// <summary>商店行只构建一次（首次打开/内容缺失时）；之后升级、买道具、Notify 一律走 RefreshShopContentInPlace 原地刷新。</summary>
        private bool EnsureShopContent()
        {
            if (_shopContent == null || _store == null) return false;
            if (_shopRows.Count > 0 && _shopContent.childCount == _shopRows.Count) return false;
            RebuildShopContent();
            return true;
        }
        /// <summary>
        /// 首次构建商店行并缓存每行引用（只在这里 Clear/建节点一次；之后不再销毁/重建、不改子物体数量/层级）。
        /// 每行固定结构：卡片(名称/等级 Tag/Effect) + Purchase 按钮(Label + Price)；满级/禁用只改文本/显隐/interactable。
        /// </summary>
        private void RebuildShopContent()
        {
            if (_shopContent == null || _store == null) return;
            GalleryUI.Clear(_shopContent);
            _shopRows.Clear();
            foreach (var definition in GameStore.UpgradeDefs)
            {
                var def = definition;
                // 每项只留 名称 / 等级 / 当前→下一级效果 / 价格；长描述删除。
                var card = ShopCell("Upgrade_" + def.id, def.name, $"等级 {0:D2} / {def.maxLevel:D2}", def.effectText(0) + " → " + def.nextEffectText(0));
                var buy = GalleryUI.Button(card, "Purchase", "升级", true, 24, true);
                GalleryUI.Place((RectTransform)buy.transform, 0.72f, 0.12f, 0.975f, 0.88f);
                var buyLabel = buy.GetComponentInChildren<TMP_Text>();
                var buyPrice = GalleryUI.Number(buy.transform, "Price", CollectibleDatabase.FormatMoney(def.GetCost(0), true), 24, GalleryUI.CreamWhite, TextAlignmentOptions.Center, false);
                GalleryUI.Place(buyPrice.rectTransform, 0.06f, 0.10f, 0.94f, 0.50f);
                var row = new ShopRow
                {
                    Consumable = false, Upgrade = def, Buy = buy, BuyLabel = buyLabel, Price = buyPrice, PriceGo = buyPrice.gameObject,
                    Tag = card.Find("Tag")?.GetComponent<TMP_Text>(), Effect = card.Find("Effect")?.GetComponent<TMP_Text>(),
                    Pips = card.Find("LevelPips") != null ? card.Find("LevelPips").GetComponentsInChildren<Image>() : null
                };
                buy.onClick.AddListener(() =>
                {
                    if (!_store.TryBuyUpgrade(def.id)) return;
                    ProceduralAudioEngine.Instance?.PlayUpgrade();
                    // 爪类强化（爪径/夹力/速度）在夹取流程中购买：显示延后提示（实际生效由 CraneController 在回到 Idle 时应用；不置暗按钮）。
                    bool grabbing = _crane != null && _crane.CurrentState != CraneState.Idle;
                    bool clawUpgrade = def.id == "clawSize" || def.id == "clawGrip" || def.id == "clawSpeed";
                    ShowToast(clawUpgrade && grabbing ? $"已强化 · {def.name}（本次夹取结束后生效）" : $"已强化 · {def.name}", GalleryUI.Strawberry);
                });
                _shopRows.Add(row);
            }
            foreach (var definition in GameStore.ConsumableDefs)
            {
                var def = definition;
                // 道具只留 名称 / 效果 / 价格（不显示“一次性道具”标签与长描述；desc 即效果文本）。
                var card = ShopCell("Consumable_" + def.id, def.name, string.Empty, def.desc);
                var buy = GalleryUI.Button(card, "Purchase", "使用", true, 24, true);
                GalleryUI.Place((RectTransform)buy.transform, 0.72f, 0.12f, 0.975f, 0.88f);
                var buyLabel = buy.GetComponentInChildren<TMP_Text>();
                var buyPrice = GalleryUI.Number(buy.transform, "Price", CollectibleDatabase.FormatMoney(def.GetCost(_store.State.totalEarned), true), 24, GalleryUI.CreamWhite, TextAlignmentOptions.Center, false);
                GalleryUI.Place(buyPrice.rectTransform, 0.06f, 0.10f, 0.94f, 0.50f);
                var row = new ShopRow
                {
                    Consumable = true, Item = def, Buy = buy, BuyLabel = buyLabel, Price = buyPrice, PriceGo = buyPrice.gameObject,
                    Tag = null, Effect = card.Find("Effect")?.GetComponent<TMP_Text>()
                };
                buy.onClick.AddListener(() =>
                {
                    if (!_store.TryBuyConsumable(def.id)) return;
                    if (def.id == "gold_bless" && _room != null) { int count = _room.ApplyPendingBlessings(_store); ShowToast($"点金已生效 · {count} 只娃娃升品质", GalleryUI.Strawberry); }
                    else ShowToast("幸运加成已激活！", GalleryUI.Strawberry);
                    ProceduralAudioEngine.Instance?.PlayUpgrade();
                });
                _shopRows.Add(row);
            }
            RefreshShopContentInPlace();
            Reflow(_shopContent);
        }
        /// <summary>
        /// 原地刷新商店（不销毁/不重建/不改子物体数量与层级/不 Reflow/不动滚动位置）：
        /// 余额；升级行=等级 Tag、当前→下一级效果、按钮「升级/已满级」与布局、Price 文本/显隐、interactable（!maxed && 钱够）；
        /// 道具行=效果、Price 文本、按钮「使用」、interactable（钱够 && 非 gold_bless 或无点金目标限制）。
        /// </summary>
        private void RefreshShopContentInPlace()
        {
            if (_shopContent == null || _store == null || _shopRows.Count == 0) return;
            if (_shopMoney != null) _shopMoney.text = CollectibleDatabase.FormatMoney(_store.State.money);
            foreach (var row in _shopRows)
            {
                if (row.Consumable)
                {
                    var def = row.Item;
                    if (def == null) continue;
                    long cost = def.GetCost(_store.State.totalEarned);
                    int targets = 0;
                    if (def.id == "gold_bless" && _room != null && !_room.IsSettling)
                    {
                        foreach (var doll in _room.ActiveDolls)
                            if (doll != null && doll.tier == 0 && ++targets == 24) break;
                    }
                    // 道具效果文案一律来自配表 desc（网页「道具表」改描述保存即生效，含 gold_bless 有点金目标时）；
                    // targets 只用于下面「使用」按钮的可用性，不再用硬编码旧文案覆盖配表。
                    if (row.Effect != null) row.Effect.text = def.desc;
                    if (row.PriceGo != null && !row.PriceGo.activeSelf) row.PriceGo.SetActive(true);
                    if (row.Price != null) row.Price.text = CollectibleDatabase.FormatMoney(cost, true);
                    SetBuyLabel(row, "使用", false);
                    if (row.Buy != null) row.Buy.interactable = _store.State.money >= cost && (def.id != "gold_bless" || targets > 0);
                }
                else
                {
                    var def = row.Upgrade;
                    if (def == null) continue;
                    int level = _store.GetUpgradeLevel(def.id); bool maxed = level >= def.maxLevel;
                    long cost = maxed ? 0 : def.GetCost(level);
                    if (row.Tag != null) row.Tag.text = $"等级 {level:D2} / {def.maxLevel:D2}";
                    if (row.Pips != null && row.Pips.Length > 0)
                    {
                        int filled = level <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt((float)level / Mathf.Max(1, def.maxLevel) * row.Pips.Length), 1, row.Pips.Length);
                        for (int pi = 0; pi < row.Pips.Length; pi++)
                            if (row.Pips[pi] != null) row.Pips[pi].color = pi < filled ? GalleryUI.Strawberry : GalleryUI.A(GalleryUI.CocoaSoft, 0.34f);
                    }
                    // 差量高亮：当前值保持深可可，下一级（→ 之后）用深草莓红（#BE3248 on 奶油白 5.49:1）；满级无箭头。
                    if (row.Effect != null) row.Effect.text = def.effectText(level) + (maxed ? string.Empty : " <color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(GalleryUI.Strawberry) + ">→ " + def.nextEffectText(level) + "</color>");
                    SetBuyLabel(row, maxed ? "已满级" : "升级", maxed);
                    if (row.PriceGo != null && row.PriceGo.activeSelf == maxed) row.PriceGo.SetActive(!maxed);
                    if (row.Price != null && !maxed) row.Price.text = CollectibleDatabase.FormatMoney(cost, true);
                    if (row.Buy != null) row.Buy.interactable = !maxed && _store.State.money >= cost;
                }
                if (row.Buy != null)
                {
                    bool ready = row.Buy.interactable;
                    row.Buy.image.color = ready ? GalleryUI.Mint : GalleryUI.PinkSoft;
                    row.BuyLabel.color = GalleryUI.Cocoa;
                    row.Price.color = ready ? GalleryUI.Cocoa : GalleryUI.CocoaSoft;
                }
            }
        }
        /// <summary>Purchase 按钮文字与布局（满级：居中「已满级」+ 隐藏 Price；其余：上方动作 + 下方价格）。只改文本/锚点，不换实例。</summary>
        private static void SetBuyLabel(ShopRow row, string text, bool centered)
        {
            if (row == null || row.BuyLabel == null) return;
            row.BuyLabel.text = text;
            if (centered) GalleryUI.Place(row.BuyLabel.rectTransform, 0.06f, 0.18f, 0.94f, 0.82f);
            else GalleryUI.Place(row.BuyLabel.rectTransform, 0.08f, 0.52f, 0.92f, 0.90f);
        }
        /// <summary>商店格子：名称 / 等级（可选）/ 当前→下一级效果 / 价格按钮（价格在按钮上）；无长描述。</summary>
        private Transform ShopCell(string name, string title, string tag, string effect)
        {
            var panel = GalleryUI.Panel(_shopContent, name, GalleryUI.PinkMid);
            var body = GalleryUI.Panel(panel.transform, "Body", GalleryUI.CreamWhite);
            GalleryUI.Stretch(body.rectTransform, 2.5f, 2.5f, 2.5f, 2.5f);
            // 商店行质感：奶油暖光/底影 + 顶部高光（在内容之下）；升级行右上角 5 格等级点。
            GalleryUI.ArtLayer(body.transform, "CellGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.97f, 0.93f, 0.62f), 0.012f, 0.52f, 0.988f, 0.985f);
            GalleryUI.ArtLayer(body.transform, "CellShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.14f), 0.012f, 0.012f, 0.988f, 0.40f);
            var badge = GalleryUI.ArtLayer(body.transform, "CellBadge", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Sky,.68f), .002f,.28f,.16f,.8f);
            badge.preserveAspect = true;
            AddDecor(badge.transform, "CellGlyph", FairgroundArt.Goods(name), Color.white, .04f,.03f,.96f,.97f);
            if (!string.IsNullOrEmpty(tag))
            {
                // 等级/计数用 Noto 粗体；字号 24（1024 逻辑下实际 ≥14px）。
                var tagText = GalleryUI.Number(body.transform, "Tag", tag, 24, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false);
                GalleryUI.Place(tagText.rectTransform, 0.166f, 0.755f, 0.58f, 0.96f);
                // 等级点：5 格胶囊（随等级点亮；只改颜色，不增删节点/不改实例）；放在等级文字右侧、购买按钮左侧，避免被按钮盖住。
                var pips = GalleryUI.Node(body.transform, "LevelPips"); GalleryUI.Place(pips, 0.59f, 0.80f, 0.70f, 0.94f);
                for (int pi = 0; pi < 5; pi++)
                {
                    var pip = GalleryUI.Panel(pips, "Pip" + pi, GalleryUI.A(GalleryUI.CocoaSoft, 0.42f), false, true);
                    GalleryUI.Place(pip.rectTransform, pi * 0.205f, 0.25f, pi * 0.205f + 0.17f, 0.75f);
                }
            }
            var titleText = GalleryUI.Text(body.transform, "Title", title, 28, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(titleText.rectTransform, 0.166f, 0.50f, 0.706f, 0.78f);
            // 效果行字号 24；右侧收至 .70 给购买按钮（.72–.975）让位，允许两行，避免被按钮裁切；差量深红高亮；1024 下实际 ≥14px。
            // 允许两行（wrap=true）：长差量（整批加价概率 / 爪径 ×1.55 …）完整显示，不出现省略号；24px 两行在 79px 行高内不裁切。
            var effectText = GalleryUI.Text(body.transform, "Effect", effect, 24, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false, true);
            GalleryUI.Place(effectText.rectTransform, 0.166f, 0.050f, 0.71f, 0.50f);
            return body.transform;
        }
        private void RebuildCollectionContent()
        {
            if (_collectionContent == null || _store == null) return;
            GalleryUI.Clear(_collectionContent);
            _collectionStat.text = $"已收集 {_store.UnlockedCollectionCount} / {CollectibleDatabase.AllItems.Count} 件 · 点击查看详情";
            if (_collectionFill != null)
            {
                float ratio = CollectibleDatabase.AllItems.Count > 0 ? Mathf.Clamp01((float)_store.UnlockedCollectionCount / CollectibleDatabase.AllItems.Count) : 0f;
                GalleryUI.Place(_collectionFill.rectTransform, 0.008f, 0.12f, Mathf.Max(0.012f, 0.008f + 0.984f * ratio), 0.88f);
            }
            for (int i = 0; i < _filterButtons.Count; i++)
            {
                int value = i == 0 ? 0 : i + 2; bool selected = value == _filter;
                var image = _filterButtons[i].GetComponent<Image>();
                var label = _filterButtons[i].GetComponentInChildren<TMP_Text>();
                image.color = selected ? GalleryUI.Strawberry : GalleryUI.PinkSoft;
                if (selected) label.color = GalleryUI.CreamWhite;
                else label.color = i == 0 ? GalleryUI.CocoaSoft : GachaVisualStyle.AccentText((RarityTier)(i + 2));
            }
            for (int index = 0; index < CollectibleDatabase.AllItems.Count; index++)
            {
                var item = CollectibleDatabase.AllItems[index];
                if (_filter != 0 && (int)item.rarity != _filter) continue;
                var record = _store.GetCollectionRecord(item.id); bool unlocked = record != null;
                Color accent = GachaVisualStyle.Accent(item.rarity);
                // 已解锁：奶油白卡 + 星色描边；未解锁：浅粉剪影卡（仍可点开读描述/查看线索）。
                // 星色外框降饱和/收细到 2px（未解锁仍浅粉）。
                var panel = GalleryUI.Panel(_collectionContent, "Collection_" + item.id, unlocked ? GalleryUI.A(Color.Lerp(accent, GalleryUI.CreamWhite, 0.32f), 0.92f) : GalleryUI.PinkMid, true);
                var body = GalleryUI.Panel(panel.transform, "Body", unlocked ? GalleryUI.CreamWhite : GalleryUI.PinkSoft);
                GalleryUI.Stretch(body.rectTransform, 2f, 2f, 2f, 2f);
                GalleryUI.ArtLayer(body.transform, "CardPaper", GachaVisualStyle.Paper, Color.white, 0f, 0f, 1f, 1f);
                // 图鉴卡质感：顶部高光 + 底部暖影 + 图窗内描边（非射线；未解锁更淡）。
                GalleryUI.ArtLayer(body.transform, "CardGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, unlocked ? 0.58f : 0.38f), 0.012f, 0.52f, 0.988f, 0.985f);
                GalleryUI.ArtLayer(body.transform, "CardShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, unlocked ? 0.14f : 0.08f), 0.012f, 0.012f, 0.988f, 0.38f);
                var pill = GalleryUI.Panel(body.transform, "RarityPill", unlocked ? GachaVisualStyle.AccentSoft(item.rarity) : GalleryUI.PinkMid, false, true);
                GalleryUI.Place(pill.rectTransform, 0.06f, 0.872f, 0.62f, 0.968f);
                var pillText = GalleryUI.Text(pill.transform, "Rarity", CollectibleDatabase.Rarities[item.rarity].displayName, 21f,
                    unlocked ? GachaVisualStyle.AccentText(item.rarity) : GalleryUI.CocoaSoft, TextAlignmentOptions.Center, true, false);
                GalleryUI.Stretch(pillText.rectTransform, 4, 0, 4, 0);
                var label = GalleryUI.Number(body.transform, "Index", $"#{index + 1:D2}", 22, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineRight, false);
                GalleryUI.Place(label.rectTransform, 0.64f, 0.872f, 0.94f, 0.968f);
                var artWindow = GalleryUI.Panel(body.transform, "ArtworkWindow", unlocked ? GachaVisualStyle.AccentSoft(item.rarity) : GalleryUI.PinkSoft);
                GalleryUI.Place(artWindow.rectTransform, 0.045f, 0.355f, 0.955f, 0.86f);
                // 已解锁光环统一：4★ 紫（轻 aura）/ 5★ 金 / 6★ 彩虹多色环（旋转+呼吸）；未解锁剪影/3★ 无光晕。
                if (unlocked && item.rarity >= RarityTier.Epic4)
                {
                    bool sixH = item.rarity == RarityTier.Mythic6;
                    bool fiveH = item.rarity == RarityTier.Legend5;
                    var artHalo = GalleryUI.Panel(artWindow.transform, "ArtHalo", sixH ? Color.white : GachaVisualStyle.A(fiveH ? Color.Lerp(GalleryUI.Butter, GalleryUI.CreamWhite, 0.25f) : new Color(0.70f, 0.55f, 0.95f), fiveH ? 0.46f : 0.30f));
                    artHalo.sprite = sixH ? GachaVisualStyle.RainbowRing : GachaVisualStyle.Disc; artHalo.type = Image.Type.Simple; artHalo.preserveAspect = true; artHalo.raycastTarget = false;
                    GalleryUI.Place(artHalo.rectTransform, sixH ? -0.08f : 0.0f, sixH ? -0.10f : -0.06f, sixH ? 1.08f : 1.0f, sixH ? 1.10f : 1.06f);
                    var haloPulse = artHalo.gameObject.AddComponent<CandyPulse>();
                    haloPulse.scaleAmp = sixH ? 0.06f : fiveH ? 0.05f : 0.03f; haloPulse.alphaAmp = sixH ? 0.12f : fiveH ? 0.16f : 0.14f; haloPulse.speed = sixH ? 3.0f : fiveH ? 2.4f : 2.0f;
                    if (sixH) { haloPulse.rotate = true; haloPulse.rotateSpeed = 16f; }
                }
                var artGlow = GalleryUI.Panel(artWindow.transform, "ArtGlow", GalleryUI.A(accent, unlocked ? 0.30f : 0.14f));
                artGlow.sprite = GachaVisualStyle.Disc; artGlow.type = Image.Type.Simple; artGlow.preserveAspect = true; artGlow.raycastTarget = false;
                GalleryUI.Place(artGlow.rectTransform, 0.08f, 0.05f, 0.92f, 0.95f);
                var icon = GalleryUI.Panel(artWindow.transform, "Artwork", unlocked ? Color.white : new Color(.09f, .12f, .22f, .26f));
                GalleryUI.Stretch(icon.rectTransform, 6, 3, 6, 3); icon.sprite = CollectibleIconFactory.GetIcon(item); icon.type = Image.Type.Simple; icon.preserveAspect = true;
                GalleryUI.Frame(artWindow.transform, "ArtRim", GalleryUI.A(unlocked && item.rarity >= RarityTier.Legend5 ? Color.Lerp(accent, GalleryUI.CreamWhite, 0.45f) : Color.Lerp(accent, GalleryUI.Butter, 0.35f), unlocked ? (item.rarity >= RarityTier.Legend5 ? 0.95f : 0.60f) : 0.24f), 2.5f);
                label = GalleryUI.Text(body.transform, "Title", unlocked ? item.name : "未发现 · " + item.category, 22, unlocked ? GalleryUI.Cocoa : GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, true, false);
                GalleryUI.Place(label.rectTransform, 0.06f, 0.20f, 0.94f, 0.335f);
                // 记录行含金额/次数 → Noto 粗体；未解锁提示是中文文案 → Noto 常规。
                label = unlocked
                    ? GalleryUI.Number(body.transform, "Record", $"最高 {CollectibleDatabase.FormatMoney(record.bestPrice)} · ×{record.count}", 24, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false)
                    : GalleryUI.Text(body.transform, "Record", "尚未入藏", 24, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false, false);
                if (unlocked) label.fontSizeMin = Mathf.Max(12.5f, 24f * 0.58f);
                GalleryUI.Place(label.rectTransform, 0.06f, 0.052f, 0.94f, 0.20f);
                var button = panel.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = panel;
                var hover = panel.gameObject.AddComponent<CandyButtonFx>(); hover.hoverScale = 1.024f;
                button.onClick.AddListener(() => ShowCollectibleDetail(item));
            }
            Reflow(_collectionContent);
        }
        private static void Reflow(RectTransform content)
        {
            Canvas.ForceUpdateCanvases(); content.GetComponent<GalleryResponsiveGrid>()?.Reflow(); LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        // ============================ 构建 ============================

        private void BuildEntireUI()
        {
            _canvasRoot = GalleryUI.Node(transform, "GalleryHUDCanvas");
            var canvas = _canvasRoot.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = _canvasRoot.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            _canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
            // 悬浮提示层（最后置顶）：开盒票面的稀有/珍品计数与单抽/十连/全开 hover 气泡挂在这里，随鼠标移动并夹在屏幕内。
            _hoverTipLayer = GalleryUI.Node(_canvasRoot, "HoverTipLayer"); GalleryUI.Stretch(_hoverTipLayer);
            _safeRoot = GalleryUI.Node(_canvasRoot, "SafeArea"); GalleryUI.Stretch(_safeRoot);
            BuildHeader(); BuildControls(); BuildEntryDock(); BuildKeyBadge();
            // 1 亿钥匙飞入层：在 HUD（顶栏/入口/钥匙槽）之上、开盒/商店/抽卡/结算弹层之下，弹层打开时 token 被盖住不穿模。
            _keyFlightLayer = GalleryUI.Node(_safeRoot, "KeyFlightLayer"); GalleryUI.Stretch(_keyFlightLayer);
            BuildBoxShopPanel(); BuildVictory(); BuildGacha();
            // 暂停菜单层：开始页 / 暂停 / 图鉴 / 设置 / 操作说明 / 音效设置（由下到上：开始/暂停 → 设置/图鉴 → 帮助 → 音效设置）。
            _menuRoot = GalleryUI.Node(_canvasRoot, "MenuRoot"); GalleryUI.Stretch(_menuRoot);
            BuildStartMenu(); BuildPauseMenu(); BuildCollection(); BuildSettings(); BuildHelp(); BuildAudioSettings();
            _menuRoot.gameObject.SetActive(false);
            // 第一人称自由区：小准星 + 靠近操控台/大门时的 F 提示；顶栏/入口/钥匙槽在 SafeArea，自由区同样保留。
            _roamRoot = GalleryUI.Node(_canvasRoot, "RoamRoot"); GalleryUI.Stretch(_roamRoot);
            var reticle = GalleryUI.Panel(_roamRoot, "Reticle", GalleryUI.A(GalleryUI.CreamWhite, 0.85f)); reticle.sprite = GachaVisualStyle.Circle; reticle.type = Image.Type.Simple; reticle.raycastTarget = false;
            GalleryUI.Place(reticle.rectTransform, 0.4975f, 0.4975f, 0.5025f, 0.5025f);
            var prompt = GalleryUI.Panel(_roamRoot, "ConsolePrompt", GalleryUI.CreamWhite, false, true);
            GalleryUI.Place(prompt.rectTransform, 0.385f, 0.105f, 0.615f, 0.168f);
            var promptText = GalleryUI.Text(prompt.transform, "Text", "F  接管操控台", 22, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(promptText.rectTransform, 12, 0, 12, 0); promptText.raycastTarget = false;
            _roamPromptText = promptText;
            _roamPrompt = prompt.gameObject; _roamPrompt.SetActive(false);
            _roamRoot.gameObject.SetActive(false);
            // RoamRoot 放到最底层（在 SafeArea 顶栏/入口/弹层之下），自由区打开商店/抽卡时准星与提示不会盖在弹层上。
            _roamRoot.SetSiblingIndex(0);
            // 最上层：图鉴详情、重置确认与 Toast 提示；暂停/自由区/抓取都能盖住（Toast 在确认框之上）。
            _topRoot = GalleryUI.Node(_canvasRoot, "TopOverlay"); GalleryUI.Stretch(_topRoot);
            _collectionDetail = CardDetailOverlay.Create(_topRoot);
            BuildConfirmation();
            _toastRoot = GalleryUI.Node(_topRoot, "Notices"); GalleryUI.Place(_toastRoot, 0.27f, 0.78f, 0.73f, 0.88f);
            var stack = _toastRoot.gameObject.AddComponent<VerticalLayoutGroup>(); stack.spacing = 8; stack.childControlHeight = true; stack.childForceExpandHeight = false;
            // 入仓飞入 token 层：盖在 HUD 与弹层之上（只含飞行的金币 token，不拦点击）。
            _flyLayer = GalleryUI.Node(_safeRoot, "FlyTokens"); GalleryUI.Stretch(_flyLayer); _flyLayer.SetAsLastSibling();
            SetupFloatingTips();
            _hoverTipLayer.SetAsLastSibling();
        }
        /// <summary>把开盒票面计数/按钮的 hover 气泡移到全屏顶层，按鼠标位置显示（原本固定在票面/按钮上方）。</summary>
        private void SetupFloatingTips()
        {
            if (_hoverTipLayer == null) return;
            FloatTip(_tenHoverTip != null ? _tenHoverTip.tip : null, 230f, 52f);
            FloatTip(_open1 != null && _open1.GetComponent<TenHoverTip>() != null ? _open1.GetComponent<TenHoverTip>().tip : null, 230f, 52f);
            FloatTip(_open100 != null && _open100.GetComponent<TenHoverTip>() != null ? _open100.GetComponent<TenHoverTip>().tip : null, 230f, 52f);
            FloatTip(_rareCountText != null && _rareCountText.GetComponent<TipHover>() != null ? _rareCountText.GetComponent<TipHover>().tip : null, 320f, 52f);
            FloatTip(_treasureCountText != null && _treasureCountText.GetComponent<TipHover>() != null ? _treasureCountText.GetComponent<TipHover>().tip : null, 320f, 52f);
        }
        private void FloatTip(GameObject tip, float width, float height)
        {
            if (tip == null) return;
            tip.transform.SetParent(_hoverTipLayer, false);
            var rt = (RectTransform)tip.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(width, height); rt.anchoredPosition = Vector2.zero;
            tip.SetActive(false);
        }
        private void BuildStartMenu()
        {
            var overlay = GalleryUI.Panel(_menuRoot, "StartMenu", GalleryUI.Sky, true);
            overlay.sprite = null; overlay.type = Image.Type.Simple; GalleryUI.Stretch(overlay.rectTransform);
            _startMenu = overlay.gameObject;
            overlay.gameObject.AddComponent<CandyFadeIn>().duration = .32f;
            FairgroundArt.Sky(overlay.transform, 1f);

            // 云层、吊爪、前景伙伴分开构图，任意宽高比均从上方悬挂。
            var hook = GalleryUI.ArtLayer(overlay.transform, "SkyHook", FairgroundArt.Load("StarBunny"), Color.white, 0, 0, 1, 1);
            var hr = hook.rectTransform;
            hr.pivot = new Vector2(.5f, 1f);
            hr.anchorMin = new Vector2(.525f,.175f); hr.anchorMax = new Vector2(.975f,1.032f);
            hook.preserveAspect = true;
            hook.gameObject.AddComponent<FairgroundSway>();
            var friends = GalleryUI.ArtLayer(overlay.transform, "Friends", FairgroundArt.Load("Friends"), Color.white, .46f, 0, 1.035f, .39f);
            friends.rectTransform.pivot = new Vector2(1,0); friends.preserveAspect = true;
            friends.gameObject.AddComponent<CandyIntro>().slideY = -40f;

            var card = GalleryUI.Node(overlay.transform, "StartCard");
            GalleryUI.Place(card,.043f,.09f,.557f,.865f);
            var logo = AddDecor(card, "亿万娃娃屋", FairgroundArt.Load("Marquee"), Color.white, 0,.545f,1,1f);
            logo.rectTransform.localRotation = Quaternion.Euler(0,0,3.5f);
            _startLogoArt = logo;
            var intro = logo.gameObject.AddComponent<CandyIntro>(); intro.fromScale = .76f; intro.duration = .48f;
            // 配表把品牌中文改掉后，烘焙 Logo 图不再适用：回退为可本地化的文字标题（默认品牌仍用原画）。
            var brandFallback = GalleryUI.Number(card, "BrandTitleFallback", GameLocalization.BrandKey, 86, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true);
            GalleryUI.Place(brandFallback.rectTransform, .055f, .585f, .985f, .865f);
            brandFallback.fontSizeMin = 40f; brandFallback.fontSizeMax = 86f;
            brandFallback.outlineWidth = .16f; brandFallback.outlineColor = GalleryUI.CreamWhite;
            brandFallback.gameObject.SetActive(false);
            _startLogoFallback = brandFallback;
            var tagline = GalleryUI.Text(card, "Tagline", CollectibleDatabase.GoalTagline, 34, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            _startTagline = tagline;
            GalleryUI.Place(tagline.rectTransform,.06f,.451f,.94f,.563f);
            tagline.characterSpacing = 5f;
            var tagIn = tagline.gameObject.AddComponent<CandyIntro>(); tagIn.useAlpha = true; tagIn.delay = .12f; tagIn.slideY = -10;
            var startShadow = GalleryUI.Panel(card,"KeyShadow",GalleryUI.Cocoa,false,true);
            startShadow.sprite = FairgroundArt.Load("Key");
            GalleryUI.Place(startShadow.rectTransform,.183f,.231f,.817f,.407f);
            var start = GalleryUI.Button(card, "StartGame", "开始游戏", true, 50, true);
            GalleryUI.Place((RectTransform)start.transform,.19f,.248f,.81f,.398f);
            start.GetComponentInChildren<TMP_Text>().characterSpacing = 7f;
            AddDecor(start.transform,"PlayMark",FairgroundArt.Load("Play"),Color.white,.085f,.225f,.204f,.815f);
            GalleryUI.Star(start.transform,"KeyStar",.82f,.32f,.92f,.75f,GalleryUI.Butter);
            start.onClick.AddListener(StartGameFromMenu); _startGameButton = start;
            _startGameLabel = start.GetComponentInChildren<TMP_Text>(true);
            foreach (var buttonFace in new[]{startShadow.gameObject, start.gameObject})
            {
                var pop = buttonFace.AddComponent<CandyIntro>(); pop.fromScale = .82f; pop.delay = .19f; pop.duration = .42f;
            }
            var settings = GalleryUI.Button(card,"StartSettings","设置",false,31,true);
            var quit = GalleryUI.Button(card,"StartQuit","退出游戏",false,31,true);
            foreach (var btn in new[]{settings,quit})
            {
                StyleButton(btn, GalleryUI.CreamWhite, GalleryUI.Cocoa);
                GalleryUI.Frame(btn.transform,"GhostBorder",GalleryUI.Cocoa,.5f);
                var pop = btn.gameObject.AddComponent<CandyIntro>(); pop.fromScale = .9f; pop.delay = .28f; pop.duration = .28f; pop.useAlpha = true;
            }
            GalleryUI.Place((RectTransform)settings.transform,.2f,.102f,.48f,.201f);
            GalleryUI.Place((RectTransform)quit.transform,.52f,.102f,.8f,.201f);
            settings.onClick.AddListener(() => SetSettingsOpen(true)); quit.onClick.AddListener(QuitGame);
            _startSettingsButton = settings; _startQuitButton = quit;
            RefreshStartButtonLabel();
            RefreshBrandVisuals();
            SetStartButtonsInteractable(true);
        }
        /// <summary>开始页三按钮的可点状态：设置面板打开时禁点（同时设置全屏遮罩盖住开始页），关闭后恢复。</summary>
        private void SetStartButtonsInteractable(bool value)
        {
            if (_startGameButton != null) _startGameButton.interactable = value;
            if (_startSettingsButton != null) _startSettingsButton.interactable = value;
            if (_startQuitButton != null) _startQuitButton.interactable = value;
        }
        private static void AddBlob(Transform parent, string name, Color color, float x0, float y0, float x1, float y1)
        {
            var image = GalleryUI.Panel(parent, name, color); image.sprite = GachaVisualStyle.Disc; image.type = Image.Type.Simple; image.raycastTarget = false;
            GalleryUI.Place(image.rectTransform, x0, y0, x1, y1);
        }
        private static Image AddDecor(Transform parent, string name, Sprite sprite, Color color, float x0, float y0, float x1, float y1)
        {
            var image = GalleryUI.Panel(parent, name, color); image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = true; image.raycastTarget = false;
            GalleryUI.Place(image.rectTransform, x0, y0, x1, y1);
            return image;
        }
        private void BuildPauseMenu()
        {
            // 暂停遮罩改为暖暗纱罩（0.56 可可）+ 暗角：不再粉糊；面板纸纹/内描边；只留「继续游戏」红主按钮。
            var overlay = GalleryUI.Panel(_menuRoot, "PauseMenu", GalleryUI.A(GachaVisualStyle.MaskWarm, 0.36f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple; GalleryUI.Stretch(overlay.rectTransform); _pauseMenu = overlay.gameObject;
            overlay.gameObject.AddComponent<CandyFadeIn>();
            GalleryUI.ArtLayer(overlay.transform, "PauseVignette", GachaVisualStyle.Vignette, GalleryUI.A(GachaVisualStyle.MaskWarm, 0.26f), 0f, 0f, 1f, 1f);
            GalleryUI.PlaceShadow(overlay.transform, "PauseShadow", 0.33f, 0.20f, 0.67f, 0.80f, 16f, 8f);
            var frame = GalleryUI.Panel(overlay.transform, "PauseFrame", GalleryUI.PinkMid, true);
            { var pop = frame.gameObject.AddComponent<CandyIntro>(); pop.fromScale = 0.94f; pop.duration = 0.15f; }
            GalleryUI.Place(frame.rectTransform, 0.33f, 0.20f, 0.67f, 0.80f);
            var sheet = GalleryUI.Panel(frame.transform, "PauseSheet", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 4, 4, 4, 4);
            AddDecor(sheet.transform, "RestingBunny", GachaVisualStyle.PlushDollIcon, Color.white,.10f,.78f,.34f,1.04f);
            // 暂停面板统一质感：顶部暖光/底部暖影/标题柔光/两侧星饰（在内容之下、非射线）。
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.955f, 0.92f, 0.62f), 0.02f, 0.52f, 0.98f, 0.992f);
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.13f), 0.02f, 0.01f, 0.98f, 0.30f);
            GalleryUI.ArtLayer(sheet.transform, "PausePaper", GachaVisualStyle.Paper, Color.white, 0f, 0f, 1f, 1f);
            GalleryUI.ArtLayer(sheet.transform, "PauseTitleGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.30f), 0.20f, 0.77f, 0.80f, 0.965f);
            GalleryUI.Star(sheet.transform, "PauseSparkL", 0.065f, 0.79f, 0.115f, 0.885f, GalleryUI.A(GalleryUI.Butter, 0.92f));
            GalleryUI.Star(sheet.transform, "PauseSparkR", 0.885f, 0.79f, 0.935f, 0.885f, GalleryUI.A(GalleryUI.StrawberryLight, 0.88f));
            // 顺序：标题「暂停」→ 继续游戏 → 设置 → 图鉴 → 重新开始 → 退出游戏。
            // 音效设置与操作说明统一收进暂停的「设置」面板，不再单独放按钮。
            var title = GalleryUI.Text(sheet.transform, "Title", "暂停", 54, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(title.rectTransform, 0.08f, 0.80f, 0.92f, 0.93f);
            GalleryUI.RuleBetween(sheet.transform, "PauseRule", 0.36f, 0.786f, 0.64f, GalleryUI.Line, 2f);

            // 主焦点置顶：继续游戏（唯一主按钮，34px 草莓红）→ 设置 → 图鉴 → 重新开始 → 退出游戏。
            var resume = GalleryUI.Button(sheet.transform, "Resume", "继续游戏", true, 34, true);
            GalleryUI.Place((RectTransform)resume.transform, 0.13f, 0.635f, 0.87f, 0.755f); resume.onClick.AddListener(ResumeGame);

            // ---------- 设置按钮（原音效设置位置；在暂停之上打开 SettingsModal；暂停保持 timeScale=0） ----------
            _pauseSettingsButton = GalleryUI.Button(sheet.transform, "PauseSettings", "设置", false, 28, true);
            StyleButton(_pauseSettingsButton, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(_pauseSettingsButton.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            GalleryUI.Place((RectTransform)_pauseSettingsButton.transform, 0.13f, 0.515f, 0.87f, 0.615f);
            _pauseSettingsButton.onClick.AddListener(() => SetSettingsOpen(true, true));

            // 图鉴（音效与操作说明只从「设置」里进入）。
            _pauseCollectionButton = GalleryUI.Button(sheet.transform, "PauseCollection", "图鉴", false, 24, true);
            StyleButton(_pauseCollectionButton, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(_pauseCollectionButton.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            GalleryUI.Place((RectTransform)_pauseCollectionButton.transform, 0.13f, 0.385f, 0.87f, 0.475f);
            var pauseCollectionLabel = _pauseCollectionButton.GetComponentInChildren<TMP_Text>();
            if (pauseCollectionLabel != null) { pauseCollectionLabel.alignment = TextAlignmentOptions.MidlineRight; GalleryUI.Place(pauseCollectionLabel.rectTransform, 0.08f, 0.10f, 0.50f, 0.90f); }
            _collectionCount = GalleryUI.Number(_pauseCollectionButton.transform, "Count", "", 22, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_collectionCount.rectTransform, 0.52f, 0.10f, 0.94f, 0.90f);
            _pauseCollectionButton.onClick.AddListener(() => SetCollectionOpen(true));
            var restart = GalleryUI.Button(sheet.transform, "Restart", "重新开始", false, 26, true);
            StyleButton(restart, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(restart.transform, "GhostBorder", GalleryUI.A(GalleryUI.Peach, 0.82f), 1.5f);
            GalleryUI.Place((RectTransform)restart.transform, 0.13f, 0.255f, 0.87f, 0.340f); restart.onClick.AddListener(RestartFromMenu);
            var quit = GalleryUI.Button(sheet.transform, "Quit", "退出游戏", false, 26, true);
            StyleButton(quit, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(quit.transform, "GhostBorder", GalleryUI.A(GalleryUI.CocoaSoft, 0.38f), 1.5f);
            GalleryUI.Place((RectTransform)quit.transform, 0.13f, 0.125f, 0.87f, 0.210f); quit.onClick.AddListener(QuitGame);
            _pauseMenu.SetActive(false);
        }
        /// <summary>音量初值：优先读引擎当前 MasterVolume（含持久化），引擎未就绪时回退默认 80。</summary>
        private static int InitialVolume()
        {
            var engine = ProceduralAudioEngine.Instance;
            return engine != null ? Mathf.Clamp(engine.MasterVolume, 0, 100) : ProceduralAudioEngine.DefaultMasterVolume;
        }
        /// <summary>把嵌套音效面板的滑条与「音效 N」标签同步到引擎当前音量（不回调、不写引擎）。</summary>
        private void SyncAudioFromEngine()
        {
            int volume = InitialVolume();
            if (_audioVolumeSlider != null) _audioVolumeSlider.SetValueWithoutNotify(volume);
            if (_audioVolumeLabel != null) _audioVolumeLabel.text = $"音效 {volume}";
        }
        /// <summary>音效滑条拖动/点击：更新「音效 N」并把 0–100 写入引擎；0 即静音（开始页设置与暂停共用同一模态/引擎值）。</summary>
        private void OnAudioVolumeChanged(float value)
        {
            int volume = Mathf.Clamp(Mathf.RoundToInt(value), 0, 100);
            if (_audioVolumeLabel != null) _audioVolumeLabel.text = $"音效 {volume}";
            ProceduralAudioEngine.Instance?.SetMasterVolume(volume);
        }
        /// <summary>
        /// 打开嵌套「音效设置」面板（AudioSettingsModal）：fromSettings = 开始页设置菜单里点「音效设置」；
        /// false = 暂停菜单里点「音效设置」。面板盖在当前面板之上，打开时同步引擎当前音量；不改变暂停/timeScale 状态。
        /// </summary>
        private void OpenAudioSettings(bool fromSettings)
        {
            if (_audioModal == null) return;
            CloseResolutionDropdown();
            if (fromSettings)
            {
                if (!Active(_settingsModal) || Active(_helpModal) || Active(_audioModal)) return;
            }
            else
            {
                if (!_paused || !Active(_pauseMenu) || Active(_helpModal) || Active(_audioModal) || (_gachaStage != null && _gachaStage.IsOpen)) return;
            }
            _audioModal.SetActive(true);
            SyncAudioFromEngine();
            ProceduralAudioEngine.Instance?.PlayClick();
            LockInputs();
        }
        /// <summary>关闭嵌套「音效设置」面板：返回打开它的设置面板或暂停菜单（下层保持原状）；ESC 优先调用它。</summary>
        private void CloseAudioSettings()
        {
            if (_audioModal != null && _audioModal.activeSelf) { _audioModal.SetActive(false); CandyScreenFx.Pulse(); }
            LockInputs();
        }
        /// <summary>
        /// 打开/关闭「操作说明」：可从暂停菜单（fromSettings=false）或开始页设置菜单（fromSettings=true）打开；
        /// 关闭/ESC 后回到打开它的面板（暂停或设置），不自动恢复游戏/不关闭设置；暂停保持 timeScale=0。
        /// </summary>
        private void SetHelpOpen(bool open, bool fromSettings = false)
        {
            if (_helpModal == null) return;
            if (open) CloseResolutionDropdown();
            if (open)
            {
                bool fromSettingsPanel = fromSettings && !_started && Active(_settingsModal);
                bool fromPause = _paused && Active(_pauseMenu);
                if (!fromSettingsPanel && !fromPause) return;
                if ((_gachaStage != null && _gachaStage.IsOpen) || Active(_boxShopModal) || Active(_collectionModal) || Active(_confirmModal) || Active(_audioModal)) return;
                if (_collectionDetail != null) _collectionDetail.Hide();
                _helpModal.SetActive(true);
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else if (_helpModal.activeSelf) { _helpModal.SetActive(false); CandyScreenFx.Pulse(); }
            LockInputs();
        }
        private void BuildHelp()
        {
            // 两列四行，鼠标在漫游和抓取时的用法放在同一格。
            var sheet = Modal(_menuRoot, "HelpModal", out _helpModal, "操作说明"); ModalClose(sheet, () => SetHelpOpen(false));
            float[] colX0 = { 0.045f, 0.515f };
            float[] rowTop = { 0.794f, 0.607f, 0.420f, 0.233f };
            const float rowH = 0.163f, colW = 0.44f;
            for (int r = 0; r < rowTop.Length; r++)
            for (int c = 0; c < 2; c++)
            {
                int index = r * 2 + c;
                var cell = GalleryUI.Panel(sheet, "HelpCell_" + index, GalleryUI.PinkSoft);
                GalleryUI.Place(cell.rectTransform, colX0[c], rowTop[r] - rowH, colX0[c] + colW, rowTop[r]);
                cell.raycastTarget = false;
                GalleryUI.ArtLayer(cell.transform, "CellGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.55f), 0.012f, 0.52f, 0.988f, 0.985f);
                GalleryUI.ArtLayer(cell.transform, "CellShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.10f), 0.012f, 0.02f, 0.988f, 0.40f);
                var keys = GalleryUI.Node(cell.transform, "Keys");
                GalleryUI.Place(keys, 0.055f, 0.16f, 0.43f, 0.84f);
                string desc;
                switch (index)
                {
                    case 0: // WASD → 移动（自由区 / 天车）；四个独立键帽 + 下方 WASD 标签
                        AddKeycap(keys, "KeyW", "W", 44f, 46f, 0f, 26f, GalleryUI.Cocoa, 12f);
                        AddKeycap(keys, "KeyA", "A", 44f, 46f, 50f, 26f, GalleryUI.Cocoa, 12f);
                        AddKeycap(keys, "KeyS", "S", 44f, 46f, 100f, 26f, GalleryUI.Cocoa, 12f);
                        AddKeycap(keys, "KeyD", "D", 44f, 46f, 150f, 26f, GalleryUI.Cocoa, 12f);
                        AddHelpCaption(keys, "CaptionWASD", "WASD", 97f, -29f, GalleryUI.Cocoa);
                        desc = "移动（自由区 / 天车）";
                        break;
                    case 1: // F → 接管 / 退出操控台
                        AddKeycap(keys, "KeyF", "F", 46f, 46f, 0f, 26f, GalleryUI.StrawberryDeep);
                        desc = "接管 / 退出操控台";
                        break;
                    case 2:
                        AddHelpGlyph(keys, "KeyMouse", GachaVisualStyle.MouseIcon, "鼠标", 0f, GalleryUI.Cocoa);
                        desc = "移动环视，抓取时拖动转向";
                        break;
                    case 3:
                        AddHelpGlyph(keys, "KeyWheel", GachaVisualStyle.WheelIcon, "滚轮", 0f, GalleryUI.Cocoa);
                        desc = "抓取时缩放视角";
                        break;
                    case 4:
                        AddKeycap(keys, "KeySpace", "空格", 68f, 46f, 0f, 20f, GalleryUI.StrawberryDeep);
                        desc = "下爪，再按一次停止";
                        break;
                    case 5: // C → 切换视角
                        AddKeycap(keys, "KeyC", "C", 46f, 46f, 0f, 26f, GalleryUI.Cocoa);
                        desc = "切换视角";
                        break;
                    case 6: // ESC → 暂停 / 继续
                        AddKeycap(keys, "KeyEsc", "ESC", 72f, 46f, 0f, 20f, GalleryUI.StrawberryDeep);
                        desc = "暂停 / 继续";
                        break;
                    default: // Tab → 打开/关闭商店（默认打开「打开娃娃」Tab）
                        AddKeycap(keys, "KeyTab", "Tab", 72f, 46f, 0f, 20f, GalleryUI.StrawberryDeep);
                        desc = "打开/关闭商店";
                        break;
                }
                var descText = GalleryUI.Text(cell.transform, "Desc_" + index, desc, 26, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, false, false);
                GalleryUI.Place(descText.rectTransform, index == 0 ? .44f : .29f, .10f, .97f, .90f);
            }
            _helpModal.SetActive(false);
        }
        /// <summary>帮助键位表的键帽：奶油白键面 + 蜜桃键身 + 底部浅阴影 + 可可/草莓键字；圆角走 RoundedSliceFitter。</summary>
        private static void AddKeycap(Transform keys, string name, string legend, float width, float height, float x, float fontSize, Color legendColor, float y = 0f)
        {
            var root = GalleryUI.Node(keys, name);
            var rt = root; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(width, height); rt.anchoredPosition = new Vector2(x, y);
            var shadow = GalleryUI.Panel(root, "Shadow", GalleryUI.A(GalleryUI.Cocoa, 0.16f));
            shadow.sprite = GachaVisualStyle.Keycap; shadow.type = Image.Type.Sliced;
            GalleryUI.Place(shadow.rectTransform, 0.05f, 0.00f, 0.95f, 0.82f); shadow.raycastTarget = false;
            var rim = GalleryUI.Panel(root, "Rim", GalleryUI.PeachLight);
            rim.sprite = GachaVisualStyle.Keycap; rim.type = Image.Type.Sliced;
            GalleryUI.Place(rim.rectTransform, 0f, 0.10f, 1f, 0.96f); rim.raycastTarget = false;
            var face = GalleryUI.Panel(root, "Face", GalleryUI.CreamWhite);
            face.sprite = GachaVisualStyle.Keycap; face.type = Image.Type.Sliced;
            GalleryUI.Place(face.rectTransform, 0.04f, 0.18f, 0.96f, 0.97f); face.raycastTarget = false;
            var text = GalleryUI.Text(face.transform, "Legend", legend, fontSize, legendColor, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(text.rectTransform, 2, 0, 2, 1);
        }
        /// <summary>键帽/图标下方的短标签（KuaiLe 20，居中于图标或 WASD 四键下方）。</summary>
        private static void AddHelpCaption(Transform keys, string name, string text, float centerX, float y, Color color)
        {
            var t = GalleryUI.Text(keys, name, text, 20f, color, TextAlignmentOptions.Center, true, false);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(84f, 24f); rt.anchoredPosition = new Vector2(centerX, y);
        }
        /// <summary>鼠标/拖拽/滚轮：图形图标（58×58，含奶油/蜜桃键帽底，比 46px 键帽更大）+ 下方 20px 短标签；图标 Simple+preserveAspect。</summary>
        private static void AddHelpGlyph(Transform keys, string name, Sprite sprite, string caption, float x, Color color)
        {
            var image = GalleryUI.Panel(keys, name, Color.white);
            image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = true; image.raycastTarget = false;
            var rt = image.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(58f, 58f); rt.anchoredPosition = new Vector2(x, 14f);
            AddHelpCaption(keys, "Caption" + name.Replace("Key", string.Empty), caption, x + 29f, -24f, color);
        }
        /// <summary>
        /// 开始页「设置」菜单：盖在开始页上（MenuRoot 内，位于 HelpModal/AudioSettingsModal 之下）。
        /// 只放三个按钮（自上而下）：音效设置（SettingsAudio → 嵌套 AudioSettingsModal，关闭/ESC 回设置）、操作说明（SettingsHelp → HelpModal，关闭/ESC 回设置）、
        /// 关闭（SettingsClose → 回开始页）；不再有内联音效滑条。打开时开始页按钮禁点/IsBlockingOverlayOpen/LockInputs 生效；不进入暂停、不改 timeScale。
        /// 音效设置置顶，与暂停菜单顺序一致。
        /// </summary>
        private void BuildSettings()
        {
            // 设置行：音效设置 / 操作说明 / 语言 / 分辨率下拉 / 关闭。动效始终开启，不再提供关闭开关。
            var sheet = Modal(_menuRoot, "SettingsModal", out _settingsModal, "设置", 0.32f, 0.20f, 0.68f, 0.80f);
            _settingsAudioButton = GalleryUI.Button(sheet, "SettingsAudio", "音效设置", false, 28, true);
            StyleButton(_settingsAudioButton, GalleryUI.Mint, GalleryUI.Cocoa);
            GalleryUI.Place((RectTransform)_settingsAudioButton.transform, 0.13f, 0.715f, 0.87f, 0.805f);
            _settingsAudioButton.onClick.AddListener(() => OpenAudioSettings(true));
            _settingsHelpButton = GalleryUI.Button(sheet, "SettingsHelp", "操作说明", false, 26, true);
            StyleButton(_settingsHelpButton, GalleryUI.Sky, GalleryUI.Cocoa);
            GalleryUI.Place((RectTransform)_settingsHelpButton.transform, 0.13f, 0.585f, 0.87f, 0.675f);
            _settingsHelpButton.onClick.AddListener(() => SetHelpOpen(true, true));
            _settingsLanguageButton = GalleryUI.Button(sheet, "SettingsLanguage", GameLocalization.LanguageButtonLabel, false, 26, true);
            StyleButton(_settingsLanguageButton, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(_settingsLanguageButton.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            GalleryUI.Place((RectTransform)_settingsLanguageButton.transform, 0.13f, 0.455f, 0.87f, 0.545f);
            _settingsLanguageLabel = _settingsLanguageButton.GetComponentInChildren<TMP_Text>(true);
            _settingsLanguageButton.onClick.AddListener(ToggleLanguage);
            // 原「全屏：开/关」按钮改为分辨率下拉字段：默认「全屏」，展开选 1920×1080 等窗口分辨率。
            _settingsResolutionButton = GalleryUI.Button(sheet, "SettingsResolution", "分辨率：全屏", false, 26, true);
            StyleButton(_settingsResolutionButton, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(_settingsResolutionButton.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            GalleryUI.Place((RectTransform)_settingsResolutionButton.transform, 0.13f, 0.325f, 0.87f, 0.415f);
            _settingsResolutionLabel = _settingsResolutionButton.GetComponentInChildren<TMP_Text>(true);
            _settingsResolutionArrow = GalleryUI.Text(_settingsResolutionButton.transform, "ResolutionArrow", "▼", 22f, GalleryUI.Cocoa, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(_settingsResolutionArrow.rectTransform, 0.845f, 0.18f, 0.985f, 0.82f);
            _settingsResolutionButton.onClick.AddListener(ToggleResolutionDropdown);
            var close = GalleryUI.Button(sheet, "SettingsClose", "关闭", false, 26, true);
            StyleButton(close, GalleryUI.A(GalleryUI.Cream, 0.90f), GalleryUI.Cocoa);
            GalleryUI.Frame(close.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            GalleryUI.Place((RectTransform)close.transform, 0.13f, 0.105f, 0.87f, 0.205f);
            close.onClick.AddListener(() => SetSettingsOpen(false));
            // 下拉选项列表：贴在字段正下方、盖在关闭按钮之上（最后创建）；默认隐藏，点字段展开，选完或 ESC 收起。
            var list = GalleryUI.Panel(sheet, "SettingsResolutionList", GalleryUI.CreamWarm, true, true);
            GalleryUI.Place(list.rectTransform, 0.13f, 0.004f, 0.87f, 0.32f);
            GalleryUI.Frame(list.transform, "ResolutionListBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.92f), 0f);
            var options = GameSettings.ResolutionOptions;
            _settingsResolutionOptions = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var optionButton = GalleryUI.Button(list.transform, "ResolutionOption" + i, options[i].Label, false, 22, true);
                StyleButton(optionButton, index == 0 ? GalleryUI.Mint : GalleryUI.CreamWhite, GalleryUI.Cocoa);
                GalleryUI.Place((RectTransform)optionButton.transform, 0.035f, 0.985f - i * 0.162f - 0.142f, 0.965f, 0.985f - i * 0.162f);
                optionButton.onClick.AddListener(() => SelectResolutionOption(index));
                _settingsResolutionOptions[i] = optionButton;
            }
            _settingsResolutionList = list.gameObject;
            _settingsResolutionList.SetActive(false);
            _settingsModal.SetActive(false);
        }
        private void ToggleLanguage()
        {
            CloseResolutionDropdown();
            GameLocalization.SetLanguage(GameLocalization.IsEnglish ? GameLanguage.Chinese : GameLanguage.English);
            SyncSettingsLabels();
            ProceduralAudioEngine.Instance?.PlayClick();
        }
        private void ToggleResolutionDropdown()
        {
            if (_settingsResolutionList == null) return;
            if (_resolutionDropdownOpen) { CloseResolutionDropdown(true); return; }
            SyncSettingsLabels();
            _resolutionDropdownOpen = true;
            _settingsResolutionList.SetActive(true);
            _settingsResolutionList.transform.SetAsLastSibling();
            if (_settingsResolutionArrow != null) _settingsResolutionArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            _settingsSyncFrames = 2;
            ProceduralAudioEngine.Instance?.PlayClick();
        }
        private void CloseResolutionDropdown(bool click = false)
        {
            if (_resolutionDropdownOpen)
            {
                _resolutionDropdownOpen = false;
                if (_settingsResolutionList != null) _settingsResolutionList.SetActive(false);
                if (_settingsResolutionArrow != null) _settingsResolutionArrow.rectTransform.localRotation = Quaternion.identity;
            }
            if (click) ProceduralAudioEngine.Instance?.PlayClick();
        }
        private void SelectResolutionOption(int index)
        {
            GameSettings.SelectResolution(index);
            CloseResolutionDropdown(true);
            SyncSettingsLabels();
            _settingsSyncFrames = 6;
        }
        private void RefreshResolutionOptions()
        {
            if (_settingsResolutionOptions == null) return;
            int selected = GameSettings.CurrentResolutionIndex;
            for (int i = 0; i < _settingsResolutionOptions.Length; i++)
            {
                var option = _settingsResolutionOptions[i];
                if (option == null) continue;
                StyleButton(option, i == selected ? GalleryUI.Mint : GalleryUI.CreamWhite, GalleryUI.Cocoa);
            }
        }
        private void SyncSettingsLabels()
        {
            SetLocalizedSource(_settingsLanguageLabel, GameLocalization.LanguageButtonLabel);
            SetLocalizedSource(_settingsResolutionLabel, "分辨率：" + GameSettings.CurrentResolutionLabel);
            RefreshResolutionOptions();
        }
        private static void SetLocalizedSource(TMP_Text label, string source)
        {
            if (label == null) return;
            var localized = label.GetComponent<LocalizedText>();
            if (localized != null) localized.SetSource(source);
            else label.text = GameLocalization.Translate(source);
        }
        /// <summary>
        /// 嵌套「音效设置」面板（AudioSettingsModal）：标题「音效设置」+「音效 N」Noto 粗体标签 + 0–100 滑条 + 底部「返回」。
        /// 开始页设置 / 暂停菜单共用这一个模态（MenuRoot 最上层，盖在 Help/设置/暂停之上）与同一引擎音量（MasterVolume/SetMasterVolume，0=静音）。
        /// </summary>
        private void BuildAudioSettings()
        {
            var sheet = Modal(_menuRoot, "AudioSettingsModal", out _audioModal, "音效设置", 0.32f, 0.31f, 0.68f, 0.69f);
            _audioVolumeLabel = GalleryUI.Number(sheet, "AudioVolumeLabel", "音效 80", 24, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_audioVolumeLabel.rectTransform, 0.13f, 0.52f, 0.87f, 0.63f);
            var sliderRt = GalleryUI.Node(sheet, "AudioVolume");
            GalleryUI.Place(sliderRt, 0.13f, 0.34f, 0.87f, 0.50f);
            // 奶油圆角底板（整段可点/可拖）+ 薄荷轨道 + 草莓填充 + 爱心圆钮（与旧暂停/设置滑条同款）。
            var sliderHit = sliderRt.gameObject.AddComponent<Image>();
            sliderHit.sprite = GachaVisualStyle.Pill; sliderHit.type = Image.Type.Sliced;
            sliderHit.color = GalleryUI.A(GalleryUI.CreamWarm, 0.95f); sliderHit.raycastTarget = true;
            RoundedSliceFitter.Ensure(sliderHit);
            _audioVolumeSlider = sliderRt.gameObject.AddComponent<Slider>();
            _audioVolumeSlider.transition = Selectable.Transition.None;
            _audioVolumeSlider.targetGraphic = sliderHit;
            _audioVolumeSlider.direction = Slider.Direction.LeftToRight;
            _audioVolumeSlider.wholeNumbers = true;
            _audioVolumeSlider.minValue = 0f; _audioVolumeSlider.maxValue = 100f;
            var track = GalleryUI.Panel(sliderRt, "Track", GalleryUI.A(GalleryUI.Mint, 0.60f));
            track.sprite = GachaVisualStyle.Pill; track.type = Image.Type.Sliced; track.raycastTarget = false;
            GalleryUI.Place(track.rectTransform, 0.012f, 0.33f, 0.988f, 0.67f);
            var fillArea = GalleryUI.Node(sliderRt, "FillArea");
            GalleryUI.Place(fillArea, 0.012f, 0.33f, 0.988f, 0.67f);
            var fill = GalleryUI.Panel(fillArea, "Fill", GalleryUI.Strawberry);
            fill.sprite = GachaVisualStyle.Pill; fill.type = Image.Type.Sliced; fill.raycastTarget = false;
            GalleryUI.Stretch(fill.rectTransform);
            _audioVolumeSlider.fillRect = fill.rectTransform;
            var handleArea = GalleryUI.Node(sliderRt, "HandleArea");
            GalleryUI.Stretch(handleArea, 20f, 0f, 20f, 0f);
            var handle = GalleryUI.Panel(handleArea, "Handle", GalleryUI.Strawberry);
            handle.sprite = GachaVisualStyle.Circle; handle.type = Image.Type.Simple; handle.preserveAspect = true; handle.raycastTarget = false;
            var hrt = handle.rectTransform; hrt.sizeDelta = new Vector2(40f, -12f); hrt.anchoredPosition = Vector2.zero;
            var knobInner = GalleryUI.Panel(handle.transform, "KnobInner", GalleryUI.CreamWhite);
            knobInner.sprite = GachaVisualStyle.Circle; knobInner.type = Image.Type.Simple; knobInner.preserveAspect = true; knobInner.raycastTarget = false;
            GalleryUI.Stretch(knobInner.rectTransform, 3.5f, 3.5f, 3.5f, 3.5f);
            AddDecor(handle.transform, "KnobHeart", GachaVisualStyle.Heart, GalleryUI.Strawberry, 0.33f, 0.33f, 0.67f, 0.67f);
            _audioVolumeSlider.handleRect = hrt;
            _audioVolumeSlider.SetValueWithoutNotify(InitialVolume());
            _audioVolumeSlider.onValueChanged.AddListener(OnAudioVolumeChanged);
            SyncAudioFromEngine();
            var back = GalleryUI.Button(sheet, "AudioClose", "返回", true, 26, true);
            GalleryUI.Place((RectTransform)back.transform, 0.31f, 0.10f, 0.69f, 0.22f);
            back.onClick.AddListener(CloseAudioSettings);
            _audioModal.SetActive(false);
        }
        /// <summary>开始页或暂停菜单打开同一套设置；暂停保持 timeScale=0，不恢复游戏。</summary>
        private void SetSettingsOpen(bool open, bool fromPause = false)
        {
            if (_settingsModal == null) return;
            if (open)
            {
                bool startOk = !_started && _startMenu != null && _startMenu.activeSelf;
                bool pauseOk = fromPause && _started && _paused && _pauseMenu != null && _pauseMenu.activeSelf;
                if ((!startOk && !pauseOk) || (_gachaStage != null && _gachaStage.IsOpen)) return;
                if (Active(_boxShopModal) || Active(_collectionModal) || Active(_helpModal) || Active(_audioModal) || Active(_confirmModal) || Active(_victoryModal)) return;
                CloseResolutionDropdown();
                SyncSettingsLabels();
                _settingsSyncFrames = 2;
                _settingsModal.SetActive(true);
                if (startOk) SetStartButtonsInteractable(false);
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else
            {
                // 关闭设置时一并收起其上层（ESC 顺序已保证先关；此处兜底），恢复开始页按钮。
                CloseResolutionDropdown();
                if (_audioModal != null && _audioModal.activeSelf) _audioModal.SetActive(false);
                if (_helpModal != null && _helpModal.activeSelf) _helpModal.SetActive(false);
                if (_settingsModal.activeSelf) { _settingsModal.SetActive(false); CandyScreenFx.Pulse(); }
                if (!_started) SetStartButtonsInteractable(true);
            }
            LockInputs();
        }
        private void BuildHeader()
        {
            // 现金与目标分居两角，正中留给高位天车和瞄准区。
            var bar = GalleryUI.Node(_safeRoot, "TopHUD");
            bar.anchorMin = Vector2.up; bar.anchorMax = Vector2.one;
            bar.offsetMin = new Vector2(28,-119); bar.offsetMax = new Vector2(-28,-20);
            GalleryUI.PlaceShadow(bar,"MoneyShadow",0,0,.232f,1,11,5);
            var purse = GalleryUI.Panel(bar,"Purse",GalleryUI.CreamWhite,false,true);
            GalleryUI.Place(purse.rectTransform,0,0,.232f,1);
            GalleryUI.ArtLayer(purse.transform,"ArtBrandGlow",GachaVisualStyle.Disc,GalleryUI.Butter,0,0,.29f,1);
            AddDecor(purse.transform,"BrandMark",GachaVisualStyle.PlushDollIcon,Color.white,-.009f,-.084f,.268f,1.12f);
            var brand = GalleryUI.Text(purse.transform,"Brand","亿万娃娃屋",22,GalleryUI.CocoaSoft,TextAlignmentOptions.MidlineLeft,true,false);
            GalleryUI.Place(brand.rectTransform,.268f,.579f,.965f,.946f);
            GalleryUI.ArtLayer(purse.transform,"ArtMoneyGlow",GachaVisualStyle.Disc,GalleryUI.A(GalleryUI.Butter,.24f),.23f,.04f,.94f,.65f);
            _moneyText = GalleryUI.Number(purse.transform,"Money","¥0",38,GalleryUI.StrawberryDeep,TextAlignmentOptions.MidlineLeft);
            _moneyText.fontSizeMin = 21;
            GalleryUI.Place(_moneyText.rectTransform,.258f,.055f,.966f,.619f);
            GalleryUI.PlaceShadow(bar,"GoalShadow",.675f,0,1,1,11,5);
            var wallet = GalleryUI.Panel(bar,"Target",GalleryUI.CreamWhite,false,true);
            _goalTargetPanel = wallet.gameObject;
            var goalShadowTf = bar.Find("GoalShadow");
            if (goalShadowTf != null) _goalShadowPanel = goalShadowTf.gameObject;
            GalleryUI.Place(wallet.rectTransform,.675f,0,1,1);
            GalleryUI.Gloss(wallet.transform,"ArtTopGloss",.06f,.6f,.94f,1);
            GalleryUI.Shade(wallet.transform,"ArtTopShade",.06f,0,.94f,.33f,.12f);
            AddDecor(wallet.transform,"GoalKey",GachaVisualStyle.KeyIcon,Color.white,.026f,.135f,.158f,.865f);
            _escapePctText = GalleryUI.Number(wallet.transform,"Goal","",24,GalleryUI.Cocoa,TextAlignmentOptions.MidlineLeft);
            _escapePctText.fontSizeMin = 16;
            GalleryUI.Place(_escapePctText.rectTransform,.18f,.436f,.95f,.907f);
            var track = GalleryUI.Panel(wallet.transform,"GoalTrack",GalleryUI.PinkMid,false,true);
            GalleryUI.Place(track.rectTransform,.18f,.203f,.937f,.409f);
            track.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _escapeFill = GalleryUI.Panel(track.transform,"Progress",GalleryUI.Strawberry,false,true);
            GalleryUI.Place(_escapeFill.rectTransform,0,0,0,1);
            GalleryUI.Gloss(_escapeFill.transform,"ArtTopAccent",.05f,.38f,.95f,.98f,.46f);
            _escapeFill.gameObject.SetActive(false);
            // 幸运加成：仅在有剩余抽数时显示在顶栏下方左侧（不是按钮，不占顶栏）。
            var feverBadge = GalleryUI.Panel(_safeRoot, "FeverBadge", GalleryUI.A(GalleryUI.Butter, 0.96f), false, true);
            GalleryUI.Place(feverBadge.rectTransform, 0.02f, 0.845f, 0.215f, 0.897f);
            _feverBadge = feverBadge.gameObject;
            GalleryUI.ArtLayer(feverBadge.transform, "FeverGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.52f), 0.02f, 0.48f, 0.98f, 0.95f);
            var feverDot = GalleryUI.Panel(feverBadge.transform, "Dot", GalleryUI.Strawberry); feverDot.sprite = GachaVisualStyle.Circle; feverDot.type = Image.Type.Simple; feverDot.raycastTarget = false;
            feverDot.rectTransform.anchorMin = feverDot.rectTransform.anchorMax = new Vector2(0.05f, 0.5f); feverDot.rectTransform.sizeDelta = new Vector2(9f, 9f); feverDot.rectTransform.anchoredPosition = Vector2.zero;
            _feverText = GalleryUI.Number(feverBadge.transform, "Fever", "", 17, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_feverText.rectTransform, 0.11f, 0f, 0.97f, 1f);
        }
        private void BuildControls()
        {
            var joy = GalleryUI.Panel(_safeRoot, "MovementDock", GalleryUI.A(GalleryUI.Cocoa, 0.72f));
            joy.sprite = GachaVisualStyle.Circle; joy.preserveAspect = true; joy.type = Image.Type.Simple;
            GalleryUI.Place(joy.rectTransform, 0.01f, 0.02f, 0.12f, 0.188f);
            var padBounds = GalleryUI.Node(joy.transform, "PadBounds"); GalleryUI.Place(padBounds, 0.12f, 0.12f, 0.88f, 0.88f);
            var pad = GalleryUI.Panel(padBounds, "MovePad", GalleryUI.PinkSoft, true);
            pad.sprite = GachaVisualStyle.Circle; pad.type = Image.Type.Simple; GalleryUI.Stretch(pad.rectTransform);
            var aspect = pad.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            var ring = GalleryUI.Panel(pad.transform, "PadRing", GalleryUI.A(GalleryUI.Peach, 0.85f)); ring.sprite = GachaVisualStyle.Ring; ring.type = Image.Type.Simple; ring.preserveAspect = true; ring.raycastTarget = false;
            GalleryUI.Stretch(ring.rectTransform, 5, 5, 5, 5);
            var knob = GalleryUI.Panel(pad.transform, "Handle", GalleryUI.Strawberry); knob.sprite = GachaVisualStyle.Circle; knob.type = Image.Type.Simple; knob.raycastTarget = false;
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); knob.rectTransform.sizeDelta = new Vector2(40, 40);
            var knobPin = GalleryUI.Panel(knob.transform, "HandlePin", GalleryUI.CreamWhite); knobPin.sprite = GachaVisualStyle.Circle; knobPin.type = Image.Type.Simple; knobPin.raycastTarget = false;
            GalleryUI.Place(knobPin.rectTransform, 0.36f, 0.36f, 0.64f, 0.64f);
            _joystick = pad.gameObject.AddComponent<VirtualJoystick>(); _joystick.background = pad.rectTransform; _joystick.handle = knob.rectTransform; _joystick.maxRadius = 36;
            _joystick.OnDirectionChanged += value => { if (_crane != null) _crane.SetExternalMoveInput(value); };
            _movementDock = joy.gameObject;
            var dock = GalleryUI.Node(_safeRoot, "DropDock"); GalleryUI.Place(dock, 0.377f, 0.022f, 0.623f, 0.195f);
            _dropDock = dock.gameObject;
            _status = GalleryUI.Text(dock, "Status", "", 16, GalleryUI.Cocoa, TextAlignmentOptions.Center, false, false); GalleryUI.Place(_status.rectTransform, 0, 0.70f, 1, 0.99f); _status.gameObject.SetActive(false);
            var dropRim = GalleryUI.Panel(dock, "DropRim", GalleryUI.CreamWhite, false, true);
            dropRim.sprite = FairgroundArt.Load("Key"); GalleryUI.Place(dropRim.rectTransform,.018f,.04f,.982f,.68f);
            var drop = GalleryUI.Button(dock, "Drop", "下爪", true, 38, true); GalleryUI.Place((RectTransform)drop.transform, 0.04f, 0.10f, 0.96f, 0.64f); drop.onClick.AddListener(() => _crane?.TryStartDrop());
            AddDecor(drop.transform,"MiniClaw",FairgroundArt.Goods("Upgrade_clawSize"),Color.white,.036f,.10f,.225f,.94f);
            // 禁用态（含出口禁夹）保留深草莓警示色/浅粉过渡的可见度，不压成暗灰。
            var dropColors = drop.colors; dropColors.disabledColor = new Color(0.90f, 0.90f, 0.90f, 0.94f); drop.colors = dropColors;
            _dropButton = drop; _dropLabel = drop.GetComponentInChildren<TMP_Text>();
            var keyCap = GalleryUI.Panel(drop.transform, "KeyCap", GalleryUI.A(GalleryUI.Cocoa, 0.16f), false, true); GalleryUI.Place(keyCap.rectTransform, 0.80f, 0.24f, 0.96f, 0.76f);
            _dropKeyCap = keyCap.gameObject; _dropKeyCapImage = keyCap;
            var keyHint = GalleryUI.Text(keyCap.transform, "KeyHint", "空格", 16, GalleryUI.A(GalleryUI.Cocoa, 0.80f), TextAlignmentOptions.Center, false, false); GalleryUI.Stretch(keyHint.rectTransform, 2, 0, 2, 0); _dropKeyHint = keyHint;
        }
        /// <summary>
        /// 右下角单入口：仅 BoxEntry（礼盒 + 徽标 + 待开启高亮 + 入仓飞入）；ShopEntry/购物车入口已合并移除。
        /// 点击礼盒打开共享面板「打开娃娃」Tab；Tab 键切到「能力强化」Tab。固定像素锚在右下角，不随宽高比拉伸。
        /// </summary>
        private void BuildEntryDock()
        {
            _entryDock = GalleryUI.Node(_safeRoot, "EntryDock");
            _entryDock.anchorMin = _entryDock.anchorMax = new Vector2(1f, 0f);
            _entryDock.pivot = new Vector2(1f, 0f);
            _entryDock.anchoredPosition = new Vector2(-18f, 14f);
            // 单入口：EntryDock 200×164；礼盒中心 (-100,-60)（112 宽）；标签胶囊 172×32 居中 (-100,-137)，在图标正下方 5px。
            _entryDock.sizeDelta = new Vector2(200f, 164f);

            // ---------- BoxEntry（唯一入口）：礼盒 + 徽标 + 待开启高亮 + 飞入 token ----------
            _boxEntryRt = GalleryUI.Node(_entryDock, "BoxEntry");
            _boxEntryRt.anchorMin = _boxEntryRt.anchorMax = new Vector2(1f, 1f);
            _boxEntryRt.pivot = new Vector2(0.5f, 0.5f);
            _boxEntryRt.anchoredPosition = new Vector2(-100f, -60f);
            _boxEntryRt.sizeDelta = new Vector2(112f, 112f);
            var boxHit = _boxEntryRt.gameObject.AddComponent<Image>(); boxHit.color = new Color(0f, 0f, 0f, 0f); boxHit.raycastTarget = true;
            _boxEntryButton = _boxEntryRt.gameObject.AddComponent<Button>();
            _boxEntryButton.targetGraphic = boxHit; _boxEntryButton.transition = Selectable.Transition.None;
            _boxEntryButton.onClick.AddListener(() => SetBoxShopOpen(true, 0));
            _boxGlow = FlyImage(_boxEntryRt, "BoxGlow", GachaVisualStyle.Disc, Color.white, 156f);
            _boxRing = FlyImage(_boxEntryRt, "BoxRing", GachaVisualStyle.Ring, Color.white, 124f); _boxRing.preserveAspect = true;
            // 稀有多一圈外扩光环（常驻/普通/优质 alpha=0；稀有脉冲时由 RefreshEntryVisual 点亮并扩散）。
            _boxRingOuter = FlyImage(_boxEntryRt, "BoxRingOuter", GachaVisualStyle.Ring, Color.white, 150f); _boxRingOuter.preserveAspect = true;
            _boxRingOuter.color = new Color(GalleryUI.StrawberryLight.r, GalleryUI.StrawberryLight.g, GalleryUI.StrawberryLight.b, 0f);
            _boxMedallion = GalleryUI.Panel(_boxEntryRt, "BoxMedallion", GalleryUI.CreamWhite);
            var bmr = _boxMedallion.rectTransform; bmr.anchorMin = bmr.anchorMax = new Vector2(0.5f, 0.5f); bmr.pivot = new Vector2(0.5f, 0.5f); bmr.sizeDelta = new Vector2(104f, 104f); bmr.anchoredPosition = Vector2.zero;
            _boxMedallion.raycastTarget = false;
            GalleryUI.ArtLayer(_boxMedallion.transform, "MedallionGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.62f), 0.05f, 0.50f, 0.95f, 0.955f);
            GalleryUI.ArtLayer(_boxMedallion.transform, "MedallionShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.16f), 0.05f, 0.03f, 0.95f, 0.42f);
            _boxIcon = FlyImage(_boxMedallion.transform, "BoxIcon", GachaVisualStyle.GiftBox(RarityTier.Legend5), Color.white, 101f); _boxIcon.preserveAspect = true;
            _boxBadgeBg = GalleryUI.Panel(_boxEntryRt, "BoxBadge", GalleryUI.Strawberry, false, true);
            var bb = _boxBadgeBg.rectTransform; bb.anchorMin = bb.anchorMax = new Vector2(1f, 1f); bb.pivot = new Vector2(0.5f, 0.5f);
            bb.anchoredPosition = new Vector2(-6f, -4f); bb.sizeDelta = new Vector2(58f, 32f);
            _boxBadgeText = GalleryUI.Number(_boxBadgeBg.transform, "BoxBadgeText", "0", 18, GalleryUI.CreamWhite, TextAlignmentOptions.Center, false);
            GalleryUI.Stretch(_boxBadgeText.rectTransform, 4, 0, 4, 0);
            // 入口标签：深可可圆角胶囊底（Cocoa #4B3630, α0.90）+ 奶油白字（Cream #FFF7EE, KuaiLe 20）「按Tab打开商店」；
            // 胶囊加宽到 172×32（容纳 8 字/不溢出）；底/字不接射线（不挡入口点击），位于图标正下方（中心 y=-137），1920/1024 都在画布内。
            _boxLabelBg = GalleryUI.Panel(_entryDock, "BoxEntryLabelBg", GalleryUI.A(GalleryUI.Cocoa, 0.90f), false, true);
            var blb = _boxLabelBg.rectTransform; blb.anchorMin = blb.anchorMax = new Vector2(1f, 1f); blb.pivot = new Vector2(0.5f, 0.5f);
            blb.anchoredPosition = new Vector2(-100f, -137f); blb.sizeDelta = new Vector2(172f, 32f);
            _boxLabel = GalleryUI.Text(_entryDock, "BoxEntryLabel", "按Tab打开商店", 24, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            var bl = _boxLabel.rectTransform; bl.anchorMin = bl.anchorMax = new Vector2(1f, 1f); bl.pivot = new Vector2(0.5f, 0.5f);
            bl.anchoredPosition = new Vector2(-100f, -137f); bl.sizeDelta = new Vector2(172f, 32f);
        }
        /// <summary>
        /// 1 亿钥匙槽 KeyBadge：左下「手里」位置（摇杆右侧、下爪左侧、入口左侧；1920/1024 不重叠），
        /// 150px 奶油贴纸底 + KeyIcon 金钥匙（爱心柄+草莓丝带）+ 标签「大门钥匙」+ 柔光/光环（落点脉冲）。
        /// 仅 money≥1亿 且未 escaped、已展示（_keyShown）、不在大门序列/飞行中时显示。
        /// </summary>
        private void BuildKeyBadge()
        {
            var root = GalleryUI.Node(_safeRoot, "KeyBadge");
            _keyBadgeRt = root;
            _keyBadgeRt.anchorMin = _keyBadgeRt.anchorMax = new Vector2(0.155f, 0.03f);
            _keyBadgeRt.pivot = new Vector2(0f, 0f);
            _keyBadgeRt.sizeDelta = new Vector2(150f, 150f);
            _keyBadgeRt.anchoredPosition = Vector2.zero;
            _keyBadge = root.gameObject;

            var glow = GalleryUI.Panel(root, "KeyBadgeGlow", GalleryUI.A(GalleryUI.Butter, 0.55f));
            glow.sprite = GachaVisualStyle.Disc; glow.type = Image.Type.Simple; glow.preserveAspect = true; glow.raycastTarget = false;
            GalleryUI.Stretch(glow.rectTransform, -10, -10, -10, -10);
            _keyBadgeGlow = glow;
            var ring = GalleryUI.Panel(root, "KeyBadgeRing", GalleryUI.A(GalleryUI.StrawberryLight, 0f));
            ring.sprite = GachaVisualStyle.Ring; ring.type = Image.Type.Simple; ring.preserveAspect = true; ring.raycastTarget = false;
            GalleryUI.Stretch(ring.rectTransform, -16, -16, -16, -16);
            _keyBadgeRing = ring;

            GalleryUI.PlaceShadow(root, "KeyBadgeShadow", 0.08f, 0.05f, 0.94f, 0.91f, 12f, 6f);
            var frame = GalleryUI.Panel(root, "KeyBadgeFrame", GalleryUI.PinkMid);
            GalleryUI.Place(frame.rectTransform, 0.06f, 0.09f, 0.94f, 0.95f);
            var sticker = GalleryUI.Panel(frame.transform, "KeyBadgeSticker", GalleryUI.CreamWhite);
            GalleryUI.Stretch(sticker.rectTransform, 3, 3, 3, 3);

            var icon = GalleryUI.Panel(sticker.transform, "KeyIcon", Color.white);
            icon.sprite = GachaVisualStyle.KeyIcon; icon.type = Image.Type.Simple; icon.preserveAspect = true; icon.raycastTarget = false;
            GalleryUI.Place(icon.rectTransform, 0.19f, 0.32f, 0.81f, 0.92f);
            _keyIconImage = icon;
            _keyBadgeLabel = GalleryUI.Text(sticker.transform, "KeyBadgeLabel", "大门钥匙", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(_keyBadgeLabel.rectTransform, 0.08f, 0.06f, 0.92f, 0.28f);
            _keyBadge.SetActive(false);
        }
        /// <summary>共享双 Tab 面板：顶部「开盒 / 商店」；开盒为奶油寄存票 + 三按钮，商店为精简后的强化/道具列表。</summary>
        private void BuildBoxShopPanel()
        {
            var overlay = GalleryUI.Panel(_safeRoot, "BoxShopModal", GalleryUI.A(GachaVisualStyle.MaskWarm, 0.51f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform);
            _boxShopModal = overlay.gameObject;
            overlay.gameObject.AddComponent<CandyFadeIn>();

            GalleryUI.PlaceShadow(overlay.transform, "SheetShadow", 0.11f, 0.075f, 0.89f, 0.925f, 18f, 10f);
            var frame = GalleryUI.Panel(overlay.transform, "Sheet", GalleryUI.PinkMid, true);
            { var pop = frame.gameObject.AddComponent<CandyIntro>(); pop.fromScale = 0.94f; pop.duration = 0.15f; }
            GalleryUI.Place(frame.rectTransform, 0.11f, 0.075f, 0.89f, 0.925f);
            var sheet = GalleryUI.Panel(frame.transform, "SheetBody", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 4, 4, 4, 4);
            GalleryUI.ArtLayer(sheet.transform, "ArtPaper", GachaVisualStyle.Paper, Color.white, 0f, 0f, 1f, 1f);
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.955f, 0.92f, 0.55f), 0.01f, 0.56f, 0.99f, 0.992f);
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.10f), 0.01f, 0.01f, 0.99f, 0.22f);

            // 顶部 Tab 一栏：打开娃娃 / 能力强化（点击右下礼盒定位「打开娃娃」；Tab 快捷键定位「能力强化」；仍可自由切换）。
            _tabOpenButton = GalleryUI.Button(sheet.transform, "TabOpen", "打开娃娃", false, 28, true);
            GalleryUI.Place((RectTransform)_tabOpenButton.transform, 0.035f, 0.888f, 0.215f, 0.968f);
            _tabOpenText = _tabOpenButton.GetComponentInChildren<TMP_Text>();
            _tabOpenButton.onClick.AddListener(() => SetBoxShopTab(0));
            var tabOpenMark = GalleryUI.ArtLayer(_tabOpenButton.transform, "TabMark", GachaVisualStyle.GlossBand, GalleryUI.A(GalleryUI.CreamWhite, 0.94f), 0.34f, 0.08f, 0.66f, 0.22f);
            tabOpenMark.gameObject.SetActive(false);
            _tabShopButton = GalleryUI.Button(sheet.transform, "TabShop", "能力强化", false, 28, true);
            GalleryUI.Place((RectTransform)_tabShopButton.transform, 0.23f, 0.888f, 0.41f, 0.968f);
            _tabShopText = _tabShopButton.GetComponentInChildren<TMP_Text>();
            _tabShopButton.onClick.AddListener(() => SetBoxShopTab(1));
            var tabShopMark = GalleryUI.ArtLayer(_tabShopButton.transform, "TabMark", GachaVisualStyle.GlossBand, GalleryUI.A(GalleryUI.CreamWhite, 0.94f), 0.34f, 0.08f, 0.66f, 0.22f);
            tabShopMark.gameObject.SetActive(false);
            _boxShopCloseButton = GalleryUI.Button(sheet.transform, "BoxShopClose", "关闭", false, 24, true);
            GalleryUI.Place((RectTransform)_boxShopCloseButton.transform, 0.875f, 0.888f, 0.965f, 0.968f);
            _boxShopCloseButton.onClick.AddListener(() => SetBoxShopOpen(false));
            GalleryUI.RuleBetween(sheet.transform, "TabRule", 0.035f, 0.876f, 0.965f, GalleryUI.Line, 2f);
            FairgroundArt.Crest(sheet.transform);

            // ---------- 开盒 Tab ----------
            _openTabContent = GalleryUI.Node(sheet.transform, "OpenTabContent");
            GalleryUI.Place(_openTabContent, 0f, 0.03f, 1f, 0.865f);
            { var tabIn = _openTabContent.gameObject.AddComponent<CandyIntro>(); tabIn.useAlpha = true; tabIn.fromAlpha = 0f; tabIn.fromScale = 1f; tabIn.duration = 0.12f; tabIn.backOut = false; tabIn.slideY = -6f; }
            // 票面减高约 11%（455→390 逻辑像素），下方让位给「在仓品质 / 最近获得」两行信息，减少中部留白。
            var ticketFrame = GalleryUI.Panel(_openTabContent, "StashTicketFrame", GalleryUI.PinkMid);
            GalleryUI.Place(ticketFrame.rectTransform, 0.033f, 0.455f, 0.967f, 0.985f);
            var ticket = GalleryUI.Panel(ticketFrame.transform, "StashTicket", GalleryUI.CreamWhite);
            GalleryUI.Stretch(ticket.rectTransform, 3, 3, 3, 3);
            // 两侧伙伴从票底探出，中央保留真实库存数量和两处悬停热区。
            GalleryUI.ArtLayer(ticket.transform, "TicketSky", FairgroundArt.Load("Sky"), GalleryUI.A(Color.white,.43f), .008f,.042f,.992f,.965f);
            var left = AddDecor(ticket.transform,"LeftFriends",FairgroundArt.Load("Friends"),Color.white,.008f,.042f,.264f,.68f);
            var right = AddDecor(ticket.transform,"RightFriends",FairgroundArt.Load("Friends"),Color.white,.736f,.042f,.992f,.68f);
            left.rectTransform.pivot = new Vector2(0,0);
            right.rectTransform.localScale = new Vector3(-1,1,1); right.rectTransform.pivot = new Vector2(.5f,0);
            var dollGlow = GalleryUI.Panel(ticket.transform, "StashDollGlow", GalleryUI.A(GalleryUI.Butter, 0.50f)); dollGlow.sprite = GachaVisualStyle.Disc; dollGlow.type = Image.Type.Simple; dollGlow.preserveAspect = true; dollGlow.raycastTarget = false;
            GalleryUI.Place(dollGlow.rectTransform, 0.255f, 0.26f, 0.475f, 0.88f);
            var dollIcon = GalleryUI.Panel(ticket.transform, "StashDollIcon", Color.white); dollIcon.sprite = GachaVisualStyle.PlushDollIcon; dollIcon.type = Image.Type.Simple; dollIcon.preserveAspect = true; dollIcon.raycastTarget = false;
            GalleryUI.Place(dollIcon.rectTransform, 0.285f, 0.26f, 0.445f, 0.88f);
            _stashCount = GalleryUI.Number(ticket.transform, "StashCount", "× 0", 64, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_stashCount.rectTransform, 0.46f, 0.34f, 0.78f, 0.80f);
            // 稀有/珍品计数行（×N 下方）：稀有=紫 / 珍品=深金；各带 hover 说明气泡（默认隐藏，位于文字上方、不挡按钮）。
            _rareCountText = GalleryUI.Number(ticket.transform, "RareCount", "稀有娃娃 × 0", 23, GachaVisualStyle.RareInk, TextAlignmentOptions.MidlineRight, false);
            GalleryUI.Place(_rareCountText.rectTransform, 0.20f, 0.075f, 0.49f, 0.215f);
            _rareCountText.raycastTarget = true;
            _treasureCountText = GalleryUI.Number(ticket.transform, "TreasureCount", "珍品娃娃 × 0", 23, GachaVisualStyle.TreasureInk, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_treasureCountText.rectTransform, 0.51f, 0.075f, 0.80f, 0.215f);
            _treasureCountText.raycastTarget = true;
            var rareTip = GalleryUI.Panel(ticket.transform, "RareTip", GalleryUI.A(GalleryUI.CreamWhite, 0.99f), false, true);
            GalleryUI.Place(rareTip.rectTransform, 0.10f, 0.245f, 0.60f, 0.355f);
            GalleryUI.Frame(rareTip.transform, "RareTipBorder", GalleryUI.A(GachaVisualStyle.RareInk, 0.85f), 1.5f);
            var rareTipText = GalleryUI.Text(rareTip.transform, "RareTipText", "稀有品相：开卡 4★ 起", 18, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(rareTipText.rectTransform, 0.04f, 0.10f, 0.96f, 0.90f);
            rareTip.gameObject.SetActive(false);
            var rareHover = _rareCountText.gameObject.AddComponent<TipHover>(); rareHover.tip = rareTip.gameObject;
            var treasTip = GalleryUI.Panel(ticket.transform, "TreasureTip", GalleryUI.A(GalleryUI.CreamWhite, 0.99f), false, true);
            GalleryUI.Place(treasTip.rectTransform, 0.42f, 0.245f, 0.88f, 0.355f);
            GalleryUI.Frame(treasTip.transform, "TreasureTipBorder", GalleryUI.A(GachaVisualStyle.TreasureInk, 0.85f), 1.5f);
            var treasTipText = GalleryUI.Text(treasTip.transform, "TreasureTipText", "珍品品相：开卡 5★ 起", 18, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(treasTipText.rectTransform, 0.04f, 0.10f, 0.96f, 0.90f);
            treasTip.gameObject.SetActive(false);
            var treasHover = _treasureCountText.gameObject.AddComponent<TipHover>(); treasHover.tip = treasTip.gameObject;

            // 开盒 Tab 三按钮：单抽（1）/ 十连（10，仓库不足 10 时禁用+变暗）/ 全开（一次开完当前仓库全部，按点击时 pending 数量）。
            // 节点名保持 OpenOne/OpenTen/OpenHundred 兼容脚本；每个按钮挂 CanvasGroup 由 RefreshHUD 控制可用态与变暗。
            // 三个开盒按钮统一同宽同高同字号（.035–.30 / .3675–.6325 / .70–.965，y .185–.325，32px）；仅配色按库存动态主按钮/幽灵。
            _open1 = GalleryUI.Button(_openTabContent, "OpenOne", "单抽", false, 32, true); GalleryUI.Place((RectTransform)_open1.transform, 0.035f, 0.185f, 0.30f, 0.325f); _open1.onClick.AddListener(() => OpenGacha(1));
            _open10 = GalleryUI.Button(_openTabContent, "OpenTen", "十连", true, 32, true); GalleryUI.Place((RectTransform)_open10.transform, 0.3675f, 0.185f, 0.6325f, 0.325f); _open10.onClick.AddListener(() => OpenGacha(10));
            _open100 = GalleryUI.Button(_openTabContent, "OpenHundred", "全开", false, 32, true); GalleryUI.Place((RectTransform)_open100.transform, 0.70f, 0.185f, 0.965f, 0.325f);
            _open100.onClick.AddListener(() => OpenGacha(_store != null ? _store.State.dollStash.Count : 0));
            StyleButton(_open100, GalleryUI.Mint, GalleryUI.Cocoa);
            // 非主按钮加浅玫瑰细描边（幽灵感；红主时边框与红底同色系不抢）。
            _open1Border = GalleryUI.Frame(_open1.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            _open100Border = GalleryUI.Frame(_open100.transform, "GhostBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.86f), 1.5f);
            _open1Group = _open1.gameObject.AddComponent<CanvasGroup>();
            _open10Group = _open10.gameObject.AddComponent<CanvasGroup>();
            _open100Group = _open100.gameObject.AddComponent<CanvasGroup>();
            // 十连不足提示：默认隐藏的奶油小气泡（TenTip，位于按钮上方、不遮按钮/票面）；仅悬停禁用十连时显示（TenHoverTip），移出即隐藏。
            var tenTip = GalleryUI.Panel(_openTabContent, "TenTip", GalleryUI.A(GalleryUI.CreamWhite, 0.98f), false, true);
            GalleryUI.Place(tenTip.rectTransform, 0.315f, 0.335f, 0.685f, 0.405f);
            GalleryUI.Frame(tenTip.transform, "TenTipBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.90f), 1.5f);
            _tenReason = GalleryUI.Text(tenTip.transform, "TenReason", "仓库需 10 只", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(_tenReason.rectTransform, 0.05f, 0.12f, 0.95f, 0.88f);
            tenTip.gameObject.SetActive(false);
            _tenHoverTip = _open10.gameObject.AddComponent<TenHoverTip>();
            _tenHoverTip.button = _open10; _tenHoverTip.tip = tenTip.gameObject;
            // 单抽/全开禁用 hover 提示（空仓时显示「仓库暂无娃娃」）；与十连同用一个 TenHoverTip 组件逻辑。
            var singleTip = GalleryUI.Panel(_openTabContent, "SingleTip", GalleryUI.A(GalleryUI.CreamWhite, 0.98f), false, true);
            GalleryUI.Place(singleTip.rectTransform, 0.0725f, 0.335f, 0.2625f, 0.405f);
            GalleryUI.Frame(singleTip.transform, "SingleTipBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.90f), 1.5f);
            var singleTipText = GalleryUI.Text(singleTip.transform, "SingleTipText", "仓库暂无娃娃", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(singleTipText.rectTransform, 0.05f, 0.12f, 0.95f, 0.88f);
            singleTip.gameObject.SetActive(false);
            var singleHover = _open1.gameObject.AddComponent<TenHoverTip>(); singleHover.button = _open1; singleHover.tip = singleTip.gameObject;
            var allTip = GalleryUI.Panel(_openTabContent, "AllTip", GalleryUI.A(GalleryUI.CreamWhite, 0.98f), false, true);
            GalleryUI.Place(allTip.rectTransform, 0.7375f, 0.335f, 0.9275f, 0.405f);
            GalleryUI.Frame(allTip.transform, "AllTipBorder", GalleryUI.A(GalleryUI.StrawberryLight, 0.90f), 1.5f);
            var allTipText = GalleryUI.Text(allTip.transform, "AllTipText", "仓库暂无娃娃", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(allTipText.rectTransform, 0.05f, 0.12f, 0.95f, 0.88f);
            allTip.gameObject.SetActive(false);
            var allHover = _open100.gameObject.AddComponent<TenHoverTip>(); allHover.button = _open100; allHover.tip = allTip.gameObject;

            // ---------- 商店 Tab（精简：名称/等级/效果/价格；复用原有强化与道具数据） ----------
            _shopTabContent = GalleryUI.Node(sheet.transform, "ShopTabContent");
            { var tabIn = _shopTabContent.gameObject.AddComponent<CandyIntro>(); tabIn.useAlpha = true; tabIn.fromAlpha = 0f; tabIn.fromScale = 1f; tabIn.duration = 0.12f; tabIn.backOut = false; tabIn.slideY = -6f; }
            GalleryUI.Place(_shopTabContent, 0f, 0.03f, 1f, 0.865f);
            var balanceTag = GalleryUI.Text(_shopTabContent, "BalanceTag", "可用余额", 24, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(balanceTag.rectTransform, 0.045f, 0.885f, 0.145f, 0.955f);
            // 余额（金额）用 Noto 粗体。
            _shopMoney = GalleryUI.Number(_shopTabContent, "Balance", "", 27, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, false); GalleryUI.Place(_shopMoney.rectTransform, 0.155f, 0.872f, 0.60f, 0.968f);
            // 夹取中提示（仅夹取流程中显示；不遮余额/行、不置暗按钮）：爪类强化本次夹取结束后生效。
            _shopGrabHint = GalleryUI.Text(_shopTabContent, "ShopGrabHint", "夹取中：爪类强化将在本次夹取结束后生效", 17, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineRight, true, false);
            GalleryUI.Place(_shopGrabHint.rectTransform, 0.60f, 0.862f, 0.975f, 0.972f);
            _shopGrabHint.gameObject.SetActive(false);
            _shopScroll = GalleryUI.ScrollGrid(_shopTabContent, "ShopScroll", out _shopContent, out var grid); GalleryUI.Place((RectTransform)_shopScroll.transform, 0.025f, 0.0f, 0.975f, 0.862f);
            // 去掉底部白色渐隐罩/小箭头（用户反馈：遮住最下方两行升级文字）；滚动列表底部行完整可读。
            var responsive = _shopContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 520; responsive.maxColumns = 2; responsive.fixedHeight = 184;

            _shopTabContent.gameObject.SetActive(false);
            _boxShopModal.SetActive(false);
            SetBoxShopTab(0);
        }
        private RectTransform Modal(Transform parent, string name, out GameObject root, string title, float x0 = 0.07f, float y0 = 0.06f, float x1 = 0.93f, float y1 = 0.94f)
        {
            var overlay = GalleryUI.Panel(parent, name, GalleryUI.A(GachaVisualStyle.MaskWarm, 0.53f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform); root = overlay.gameObject;
            overlay.gameObject.AddComponent<CandyFadeIn>();
            GalleryUI.PlaceShadow(overlay.transform, "SheetShadow", x0, y0, x1, y1, 18f, 10f);
            var frame = GalleryUI.Panel(overlay.transform, "Sheet", GalleryUI.PinkMid, true);
            { var pop = frame.gameObject.AddComponent<CandyIntro>(); pop.fromScale = 0.94f; pop.duration = 0.15f; }
            GalleryUI.Place(frame.rectTransform, x0, y0, x1, y1);
            var sheet = GalleryUI.Panel(frame.transform, "SheetBody", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 4, 4, 4, 4);
            // 统一面板质感：顶部暖奶油柔光 + 底部暖影 + 右上小星饰（全部在内容之下、非射线，不参与圆角扫描）。
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.955f, 0.92f, 0.62f), 0.02f, 0.52f, 0.98f, 0.992f);
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.13f), 0.02f, 0.01f, 0.98f, 0.30f);
            GalleryUI.Star(sheet.transform, "ArtSheetStar", 0.812f, 0.892f, 0.858f, 0.955f, GalleryUI.A(GalleryUI.Butter, 0.92f));
            GalleryUI.ArtLayer(sheet.transform, "ArtSheetStarGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.22f), 0.795f, 0.875f, 0.875f, 0.975f);
            GalleryUI.ArtLayer(sheet.transform, "ArtPaper", GachaVisualStyle.Paper, Color.white, 0f, 0f, 1f, 1f);
            AddDecor(sheet.transform, "CollectorPin", GachaVisualStyle.PlushDollIcon, Color.white, .022f,.848f,.141f,.986f);
            var text = GalleryUI.Text(sheet.transform, "Title", title, 42, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(text.rectTransform, 0.155f, 0.855f, 0.80f, 0.95f);
            GalleryUI.RuleBetween(sheet.transform, "TitleRule", 0.035f, 0.842f, 0.965f, GalleryUI.Line, 2f);
            return sheet.rectTransform;
        }
        private Button ModalClose(Transform sheet, Action action)
        {
            var close = GalleryUI.Button(sheet, "Close", "关闭", false, 24, true); GalleryUI.Place((RectTransform)close.transform, 0.875f, 0.885f, 0.965f, 0.955f); close.onClick.AddListener(() => action()); return close;
        }
        private void BuildCollection()
        {
            // 图鉴只在暂停菜单里打开：挂在 _menuRoot 下、盖在暂停菜单之上；关闭后回到暂停菜单（timeScale 保持 0）。
            // 按用户要求：图鉴内不再放「重新开始…」按钮（重开只在暂停菜单/胜利结算里）。
            var sheet = Modal(_menuRoot, "CollectionModal", out _collectionModal, "图鉴"); ModalClose(sheet, () => SetCollectionOpen(false));
            // 已收集说明含计数 → Noto 粗体。
            _collectionStat = GalleryUI.Number(sheet, "CollectionStats", "", 20, GalleryUI.CocoaSoft, TextAlignmentOptions.MidlineLeft, false); GalleryUI.Place(_collectionStat.rectTransform, 0.035f, 0.786f, 0.675f, 0.838f);
            // 图鉴完成度进度条（右侧胶囊 + 草莓填充；只改填充宽度，不重建节点）。
            var cpTrack = GalleryUI.Panel(sheet, "CollectionProgress", GalleryUI.PinkMid, false, true); GalleryUI.Place(cpTrack.rectTransform, 0.695f, 0.788f, 0.965f, 0.836f);
            GalleryUI.ArtLayer(cpTrack.transform, "ProgressGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.52f), 0.02f, 0.46f, 0.98f, 0.95f);
            GalleryUI.ArtLayer(cpTrack.transform, "ProgressShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.12f), 0.02f, 0.05f, 0.98f, 0.48f);
            _collectionFill = GalleryUI.Panel(cpTrack.transform, "Fill", GalleryUI.Strawberry, false, true);
            GalleryUI.Place(_collectionFill.rectTransform, 0.008f, 0.12f, 0.012f, 0.88f);
            string[] labels = { "全部", "3★ 精良", "4★ 史诗", "5★ 传说", "6★ 神话" };
            for (int i = 0; i < labels.Length; i++)
            {
                int value = i == 0 ? 0 : i + 2;
                var button = GalleryUI.Button(sheet, "Filter_" + value, labels[i], false, 24, true); GalleryUI.Place((RectTransform)button.transform, 0.035f + i * 0.19f, 0.712f, 0.213f + i * 0.19f, 0.778f);
                button.onClick.AddListener(() => { _filter = value; RebuildCollectionContent(); _collectionScroll.verticalNormalizedPosition = 1; }); _filterButtons.Add(button);
            }
            _collectionScroll = GalleryUI.ScrollGrid(sheet, "CollectionScroll", out _collectionContent, out var grid); GalleryUI.Place((RectTransform)_collectionScroll.transform, 0.025f, 0.035f, 0.975f, 0.696f);
            var responsive = _collectionContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 220; responsive.maxColumns = 6; responsive.aspect = 0.86f;
            _collectionModal.SetActive(false);
        }
        private void BuildVictory()
        {
            var sheet = Modal(_safeRoot, "VictoryModal", out _victoryModal, "成功逃离娃娃屋！", 0.2f, 0.13f, 0.8f, 0.87f);
            // 结算统计含金额/数量 → Noto 粗体（混合文案整段粗体）。
            _victoryStats = GalleryUI.Number(sheet, "Stats", "", 24, GalleryUI.Cocoa, TextAlignmentOptions.Center, true); GalleryUI.Place(_victoryStats.rectTransform, 0.07f, 0.225f, 0.93f, 0.80f);
            var keep = GalleryUI.Button(sheet, "Continue", "继续收集", true, 24, true); GalleryUI.Place((RectTransform)keep.transform, 0.07f, 0.07f, 0.48f, 0.185f); keep.onClick.AddListener(() => { _victoryModal.SetActive(false); LockInputs(); });
            var restart = GalleryUI.Button(sheet, "Restart", "重新开始", false, 22, true); GalleryUI.Place((RectTransform)restart.transform, 0.52f, 0.07f, 0.93f, 0.185f); restart.onClick.AddListener(RequestReset);
            StyleButton(restart, GalleryUI.Peach, GalleryUI.Cocoa);
            _victoryModal.SetActive(false);
        }
        private void BuildConfirmation()
        {
            // 重置确认挂在最上层 _topRoot：暂停中从暂停菜单触发、自由区、抓取中都能盖住。
            var sheet = Modal(_topRoot, "ResetConfirmation", out _confirmModal, "重新开始？", 0.25f, 0.26f, 0.75f, 0.76f);
            _confirmText = GalleryUI.Text(sheet, "Warning", "", 24, GalleryUI.Cocoa, TextAlignmentOptions.Center, false, true); GalleryUI.Place(_confirmText.rectTransform, 0.07f, 0.27f, 0.93f, 0.80f);
            var cancel = GalleryUI.Button(sheet, "Cancel", "继续当前旅程", true, 24, true); GalleryUI.Place((RectTransform)cancel.transform, 0.07f, 0.08f, 0.48f, 0.21f); cancel.onClick.AddListener(CancelConfirmation);
            var confirm = GalleryUI.Button(sheet, "ConfirmReset", "确认重新开始", false, 22, true); GalleryUI.Place((RectTransform)confirm.transform, 0.52f, 0.08f, 0.93f, 0.21f); confirm.onClick.AddListener(ConfirmReset);
            StyleButton(confirm, GalleryUI.Peach, GalleryUI.Cocoa);
            _confirmModal.SetActive(false);
        }
        private void BuildGacha()
        {
            var overlay = GalleryUI.Panel(_safeRoot, "GachaOverlay", GalleryUI.PinkSoft, true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform);
            _gachaStage = overlay.gameObject.AddComponent<GachaStageUI>(); _gachaStage.overlayRoot = overlay.gameObject;
            var root = GalleryUI.Node(overlay.transform, "StageRoot"); GalleryUI.Stretch(root); _gachaStage.stageShakeRoot = root;
            FairgroundArt.Sky(root, .45f);
            AddBlob(root, "StageHaloCream", GalleryUI.A(GalleryUI.CreamWhite,.78f), .08f,.05f,.92f,.97f);
            var stageRays = GalleryUI.ArtLayer(root, "StageRays", GachaVisualStyle.Rays, GalleryUI.A(GalleryUI.Butter, 0.20f), 0.11f, 0.04f, 0.89f, 0.90f);
            _gachaStage.stageRaysRt = stageRays.rectTransform; _gachaStage.stageRaysImage = stageRays;
            AddDecor(root, "StageBrandBerry", GachaVisualStyle.PlushDollIcon, Color.white, 0.003f, 0.934f, 0.039f, 0.996f);
            AddDecor(root, "StageSparkA", GachaVisualStyle.Star, GalleryUI.A(GalleryUI.Strawberry, 0.62f), 0.895f, 0.30f, 0.918f, 0.335f);
            AddDecor(root, "StageSparkB", GachaVisualStyle.Star, GalleryUI.A(GalleryUI.Butter, 0.85f), 0.092f, 0.56f, 0.112f, 0.592f);
            AddDecor(root, "StageSparkC", GachaVisualStyle.Heart, GalleryUI.A(GalleryUI.Peach, 0.55f), 0.045f, 0.14f, 0.073f, 0.183f);
            var caption = GalleryUI.Text(root, "StageCaption", "亿万娃娃屋", 32, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(caption.rectTransform, 0.040f, 0.94f, 0.25f, 0.99f);
            // 用户要求：抽卡顶部「午夜玻璃珍品店」副题与稀有度统计条均删除。
            _gachaStage.btnSkip = GachaButton(root, "SkipPresentation", "跳过演出", GalleryUI.A(GalleryUI.CreamWhite, 0.96f), GalleryUI.Cocoa, 20, true); GalleryUI.Place((RectTransform)_gachaStage.btnSkip.transform, 0.86f, 0.932f, 0.975f, 0.990f);
            var burst = GalleryUI.Node(root, "PlushBurst"); GalleryUI.Place(burst, 0.03f, 0.04f, 0.97f, 0.92f); _gachaStage.burstPanel = burst.gameObject;
            // 拆封待机美术：背后星芒（随最高星级染色、慢转）+ 底座柔光 + 环绕星光（全部非射线）。
            var burstRays = GalleryUI.ArtLayer(burst, "BurstRays", GachaVisualStyle.Rays, GalleryUI.A(GalleryUI.Butter, 0.42f), 0.16f, 0.11f, 0.84f, 0.90f);
            _gachaStage.burstRaysImage = burstRays;
            // 含数量（×N）的标题用 Noto 粗体（整批拆封 ×10 / 本批藏品 ×100），快乐体只保留纯中文标题/名称/按钮。
            _gachaStage.burstBadgeText = GalleryUI.Number(burst, "BatchCaption", "", 52, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, false); GalleryUI.Place(_gachaStage.burstBadgeText.rectTransform, 0.08f, 0.79f, 0.92f, 0.91f);
            var aura = GalleryUI.Panel(burst, "PlushAura", Color.white); aura.sprite = GachaVisualStyle.Disc; aura.type = Image.Type.Simple; aura.raycastTarget = false; GalleryUI.Place(aura.rectTransform, 0.23f, 0.17f, 0.77f, 0.86f); _gachaStage.burstAuraImage = aura;
            var haloRing = GalleryUI.Panel(burst, "PlushRing", Color.white); haloRing.sprite = Resources.Load<Sprite>("FairgroundCards/Orbit") ?? GachaVisualStyle.Ring; haloRing.type = Image.Type.Simple; haloRing.preserveAspect = true; haloRing.raycastTarget = false;
            GalleryUI.Place(haloRing.rectTransform, 0.29f, 0.20f, 0.71f, 0.79f);
            // 拆封待机美术：底座柔光（蜜桃/奶油双层）+ 环绕的四角星（慢转）。
            GalleryUI.ArtLayer(burst, "BurstPedestal", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.58f), 0.24f, 0.16f, 0.76f, 0.35f);
            GalleryUI.ArtLayer(burst, "BurstPedestalCore", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.CreamWhite, 0.55f), 0.32f, 0.195f, 0.68f, 0.325f);
            var burstOrbit = GalleryUI.Node(burst, "BurstOrbit"); GalleryUI.Place(burstOrbit, 0.20f, 0.14f, 0.80f, 0.86f);
            GalleryUI.Star(burstOrbit, "OrbitStarA", 0.483f, 0.925f, 0.517f, 0.975f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            GalleryUI.Star(burstOrbit, "OrbitStarB", 0.952f, 0.472f, 0.986f, 0.522f, GalleryUI.A(GalleryUI.CreamWhite, 0.95f));
            GalleryUI.Star(burstOrbit, "OrbitStarC", 0.483f, 0.025f, 0.517f, 0.075f, GalleryUI.A(GalleryUI.StrawberryLight, 0.95f));
            GalleryUI.Star(burstOrbit, "OrbitStarD", 0.014f, 0.472f, 0.048f, 0.522f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            _gachaStage.burstOrbitRt = burstOrbit;
            GalleryUI.Star(burst, "BurstSparkL", 0.085f, 0.60f, 0.125f, 0.70f, GalleryUI.A(GalleryUI.StrawberryLight, 0.85f));
            GalleryUI.Star(burst, "BurstSparkR", 0.875f, 0.58f, 0.915f, 0.68f, GalleryUI.A(GalleryUI.Butter, 0.90f));
            var plushBounds = GalleryUI.Node(burst, "PlushBounds"); GalleryUI.Place(plushBounds, 0.31f, 0.20f, 0.69f, 0.78f);
            var plushRt = GalleryUI.Node(plushBounds, "BurstPlush"); GalleryUI.Stretch(plushRt);
            var plushImage = plushRt.gameObject.AddComponent<Image>();
            plushImage.sprite = GachaVisualStyle.GiftBox(RarityTier.Mythic6); plushImage.type = Image.Type.Simple; plushImage.preserveAspect = true; plushImage.raycastTarget = true; plushImage.color = Color.white;
            var plushButton = plushRt.gameObject.AddComponent<Button>(); plushButton.targetGraphic = plushImage; plushButton.transition = Selectable.Transition.None;
            var aspect = plushRt.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            _gachaStage.burstDollButton = plushButton; _gachaStage.burstDollImage = plushImage;
            // F2：明显主 CTA「点击拆开」（与礼盒本体都可点，弹跳待机）；提示降为辅助小字。
            var burstCta = GachaButton(burst, "BurstCta", "点击拆开", GalleryUI.Strawberry, GalleryUI.CreamWhite, 30, true); GalleryUI.Place((RectTransform)burstCta.transform, 0.395f, 0.092f, 0.605f, 0.188f);
            _gachaStage.burstCta = burstCta;
            _gachaStage.burstHintText = GalleryUI.Text(burst, "BurstHint", "", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, true); GalleryUI.Place(_gachaStage.burstHintText.rectTransform, 0.08f, 0.006f, 0.92f, 0.086f);
            var panel = GalleryUI.Node(root, "GachaResults"); GalleryUI.Place(panel, 0, 0, 1, 0.935f); _gachaStage.cardsPanel = panel.gameObject;
            // 美术升级：卡阵背后的聚光柔光 + 出货横幅的奶油彩带/光晕/星饰（常规态低调，5★/6★ 出货时按星级染色并弹跳）。
            GalleryUI.ArtLayer(panel, "CardsRibbonA", GachaVisualStyle.GlossBand, GalleryUI.A(GalleryUI.Butter, 0.16f), 0.02f, 0.24f, 0.98f, 0.40f).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            GalleryUI.ArtLayer(panel, "CardsRibbonB", GachaVisualStyle.GlossBand, GalleryUI.A(GalleryUI.PeachLight, 0.20f), 0.02f, 0.58f, 0.98f, 0.74f).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            GalleryUI.ArtLayer(panel, "CardsGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.CreamWhite, 0.56f), 0.14f, 0.16f, 0.86f, 0.875f);
            GalleryUI.Star(panel, "CardsSparkA", 0.075f, 0.60f, 0.11f, 0.655f, GalleryUI.A(GalleryUI.Butter, 0.75f));
            GalleryUI.Star(panel, "CardsSparkB", 0.89f, 0.505f, 0.925f, 0.56f, GalleryUI.A(GalleryUI.StrawberryLight, 0.78f));
            GalleryUI.Star(panel, "CardsSparkC", 0.10f, 0.30f, 0.13f, 0.345f, GalleryUI.A(GalleryUI.StrawberryLight, 0.62f));
            var bannerAura = GalleryUI.ArtLayer(panel, "BannerAura", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.StrawberryLight, 0f), 0.20f, 0.858f, 0.80f, 0.999f);
            _gachaStage.bannerAuraImage = bannerAura;
            var bannerRibbon = GalleryUI.Panel(panel, "BannerRibbon", GalleryUI.A(GalleryUI.CreamWhite, 0.86f), false, true);
            GalleryUI.Place(bannerRibbon.rectTransform, 0.16f, 0.884f, 0.84f, 0.997f);
            GalleryUI.ArtLayer(bannerRibbon.transform, "BannerRibbonGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.55f), 0.01f, 0.48f, 0.99f, 0.985f);
            GalleryUI.ArtLayer(bannerRibbon.transform, "BannerRibbonShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.20f), 0.01f, 0.015f, 0.99f, 0.48f);
            _gachaStage.bannerRibbonImage = bannerRibbon;
            _gachaStage.bannerStarL = GalleryUI.Star(panel, "BannerStarL", 0.128f, 0.916f, 0.160f, 0.970f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            _gachaStage.bannerStarR = GalleryUI.Star(panel, "BannerStarR", 0.840f, 0.916f, 0.872f, 0.970f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            _gachaStage.bannerTitleText = GalleryUI.Number(panel, "DropBanner", "本批藏品", 46, GalleryUI.Cocoa, TextAlignmentOptions.Center, true); GalleryUI.Place(_gachaStage.bannerTitleText.rectTransform, 0.06f, 0.892f, 0.94f, 0.988f);
            _gachaStage.bannerTitleRt = _gachaStage.bannerTitleText.rectTransform;
            // 稀有度统计条已删除：不创建 summaryCountsText 节点（字段保持 null）。
            var scroll = GalleryUI.ScrollGrid(panel, "CardsScroll", out var content, out var grid, 36f); GalleryUI.Place((RectTransform)scroll.transform, 0.018f, 0.183f, 0.982f, 0.842f);
            // 单开/十连内容不溢出时不显示右侧滑条；百连才临时出现（ScrollRect 自己负责增删与视口）。
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0f);
            var bar = scroll.verticalScrollbar; var track = bar.GetComponent<Image>(); track.color = GalleryUI.A(GalleryUI.CreamWhite, 0.94f); track.sprite = GachaVisualStyle.Pill; track.type = Image.Type.Sliced;
            var thumb = bar.targetGraphic as Image; thumb.color = GalleryUI.Strawberry; thumb.sprite = GachaVisualStyle.Pill; thumb.type = Image.Type.Sliced;
            var barColors = bar.colors; barColors.normalColor = Color.white; barColors.highlightedColor = new Color(1.08f, 1.02f, 1.02f, 1f); barColors.pressedColor = GalleryUI.StrawberryLight; bar.colors = barColors;
            _gachaStage.cardsScrollRect = scroll; _gachaStage.cardsContent = content; _gachaStage.cardsGrid = grid;
            _gachaStage.scrollProgressText = GalleryUI.Number(panel, "VisibleRange", "", 18, GalleryUI.CocoaSoft, TextAlignmentOptions.Center, false); GalleryUI.Place(_gachaStage.scrollProgressText.rectTransform, 0.04f, 0.146f, 0.96f, 0.180f);
            GalleryUI.PlaceShadow(panel, "PayoutShadow", 0.03f, 0.020f, 0.97f, 0.136f, 8f, 6f);
            var footer = GalleryUI.Panel(panel, "PayoutBar", GalleryUI.A(GalleryUI.CreamWhite, 0.98f), true, false); GalleryUI.Place(footer.rectTransform, 0.03f, 0.020f, 0.97f, 0.136f);
            // 结算底栏糖果质感：顶部柔光 + 底部暖影（放在内容之下，不遮按钮/金额）。
            var pShade = GalleryUI.ArtLayer(footer.transform, "PayoutShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.26f), 0.012f, 0.015f, 0.988f, 0.48f); pShade.transform.SetAsFirstSibling();
            var pGloss = GalleryUI.ArtLayer(footer.transform, "PayoutGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.60f), 0.012f, 0.48f, 0.988f, 0.985f); pGloss.transform.SetAsFirstSibling();
            // 原 PayoutEdge（细长草莓粉横线）会横穿底栏金额显示，已按用户反馈移除；底栏只保留柔光/暖影。
            _gachaStage.critBadgeText = GalleryUI.Number(footer.transform, "BidBonus", "", 18, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, false); GalleryUI.Place(_gachaStage.critBadgeText.rectTransform, 0.035f, 0.70f, 0.34f, 0.95f);
            _gachaStage.btnRevealAll = GachaButton(footer.transform, "RevealAll", "一键全翻", GalleryUI.Peach, GalleryUI.Cocoa, 24, true); GalleryUI.Place((RectTransform)_gachaStage.btnRevealAll.transform, 0.36f, 0.14f, 0.55f, 0.75f);
            _gachaStage.btnOpenAgain = GachaButton(footer.transform, "OpenAgain", "再拆", GalleryUI.Butter, GalleryUI.Cocoa, 24, true); GalleryUI.Place((RectTransform)_gachaStage.btnOpenAgain.transform, 0.57f, 0.14f, 0.76f, 0.75f);
            _gachaStage.btnOpenAgainText = _gachaStage.btnOpenAgain.GetComponentInChildren<TMP_Text>();
            // 「再拆」按钮：中文动作快乐体 + 数量（N 件）Noto 粗体；仓库为空时整个按钮隐藏（不再显示「仓库空了」），收钱离场加宽补位。
            if (_gachaStage.btnOpenAgainText != null) { _gachaStage.btnOpenAgainText.alignment = TextAlignmentOptions.MidlineRight; GalleryUI.Place(_gachaStage.btnOpenAgainText.rectTransform, 0.06f, 0.12f, 0.46f, 0.88f); }
            _gachaStage.btnOpenAgainCount = GalleryUI.Number(_gachaStage.btnOpenAgain.transform, "OpenAgainCount", "", 22, GalleryUI.Cocoa, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(_gachaStage.btnOpenAgainCount.rectTransform, 0.48f, 0.12f, 0.94f, 0.88f);
            _gachaStage.btnClaimClose = GachaButton(footer.transform, "ClaimFinish", "收钱离场", GalleryUI.Strawberry, GalleryUI.CreamWhite, 24, true); GalleryUI.Place((RectTransform)_gachaStage.btnClaimClose.transform, 0.78f, 0.14f, 0.975f, 0.75f);
            // 金额与整批加价同在固定底栏，卡阵滚动不会带走结算信息；在底栏之后创建以确保绘制在其上方。
            _gachaStage.totalMoneyText = GalleryUI.Number(panel, "PayoutValue", "", 42, GalleryUI.StrawberryDeep, TextAlignmentOptions.MidlineLeft, false); GalleryUI.Place(_gachaStage.totalMoneyText.rectTransform, 0.045f, 0.024f, 0.34f, 0.101f);
            // F3 5★/6★ 专属展示层（默认隐藏）：压暗舞台（挡误点）+ 放射星芒 + 柔光 + 奶油放大卡（星级专属框/图窗/药丸/名/价）。
            var rareFocus = GalleryUI.Node(root, "RareFocus"); GalleryUI.Stretch(rareFocus); rareFocus.gameObject.SetActive(false); _gachaStage.rareFocusRoot = rareFocus.gameObject;
            var rfDim = GalleryUI.Panel(rareFocus, "FocusDim", GalleryUI.A(GalleryUI.Cocoa, 0f), true); rfDim.sprite = null; rfDim.type = Image.Type.Simple; GalleryUI.Stretch(rfDim.rectTransform); _gachaStage.rareFocusDim = rfDim;
            var rfRays = GalleryUI.ArtLayer(rareFocus, "FocusRays", GachaVisualStyle.Rays, GalleryUI.A(GalleryUI.Butter, 0.58f), 0.16f, 0.02f, 0.84f, 0.98f); rfRays.preserveAspect = true; _gachaStage.rareFocusRays = rfRays;
            var rfGlow = GalleryUI.ArtLayer(rareFocus, "FocusGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.55f), 0.22f, 0.10f, 0.78f, 0.92f); _gachaStage.rareFocusGlow = rfGlow;
            // 6★ 静态多色彩虹环（FocusCard 之后方；粉/金/薄荷/蓝/紫同时可见，缓慢旋转+呼吸；5★ 隐藏）。
            var rfRainbow = GalleryUI.ArtLayer(rareFocus, "FocusRainbowRing", GachaVisualStyle.RainbowRing, new Color(1f, 1f, 1f, 0f), 0.30f, 0.11f, 0.70f, 0.81f);
            rfRainbow.preserveAspect = true; rfRainbow.raycastTarget = false; rfRainbow.gameObject.SetActive(false); _gachaStage.rareFocusRainbowRing = rfRainbow;
            GalleryUI.PlaceShadow(rareFocus, "FocusShadow", 0.385f, 0.165f, 0.615f, 0.755f, 20f, 12f);
            var rfCard = GalleryUI.Node(rareFocus, "FocusCard"); GalleryUI.Place(rfCard, 0.385f, 0.165f, 0.615f, 0.755f); _gachaStage.rareFocusCardRt = rfCard;
            var rfFrame = GalleryUI.Panel(rfCard, "FocusFrame", GachaVisualStyle.Accent(RarityTier.Legend5)); GalleryUI.Stretch(rfFrame.rectTransform); _gachaStage.rareFocusFrame = rfFrame;
            var rfBody = GalleryUI.Panel(rfFrame.transform, "FocusBody", GalleryUI.CreamWhite); GalleryUI.Stretch(rfBody.rectTransform, 5f, 5f, 5f, 5f);
            GalleryUI.ArtLayer(rfBody.transform, "FocusBodyGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.97f, 0.93f, 0.62f), 0.012f, 0.52f, 0.988f, 0.99f);
            GalleryUI.ArtLayer(rfBody.transform, "FocusBodyShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.16f), 0.012f, 0.012f, 0.988f, 0.36f);
            var rfPill = GalleryUI.Panel(rfBody.transform, "FocusRarityPill", GachaVisualStyle.AccentSoft(RarityTier.Legend5), false, true); GalleryUI.Place(rfPill.rectTransform, 0.055f, 0.885f, 0.945f, 0.965f); _gachaStage.rareFocusRarityBg = rfPill;
            GalleryUI.ArtLayer(rfPill.transform, "PillGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.52f), 0.02f, 0.46f, 0.98f, 0.95f);
            _gachaStage.rareFocusRarityText = GalleryUI.Text(rfPill.transform, "FocusRarity", "", 24, GachaVisualStyle.AccentText(RarityTier.Legend5), TextAlignmentOptions.Center, true, false); GalleryUI.Stretch(_gachaStage.rareFocusRarityText.rectTransform, 8, 0, 8, 0);
            var rfArt = GalleryUI.Panel(rfBody.transform, "FocusArtwork", GachaVisualStyle.CocoaWindow); GalleryUI.Place(rfArt.rectTransform, 0.06f, 0.335f, 0.94f, 0.865f);
            var rfArtGlow = GalleryUI.Panel(rfArt.transform, "FocusArtGlow", Color.white); rfArtGlow.sprite = GachaVisualStyle.Disc; rfArtGlow.type = Image.Type.Simple; rfArtGlow.preserveAspect = true; rfArtGlow.raycastTarget = false; GalleryUI.Place(rfArtGlow.rectTransform, 0.07f, 0.02f, 0.93f, 0.98f); _gachaStage.rareFocusArtGlow = rfArtGlow;
            var rfIcon = GalleryUI.Panel(rfArt.transform, "FocusIcon", Color.white); rfIcon.type = Image.Type.Simple; rfIcon.preserveAspect = true; rfIcon.raycastTarget = false; GalleryUI.Stretch(rfIcon.rectTransform, 14, 10, 14, 10); _gachaStage.rareFocusIcon = rfIcon;
            GalleryUI.Frame(rfArt.transform, "FocusArtRim", GalleryUI.A(GalleryUI.Butter, 0.55f), 3f);
            GalleryUI.Star(rfArt.transform, "FocusSparkL", 0.04f, 0.855f, 0.10f, 0.955f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            GalleryUI.Star(rfArt.transform, "FocusSparkR", 0.90f, 0.855f, 0.96f, 0.955f, GalleryUI.A(GalleryUI.CreamWhite, 0.94f));
            _gachaStage.rareFocusNameText = GalleryUI.Text(rfBody.transform, "FocusName", "", 40, GalleryUI.Cocoa, TextAlignmentOptions.Center, true, false); GalleryUI.Place(_gachaStage.rareFocusNameText.rectTransform, 0.05f, 0.205f, 0.95f, 0.32f);
            _gachaStage.rareFocusPriceText = GalleryUI.Number(rfBody.transform, "FocusPrice", "¥0", 34, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, false); GalleryUI.Place(_gachaStage.rareFocusPriceText.rectTransform, 0.05f, 0.095f, 0.95f, 0.20f);
            var flash = GalleryUI.Panel(root, "RareFlash", new Color(1f, 1f, 1f, 0f)); flash.sprite = null; flash.type = Image.Type.Simple; flash.raycastTarget = false; GalleryUI.Stretch(flash.rectTransform); flash.gameObject.SetActive(false); _gachaStage.flashOverlay = flash;
            // 6★ 专属星冠角标（RareFocus 顶部三连星；默认隐藏，ShowRareFocus 仅 6★ 开启）。
            var focusCrown = GalleryUI.Node(rareFocus, "FocusCrown"); GalleryUI.Place(focusCrown, 0.445f, 0.735f, 0.555f, 0.860f);
            GalleryUI.ArtLayer(focusCrown, "FocusCrownGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.42f), 0.04f, 0.04f, 0.96f, 0.96f);
            GalleryUI.Star(focusCrown, "FocusCrownL", 0.02f, 0.36f, 0.34f, 0.92f, GalleryUI.A(GalleryUI.CreamWhite, 0.96f));
            GalleryUI.Star(focusCrown, "FocusCrownR", 0.66f, 0.34f, 0.98f, 0.90f, GalleryUI.A(GalleryUI.StrawberryLight, 0.96f));
            GalleryUI.Star(focusCrown, "FocusCrownBig", 0.30f, 0.08f, 0.70f, 0.74f, GalleryUI.A(GalleryUI.Butter, 0.98f));
            focusCrown.gameObject.SetActive(false); _gachaStage.rareFocusCrown = focusCrown.gameObject;
            if (_moneyText != null) _gachaStage.moneyTargetRt = _moneyText.rectTransform;
            _gachaStage.cardPoolParent = _canvasRoot;
            _gachaStage.presentationFX = root.gameObject.AddComponent<GachaPresentationFX>(); _gachaStage.presentationFX.Initialize(root);
            _gachaStage.Initialize(_store, OnStageClosed, OnReceipt);
        }

        private static Button GachaButton(Transform parent, string name, string label, Color background, Color textColor, int size, bool pill = false)
        {
            var button = GalleryUI.Button(parent, name, label, false, size, pill);
            var image = button.GetComponent<Image>(); image.color = background;
            button.GetComponentInChildren<TMP_Text>().color = textColor;
            return button;
        }

        private static bool HasDescendant(Transform root, string name)
        {
            if (root == null) return false;
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == name || HasDescendant(child, name)) return true;
            }
            return false;
        }

        /// <summary>只读结构诊断，运行中的各模态框分别打开后检查。</summary>
        public string Diagnostic()
        {
            var lines = new List<string>();
            lines.Add(_canvasRoot != null && _canvasRoot.GetComponent<GraphicRaycaster>() != null ? "PASS HUD画布与射线组件" : "FAIL HUD未初始化");
            lines.Add(_confirmModal != null ? "PASS 重置确认独立模态框（最上层）" : "FAIL 缺少重置确认");
            lines.Add(_dropButton != null && _dropLabel != null ? "PASS 下爪/出口禁夹按钮状态" : "FAIL 缺少下爪按钮");
            lines.Add(_collectionDetail != null ? "PASS 藏品详情浮层" : "FAIL 缺少藏品详情浮层");
            // 顶栏精简：无任何按钮（原「目标达成 · 开启金库」Escape 已删；达标改走钥匙飞入 KeyBadge）；副题/全景/商店/图鉴/音效已移除。
            int topButtons = 0; string topExtra = "";
            var top = _safeRoot != null ? _safeRoot.Find("TopHUD") : null;
            if (top != null)
            {
                foreach (var button in top.GetComponentsInChildren<Button>(true))
                {
                    topButtons++;
                    topExtra += " " + button.name;
                }
            }
            bool noTagline = top != null && top.Find("TopTagline") == null;
            lines.Add(top != null && topButtons == 0 && topExtra.Length == 0 && noTagline ? "PASS 顶栏仅品牌/资金/目标（无按钮/无副题/无旧入口）" : "FAIL 顶栏异常:" + topExtra + (noTagline ? "" : " 副题残留"));
            bool noShopEntry = _entryDock != null && !HasDescendant(_entryDock.transform, "ShopEntry") && !HasDescendant(_entryDock.transform, "ShopEntryLabel") && !HasDescendant(_entryDock.transform, "ShopEntryLabelBg") && !HasDescendant(_entryDock.transform, "ShopIcon");
            lines.Add(_boxEntryButton != null && _boxBadgeText != null && _entryDock != null && _boxLabelBg != null && _boxLabel != null && noShopEntry && _boxLabel.text == "按Tab打开商店"
                ? $"PASS 右下角单入口 BoxEntry（礼盒；无 ShopEntry/购物车入口）徽标={_boxBadgeText.text} 待开启={_pendingDolls} 高亮={(_pendingDolls > 0)} 可点={(_boxEntryButton.interactable ? "是" : "否")} 标签=深可可圆角/奶油字「按Tab打开商店」"
                : "FAIL 缺少右下角单入口 BoxEntry 或标签/残留 ShopEntry");
            bool noBrand = _boxShopModal == null || !HasDescendant(_boxShopModal.transform, "BoxShopBrand");
            string openStateText = "";
            if (_open1 != null && _open10 != null && _open100 != null)
            {
                var l1 = _open1.GetComponentInChildren<TMP_Text>(true); var l10 = _open10.GetComponentInChildren<TMP_Text>(true); var l100 = _open100.GetComponentInChildren<TMP_Text>(true);
                openStateText = (l1 != null ? l1.text : "?") + "/" + (l10 != null ? l10.text : "?") + "/" + (l100 != null ? l100.text : "?")
                    + " 可用=" + (_open1.interactable ? "1" : "0") + (_open10.interactable ? "1" : "0") + (_open100.interactable ? "1" : "0")
                    + " 十连=" + (_open10.interactable ? "亮" : "暗") + " α=" + (_open1Group != null ? _open1Group.alpha.ToString("F2") : "?") + "/" + (_open10Group != null ? _open10Group.alpha.ToString("F2") : "?") + "/" + (_open100Group != null ? _open100Group.alpha.ToString("F2") : "?");
            }
            bool openUiOk = _boxShopModal != null && _tabOpenButton != null && _tabShopButton != null && _openTabContent != null && _shopTabContent != null
                && _open1 != null && _open10 != null && _open100 != null && _open1Group != null && _open10Group != null && _open100Group != null
                && _tabOpenText != null && _tabOpenText.text == "打开娃娃" && _tabShopText != null && _tabShopText.text == "能力强化";
            lines.Add(openUiOk
                ? $"PASS 双Tab面板 打开={Active(_boxShopModal)} 当前Tab={(_boxShopTab == 0 ? "打开娃娃" : "能力强化")} Tab文案={(_tabOpenText != null ? _tabOpenText.text : "?")}/{(_tabShopText != null ? _tabShopText.text : "?")} 开盒按钮={openStateText}（全开=一次开完仓库全部，当前待开启={_pendingDolls}） 品牌小字={(noBrand ? "无" : "残留")}"
                : "FAIL 双Tab面板结构缺失");
            // 商店原地刷新缓存：行只建一次（升级 6 + 道具 2）；每行 Purchase/Tag(升级)/Effect/Price/BuyLabel 引用齐全；内容子物体数==行数；未建时报告尚未构建。
            int expectedShopRows = GameStore.UpgradeDefs.Length + GameStore.ConsumableDefs.Length;
            bool shopRowsBuilt = _shopRows.Count > 0;
            bool shopRowsOk = !shopRowsBuilt || (_shopRows.Count == expectedShopRows && _shopContent != null && _shopContent.childCount == _shopRows.Count);
            int shopRowsRefMissing = 0;
            if (shopRowsBuilt)
                foreach (var row in _shopRows)
                {
                    if (row == null || row.Buy == null || row.BuyLabel == null || row.Price == null || row.PriceGo == null || row.Effect == null) shopRowsRefMissing++;
                    if (row != null && !row.Consumable && row.Tag == null) shopRowsRefMissing++;
                }
            lines.Add(shopRowsOk && shopRowsRefMissing == 0
                ? $"PASS 商店行缓存/原地刷新：{(shopRowsBuilt ? $"已构建 {_shopRows.Count}/{expectedShopRows} 行（每行 Purchase/Tag/Effect/Price/Label 引用齐全，内容子物体={(_shopContent != null ? _shopContent.childCount : -1)}）" : "尚未构建（首次打开商店时一次构建）")}；升级/购买/Notify 不再销毁重建"
                : $"FAIL 商店行缓存异常：行数={_shopRows.Count}/{expectedShopRows} 缺引用={shopRowsRefMissing} 内容子物体={(_shopContent != null ? _shopContent.childCount : -1)}");
            // 提示卡结构（隐藏预览，不显示、不入队列、用完即毁）：Notice(高58, 不接射线)→Shadow/Frame→Body→Accent+Message；深可可边框+奶油实底+柔和投影。
            bool noticeOk = false; string noticeDetail = "";
            if (_toastRoot != null)
            {
                GameObject noticePreview = BuildNotice("已强化 · 巨型钛金爪", GalleryUI.Strawberry);
                noticePreview.SetActive(false);
                Transform np = noticePreview.transform;
                var shadowTf = np.Find("NoticeShadow"); var frameTf = np.Find("NoticeFrame");
                var bodyTf = frameTf != null ? frameTf.Find("NoticeBody") : null;
                var accentTf = bodyTf != null ? bodyTf.Find("Accent") : null; var msgTf = bodyTf != null ? bodyTf.Find("Message") : null;
                var frameImg = frameTf != null ? frameTf.GetComponent<Image>() : null; var bodyImg = bodyTf != null ? bodyTf.GetComponent<Image>() : null;
                var shadowImg = shadowTf != null ? shadowTf.GetComponent<Image>() : null; var accentImg = accentTf != null ? accentTf.GetComponent<Image>() : null;
                var msgText = msgTf != null ? msgTf.GetComponent<TMP_Text>() : null;
                var layout = noticePreview.GetComponent<LayoutElement>();
                bool noRay = true;
                foreach (var g in noticePreview.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) if (g.raycastTarget) noRay = false;
                bool light = bodyImg != null && bodyImg.color.r > 0.9f && bodyImg.color.g > 0.9f && bodyImg.color.b > 0.85f && bodyImg.color.a > 0.9f;
                bool dark = frameImg != null && frameImg.color.r < 0.35f && frameImg.color.g < 0.32f && frameImg.color.b < 0.32f && frameImg.color.a > 0.9f;
                bool sh = shadowImg != null && shadowImg.color.r < 0.35f && shadowImg.color.g < 0.32f && shadowImg.color.b < 0.32f && shadowImg.color.a >= 0.24f && shadowImg.color.a <= 0.32f;
                bool shp = frameImg != null && frameImg.sprite == GachaVisualStyle.Pill && frameImg.type == Image.Type.Sliced && frameImg.GetComponent<RoundedSliceFitter>() != null
                    && bodyImg != null && bodyImg.sprite == GachaVisualStyle.Pill && bodyImg.type == Image.Type.Sliced && bodyImg.GetComponent<RoundedSliceFitter>() != null
                    && shadowImg != null && !shadowImg.raycastTarget && accentImg != null && accentImg.sprite == GachaVisualStyle.Pill;
                noticeOk = shadowTf != null && frameTf != null && bodyTf != null && accentTf != null && msgTf != null && shadowImg != null && frameImg != null && bodyImg != null && accentImg != null && msgText != null
                    && layout != null && layout.preferredHeight >= 56f && layout.preferredHeight <= 60f && noRay && light && dark && sh && shp && msgText.text == "已强化 · 巨型钛金爪";
                noticeDetail = "高=" + (layout != null ? layout.preferredHeight.ToString("F0") : "?") + " 底亮=" + light + " 深边=" + dark + " 投影α=" + (shadowImg != null ? shadowImg.color.a.ToString("F2") : "?") + " 不接射线=" + noRay + " 圆角适配=" + shp;
                noticePreview.SetActive(false); noticePreview.transform.SetParent(null, false); Destroy(noticePreview);
            }
            lines.Add(noticeOk ? $"PASS 提示卡结构：Notice→Shadow/Frame→Body→Accent+Message（深可可边框+奶油实底+柔和投影，全部不接射线；{noticeDetail}）" : $"FAIL 提示卡结构异常（{noticeDetail}）");
            int pauseVol = _audioVolumeSlider != null ? Mathf.RoundToInt(_audioVolumeSlider.value) : -1;
            bool noPauseSound = _pauseMenu != null && !HasDescendant(_pauseMenu.transform, "PauseSound") && !HasDescendant(_pauseMenu.transform, "PauseVolume") && !HasDescendant(_pauseMenu.transform, "PauseVolumeLabel");
            bool pauseUiOk = _pauseCollectionButton != null && _pauseSettingsButton != null && _audioModal != null && _audioVolumeSlider != null && _audioVolumeLabel != null && _helpModal != null && _menuRoot != null && _pauseMenu != null
                && !HasDescendant(_pauseMenu.transform, "PauseAudio") && !HasDescendant(_pauseMenu.transform, "PauseHelp")
                && _helpModal.transform.parent == _menuRoot && _audioModal.transform.parent == _menuRoot && noPauseSound
                && Mathf.Approximately(_audioVolumeSlider.minValue, 0f) && Mathf.Approximately(_audioVolumeSlider.maxValue, 100f) && _audioVolumeSlider.wholeNumbers
                && _helpModal.transform.GetSiblingIndex() > _pauseMenu.transform.GetSiblingIndex() && _audioModal.transform.GetSiblingIndex() > _helpModal.transform.GetSiblingIndex();
            lines.Add(pauseUiOk
                ? $"PASS 暂停菜单：继续游戏/设置/图鉴/重新开始/退出；设置内包含 AudioSettingsModal 0–100（值={pauseVol} 标签={(_audioVolumeLabel != null ? _audioVolumeLabel.text : "?")}）与操作说明；无独立音效/操作说明按钮（无 PauseSound）"
                : "FAIL 暂停菜单缺少设置按钮/嵌套面板/图鉴或残留旧按钮/内联滑条");
            bool helpLayerOk = _helpModal != null && _menuRoot != null && _helpModal.transform.parent == _menuRoot && _pauseMenu != null && _helpModal.transform.GetSiblingIndex() > _pauseMenu.transform.GetSiblingIndex()
                && _settingsModal != null && _helpModal.transform.GetSiblingIndex() > _settingsModal.transform.GetSiblingIndex() && _audioModal != null && _audioModal.transform.GetSiblingIndex() > _helpModal.transform.GetSiblingIndex();
            lines.Add(helpLayerOk ? "PASS 操作说明/音效设置层级：MenuRoot 下，设置<操作说明<音效设置；按来源返回暂停或设置" : "FAIL 操作说明/音效设置层级异常");
            // 金额/计数统一 Noto 粗体（快乐体的 0 是斜方框）：资金、目标(含百分比)、开盒大号数、徽标、商店余额、图鉴数量。
            System.Func<TMP_Text, bool> boldNumber = t => t != null && (t.fontStyle & FontStyles.Bold) != 0 && t.font != ArcadeFonts.Display;
            bool numbersOk = boldNumber(_moneyText) && boldNumber(_escapePctText) && boldNumber(_stashCount) && boldNumber(_boxBadgeText) && boldNumber(_shopMoney) && boldNumber(_collectionCount) && boldNumber(_audioVolumeLabel);
            lines.Add(numbersOk ? "PASS 金额/计数使用 Noto 粗体（资金/目标/开盒数量/徽标/余额/图鉴数量/音效数值），中文标签仍快乐体" : "FAIL 金额/计数仍使用展示字体（快乐体 0 为斜方框）");
            lines.Add(_stashCount != null && _stashCount.text == "× " + _pendingDolls
                ? $"PASS 开盒票面极简：娃娃图标 + 「{_stashCount.text}」（待开启={_pendingDolls}，无待开启/品质/最近/空态文案；徽标={(_boxBadgeBg != null && _boxBadgeBg.gameObject.activeSelf ? _boxBadgeText.text : "隐藏")}）"
                : "FAIL 开盒票面结构异常");
            lines.Add(_flyLayer != null && _boxEntryRt != null ? $"PASS 入仓飞行动效层（在飞token={_flyTokens.Count} 最近品质={LastCollectTier} 最近文本=「{LastCollectTitle}」 飞入数={LastCollectTokenCount} 脉冲={LastCollectPulseDuration:F2}s）" : "FAIL 缺少入仓飞行动效层");
            bool noReset = _collectionModal != null && !HasDescendant(_collectionModal.transform, "Reset");
            lines.Add(_topRoot != null && _menuRoot != null && _collectionModal != null && _collectionModal.transform.parent == _menuRoot && noReset ? "PASS 图鉴挂在暂停菜单层（关闭回暂停；无重新开始按钮）" : "FAIL 图鉴层级/按钮异常");
            lines.Add(_helpModal != null && !HasDescendant(_helpModal.transform, "Reset") ? "PASS 操作说明面板无冗余重置入口" : "FAIL 操作说明面板结构异常");
            Image helpMouse = null, helpWheel = null;
            if (_helpModal != null)
                foreach (var img in _helpModal.GetComponentsInChildren<Image>(true))
                {
                    if (img.name == "KeyMouse") helpMouse = img;
                    else if (img.name == "KeyWheel") helpWheel = img;
                }
            bool helpKeyOk = _helpModal != null && HasDescendant(_helpModal.transform, "KeyW") && HasDescendant(_helpModal.transform, "KeyA") && HasDescendant(_helpModal.transform, "KeyS") && HasDescendant(_helpModal.transform, "KeyD")
                && HasDescendant(_helpModal.transform, "KeyF") && HasDescendant(_helpModal.transform, "KeySpace") && HasDescendant(_helpModal.transform, "KeyC") && HasDescendant(_helpModal.transform, "KeyEsc") && HasDescendant(_helpModal.transform, "KeyTab")
                && HasDescendant(_helpModal.transform, "HelpCell_7") && !HasDescendant(_helpModal.transform, "HelpCell_8")
                && helpMouse != null && helpMouse.sprite == GachaVisualStyle.MouseIcon && !HasDescendant(_helpModal.transform, "KeyDrag") && helpWheel != null && helpWheel.sprite == GachaVisualStyle.WheelIcon
                && !HasDescendant(_helpModal.transform, "BoxIcon") && !HasDescendant(_helpModal.transform, "ShopIcon");
            lines.Add(helpKeyOk ? "PASS 操作说明八格，含鼠标与滚轮" : "FAIL 操作说明键位表缺少键帽/图标或残留开盒/商店项");
            // 开始页：无操作提示（无 ControlsBar/Controls），开始游戏/设置/退出游戏三按钮；设置菜单=操作说明/音效设置/关闭（无内联滑条）；
            // 层级：开始页 < 设置 < 操作说明 < 音效设置（关闭/ESC 按层返回）。
            bool startUiOk = _startMenu != null && _startGameButton != null && _startSettingsButton != null && _startQuitButton != null
                && _settingsModal != null && _menuRoot != null && _settingsModal.transform.parent == _menuRoot && _startMenu.transform.GetSiblingIndex() < _settingsModal.transform.GetSiblingIndex()
                && !HasDescendant(_startMenu.transform, "ControlsBar") && !HasDescendant(_startMenu.transform, "Controls")
                && _settingsHelpButton != null && _settingsAudioButton != null && _settingsResolutionButton != null && _settingsResolutionList != null && _settingsResolutionOptions != null && _settingsResolutionOptions.Length == GameSettings.ResolutionOptions.Length
                && HasDescendant(_settingsModal.transform, "SettingsHelp") && HasDescendant(_settingsModal.transform, "SettingsAudio") && HasDescendant(_settingsModal.transform, "SettingsResolution") && HasDescendant(_settingsModal.transform, "SettingsResolutionList") && HasDescendant(_settingsModal.transform, "SettingsClose")
                && !HasDescendant(_settingsModal.transform, "SettingsFullscreen")
                && !HasDescendant(_settingsModal.transform, "SettingsVolume") && !HasDescendant(_settingsModal.transform, "SettingsVolumeLabel")
                && _helpModal != null && _audioModal != null && _helpModal.transform.parent == _menuRoot && _audioModal.transform.parent == _menuRoot
                && _helpModal.transform.GetSiblingIndex() > _settingsModal.transform.GetSiblingIndex() && _audioModal.transform.GetSiblingIndex() > _helpModal.transform.GetSiblingIndex();
            lines.Add(startUiOk ? "PASS 开始页：三按钮（无 ControlsBar/WASD 提示）+ 设置菜单（操作说明/音效设置/语言/分辨率下拉/关闭，无内联滑条）+ Help/AudioSettingsModal 层级（设置<操作说明<音效设置）" : "FAIL 开始页/设置菜单结构异常");
            // 自由区 HUD/钥匙槽：抓取控件仅在抓取区（进入自由区只隐藏摇杆/下爪）；KeyBadge 结构（KeyIcon+「大门钥匙」）；单入口礼盒（ShopEntry 已合并，ShopIcon 不再挂 HUD）。
            bool keyUiOk = _keyBadge != null && _keyIconImage != null && _keyBadgeLabel != null && _keyBadgeLabel.text == "大门钥匙" && _keyIconImage.sprite == GachaVisualStyle.KeyIcon
                && _keyFlightLayer != null && _movementDock != null && _dropDock != null && _entryDock != null && GachaVisualStyle.KeyIcon != null && GachaVisualStyle.KeyIcon.name == "GateKey"
                && noShopEntry && _boxLabel != null && _boxLabel.text == "按Tab打开商店";
            lines.Add(keyUiOk ? "PASS 自由区 HUD/钥匙槽：TopHUD 无按钮、单入口礼盒/摇杆/下爪/KeyBadge(KeyIcon+「大门钥匙」)/KeyFlightLayer 齐备；入口标签「按Tab打开商店」（ShopIcon 不再挂 HUD）" : "FAIL 自由区 HUD/钥匙槽/入口结构异常");
            bool noKickers = (_startMenu != null && !HasDescendant(_startMenu.transform, "Kicker")) && (_pauseMenu != null && !HasDescendant(_pauseMenu.transform, "PauseKicker"));
            lines.Add(noKickers ? "PASS 开始页/暂停已删除「午夜玻璃珍品店」小字" : "FAIL 开始页或暂停仍有品牌小字");
            foreach (var scroll in new[] { _shopScroll, _collectionScroll })
            {
                if (scroll == null) { lines.Add("FAIL 缺少滚动区域"); continue; }
                if (!scroll.gameObject.activeInHierarchy) { lines.Add("SKIP " + scroll.name + " 未打开"); continue; }
                var grid = scroll.content.GetComponent<GridLayoutGroup>();
                float required = grid.padding.horizontal + grid.constraintCount * grid.cellSize.x + (grid.constraintCount - 1) * grid.spacing.x;
                bool ok = required <= scroll.viewport.rect.width + 2 && scroll.verticalScrollbar != null && scroll.viewport.GetComponent<Mask>() != null;
                lines.Add($"{(ok ? "PASS" : "FAIL")} {scroll.name} 格子={scroll.content.childCount} 列={grid.constraintCount} 宽={required:F1}/{scroll.viewport.rect.width:F1}");
            }
            if (_gachaStage != null) lines.Add(_gachaStage.Diagnostic());
            return string.Join("\n", lines);
        }
    }
}
