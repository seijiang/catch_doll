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
    /// 「午夜玻璃珍品店」HUD：顶部只留品牌/资金/目标；抓取 HUD 右下角一个「开盒 · 商店」入口图标
    /// （待开启徽标 + 高亮 + 入仓飞入 token），点开是顶部双 Tab（开盒/商店）面板；图鉴与音效收进暂停菜单。
    /// 品牌统一「亿万娃娃屋」。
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
        private TMP_Text _moneyText, _escapePctText, _stashCount, _pityText, _status, _collectionCount, _muteLabel, _feverText, _openTabHint;
        private GameObject _startMenu, _pauseMenu, _dropKeyCap;
        private Button _dropButton;
        private TMP_Text _dropLabel, _dropKeyHint;
        private Image _dropKeyCapImage;
        private CraneState _shownCraneState = (CraneState)(-1);
        private bool _shownOverChute;
        private bool _started = true, _paused, _menuOwnsTimeScale, _clawMode = true;
        private float _timeScaleBeforeMenu = 1f;
        public bool IsStartScreenVisible => !_started;
        public bool IsPaused => _paused;
        public bool IsClawMode => _clawMode;
        /// <summary>开盒/商店双 Tab 面板是否打开。</summary>
        public bool IsBoxShopOpen => Active(_boxShopModal);
        /// <summary>当前 Tab：0 开盒 / 1 商店。</summary>
        public int BoxShopTab => _boxShopTab;
        /// <summary>当前在飞的入仓 token 数（只读，验收用）。</summary>
        public int PendingTokenCount => _flyTokens.Count;
        public bool IsBlockingOverlayOpen => Active(_boxShopModal) || Active(_collectionModal) || Active(_victoryModal) || Active(_confirmModal) || (_gachaStage != null && _gachaStage.IsOpen) || (_collectionDetail != null && _collectionDetail.IsOpen);
        private Image _escapeFill;
        private Button _escapeButton, _open1, _open10, _open100, _pauseCollectionButton, _pauseSoundButton;
        private GameObject _boxShopModal, _collectionModal, _victoryModal, _confirmModal, _feverBadge;
        private TMP_Text _shopMoney, _collectionStat, _victoryStats, _confirmText;
        private RectTransform _shopContent, _collectionContent, _toastRoot;
        private ScrollRect _shopScroll, _collectionScroll;
        private readonly List<Button> _filterButtons = new List<Button>();
        private int _filter;
        private float _saveTimer;
        private Action _confirmAction;
        private bool _subscribed;
        private VirtualJoystick _joystick;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;
        // 右下角入口 + 双 Tab 面板
        private Button _entryButton, _tabOpenButton, _tabShopButton, _boxShopCloseButton;
        private RectTransform _entryDock, _entryIconRt;
        private Image _entryGlow, _entryRing, _entryMedallion, _entryFrame, _entryBoxIcon, _entryBadgeBg, _tabOpenEdge, _tabShopEdge;
        private TMP_Text _entryBadgeText, _entryCaption, _tabOpenText, _tabShopText;
        private RectTransform _openTabContent, _shopTabContent;
        private int _boxShopTab, _pendingDolls;
        private float _entryPulse;
        // 入仓飞行动效
        private sealed class FlyToken
        {
            public RectTransform rt;
            public CanvasGroup group;
            public Vector2 p0, p1, p2, p3;
            public float age, delay, duration, spin;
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
                if (_confirmModal != null) _confirmModal.SetActive(false);
                if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
                if (_collectionDetail != null) _collectionDetail.Hide();
                ClearFlyTokens();
            }
            _portalTransform = null; _entryPulse = 0f;
            if (_store != null) _store.OnStateChanged += RefreshHUD;
            if (_crane != null) { _crane.OnDollsCollected += OnDollsCollected; _crane.OnStatusChanged += OnStatusChanged; }
            _subscribed = true;
            RefreshHUD(); UpdateSafeArea(); UpdateDropButtonState(); RefreshEntryVisual();
        }
        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (_store != null) _store.OnStateChanged -= RefreshHUD;
            if (_crane != null) { _crane.OnDollsCollected -= OnDollsCollected; _crane.OnStatusChanged -= OnStatusChanged; }
            _subscribed = false;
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
            ShowToast($"入仓 +{dolls.Count} 只", GalleryUI.Verdigris);
            // 徽标/高亮随 RefreshHUD 更新；同时从传送门飞 token 到右下角入口图标并触发脉冲。
            TriggerEntryPulse(1f);
            if (_safeRoot != null && _safeRoot.gameObject.activeInHierarchy) SpawnFlyTokens(dolls.Count);
            RefreshEntryVisual();
        }
        private void Update()
        {
            if (_store == null) return;
            if (_started && !_paused)
            {
                _store.AddPlayTime(Time.deltaTime); _saveTimer += Time.deltaTime;
                if (_saveTimer > 15) { _saveTimer = 0; _store.Save(); }
            }
            if (_lastSafeArea != Screen.safeArea || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) UpdateSafeArea();
            if (Input.GetKeyDown(KeyCode.Escape) && !(_gachaStage != null && _gachaStage.IsOpen))
            {
                if (_collectionDetail != null && _collectionDetail.IsOpen) _collectionDetail.Hide();
                else if (Active(_confirmModal)) CancelConfirmation();
                else if (Active(_boxShopModal)) SetBoxShopOpen(false);
                else if (Active(_collectionModal)) SetCollectionOpen(false);
                else if (Active(_victoryModal)) { _victoryModal.SetActive(false); LockInputs(); }
                else if (_started) { if (_paused) ResumeGame(); else PauseGame(); }
            }
            UpdateEntryAnimation();
            UpdateFlyTokens();
            LockInputs();
            UpdateDropButtonState();
        }
        private static bool Active(GameObject go) => go != null && go.activeSelf;
        private void LockInputs()
        {
            bool locked = !_started || _paused || !_clawMode || Active(_boxShopModal) || Active(_collectionModal) || Active(_victoryModal) || Active(_confirmModal) || (_gachaStage != null && _gachaStage.IsOpen);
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
        public void RefreshHUD()
        {
            if (_store == null) return;
            var state = _store.State;
            if (_moneyText != null) _moneyText.text = CollectibleDatabase.FormatMoney(state.money);
            float progress = Mathf.Clamp01((float)((double)state.money / CollectibleDatabase.GoalMoney));
            if (_escapePctText != null) _escapePctText.text = $"逃离目标 ¥100,000,000  ·  {progress * 100:F2}%";
            if (_escapeFill != null) _escapeFill.fillAmount = progress;
            if (_escapeButton != null) _escapeButton.gameObject.SetActive(state.money >= CollectibleDatabase.GoalMoney && !state.escaped);
            int pending = state.dollStash.Count;
            _pendingDolls = pending;
            if (_stashCount != null) _stashCount.text = pending.ToString("N0") + "<size=34%> <color=#5F5644>只</color></size>";
            if (_pityText != null) _pityText.text = $"保底 5★ 还差 {Mathf.Max(1, 10 - state.pity5Counter)} 抽  ·  6★ 还差 {Mathf.Max(1, 45 - state.pity6Counter)} 抽";
            if (_feverText != null) _feverText.text = $"幸运加成剩余 {state.feverCharges} 抽";
            if (_feverBadge != null) _feverBadge.SetActive(state.feverCharges > 0);
            if (_collectionCount != null) _collectionCount.text = $"图鉴 {_store.UnlockedCollectionCount}/{CollectibleDatabase.AllItems.Count}";
            if (_muteLabel != null && ProceduralAudioEngine.Instance != null) _muteLabel.text = ProceduralAudioEngine.Instance.IsMuted ? "音效 关" : "音效 开";
            if (_entryBadgeText != null) _entryBadgeText.text = pending.ToString();
            if (_openTabHint != null) _openTabHint.text = pending > 0 ? string.Empty : "仓库空了，先去抓一只";
            bool available = pending > 0 && _started && !_paused && _clawMode;
            if (_open1 != null) _open1.interactable = available;
            if (_open10 != null) _open10.interactable = available;
            if (_open100 != null) _open100.interactable = available;
            if (Active(_boxShopModal) && _boxShopTab == 1) RebuildShopContent();
            if (Active(_collectionModal)) RebuildCollectionContent();
            RefreshEntryVisual();
        }
        public void OpenGacha(int count)
        {
            if (!_started || _paused || !_clawMode || _gachaStage == null || Active(_confirmModal) || Active(_collectionModal) || Active(_victoryModal)) return;
            if (_store != null && _store.State.dollStash.Count <= 0)
            {
                ShowToast("还没有娃娃，先去抓一只", GalleryUI.Verdigris);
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
            else if (!_gachaStage.IsOpen) ShowToast("还没有娃娃，先去抓一只", GalleryUI.Verdigris);
        }
        private void OnStageClosed()
        {
            RefreshHUD(); LockInputs();
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
        }
        /// <summary>开局标题页：仅由 GameBootstrap 调用；测试中直接 Initialize 的 HUD 默认已开始。</summary>
        public void ShowStartScreen()
        {
            if (_menuRoot == null || _startMenu == null) return;
            _started = false; _paused = false; _clawMode = false;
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
            LockInputs();
        }
        /// <summary>由 GameFlow 在离开开始页后调用：隐藏抓取 HUD，显示第一人称自由区的小准星/操作提示。</summary>
        public void EnterFreeRoam()
        {
            _started = true; _paused = false; _clawMode = false;
            CloseTransientOverlays();
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(true);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            LockInputs();
        }
        /// <summary>由 GameFlow 按 F 接管操控台后调用：显示抓取 HUD，隐藏自由区准星与提示。</summary>
        public void EnterClawMode()
        {
            _started = true; _paused = false; _clawMode = true;
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
        }
        /// <summary>自由区靠近操控台时显示「F 接管操控台」。</summary>
        public void SetRoamPrompt(bool visible)
        {
            if (_roamPrompt == null) return;
            bool show = visible && _roamRoot != null && _roamRoot.gameObject.activeSelf && !_paused && !IsBlockingOverlayOpen;
            if (_roamPrompt.activeSelf != show) _roamPrompt.SetActive(show);
        }
        public void BeginGame() { if (!_started) StartGameFromMenu(); }
        private void StartGameFromMenu()
        {
            _started = true; _paused = false; _clawMode = true;
            RestoreMenuTimeScale();
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_startMenu != null) _startMenu.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            if (_roamPrompt != null) _roamPrompt.SetActive(false);
            if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
        }
        public void PauseGame()
        {
            if (!_started || _paused || Active(_confirmModal) || Active(_boxShopModal) || Active(_collectionModal) || Active(_victoryModal) || (_gachaStage != null && _gachaStage.IsOpen)) return;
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
            if (_collectionDetail != null) _collectionDetail.Hide();
            if (_pauseMenu != null) _pauseMenu.SetActive(true);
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
            if (_menuRoot != null) _menuRoot.gameObject.SetActive(false);
            if (_pauseMenu != null) _pauseMenu.SetActive(false);
            if (_clawMode)
            {
                if (_safeRoot != null) _safeRoot.gameObject.SetActive(true);
                if (_roamRoot != null) _roamRoot.gameObject.SetActive(false);
            }
            else
            {
                if (_safeRoot != null) _safeRoot.gameObject.SetActive(false);
                if (_roamRoot != null) _roamRoot.gameObject.SetActive(true);
                if (_roamPrompt != null) _roamPrompt.SetActive(false);
            }
            if (_toastRoot != null) _toastRoot.gameObject.SetActive(true);
            LockInputs(); RefreshHUD(); _shownCraneState = (CraneState)(-1); _shownOverChute = false; UpdateDropButtonState();
        }
        /// <summary>收起所有临时弹层（开始页/进自由区/暂停时调用），不改变暂停/时间倍率。</summary>
        private void CloseTransientOverlays()
        {
            if (_boxShopModal != null) _boxShopModal.SetActive(false);
            if (_collectionModal != null) _collectionModal.SetActive(false);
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
            CraneState state = _crane.CurrentState;
            bool overChute = state == CraneState.Idle && _crane.IsOverChute;
            if (state == _shownCraneState && overChute == _shownOverChute) return;
            _shownCraneState = state; _shownOverChute = overChute;
            string label; Color background; Color labelColor; bool interactable = true; bool showKey = false;
            if (overChute)
            {
                // 出口禁夹：爪在出口禁夹区上方时按钮酒红警示并禁用，离开后自动恢复「下爪」；空格由 CraneController 拒绝。
                label = "出口禁夹"; background = GalleryUI.Wine; labelColor = GalleryUI.Cream; interactable = false; showKey = false;
            }
            else
            {
                switch (state)
                {
                    case CraneState.Descending:
                        label = "停止"; background = GalleryUI.BloodRed; labelColor = GalleryUI.Cream; showKey = true; break;
                    case CraneState.Closing:
                        label = "夹紧中"; background = GalleryUI.Raised; labelColor = GalleryUI.Muted; interactable = false; break;
                    case CraneState.Ascending:
                        label = "上升中"; background = GalleryUI.Raised; labelColor = GalleryUI.Muted; interactable = false; break;
                    case CraneState.ReturningToChute:
                        label = "送往出口"; background = GalleryUI.Raised; labelColor = GalleryUI.Muted; interactable = false; break;
                    case CraneState.Releasing:
                        label = "放下中"; background = GalleryUI.Verdigris; labelColor = GalleryUI.Ink; interactable = false; break;
                    default:
                        label = "下爪"; background = GalleryUI.Brass; labelColor = GalleryUI.Ink; showKey = true; break;
                }
            }
            _dropLabel.text = label;
            _dropLabel.color = labelColor;
            var image = _dropButton.GetComponent<Image>();
            if (image != null) image.color = background;
            _dropButton.interactable = interactable;
            if (_dropKeyCap != null) _dropKeyCap.SetActive(showKey);
            bool warmKey = state == CraneState.Descending;
            if (_dropKeyCapImage != null) _dropKeyCapImage.color = warmKey ? GalleryUI.A(GalleryUI.Cream, 0.20f) : GalleryUI.A(GalleryUI.Ink, 0.16f);
            if (_dropKeyHint != null) _dropKeyHint.color = warmKey ? GalleryUI.Cream : GalleryUI.A(GalleryUI.Ink, 0.80f);
            if (_status != null) _status.gameObject.SetActive(false);
        }
        private void OnReceipt(long earned, bool crit)
        {
            RefreshHUD();
            if (_store.State.money >= CollectibleDatabase.GoalMoney && !_store.State.escaped) ShowToast("1 亿目标达成！快开启金库逃离娃娃屋", GalleryUI.BrassBright);
        }
        /// <summary>打开/关闭右下角「开盒 · 商店」双 Tab 面板；抽卡仍由 OpenGacha 交给全屏 GachaStageUI。</summary>
        private void SetBoxShopOpen(bool open)
        {
            if (_boxShopModal == null) return;
            if (open)
            {
                if (!_started || _paused || !_clawMode || (_gachaStage != null && _gachaStage.IsOpen) || Active(_confirmModal) || Active(_collectionModal) || Active(_victoryModal)) return;
                if (_collectionDetail != null) _collectionDetail.Hide();
                _boxShopModal.SetActive(true);
                SetBoxShopTab(0);
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else
            {
                if (_boxShopModal.activeSelf) _boxShopModal.SetActive(false);
            }
            LockInputs();
        }
        /// <summary>切换双 Tab 面板：0 开盒 / 1 商店；商店沿用原有强化商店内容。</summary>
        private void SetBoxShopTab(int tab)
        {
            _boxShopTab = Mathf.Clamp(tab, 0, 1);
            if (_openTabContent != null) _openTabContent.gameObject.SetActive(_boxShopTab == 0);
            if (_shopTabContent != null) _shopTabContent.gameObject.SetActive(_boxShopTab == 1);
            StyleTab(_tabOpenButton, _tabOpenText, _tabOpenEdge, _boxShopTab == 0);
            StyleTab(_tabShopButton, _tabShopText, _tabShopEdge, _boxShopTab == 1);
            if (_boxShopTab == 1)
            {
                RebuildShopContent();
                if (_shopScroll != null) _shopScroll.verticalNormalizedPosition = 1;
            }
            else RefreshHUD();
        }
        private static void StyleTab(Button button, TMP_Text label, Image edge, bool selected)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = selected ? GalleryUI.Brass : GalleryUI.A(GalleryUI.Raised, 0.92f);
            if (label != null) label.color = selected ? GalleryUI.Ink : GalleryUI.Cream;
            if (edge != null) edge.color = selected ? GalleryUI.A(GalleryUI.Ink, 0.30f) : GalleryUI.A(GalleryUI.Brass, 0.42f);
        }
        /// <summary>由暂停菜单打开图鉴：暂停菜单留在下层，timeScale 保持 0；关闭后回到暂停菜单。</summary>
        private void SetCollectionOpen(bool open)
        {
            if (_collectionModal == null) return;
            if (open)
            {
                if (!_paused || (_gachaStage != null && _gachaStage.IsOpen) || Active(_boxShopModal)) return;
                if (_collectionDetail != null) _collectionDetail.Hide();
                _collectionModal.SetActive(true);
                RebuildCollectionContent();
                if (_collectionScroll != null) _collectionScroll.verticalNormalizedPosition = 1;
                ProceduralAudioEngine.Instance?.PlayClick();
            }
            else
            {
                if (_collectionDetail != null) _collectionDetail.Hide();
                if (_collectionModal.activeSelf) _collectionModal.SetActive(false);
            }
            LockInputs();
        }
        private void ShowCollectibleDetail(CollectibleDef item)
        {
            if (item == null || _store == null || _collectionDetail == null) return;
            var record = _store.GetCollectionRecord(item.id);
            _collectionDetail.ShowCollectible(item, record != null, record);
        }
        private void TriggerEscapeVictory()
        {
            if (_store == null || _store.State.money < CollectibleDatabase.GoalMoney || _store.State.escaped) return;
            _store.MarkEscaped(); _room?.OpenVaultDoor(); ProceduralAudioEngine.Instance?.PlayVictory();
            var s = _store.State;
            _victoryStats.text =
                $"<color=#E4C47E>累计成交</color>   {CollectibleDatabase.FormatMoney(s.totalEarned)}\n" +
                $"<color=#E4C47E>收藏旅程</color>   {Mathf.FloorToInt(s.playTimeSeconds / 60)} 分 {Mathf.FloorToInt(s.playTimeSeconds % 60)} 秒\n" +
                $"<color=#E4C47E>抓获</color> {s.totalCaught:N0} 只    <color=#E4C47E>开启</color> {s.totalOpened:N0} 件\n\n" +
                $"<color=#A99E8A>最高单件</color>\n<size=118%><color=#F2E7D3>{s.bestPullName}</color></size>\n<size=140%><color=#E4C47E>{CollectibleDatabase.FormatMoney(s.bestPullPrice)}</color></size>";
            _victoryModal.SetActive(true); LockInputs();
        }
        private void RequestReset()
        {
            if (Active(_confirmModal)) return;
            if (_collectionDetail != null) _collectionDetail.Hide();
            _confirmText.text = "重新开始会清空资金、强化、图鉴与娃娃仓库，\n且无法恢复。\n\n确定要重新开始吗？";
            _confirmAction = () =>
            {
                if (_boxShopModal != null) _boxShopModal.SetActive(false);
                _collectionModal.SetActive(false); _victoryModal.SetActive(false);
                _store.ResetSave();
                if (_room != null) { _room.PrepareWorld(0, _store.State.settledDollIds, _store.State.worldBlessings); _room.SpawnInitialSandpile(); }
                ShowToast("重新开始！新的 1 亿挑战来了", GalleryUI.BrassBright);
            };
            _confirmModal.SetActive(true); LockInputs();
        }
        private void CancelConfirmation() { _confirmAction = null; _confirmModal.SetActive(false); LockInputs(); }
        private void ConfirmReset()
        {
            if (!Active(_confirmModal) || _confirmAction == null) return;
            Action action = _confirmAction; _confirmAction = null; _confirmModal.SetActive(false); action(); LockInputs();
        }
        public void ShowToast(string message, Color accent)
        {
            if (_toastRoot != null && _toastRoot.gameObject.activeInHierarchy && isActiveAndEnabled) StartCoroutine(Toast(message, accent));
        }
        private IEnumerator Toast(string message, Color accent)
        {
            while (_toastRoot.childCount >= 2)
            {
                var child = _toastRoot.GetChild(0); child.gameObject.SetActive(false); child.SetParent(null, false); Destroy(child.gameObject);
            }
            var panel = GalleryUI.Panel(_toastRoot, "Notice", GalleryUI.A(GalleryUI.Pine, 0.96f));
            GalleryUI.Frame(panel.transform, "ToastEdge", GalleryUI.A(GalleryUI.Brass, 0.5f));
            var layout = panel.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight = 46;
            var mark = GalleryUI.Panel(panel.transform, "Accent", accent); GalleryUI.Place(mark.rectTransform, 0.012f, 0.26f, 0.018f, 0.74f);
            var text = GalleryUI.Text(panel.transform, "Message", message, 16, GalleryUI.Cream, TextAlignmentOptions.Center, false, false); GalleryUI.Stretch(text.rectTransform, 20, 4, 20, 4);
            yield return new WaitForSecondsRealtime(2.6f);
            if (panel != null) { panel.gameObject.SetActive(false); panel.transform.SetParent(null, false); Destroy(panel.gameObject); }
        }

        private static void StyleButton(Button button, Color background, Color labelColor)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = background;
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = labelColor;
        }

        /// <summary>小菱形印章（旋转 45° 的方形黄铜片）。</summary>
        private static Image Seal(Transform parent, string name, Color color, float x, float y, float size)
        {
            var image = GalleryUI.Panel(parent, name, color);
            image.sprite = null; image.type = Image.Type.Simple; image.raycastTarget = false;
            var rt = image.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(x, y); rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.Euler(0, 0, 45);
            return image;
        }

        // ============================ 右下角入口 & 入仓飞入 ============================

        /// <summary>居中锚定的小图标（可复用于入口光晕/铜币/token）。</summary>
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
        /// <summary>入口图标常驻态：有待开启 → 黄铜高亮呼吸 + 徽标酒红；入仓/到达时脉冲放大与光环扩散。</summary>
        private void RefreshEntryVisual()
        {
            bool hot = _pendingDolls > 0;
            float breath = hot ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0f;
            float pulse = _entryPulse;
            if (_entryGlow != null)
                _entryGlow.color = new Color(GachaVisualStyle.BrassBright.r, GachaVisualStyle.BrassBright.g, GachaVisualStyle.BrassBright.b, hot ? 0.16f + 0.08f * breath + 0.46f * pulse : 0f);
            if (_entryRing != null)
            {
                _entryRing.color = new Color(GachaVisualStyle.BrassBright.r, GachaVisualStyle.BrassBright.g, GachaVisualStyle.BrassBright.b, 0.78f * pulse);
                _entryRing.rectTransform.localScale = Vector3.one * (1f + (1f - pulse) * 0.62f);
            }
            if (_entryIconRt != null)
            {
                float s = 1f + 0.17f * pulse;
                _entryIconRt.localScale = new Vector3(s, s, 1f);
            }
            if (_entryMedallion != null) _entryMedallion.color = hot ? Color.Lerp(GalleryUI.Raised, GalleryUI.Brass, 0.20f + 0.10f * breath) : GalleryUI.Raised;
            if (_entryFrame != null) _entryFrame.color = hot ? Color.Lerp(GalleryUI.Brass, GalleryUI.BrassBright, 0.45f + 0.35f * breath) : GalleryUI.A(GalleryUI.Brass, 0.5f);
            if (_entryCaption != null) _entryCaption.color = hot ? GalleryUI.BrassBright : GalleryUI.Cream;
            if (_entryBadgeBg != null) _entryBadgeBg.color = hot ? GalleryUI.Wine : GalleryUI.A(GalleryUI.Raised, 0.96f);
            if (_entryBadgeText != null) _entryBadgeText.color = hot ? GalleryUI.Cream : GalleryUI.Muted;
        }
        private void UpdateEntryAnimation()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_entryPulse > 0f) _entryPulse = Mathf.Max(0f, _entryPulse - dt / 0.55f);
            RefreshEntryVisual();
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
        private void SpawnFlyTokens(int count)
        {
            if (_flyLayer == null || _entryIconRt == null) return;
            Vector2 start = ResolveTokenStart();
            // 入口图标中心（用 Dock 局部固定坐标，避免脉冲缩放时目标偏移）：Dock 196×184、pivot 右下，图标中心在 (-98, 120)。
            Vector2 target = _entryDock != null
                ? _flyLayer.InverseTransformPoint(_entryDock.TransformPoint(new Vector3(-98f, 120f, 0f)))
                : _flyLayer.InverseTransformPoint(_entryIconRt.TransformPoint(_entryIconRt.rect.center));
            int n = Mathf.Clamp(count, 1, 4);
            for (int i = 0; i < n; i++)
            {
                var rt = GalleryUI.Node(_flyLayer, "FlyToken");
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(44f, 44f); rt.anchoredPosition = start;
                var group = rt.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
                FlyImage(rt, "TokenGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.BrassBright, 0.55f), 76f);
                FlyImage(rt, "TokenCoin", GachaVisualStyle.Circle, GalleryUI.Brass, 30f);
                FlyImage(rt, "TokenInner", GachaVisualStyle.Circle, GalleryUI.Cream, 21f);
                var star = GalleryUI.Text(rt, "TokenStar", "★", 14, GalleryUI.Wine, TextAlignmentOptions.Center, false, false);
                var srt = star.rectTransform; srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f); srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(30f, 30f); srt.anchoredPosition = new Vector2(0f, 1f);
                float spread = i - (n - 1) * 0.5f;
                Vector2 p0 = start + new Vector2(spread * 26f, (i % 2) * 16f);
                Vector2 p3 = target;
                float lift = Mathf.Clamp(Mathf.Abs(p3.x - p0.x) * 0.22f, 80f, 200f);
                Vector2 p1 = new Vector2(Mathf.Lerp(p0.x, p3.x, 0.22f) + spread * 44f, p0.y + lift);
                Vector2 p2 = new Vector2(Mathf.Lerp(p0.x, p3.x, 0.78f) - spread * 30f, p3.y + lift * 0.42f);
                _flyTokens.Add(new FlyToken { rt = rt, group = group, p0 = p0, p1 = p1, p2 = p2, p3 = p3, age = 0f, delay = i * 0.07f, duration = 0.72f + i * 0.04f, spin = i % 2 == 0 ? 1f : -1f });
            }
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
                    TriggerEntryPulse(0.9f);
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

        // ============================ 商店 / 图鉴内容（复用原内容） ============================

        private void RebuildShopContent()
        {
            if (_shopContent == null || _store == null) return;
            GalleryUI.Clear(_shopContent);
            _shopMoney.text = CollectibleDatabase.FormatMoney(_store.State.money);
            foreach (var definition in GameStore.UpgradeDefs)
            {
                var def = definition;
                int level = _store.GetUpgradeLevel(def.id); bool maxed = level >= def.maxLevel;
                long cost = maxed ? 0 : def.GetCost(level);
                var card = ShopCell("Upgrade_" + def.id, def.name, $"等级 {level:D2} / {def.maxLevel:D2}", def.desc,
                    maxed ? def.effectText(level) : $"{def.effectText(level)} → {def.nextEffectText(level)}");
                var buy = GalleryUI.Button(card, "Purchase", maxed ? "已满级" : $"升级\n{CollectibleDatabase.FormatMoney(cost, true)}", true, 16, false);
                GalleryUI.Place((RectTransform)buy.transform, 0.76f, 0.16f, 0.97f, 0.84f);
                buy.interactable = !maxed && _store.State.money >= cost;
                buy.onClick.AddListener(() => { if (_store.TryBuyUpgrade(def.id)) { ProceduralAudioEngine.Instance?.PlayUpgrade(); ShowToast($"已强化 · {def.name}", GalleryUI.BrassBright); } });
            }
            foreach (var definition in GameStore.ConsumableDefs)
            {
                var def = definition; long cost = def.GetCost(_store.State.totalEarned);
                var card = ShopCell("Consumable_" + def.id, def.name, "一次性道具 · 立即生效", def.desc, "购买后自动使用");
                var buy = GalleryUI.Button(card, "Purchase", "使用\n" + CollectibleDatabase.FormatMoney(cost, true), true, 16, false);
                GalleryUI.Place((RectTransform)buy.transform, 0.76f, 0.16f, 0.97f, 0.84f);
                bool hasBlessTarget = _room != null && !_room.IsSettling && _room.ActiveDolls.Exists(d => d != null && d.tier == 0);
                buy.interactable = _store.State.money >= cost && (def.id != "gold_bless" || hasBlessTarget);
                buy.onClick.AddListener(() =>
                {
                    if (!_store.TryBuyConsumable(def.id)) return;
                    if (def.id == "gold_bless" && _room != null) { int count = _room.ApplyPendingBlessings(_store); ShowToast($"点金已生效 · {count} 只娃娃升品质", GalleryUI.BrassBright); }
                    else ShowToast("幸运加成已激活！", GalleryUI.BrassBright);
                    ProceduralAudioEngine.Instance?.PlayUpgrade();
                });
            }
            Reflow(_shopContent);
        }
        private Transform ShopCell(string name, string title, string tag, string desc, string effect)
        {
            var panel = GalleryUI.Panel(_shopContent, name, GalleryUI.Raised);
            GalleryUI.Frame(panel.transform, "CellEdge", GalleryUI.A(GalleryUI.Brass, 0.32f));
            var accent = GalleryUI.Panel(panel.transform, "Accent", GalleryUI.Brass);
            GalleryUI.Place(accent.rectTransform, 0.018f, 0.2f, 0.024f, 0.8f);
            Seal(panel.transform, "CellSeal", GalleryUI.Brass, 0.05f, 0.86f, 7f);
            var text = GalleryUI.Text(panel.transform, "Tag", tag, 12, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, false, false); GalleryUI.Place(text.rectTransform, 0.075f, 0.76f, 0.73f, 0.94f);
            text = GalleryUI.Text(panel.transform, "Title", title, 24, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(text.rectTransform, 0.036f, 0.52f, 0.73f, 0.77f);
            text = GalleryUI.Text(panel.transform, "Description", desc, 14, GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, false, true); GalleryUI.Place(text.rectTransform, 0.036f, 0.25f, 0.73f, 0.51f);
            text = GalleryUI.Text(panel.transform, "Effect", effect, 13, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, false, true); GalleryUI.Place(text.rectTransform, 0.036f, 0.06f, 0.73f, 0.25f);
            return panel.transform;
        }
        private void RebuildCollectionContent()
        {
            if (_collectionContent == null || _store == null) return;
            GalleryUI.Clear(_collectionContent);
            _collectionStat.text = $"已收集 {_store.UnlockedCollectionCount} / {CollectibleDatabase.AllItems.Count} 件 · 点击查看详情";
            for (int i = 0; i < _filterButtons.Count; i++)
            {
                int value = i == 0 ? 0 : i + 2; bool selected = value == _filter;
                var image = _filterButtons[i].GetComponent<Image>();
                var label = _filterButtons[i].GetComponentInChildren<TMP_Text>();
                image.color = selected ? GalleryUI.Brass : GalleryUI.Raised;
                if (selected) label.color = GalleryUI.Ink;
                else label.color = i == 0 ? GalleryUI.Cream : GachaVisualStyle.AccentText((RarityTier)(i + 2));
            }
            for (int index = 0; index < CollectibleDatabase.AllItems.Count; index++)
            {
                var item = CollectibleDatabase.AllItems[index];
                if (_filter != 0 && (int)item.rarity != _filter) continue;
                var record = _store.GetCollectionRecord(item.id); bool unlocked = record != null;
                Color accent = GachaVisualStyle.Accent(item.rarity);
                // 已解锁：奶油档案卡 + 图窗；未解锁：墨绿剪影卡（仍可点开读描述/查看线索）。
                var panel = GalleryUI.Panel(_collectionContent, "Collection_" + item.id, unlocked ? CollectibleDatabase.Hex("#EFE3CC") : GalleryUI.Pine, true);
                var tint = GalleryUI.Node(panel.transform, "Tint");
                var tintImage = tint.gameObject.AddComponent<Image>();
                tintImage.sprite = GachaVisualStyle.CardGradient(item.rarity); tintImage.type = Image.Type.Sliced;
                tintImage.raycastTarget = false; tintImage.color = new Color(1f, 1f, 1f, unlocked ? 1f : 0.10f);
                GalleryUI.Stretch(tint);
                GalleryUI.Frame(panel.transform, "CardEdge", unlocked ? Color.Lerp(accent, GalleryUI.Brass, 0.35f) : GalleryUI.A(accent, 0.42f), 1.5f);
                var pill = GalleryUI.Panel(panel.transform, "RarityPill", unlocked ? GachaVisualStyle.DeepAccent(item.rarity) : GalleryUI.A(GalleryUI.EmeraldBlack, 0.7f));
                GalleryUI.Place(pill.rectTransform, 0.06f, 0.885f, 0.62f, 0.955f);
                var pillText = GalleryUI.Text(pill.transform, "Rarity", CollectibleDatabase.Rarities[item.rarity].displayName, 12,
                    unlocked ? GachaVisualStyle.AccentText(item.rarity) : GalleryUI.A(accent, 0.85f), TextAlignmentOptions.Center, true, false);
                GalleryUI.Stretch(pillText.rectTransform, 4, 0, 4, 0);
                var label = GalleryUI.Text(panel.transform, "Index", $"#{index + 1:D2}", 11, unlocked ? GachaVisualStyle.CardInkSoft : GalleryUI.Muted, TextAlignmentOptions.MidlineRight, false, false);
                GalleryUI.Place(label.rectTransform, 0.64f, 0.885f, 0.94f, 0.96f);
                var artWindow = GalleryUI.Panel(panel.transform, "ArtworkWindow", unlocked ? CollectibleDatabase.Hex("#12211D") : CollectibleDatabase.Hex("#0B1613"));
                GalleryUI.Place(artWindow.rectTransform, 0.10f, 0.36f, 0.90f, 0.86f);
                var artGlow = GalleryUI.Panel(artWindow.transform, "ArtGlow", GalleryUI.A(accent, unlocked ? 0.30f : 0.14f));
                artGlow.sprite = GachaVisualStyle.Disc; artGlow.type = Image.Type.Simple; artGlow.preserveAspect = true; artGlow.raycastTarget = false;
                GalleryUI.Place(artGlow.rectTransform, 0.08f, 0.05f, 0.92f, 0.95f);
                var icon = GalleryUI.Panel(artWindow.transform, "Artwork", unlocked ? Color.white : new Color(1f, 1f, 1f, 0.32f));
                GalleryUI.Stretch(icon.rectTransform, 8, 6, 8, 6); icon.sprite = CollectibleIconFactory.GetIcon(item); icon.type = Image.Type.Simple; icon.preserveAspect = true;
                GalleryUI.Frame(artWindow.transform, "ArtFrame", unlocked ? GalleryUI.A(GalleryUI.Brass, 0.5f) : GalleryUI.A(GalleryUI.Brass, 0.25f));
                label = GalleryUI.Text(panel.transform, "Title", unlocked ? item.name : "未发现 · " + item.category, 18, unlocked ? GachaVisualStyle.CardInk : GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, true, false);
                GalleryUI.Place(label.rectTransform, 0.07f, 0.215f, 0.93f, 0.325f);
                label = GalleryUI.Text(panel.transform, "Record", unlocked ? $"最高 {CollectibleDatabase.FormatMoney(record.bestPrice, true)} · ×{record.count}" : "尚未入藏 · 点击查看", 13, unlocked ? GachaVisualStyle.CardInkSoft : GalleryUI.A(GalleryUI.Muted, 0.85f), TextAlignmentOptions.MidlineLeft, false, false);
                GalleryUI.Place(label.rectTransform, 0.07f, 0.085f, 0.93f, 0.205f);
                GalleryUI.RuleBetween(panel.transform, "RarityRule", 0.07f, 0.048f, 0.93f, unlocked ? GalleryUI.A(GalleryUI.Brass, 0.72f) : GalleryUI.A(accent, 0.35f), 1.5f);
                var button = panel.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = panel;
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
            _safeRoot = GalleryUI.Node(_canvasRoot, "SafeArea"); GalleryUI.Stretch(_safeRoot);
            BuildHeader(); BuildControls(); BuildBoxShopEntry(); BuildBoxShopPanel(); BuildVictory(); BuildGacha();
            // 暂停菜单层：开始页 / 暂停菜单 / 图鉴（图鉴从暂停菜单打开，盖在暂停菜单之上，关闭回到暂停）。
            _menuRoot = GalleryUI.Node(_canvasRoot, "MenuRoot"); GalleryUI.Stretch(_menuRoot);
            BuildStartMenu(); BuildPauseMenu(); BuildCollection();
            _menuRoot.gameObject.SetActive(false);
            // 第一人称自由区：只保留一个很小的准星与靠近操控台时的「F 接管操控台」提示，不显示抓取 HUD。
            _roamRoot = GalleryUI.Node(_canvasRoot, "RoamRoot"); GalleryUI.Stretch(_roamRoot);
            var reticle = GalleryUI.Panel(_roamRoot, "Reticle", GalleryUI.A(GalleryUI.Cream, 0.72f)); reticle.sprite = GachaVisualStyle.Circle; reticle.type = Image.Type.Simple; reticle.raycastTarget = false;
            GalleryUI.Place(reticle.rectTransform, 0.4975f, 0.4975f, 0.5025f, 0.5025f);
            var prompt = GalleryUI.Panel(_roamRoot, "ConsolePrompt", GalleryUI.A(GalleryUI.Pine, 0.94f), false);
            GalleryUI.Place(prompt.rectTransform, 0.385f, 0.105f, 0.615f, 0.165f);
            GalleryUI.Frame(prompt.transform, "PromptEdge", GalleryUI.A(GalleryUI.Brass, 0.62f));
            var promptText = GalleryUI.Text(prompt.transform, "Text", "F  接管操控台", 21, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(promptText.rectTransform, 12, 0, 12, 0); promptText.raycastTarget = false;
            _roamPrompt = prompt.gameObject; _roamPrompt.SetActive(false);
            _roamRoot.gameObject.SetActive(false);
            // 最上层：图鉴详情、重置确认与 Toast 提示；暂停/自由区/抓取都能盖住（Toast 在确认框之上）。
            _topRoot = GalleryUI.Node(_canvasRoot, "TopOverlay"); GalleryUI.Stretch(_topRoot);
            _collectionDetail = CardDetailOverlay.Create(_topRoot);
            BuildConfirmation();
            _toastRoot = GalleryUI.Node(_topRoot, "Notices"); GalleryUI.Place(_toastRoot, 0.27f, 0.78f, 0.73f, 0.88f);
            var stack = _toastRoot.gameObject.AddComponent<VerticalLayoutGroup>(); stack.spacing = 8; stack.childControlHeight = true; stack.childForceExpandHeight = false;
            // 入仓飞入 token 层：盖在 HUD 与弹层之上（只含飞行的金币 token，不拦点击）。
            _flyLayer = GalleryUI.Node(_safeRoot, "FlyTokens"); GalleryUI.Stretch(_flyLayer); _flyLayer.SetAsLastSibling();
        }
        private void BuildStartMenu()
        {
            var overlay = GalleryUI.Panel(_menuRoot, "StartMenu", GalleryUI.A(GalleryUI.EmeraldBlack, 0.72f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple; GalleryUI.Stretch(overlay.rectTransform); _startMenu = overlay.gameObject;
            // 午夜暖光：顶部黄铜射灯、左下酒红玻璃、右下铜绿微光；不再用粉/青霓虹。
            var warm = GalleryUI.Panel(overlay.transform, "StartGlowBrass", GalleryUI.A(GalleryUI.Brass, 0.18f)); warm.sprite = GachaVisualStyle.Disc; warm.type = Image.Type.Simple; warm.raycastTarget = false;
            GalleryUI.Place(warm.rectTransform, 0.22f, 0.40f, 0.78f, 1.02f);
            var wine = GalleryUI.Panel(overlay.transform, "StartGlowWine", GalleryUI.A(GalleryUI.Wine, 0.42f)); wine.sprite = GachaVisualStyle.Disc; wine.type = Image.Type.Simple; wine.raycastTarget = false;
            GalleryUI.Place(wine.rectTransform, 0.00f, 0.04f, 0.40f, 0.56f);
            var jade = GalleryUI.Panel(overlay.transform, "StartGlowJade", GalleryUI.A(GalleryUI.Verdigris, 0.16f)); jade.sprite = GachaVisualStyle.Disc; jade.type = Image.Type.Simple; jade.raycastTarget = false;
            GalleryUI.Place(jade.rectTransform, 0.66f, 0.04f, 1.02f, 0.48f);
            // 中央玻璃展签：半透明松绿面板 + 黄铜细线。
            var card = GalleryUI.Panel(overlay.transform, "StartCard", GalleryUI.A(GalleryUI.Pine, 0.72f), false);
            GalleryUI.Place(card.rectTransform, 0.235f, 0.205f, 0.765f, 0.845f);
            GalleryUI.Frame(card.transform, "StartCardEdge", GalleryUI.A(GalleryUI.Brass, 0.68f));
            GalleryUI.RuleBetween(card.transform, "GlassSheen", 0.03f, 0.982f, 0.97f, GalleryUI.A(GalleryUI.Cream, 0.07f), 2f);
            var kicker = GalleryUI.Text(card.transform, "Kicker", "午夜玻璃珍品店", 20, GalleryUI.BrassBright, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(kicker.rectTransform, 0.08f, 0.835f, 0.92f, 0.90f);
            GalleryUI.RuleBetween(card.transform, "KickerRuleL", 0.34f, 0.822f, 0.47f, GalleryUI.A(GalleryUI.Brass, 0.6f), 1f);
            GalleryUI.RuleBetween(card.transform, "KickerRuleR", 0.53f, 0.822f, 0.66f, GalleryUI.A(GalleryUI.Brass, 0.6f), 1f);
            Seal(card.transform, "KickerSeal", GalleryUI.Brass, 0.5f, 0.822f, 8f);
            var logo = GalleryUI.Text(card.transform, "Logo", "亿万娃娃屋", 104, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(logo.rectTransform, 0.10f, 0.545f, 0.90f, 0.745f);
            var tagline = GalleryUI.Text(card.transform, "Tagline", "抓空娃娃山，凑齐一亿就逃跑", 24, GalleryUI.BrassBright, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(tagline.rectTransform, 0.18f, 0.455f, 0.82f, 0.525f);
            var start = GalleryUI.Button(card.transform, "StartGame", "开始游戏", true, 36, false);
            GalleryUI.Place((RectTransform)start.transform, 0.30f, 0.27f, 0.70f, 0.38f); start.onClick.AddListener(StartGameFromMenu);
            // 底部提示：第一人称探索 + F 接管操控台（不显示 ESC 提示）。
            var hintBar = GalleryUI.Panel(overlay.transform, "ControlsBar", GalleryUI.A(GalleryUI.Pine, 0.82f), false);
            GalleryUI.Place(hintBar.rectTransform, 0.225f, 0.085f, 0.775f, 0.162f);
            GalleryUI.Frame(hintBar.transform, "ControlsEdge", GalleryUI.A(GalleryUI.Brass, 0.42f));
            var hint = GalleryUI.Text(hintBar.transform, "Controls", "WASD 移动  ·  鼠标环视  ·  靠近操控台按 <color=#E4C47E>F</color> 接管", 17, GalleryUI.Cream, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(hint.rectTransform, 14, 0, 14, 0);
        }
        private void BuildPauseMenu()
        {
            var overlay = GalleryUI.Panel(_menuRoot, "PauseMenu", GalleryUI.A(GalleryUI.EmeraldBlack, 0.83f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple; GalleryUI.Stretch(overlay.rectTransform); _pauseMenu = overlay.gameObject;
            var glow = GalleryUI.Panel(overlay.transform, "PauseGlow", GalleryUI.A(GalleryUI.Brass, 0.12f)); glow.sprite = GachaVisualStyle.Disc; glow.type = Image.Type.Simple; glow.raycastTarget = false;
            GalleryUI.Place(glow.rectTransform, 0.22f, 0.12f, 0.78f, 0.88f);
            var frame = GalleryUI.Panel(overlay.transform, "PauseFrame", GalleryUI.A(GalleryUI.Brass, 0.72f), true);
            GalleryUI.Place(frame.rectTransform, 0.33f, 0.20f, 0.67f, 0.80f);
            var sheet = GalleryUI.Panel(frame.transform, "PauseSheet", GalleryUI.PanelColor, true);
            GalleryUI.Stretch(sheet.rectTransform, 3, 3, 3, 3);
            GalleryUI.Frame(sheet.transform, "PauseEdge", GalleryUI.A(GalleryUI.Brass, 0.42f));
            var kicker = GalleryUI.Text(sheet.transform, "PauseKicker", "午夜玻璃珍品店", 14, GalleryUI.BrassBright, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(kicker.rectTransform, 0.1f, 0.932f, 0.9f, 0.982f);
            var title = GalleryUI.Text(sheet.transform, "Title", "暂停", 46, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(title.rectTransform, 0.08f, 0.80f, 0.92f, 0.93f);
            GalleryUI.RuleBetween(sheet.transform, "PauseRule", 0.34f, 0.788f, 0.66f, GalleryUI.A(GalleryUI.Brass, 0.55f), 1.5f);
            Seal(sheet.transform, "PauseSeal", GalleryUI.Brass, 0.5f, 0.788f, 7f);
            var resume = GalleryUI.Button(sheet.transform, "Resume", "继续游戏", true, 26, false);
            GalleryUI.Place((RectTransform)resume.transform, 0.13f, 0.645f, 0.87f, 0.74f); resume.onClick.AddListener(ResumeGame);
            // 图鉴与音效收进暂停菜单（原顶栏按钮移除）。
            _pauseCollectionButton = GalleryUI.Button(sheet.transform, "PauseCollection", "图鉴", false, 20, false);
            GalleryUI.Place((RectTransform)_pauseCollectionButton.transform, 0.13f, 0.50f, 0.49f, 0.59f);
            _collectionCount = _pauseCollectionButton.GetComponentInChildren<TMP_Text>();
            _pauseCollectionButton.onClick.AddListener(() => SetCollectionOpen(true));
            _pauseSoundButton = GalleryUI.Button(sheet.transform, "PauseSound", "音效 开", false, 20, false);
            GalleryUI.Place((RectTransform)_pauseSoundButton.transform, 0.51f, 0.50f, 0.87f, 0.59f);
            _muteLabel = _pauseSoundButton.GetComponentInChildren<TMP_Text>();
            _pauseSoundButton.onClick.AddListener(() => { ProceduralAudioEngine.Instance?.ToggleMute(); RefreshHUD(); });
            var restart = GalleryUI.Button(sheet.transform, "Restart", "重新开始", false, 22, false);
            GalleryUI.Place((RectTransform)restart.transform, 0.13f, 0.355f, 0.87f, 0.445f); restart.onClick.AddListener(RestartFromMenu); StyleButton(restart, GalleryUI.Wine, GalleryUI.Cream);
            var quit = GalleryUI.Button(sheet.transform, "Quit", "退出游戏", false, 22, false);
            GalleryUI.Place((RectTransform)quit.transform, 0.13f, 0.21f, 0.87f, 0.30f); quit.onClick.AddListener(QuitGame);
            _pauseMenu.SetActive(false);
        }
        private void BuildHeader()
        {
            var bar = GalleryUI.Panel(_safeRoot, "TopHUD", GalleryUI.A(GalleryUI.PanelColor, 0.94f));
            var rt = bar.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 1); rt.offsetMin = new Vector2(14, -102); rt.offsetMax = new Vector2(-14, -12);
            GalleryUI.Frame(bar.transform, "TopEdge", GalleryUI.A(GalleryUI.Brass, 0.38f));
            // 顶栏精简：只保留品牌/资金/目标进度（以及达标后的开启金库按钮）；商店/图鉴/音效/全景已移出。
            Seal(bar.transform, "BrandSeal", GalleryUI.Brass, 0.018f, 0.5f, 9f);
            var brand = GalleryUI.Text(bar.transform, "Brand", "亿万娃娃屋", 38, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(brand.rectTransform, 0.034f, 0.14f, 0.18f, 0.72f);
            _moneyText = GalleryUI.Text(bar.transform, "Money", "¥0", 46, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(_moneyText.rectTransform, 0.18f, 0.08f, 0.37f, 0.88f);
            _escapePctText = GalleryUI.Text(bar.transform, "Goal", "", 20, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(_escapePctText.rectTransform, 0.378f, 0.54f, 0.70f, 0.90f);
            var track = GalleryUI.Panel(bar.transform, "GoalTrack", GalleryUI.A(GalleryUI.Raised, 0.95f));
            track.sprite = GachaVisualStyle.Capsule; track.type = Image.Type.Sliced;
            GalleryUI.Place(track.rectTransform, 0.378f, 0.28f, 0.70f, 0.46f);
            _escapeFill = GalleryUI.Panel(track.transform, "Progress", GalleryUI.BrassBright);
            _escapeFill.sprite = GachaVisualStyle.Capsule; _escapeFill.type = Image.Type.Filled; _escapeFill.fillMethod = Image.FillMethod.Horizontal; _escapeFill.fillOrigin = 0; _escapeFill.raycastTarget = false;
            GalleryUI.Stretch(_escapeFill.rectTransform, 2, 2, 2, 2);
            _escapeButton = GalleryUI.Button(bar.transform, "Escape", "目标达成 · 开启金库", true, 18, false); GalleryUI.Place((RectTransform)_escapeButton.transform, 0.372f, 0.12f, 0.704f, 0.88f); _escapeButton.onClick.AddListener(TriggerEscapeVictory); _escapeButton.gameObject.SetActive(false);
            var tagline = GalleryUI.Text(bar.transform, "TopTagline", "午夜玻璃珍品店", 15, GalleryUI.A(GalleryUI.Brass, 0.85f), TextAlignmentOptions.MidlineRight, true, false); GalleryUI.Place(tagline.rectTransform, 0.78f, 0.26f, 0.984f, 0.74f);
            // 幸运加成：仅在有剩余抽数时显示在顶栏下方左侧（不是按钮，不占顶栏）。
            var feverBadge = GalleryUI.Panel(_safeRoot, "FeverBadge", GalleryUI.A(GalleryUI.Wine, 0.92f)); GalleryUI.Place(feverBadge.rectTransform, 0.02f, 0.845f, 0.215f, 0.893f);
            GalleryUI.Frame(feverBadge.transform, "FeverEdge", GalleryUI.A(GalleryUI.Brass, 0.55f));
            _feverBadge = feverBadge.gameObject;
            var feverDot = GalleryUI.Panel(feverBadge.transform, "Dot", GalleryUI.BrassBright); feverDot.sprite = GachaVisualStyle.Circle; feverDot.type = Image.Type.Simple; feverDot.raycastTarget = false;
            feverDot.rectTransform.anchorMin = feverDot.rectTransform.anchorMax = new Vector2(0.045f, 0.5f); feverDot.rectTransform.sizeDelta = new Vector2(8f, 8f); feverDot.rectTransform.anchoredPosition = Vector2.zero;
            _feverText = GalleryUI.Text(feverBadge.transform, "Fever", "", 14, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(_feverText.rectTransform, 0.10f, 0f, 0.97f, 1f);
            _feverBadge.SetActive(false);
        }
        private void BuildControls()
        {
            var joy = GalleryUI.Panel(_safeRoot, "MovementDock", GalleryUI.A(GalleryUI.PanelColor, 0.88f)); GalleryUI.Place(joy.rectTransform, 0.012f, 0.02f, 0.145f, 0.175f);
            GalleryUI.Frame(joy.transform, "JoyEdge", GalleryUI.A(GalleryUI.Brass, 0.35f));
            var padBounds = GalleryUI.Node(joy.transform, "PadBounds"); GalleryUI.Place(padBounds, 0.26f, 0.06f, 0.74f, 0.94f);
            var pad = GalleryUI.Panel(padBounds, "MovePad", GalleryUI.A(GalleryUI.Raised, 0.96f), true);
            pad.sprite = GachaVisualStyle.Circle; pad.type = Image.Type.Simple; GalleryUI.Stretch(pad.rectTransform);
            var aspect = pad.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            var ring = GalleryUI.Panel(pad.transform, "PadRing", GalleryUI.A(GalleryUI.Brass, 0.62f)); ring.sprite = GachaVisualStyle.Ring; ring.type = Image.Type.Simple; ring.preserveAspect = true; ring.raycastTarget = false;
            GalleryUI.Stretch(ring.rectTransform, 5, 5, 5, 5);
            var knob = GalleryUI.Panel(pad.transform, "Handle", GalleryUI.BrassBright); knob.sprite = GachaVisualStyle.Circle; knob.type = Image.Type.Simple; knob.raycastTarget = false;
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); knob.rectTransform.sizeDelta = new Vector2(40, 40);
            var knobPin = GalleryUI.Panel(knob.transform, "HandlePin", GalleryUI.Wine); knobPin.sprite = GachaVisualStyle.Circle; knobPin.type = Image.Type.Simple; knobPin.raycastTarget = false;
            GalleryUI.Place(knobPin.rectTransform, 0.36f, 0.36f, 0.64f, 0.64f);
            _joystick = pad.gameObject.AddComponent<VirtualJoystick>(); _joystick.background = pad.rectTransform; _joystick.handle = knob.rectTransform; _joystick.maxRadius = 36;
            _joystick.OnDirectionChanged += value => { if (_crane != null) _crane.SetExternalMoveInput(value); };
            var dock = GalleryUI.Node(_safeRoot, "DropDock"); GalleryUI.Place(dock, 0.37f, 0.025f, 0.61f, 0.17f);
            _status = GalleryUI.Text(dock, "Status", "", 15, GalleryUI.Cream, TextAlignmentOptions.Center, false, false); GalleryUI.Place(_status.rectTransform, 0, 0.70f, 1, 0.99f); _status.gameObject.SetActive(false);
            var drop = GalleryUI.Button(dock, "Drop", "下爪", true, 36, false); GalleryUI.Place((RectTransform)drop.transform, 0.04f, 0.08f, 0.96f, 0.64f); drop.onClick.AddListener(() => _crane?.TryStartDrop());
            // 禁用态（含出口禁夹）保留酒红警示色的可见度，不压成暗灰。
            var dropColors = drop.colors; dropColors.disabledColor = new Color(0.86f, 0.86f, 0.86f, 0.94f); drop.colors = dropColors;
            _dropButton = drop; _dropLabel = drop.GetComponentInChildren<TMP_Text>();
            var keyCap = GalleryUI.Panel(drop.transform, "KeyCap", GalleryUI.A(GalleryUI.Ink, 0.16f)); GalleryUI.Place(keyCap.rectTransform, 0.80f, 0.24f, 0.96f, 0.76f);
            _dropKeyCap = keyCap.gameObject; _dropKeyCapImage = keyCap;
            var keyHint = GalleryUI.Text(keyCap.transform, "KeyHint", "空格", 14, GalleryUI.A(GalleryUI.Ink, 0.80f), TextAlignmentOptions.Center, false, false); GalleryUI.Stretch(keyHint.rectTransform, 2, 0, 2, 0); _dropKeyHint = keyHint;
        }
        /// <summary>右下角「开盒 · 商店」入口：固定像素锚在右下角，不随宽高比拉伸，不遮挡摇杆/下爪。</summary>
        private void BuildBoxShopEntry()
        {
            _entryDock = GalleryUI.Node(_safeRoot, "BoxShopDock");
            _entryDock.anchorMin = _entryDock.anchorMax = new Vector2(1f, 0f);
            _entryDock.pivot = new Vector2(1f, 0f);
            _entryDock.anchoredPosition = new Vector2(-20f, 18f);
            _entryDock.sizeDelta = new Vector2(196f, 184f);

            _entryIconRt = GalleryUI.Node(_entryDock, "BoxShopEntry");
            _entryIconRt.anchorMin = _entryIconRt.anchorMax = new Vector2(0.5f, 1f);
            _entryIconRt.pivot = new Vector2(0.5f, 1f);
            _entryIconRt.anchoredPosition = new Vector2(0f, -2f);
            _entryIconRt.sizeDelta = new Vector2(124f, 124f);
            var hit = _entryIconRt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;
            _entryButton = _entryIconRt.gameObject.AddComponent<Button>();
            _entryButton.targetGraphic = hit; _entryButton.transition = Selectable.Transition.None;
            _entryButton.onClick.AddListener(() => SetBoxShopOpen(true));

            _entryGlow = FlyImage(_entryIconRt, "EntryGlow", GachaVisualStyle.Disc, Color.white, 170f);
            _entryRing = FlyImage(_entryIconRt, "EntryRing", GachaVisualStyle.Ring, Color.white, 132f);
            _entryRing.preserveAspect = true;
            _entryMedallion = GalleryUI.Panel(_entryIconRt, "EntryMedallion", GalleryUI.Raised);
            var mrt = _entryMedallion.rectTransform; mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f); mrt.pivot = new Vector2(0.5f, 0.5f); mrt.sizeDelta = new Vector2(112f, 112f); mrt.anchoredPosition = Vector2.zero;
            _entryMedallion.raycastTarget = false;
            _entryFrame = GalleryUI.Frame(_entryMedallion.transform, "EntryFrame", GalleryUI.A(GalleryUI.Brass, 0.5f));
            _entryBoxIcon = FlyImage(_entryMedallion.transform, "EntryBoxIcon", GachaVisualStyle.BoxIcon, Color.white, 82f);
            _entryBoxIcon.preserveAspect = true;

            _entryBadgeBg = GalleryUI.Panel(_entryIconRt, "EntryBadge", GalleryUI.Wine);
            _entryBadgeBg.sprite = GachaVisualStyle.Pill; _entryBadgeBg.type = Image.Type.Sliced; _entryBadgeBg.raycastTarget = false;
            var brt = _entryBadgeBg.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f); brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(-8f, -6f); brt.sizeDelta = new Vector2(58f, 32f);
            GalleryUI.Frame(_entryBadgeBg.transform, "EntryBadgeEdge", GalleryUI.A(GalleryUI.Brass, 0.55f));
            _entryBadgeText = GalleryUI.Text(_entryBadgeBg.transform, "EntryBadgeText", "0", 16, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            GalleryUI.Stretch(_entryBadgeText.rectTransform, 4, 0, 4, 0);

            _entryCaption = GalleryUI.Text(_entryDock, "EntryCaption", "开盒 · 商店", 18, GalleryUI.Cream, TextAlignmentOptions.Center, true, false);
            var crt = _entryCaption.rectTransform; crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0f); crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 2f); crt.sizeDelta = new Vector2(196f, 30f);
        }
        /// <summary>双 Tab 面板：顶部「开盒 / 商店」；开盒为奶油寄存票 + 三按钮，商店复用原强化商店。</summary>
        private void BuildBoxShopPanel()
        {
            var overlay = GalleryUI.Panel(_safeRoot, "BoxShopModal", GalleryUI.A(GalleryUI.EmeraldBlack, 0.86f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform);
            _boxShopModal = overlay.gameObject;

            var frame = GalleryUI.Panel(overlay.transform, "Sheet", GalleryUI.A(GalleryUI.Brass, 0.74f), true);
            GalleryUI.Place(frame.rectTransform, 0.11f, 0.075f, 0.89f, 0.925f);
            var sheet = GalleryUI.Panel(frame.transform, "SheetBody", GalleryUI.PanelColor, true);
            GalleryUI.Stretch(sheet.rectTransform, 3, 3, 3, 3);
            GalleryUI.Frame(sheet.transform, "SheetEdge", GalleryUI.A(GalleryUI.Brass, 0.45f));

            // 顶部 Tab 一栏：开盒 / 商店
            _tabOpenButton = GalleryUI.Button(sheet.transform, "TabOpen", "开盒", false, 24, false);
            GalleryUI.Place((RectTransform)_tabOpenButton.transform, 0.035f, 0.898f, 0.20f, 0.966f);
            _tabOpenText = _tabOpenButton.GetComponentInChildren<TMP_Text>();
            _tabOpenEdge = _tabOpenButton.transform.Find("BrassEdge") != null ? _tabOpenButton.transform.Find("BrassEdge").GetComponent<Image>() : null;
            _tabOpenButton.onClick.AddListener(() => SetBoxShopTab(0));
            _tabShopButton = GalleryUI.Button(sheet.transform, "TabShop", "商店", false, 24, false);
            GalleryUI.Place((RectTransform)_tabShopButton.transform, 0.21f, 0.898f, 0.375f, 0.966f);
            _tabShopText = _tabShopButton.GetComponentInChildren<TMP_Text>();
            _tabShopEdge = _tabShopButton.transform.Find("BrassEdge") != null ? _tabShopButton.transform.Find("BrassEdge").GetComponent<Image>() : null;
            _tabShopButton.onClick.AddListener(() => SetBoxShopTab(1));
            var brand = GalleryUI.Text(sheet.transform, "BoxShopBrand", "午夜玻璃珍品店", 14, GalleryUI.A(GalleryUI.Brass, 0.9f), TextAlignmentOptions.MidlineRight, true, false);
            GalleryUI.Place(brand.rectTransform, 0.56f, 0.905f, 0.86f, 0.958f);
            _boxShopCloseButton = GalleryUI.Button(sheet.transform, "BoxShopClose", "关闭", false, 16, false);
            GalleryUI.Place((RectTransform)_boxShopCloseButton.transform, 0.875f, 0.898f, 0.965f, 0.966f);
            _boxShopCloseButton.onClick.AddListener(() => SetBoxShopOpen(false));
            GalleryUI.RuleBetween(sheet.transform, "TabRule", 0.035f, 0.886f, 0.965f, GalleryUI.A(GalleryUI.Brass, 0.55f), 1.5f);

            // ---------- 开盒 Tab ----------
            _openTabContent = GalleryUI.Node(sheet.transform, "OpenTabContent");
            GalleryUI.Place(_openTabContent, 0f, 0.03f, 1f, 0.872f);
            var ticket = GalleryUI.Panel(_openTabContent, "StashTicket", CollectibleDatabase.Hex("#EFE3CC"));
            GalleryUI.Place(ticket.rectTransform, 0.035f, 0.44f, 0.965f, 0.985f);
            var tint = GalleryUI.Node(ticket.transform, "Tint");
            var tintImg = tint.gameObject.AddComponent<Image>(); tintImg.sprite = GachaVisualStyle.CardGradient(RarityTier.Rare3); tintImg.type = Image.Type.Sliced; tintImg.raycastTarget = false; GalleryUI.Stretch(tint);
            GalleryUI.Frame(ticket.transform, "TicketEdge", GalleryUI.A(GalleryUI.Brass, 0.62f));
            GalleryUI.Frame(ticket.transform, "TicketInner", GalleryUI.A(GalleryUI.Brass, 0.32f), 8f);
            var kicker = GalleryUI.Text(ticket.transform, "StashKicker", "待开启娃娃", 18, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(kicker.rectTransform, 0.055f, 0.77f, 0.44f, 0.90f);
            _stashCount = GalleryUI.Text(ticket.transform, "StashCount", "0", 88, GachaVisualStyle.CardPrice, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(_stashCount.rectTransform, 0.05f, 0.27f, 0.62f, 0.78f);
            _pityText = GalleryUI.Text(ticket.transform, "Pity", "", 16, GachaVisualStyle.CardInkSoft, TextAlignmentOptions.MidlineLeft, false, false);
            GalleryUI.Place(_pityText.rectTransform, 0.055f, 0.115f, 0.66f, 0.27f);
            GalleryUI.RuleBetween(ticket.transform, "TicketRule", 0.055f, 0.10f, 0.66f, GalleryUI.A(GachaVisualStyle.CardInkSoft, 0.35f), 1f);
            var emblemGlow = GalleryUI.Panel(ticket.transform, "EmblemGlow", GalleryUI.A(GachaVisualStyle.BrassBright, 0.34f)); emblemGlow.sprite = GachaVisualStyle.Disc; emblemGlow.type = Image.Type.Simple; emblemGlow.raycastTarget = false;
            GalleryUI.Place(emblemGlow.rectTransform, 0.70f, 0.14f, 0.94f, 0.88f);
            var emblemRing = GalleryUI.Panel(ticket.transform, "EmblemRing", GalleryUI.A(GachaVisualStyle.Brass, 0.8f)); emblemRing.sprite = GachaVisualStyle.Ring; emblemRing.type = Image.Type.Simple; emblemRing.preserveAspect = true; emblemRing.raycastTarget = false;
            GalleryUI.Place(emblemRing.rectTransform, 0.715f, 0.16f, 0.955f, 0.86f);
            var emblem = GalleryUI.Panel(ticket.transform, "EmblemPlush", Color.white); emblem.sprite = CollectibleIconFactory.GetPlushBurstSprite(); emblem.type = Image.Type.Simple; emblem.preserveAspect = true; emblem.raycastTarget = false;
            GalleryUI.Place(emblem.rectTransform, 0.755f, 0.27f, 0.915f, 0.77f);
            Seal(ticket.transform, "TicketSeal", GalleryUI.Wine, 0.925f, 0.115f, 9f);

            _open1 = GalleryUI.Button(_openTabContent, "OpenOne", "单开", false, 26, false); GalleryUI.Place((RectTransform)_open1.transform, 0.035f, 0.19f, 0.30f, 0.32f); _open1.onClick.AddListener(() => OpenGacha(1));
            _open10 = GalleryUI.Button(_openTabContent, "OpenTen", "十连", true, 28, false); GalleryUI.Place((RectTransform)_open10.transform, 0.36f, 0.17f, 0.64f, 0.34f); _open10.onClick.AddListener(() => OpenGacha(10));
            _open100 = GalleryUI.Button(_openTabContent, "OpenHundred", "百开", false, 26, false); GalleryUI.Place((RectTransform)_open100.transform, 0.70f, 0.19f, 0.965f, 0.32f); _open100.onClick.AddListener(() => OpenGacha(100));
            StyleButton(_open100, GalleryUI.Wine, GalleryUI.Cream);
            _openTabHint = GalleryUI.Text(_openTabContent, "OpenHint", "", 15, GalleryUI.Muted, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(_openTabHint.rectTransform, 0.06f, 0.045f, 0.94f, 0.125f);

            // ---------- 商店 Tab（复用原强化商店内容） ----------
            _shopTabContent = GalleryUI.Node(sheet.transform, "ShopTabContent");
            GalleryUI.Place(_shopTabContent, 0f, 0.03f, 1f, 0.872f);
            var balanceTag = GalleryUI.Text(_shopTabContent, "BalanceTag", "可用资金", 13, GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, false, false); GalleryUI.Place(balanceTag.rectTransform, 0.045f, 0.885f, 0.14f, 0.958f);
            _shopMoney = GalleryUI.Text(_shopTabContent, "Balance", "", 20, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(_shopMoney.rectTransform, 0.148f, 0.872f, 0.60f, 0.972f);
            _shopScroll = GalleryUI.ScrollGrid(_shopTabContent, "ShopScroll", out _shopContent, out var grid); GalleryUI.Place((RectTransform)_shopScroll.transform, 0.025f, 0.0f, 0.975f, 0.865f);
            var responsive = _shopContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 480; responsive.maxColumns = 2; responsive.fixedHeight = 172;

            _shopTabContent.gameObject.SetActive(false);
            _boxShopModal.SetActive(false);
            SetBoxShopTab(0);
        }
        private RectTransform Modal(Transform parent, string name, out GameObject root, string title, float x0 = 0.07f, float y0 = 0.06f, float x1 = 0.93f, float y1 = 0.94f)
        {
            var overlay = GalleryUI.Panel(parent, name, GalleryUI.A(GalleryUI.EmeraldBlack, 0.86f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform); root = overlay.gameObject;
            var frame = GalleryUI.Panel(overlay.transform, "Sheet", GalleryUI.A(GalleryUI.Brass, 0.72f), true);
            GalleryUI.Place(frame.rectTransform, x0, y0, x1, y1);
            var sheet = GalleryUI.Panel(frame.transform, "SheetBody", GalleryUI.PanelColor, true);
            GalleryUI.Stretch(sheet.rectTransform, 3, 3, 3, 3);
            GalleryUI.Frame(sheet.transform, "SheetEdge", GalleryUI.A(GalleryUI.Brass, 0.45f));
            Seal(sheet.transform, "TitleSeal", GalleryUI.Wine, 0.026f, 0.90f, 9f);
            var text = GalleryUI.Text(sheet.transform, "Title", title, 36, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(text.rectTransform, 0.045f, 0.855f, 0.82f, 0.945f);
            GalleryUI.RuleBetween(sheet.transform, "TitleRule", 0.035f, 0.842f, 0.965f, GalleryUI.A(GalleryUI.Brass, 0.55f), 1.5f);
            return sheet.rectTransform;
        }
        private Button ModalClose(Transform sheet, Action action)
        {
            var close = GalleryUI.Button(sheet, "Close", "关闭", false, 16, false); GalleryUI.Place((RectTransform)close.transform, 0.885f, 0.885f, 0.965f, 0.955f); close.onClick.AddListener(() => action()); return close;
        }
        private void BuildCollection()
        {
            // 图鉴只在暂停菜单里打开：挂在 _menuRoot 下、盖在暂停菜单之上；关闭后回到暂停菜单（timeScale 保持 0）。
            var sheet = Modal(_menuRoot, "CollectionModal", out _collectionModal, "图鉴"); ModalClose(sheet, () => SetCollectionOpen(false));
            _collectionStat = GalleryUI.Text(sheet, "CollectionStats", "", 16, GalleryUI.Muted, TextAlignmentOptions.MidlineLeft, false, false); GalleryUI.Place(_collectionStat.rectTransform, 0.035f, 0.775f, 0.76f, 0.83f);
            var reset = GalleryUI.Button(sheet, "Reset", "重新开始…", false, 15, false); GalleryUI.Place((RectTransform)reset.transform, 0.775f, 0.772f, 0.965f, 0.832f); reset.onClick.AddListener(RequestReset);
            string[] labels = { "全部", "3★ 精良", "4★ 史诗", "5★ 传说", "6★ 神话" };
            for (int i = 0; i < labels.Length; i++)
            {
                int value = i == 0 ? 0 : i + 2;
                var button = GalleryUI.Button(sheet, "Filter_" + value, labels[i], false, 16, false); GalleryUI.Place((RectTransform)button.transform, 0.035f + i * 0.19f, 0.703f, 0.213f + i * 0.19f, 0.762f);
                button.onClick.AddListener(() => { _filter = value; RebuildCollectionContent(); _collectionScroll.verticalNormalizedPosition = 1; }); _filterButtons.Add(button);
            }
            _collectionScroll = GalleryUI.ScrollGrid(sheet, "CollectionScroll", out _collectionContent, out var grid); GalleryUI.Place((RectTransform)_collectionScroll.transform, 0.025f, 0.035f, 0.975f, 0.682f);
            var responsive = _collectionContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 220; responsive.maxColumns = 6; responsive.aspect = 0.86f;
            _collectionModal.SetActive(false);
        }
        private void BuildVictory()
        {
            var sheet = Modal(_safeRoot, "VictoryModal", out _victoryModal, "成功逃离娃娃屋！", 0.2f, 0.14f, 0.8f, 0.86f);
            _victoryStats = GalleryUI.Text(sheet, "Stats", "", 22, GalleryUI.Cream, TextAlignmentOptions.Center, false, true); GalleryUI.Place(_victoryStats.rectTransform, 0.07f, 0.225f, 0.93f, 0.80f);
            var keep = GalleryUI.Button(sheet, "Continue", "继续收集", true, 20, false); GalleryUI.Place((RectTransform)keep.transform, 0.07f, 0.07f, 0.48f, 0.17f); keep.onClick.AddListener(() => { _victoryModal.SetActive(false); LockInputs(); });
            var restart = GalleryUI.Button(sheet, "Restart", "重新开始", false, 18, false); GalleryUI.Place((RectTransform)restart.transform, 0.52f, 0.07f, 0.93f, 0.17f); restart.onClick.AddListener(RequestReset);
            _victoryModal.SetActive(false);
        }
        private void BuildConfirmation()
        {
            // 重置确认挂在最上层 _topRoot：暂停中从图鉴/暂停菜单触发、自由区、抓取中都能盖住。
            var sheet = Modal(_topRoot, "ResetConfirmation", out _confirmModal, "重新开始？", 0.25f, 0.28f, 0.75f, 0.74f);
            _confirmText = GalleryUI.Text(sheet, "Warning", "", 21, GalleryUI.Cream, TextAlignmentOptions.Center, false, true); GalleryUI.Place(_confirmText.rectTransform, 0.07f, 0.27f, 0.93f, 0.80f);
            var cancel = GalleryUI.Button(sheet, "Cancel", "继续当前旅程", true, 19, false); GalleryUI.Place((RectTransform)cancel.transform, 0.07f, 0.08f, 0.48f, 0.22f); cancel.onClick.AddListener(CancelConfirmation);
            var confirm = GalleryUI.Button(sheet, "ConfirmReset", "确认重新开始", false, 17, false); GalleryUI.Place((RectTransform)confirm.transform, 0.52f, 0.08f, 0.93f, 0.22f); confirm.onClick.AddListener(ConfirmReset);
            StyleButton(confirm, GalleryUI.Wine, GalleryUI.Cream);
            _confirmModal.SetActive(false);
        }
        private void BuildGacha()
        {
            var overlay = GalleryUI.Panel(_safeRoot, "GachaOverlay", GachaVisualStyle.Backdrop, true);
            overlay.sprite = null; overlay.type = Image.Type.Simple;
            GalleryUI.Stretch(overlay.rectTransform);
            _gachaStage = overlay.gameObject.AddComponent<GachaStageUI>(); _gachaStage.overlayRoot = overlay.gameObject;
            var root = GalleryUI.Node(overlay.transform, "StageRoot"); GalleryUI.Stretch(root); _gachaStage.stageShakeRoot = root;
            // 午夜暖光：顶部黄铜射灯、左下酒红玻璃、右下铜绿柜光；不抢卡面与底栏金额。
            var haloWarm = GalleryUI.Panel(root, "StageHaloWarm", GalleryUI.A(GalleryUI.Brass, 0.15f)); haloWarm.sprite = GachaVisualStyle.Disc; haloWarm.type = Image.Type.Simple; haloWarm.raycastTarget = false;
            GalleryUI.Place(haloWarm.rectTransform, 0.16f, 0.42f, 0.84f, 1.02f);
            var haloWine = GalleryUI.Panel(root, "StageHaloWine", GalleryUI.A(GalleryUI.Wine, 0.38f)); haloWine.sprite = GachaVisualStyle.Disc; haloWine.type = Image.Type.Simple; haloWine.raycastTarget = false;
            GalleryUI.Place(haloWine.rectTransform, 0.01f, 0.05f, 0.36f, 0.52f);
            var haloJade = GalleryUI.Panel(root, "StageHaloJade", GalleryUI.A(GalleryUI.Verdigris, 0.10f)); haloJade.sprite = GachaVisualStyle.Disc; haloJade.type = Image.Type.Simple; haloJade.raycastTarget = false;
            GalleryUI.Place(haloJade.rectTransform, 0.68f, 0.04f, 1.02f, 0.48f);
            var caption = GalleryUI.Text(root, "StageCaption", "亿万娃娃屋", 26, GalleryUI.Cream, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(caption.rectTransform, 0.035f, 0.94f, 0.25f, 0.99f);
            var subCaption = GalleryUI.Text(root, "StageSubCaption", "午夜玻璃珍品店", 14, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(subCaption.rectTransform, 0.255f, 0.94f, 0.45f, 0.99f);
            _gachaStage.btnSkip = GachaButton(root, "SkipPresentation", "跳过演出", GalleryUI.A(GalleryUI.PanelColor, 0.94f), GalleryUI.Cream, 14); GalleryUI.Place((RectTransform)_gachaStage.btnSkip.transform, 0.865f, 0.94f, 0.975f, 0.985f);
            var burst = GalleryUI.Node(root, "PlushBurst"); GalleryUI.Place(burst, 0.03f, 0.04f, 0.97f, 0.92f); _gachaStage.burstPanel = burst.gameObject;
            _gachaStage.burstBadgeText = GalleryUI.Text(burst, "BatchCaption", "", 44, GalleryUI.Cream, TextAlignmentOptions.Center, true, false); GalleryUI.Place(_gachaStage.burstBadgeText.rectTransform, 0.08f, 0.79f, 0.92f, 0.91f);
            var aura = GalleryUI.Panel(burst, "PlushAura", Color.white); aura.sprite = GachaVisualStyle.Disc; aura.type = Image.Type.Simple; aura.raycastTarget = false; GalleryUI.Place(aura.rectTransform, 0.23f, 0.17f, 0.77f, 0.86f); _gachaStage.burstAuraImage = aura;
            var haloRing = GalleryUI.Panel(burst, "PlushRing", Color.white); haloRing.sprite = GachaVisualStyle.Ring; haloRing.type = Image.Type.Simple; haloRing.preserveAspect = true; haloRing.raycastTarget = false;
            GalleryUI.Place(haloRing.rectTransform, 0.29f, 0.20f, 0.71f, 0.79f);
            var plushBounds = GalleryUI.Node(burst, "PlushBounds"); GalleryUI.Place(plushBounds, 0.31f, 0.20f, 0.69f, 0.78f);
            var plushRt = GalleryUI.Node(plushBounds, "BurstPlush"); GalleryUI.Stretch(plushRt);
            var plushImage = plushRt.gameObject.AddComponent<Image>();
            plushImage.sprite = CollectibleIconFactory.GetPlushBurstSprite(); plushImage.type = Image.Type.Simple; plushImage.preserveAspect = true; plushImage.raycastTarget = true; plushImage.color = Color.white;
            var plushButton = plushRt.gameObject.AddComponent<Button>(); plushButton.targetGraphic = plushImage; plushButton.transition = Selectable.Transition.None;
            var aspect = plushRt.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            _gachaStage.burstDollButton = plushButton; _gachaStage.burstDollImage = plushImage;
            _gachaStage.burstHintText = GalleryUI.Text(burst, "BurstHint", "", 22, GachaVisualStyle.Text, TextAlignmentOptions.Center, true, true); GalleryUI.Place(_gachaStage.burstHintText.rectTransform, 0.10f, 0.035f, 0.90f, 0.19f);
            var panel = GalleryUI.Node(root, "GachaResults"); GalleryUI.Place(panel, 0, 0, 1, 0.935f); _gachaStage.cardsPanel = panel.gameObject;
            _gachaStage.bannerTitleText = GalleryUI.Text(panel, "DropBanner", "本批藏品", 40, GachaVisualStyle.Text, TextAlignmentOptions.Center, true, true); GalleryUI.Place(_gachaStage.bannerTitleText.rectTransform, 0.06f, 0.892f, 0.94f, 0.988f);
            _gachaStage.summaryCountsText = GalleryUI.Text(panel, "Counts", "", 18, GachaVisualStyle.Muted, TextAlignmentOptions.Center, true, false); GalleryUI.Place(_gachaStage.summaryCountsText.rectTransform, 0.04f, 0.842f, 0.96f, 0.892f);
            var scroll = GalleryUI.ScrollGrid(panel, "CardsScroll", out var content, out var grid, 34f); GalleryUI.Place((RectTransform)scroll.transform, 0.018f, 0.183f, 0.982f, 0.842f);
            // 单开/十连内容不溢出时不显示右侧滑条；百连才临时出现（ScrollRect 自己负责增删与视口）。
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0f);
            var bar = scroll.verticalScrollbar; var track = bar.GetComponent<Image>(); track.color = GalleryUI.A(GalleryUI.PanelColor, 0.94f); track.sprite = GachaVisualStyle.Pill; track.type = Image.Type.Sliced;
            var thumb = bar.targetGraphic as Image; thumb.color = GalleryUI.Brass; thumb.sprite = GachaVisualStyle.Pill; thumb.type = Image.Type.Sliced;
            var barColors = bar.colors; barColors.normalColor = Color.white; barColors.highlightedColor = new Color(1.14f, 1.12f, 1.04f, 1f); barColors.pressedColor = GalleryUI.BrassBright; bar.colors = barColors;
            _gachaStage.cardsScrollRect = scroll; _gachaStage.cardsContent = content; _gachaStage.cardsGrid = grid;
            _gachaStage.scrollProgressText = GalleryUI.Text(panel, "VisibleRange", "", 13, GachaVisualStyle.Muted, TextAlignmentOptions.Center, false, false); GalleryUI.Place(_gachaStage.scrollProgressText.rectTransform, 0.04f, 0.146f, 0.96f, 0.180f);
            var footer = GalleryUI.Panel(panel, "PayoutBar", GalleryUI.A(GalleryUI.Raised, 0.97f), true); GalleryUI.Place(footer.rectTransform, 0.03f, 0.020f, 0.97f, 0.136f);
            GalleryUI.Frame(footer.transform, "PayoutEdge", GalleryUI.A(GalleryUI.Brass, 0.40f));
            _gachaStage.critBadgeText = GalleryUI.Text(footer.transform, "BidBonus", "", 13, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, false, false); GalleryUI.Place(_gachaStage.critBadgeText.rectTransform, 0.035f, 0.72f, 0.33f, 0.95f);
            _gachaStage.btnRevealAll = GachaButton(footer.transform, "RevealAll", "一键全翻", GalleryUI.A(GalleryUI.Pine, 0.98f), GalleryUI.Cream, 20, false); GalleryUI.Place((RectTransform)_gachaStage.btnRevealAll.transform, 0.36f, 0.14f, 0.55f, 0.72f);
            _gachaStage.btnOpenAgain = GachaButton(footer.transform, "OpenAgain", "再拆一批", GalleryUI.Wine, GalleryUI.Cream, 20, false); GalleryUI.Place((RectTransform)_gachaStage.btnOpenAgain.transform, 0.57f, 0.14f, 0.76f, 0.72f); _gachaStage.btnOpenAgainText = _gachaStage.btnOpenAgain.GetComponentInChildren<TMP_Text>();
            _gachaStage.btnClaimClose = GachaButton(footer.transform, "ClaimFinish", "收钱离场", GalleryUI.Brass, GalleryUI.Ink, 20, false); GalleryUI.Place((RectTransform)_gachaStage.btnClaimClose.transform, 0.78f, 0.14f, 0.975f, 0.72f);
            // 金额与整批加价同在固定底栏，卡阵滚动不会带走结算信息；在底栏之后创建以确保绘制在其上方。
            _gachaStage.totalMoneyText = GalleryUI.Text(panel, "PayoutValue", "", 34, GalleryUI.BrassBright, TextAlignmentOptions.MidlineLeft, true, false); GalleryUI.Place(_gachaStage.totalMoneyText.rectTransform, 0.045f, 0.024f, 0.34f, 0.101f);
            var flash = GalleryUI.Panel(root, "RareFlash", new Color(1f, 1f, 1f, 0f)); flash.sprite = null; flash.type = Image.Type.Simple; flash.raycastTarget = false; GalleryUI.Stretch(flash.rectTransform); flash.gameObject.SetActive(false); _gachaStage.flashOverlay = flash;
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

        /// <summary>只读结构诊断，运行中的各模态框分别打开后检查。</summary>
        public string Diagnostic()
        {
            var lines = new List<string>();
            lines.Add(_canvasRoot != null && _canvasRoot.GetComponent<GraphicRaycaster>() != null ? "PASS HUD画布与射线组件" : "FAIL HUD未初始化");
            lines.Add(_confirmModal != null ? "PASS 重置确认独立模态框（最上层）" : "FAIL 缺少重置确认");
            lines.Add(_dropButton != null && _dropLabel != null ? "PASS 下爪/出口禁夹按钮状态" : "FAIL 缺少下爪按钮");
            lines.Add(_collectionDetail != null ? "PASS 藏品详情浮层" : "FAIL 缺少藏品详情浮层");
            // 顶栏精简：只允许「达标开启金库」一个按钮；全景/商店/图鉴/音效已移出。
            int topButtons = 0; string topExtra = "";
            var top = _safeRoot != null ? _safeRoot.Find("TopHUD") : null;
            if (top != null)
            {
                foreach (var button in top.GetComponentsInChildren<Button>(true))
                {
                    topButtons++;
                    if (button.name != "Escape") topExtra += " " + button.name;
                }
            }
            lines.Add(top != null && topButtons <= 1 && topExtra.Length == 0 ? "PASS 顶栏仅品牌/资金/目标（无全景/商店/图鉴/音效）" : "FAIL 顶栏按钮异常:" + topExtra);
            lines.Add(_entryButton != null && _entryBadgeText != null && _entryDock != null
                ? $"PASS 右下角开盒/商店入口 徽标={_entryBadgeText.text} 待开启={_pendingDolls} 高亮={(_pendingDolls > 0)} 入口按钮={( _entryButton.interactable ? "可点" : "禁用")}"
                : "FAIL 缺少右下角开盒/商店入口");
            lines.Add(_boxShopModal != null && _tabOpenButton != null && _tabShopButton != null && _openTabContent != null && _shopTabContent != null
                ? $"PASS 双Tab面板 打开={Active(_boxShopModal)} 当前Tab={(_boxShopTab == 0 ? "开盒" : "商店")} 开盒按钮={(_open1 != null && _open10 != null && _open100 != null)}"
                : "FAIL 双Tab面板结构缺失");
            lines.Add(_pauseCollectionButton != null && _pauseSoundButton != null ? "PASS 暂停菜单含图鉴/音效" : "FAIL 暂停菜单缺少图鉴/音效");
            lines.Add(_flyLayer != null && _entryIconRt != null ? $"PASS 入仓飞行动效层（在飞token={_flyTokens.Count}）" : "FAIL 缺少入仓飞行动效层");
            lines.Add(_topRoot != null && _menuRoot != null && _collectionModal != null && _collectionModal.transform.parent == _menuRoot ? "PASS 图鉴挂在暂停菜单层（关闭回暂停）" : "FAIL 图鉴层级异常");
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
