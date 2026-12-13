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
    /// <summary>深海蓝收藏馆 HUD。玩法视野保持开放，复杂操作仅在模态展厅中出现。</summary>
    public class GameHUDController : MonoBehaviour
    {
        private GameStore _store;
        private GiantDollRoom _room;
        private CraneController _crane;
        private OrbitCameraController _cameraCtrl;
        private GachaStageUI _gachaStage;
        private RectTransform _canvasRoot, _safeRoot;
        private TMP_Text _moneyText, _escapePctText, _roomCount, _stashCount, _pityText, _status, _cameraLabel, _collectionCount, _muteLabel, _feverText;
        private Image _escapeFill;
        private Button _escapeButton, _open1, _open10, _open100;
        private GameObject _shopModal, _collectionModal, _victoryModal, _confirmModal;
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
        public GachaStageUI GachaStage => _gachaStage;

        public void Initialize(GameStore store, GiantDollRoom room, CraneController crane, OrbitCameraController camCtrl)
        {
            Unsubscribe();
            _store = store; _room = room; _crane = crane; _cameraCtrl = camCtrl;
            if (_canvasRoot == null) BuildEntireUI();
            else _gachaStage.Initialize(_store, OnStageClosed, OnReceipt);
            if (_store != null) _store.OnStateChanged += RefreshHUD;
            if (_crane != null) { _crane.OnDollsCollected += OnDollsCollected; _crane.OnStatusChanged += OnStatusChanged; }
            _subscribed = true;
            RefreshHUD(); UpdateSafeArea();
            ShowToast("WASD 移动天车 · 空格下爪 · 拖动旋转视角 / 滚轮缩放", GalleryUI.Gold);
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
        }
        private void OnStatusChanged(string value) { if (_status != null) _status.text = value; }
        private void OnDollsCollected(List<StashedDoll> dolls)
        {
            if (_store == null || dolls == null || dolls.Count == 0) return;
            _store.AddCaughtDolls(dolls);
            ShowToast($"成功入仓 {dolls.Count} 只娃娃 · 可在右下角开启珍藏", GalleryUI.Gold);
        }
        private void Update()
        {
            if (_store == null) return;
            _store.AddPlayTime(Time.deltaTime); _saveTimer += Time.deltaTime;
            if (_saveTimer > 15) { _saveTimer = 0; _store.Save(); }
            if (_roomCount != null && _room != null) _roomCount.text = $"展厅余量  {_room.ActiveDolls.Count:N0}";
            if (_lastSafeArea != Screen.safeArea || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) UpdateSafeArea();
            if (Input.GetKeyDown(KeyCode.Escape) && !(_gachaStage != null && _gachaStage.IsOpen))
            {
                if (Active(_confirmModal)) CancelConfirmation();
                else if (Active(_shopModal)) SetShopOpen(false);
                else if (Active(_collectionModal)) SetCollectionOpen(false);
                else if (Active(_victoryModal)) { _victoryModal.SetActive(false); LockInputs(); }
            }
            LockInputs();
        }
        private static bool Active(GameObject go) => go != null && go.activeSelf;
        private void LockInputs()
        {
            bool locked = Active(_shopModal) || Active(_collectionModal) || Active(_victoryModal) || Active(_confirmModal) || (_gachaStage != null && _gachaStage.IsOpen);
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
            if (_escapePctText != null) _escapePctText.text = $"1亿元目标  ·  {progress * 100:F2}%";
            if (_escapeFill != null) _escapeFill.fillAmount = progress;
            if (_escapeButton != null) _escapeButton.gameObject.SetActive(state.money >= CollectibleDatabase.GoalMoney && !state.escaped);
            if (_stashCount != null) _stashCount.text = $"{state.dollStash.Count:N0} 只待开启";
            if (_pityText != null) _pityText.text = $"5★保底 {Mathf.Max(1, 10 - state.pity5Counter)}   /   6★保底 {Mathf.Max(1, 45 - state.pity6Counter)}";
            if (_feverText != null) { _feverText.gameObject.SetActive(state.feverCharges > 0); _feverText.text = $"幸运加成剩余 {state.feverCharges} 抽"; }
            if (_collectionCount != null) _collectionCount.text = $"图鉴  {_store.UnlockedCollectionCount}/{CollectibleDatabase.AllItems.Count}";
            if (_muteLabel != null && ProceduralAudioEngine.Instance != null) _muteLabel.text = ProceduralAudioEngine.Instance.IsMuted ? "音效 关" : "音效 开";
            bool available = state.dollStash.Count > 0;
            if (_open1 != null) _open1.interactable = available;
            if (_open10 != null) _open10.interactable = available;
            if (_open100 != null) _open100.interactable = available;
            if (Active(_shopModal)) RebuildShopContent();
            if (Active(_collectionModal)) RebuildCollectionContent();
        }
        public void OpenGacha(int count)
        {
            if (_gachaStage == null || Active(_confirmModal) || Active(_shopModal) || Active(_collectionModal) || Active(_victoryModal)) return;
            if (_gachaStage.OpenBatch(count)) { ProceduralAudioEngine.Instance?.PlayClick(); LockInputs(); }
            else if (!_gachaStage.IsOpen) ShowToast("先抓取娃娃并送入出口，再开启珍藏", GalleryUI.Muted);
        }
        private void OnStageClosed() { RefreshHUD(); LockInputs(); }
        private void OnReceipt(long earned, bool crit)
        {
            RefreshHUD();
            if (_store.State.money >= CollectibleDatabase.GoalMoney && !_store.State.escaped) ShowToast("1亿元目标已达成 · 返回展厅后可开启金库", GalleryUI.Gold);
        }
        private void SetShopOpen(bool open)
        {
            if (_shopModal == null) return;
            if (open && _gachaStage.IsOpen) return;
            _shopModal.SetActive(open);
            if (open) { _collectionModal.SetActive(false); RebuildShopContent(); _shopScroll.verticalNormalizedPosition = 1; }
            LockInputs();
        }
        private void SetCollectionOpen(bool open)
        {
            if (_collectionModal == null) return;
            if (open && _gachaStage.IsOpen) return;
            _collectionModal.SetActive(open);
            if (open) { _shopModal.SetActive(false); RebuildCollectionContent(); _collectionScroll.verticalNormalizedPosition = 1; }
            LockInputs();
        }
        private void TriggerEscapeVictory()
        {
            if (_store == null || _store.State.money < CollectibleDatabase.GoalMoney || _store.State.escaped) return;
            _store.MarkEscaped(); _room?.OpenVaultDoor(); ProceduralAudioEngine.Instance?.PlayVictory();
            var s = _store.State;
            _victoryStats.text = $"累计成交  {CollectibleDatabase.FormatMoney(s.totalEarned)}\n收藏旅程  {Mathf.FloorToInt(s.playTimeSeconds / 60)} 分 {Mathf.FloorToInt(s.playTimeSeconds % 60)} 秒\n抓获 {s.totalCaught:N0} 只  ·  开启 {s.totalOpened:N0} 件\n\n最高单件  {s.bestPullName}\n{CollectibleDatabase.FormatMoney(s.bestPullPrice)}";
            _victoryModal.SetActive(true); LockInputs();
        }
        private void RequestReset()
        {
            if (Active(_confirmModal)) return;
            _confirmText.text = "重新开始收藏旅程？\n\n资金、强化、图鉴与娃娃仓库都会清空。\n此操作无法撤销。";
            _confirmAction = () =>
            {
                _shopModal.SetActive(false); _collectionModal.SetActive(false); _victoryModal.SetActive(false);
                _store.ResetSave();
                if (_room != null) { _room.PrepareWorld(0, _store.State.settledDollIds, _store.State.worldBlessings); _room.SpawnInitialSandpile(); }
                ShowToast("新一轮1亿元收藏旅程已开始", GalleryUI.Gold);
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
            if (_toastRoot != null && isActiveAndEnabled) StartCoroutine(Toast(message, accent));
        }
        private IEnumerator Toast(string message, Color accent)
        {
            while (_toastRoot.childCount >= 2)
            {
                var child = _toastRoot.GetChild(0); child.gameObject.SetActive(false); child.SetParent(null, false); Destroy(child.gameObject);
            }
            var panel = GalleryUI.Panel(_toastRoot, "Notice", GalleryUI.Navy);
            var layout = panel.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight = 42;
            var mark = GalleryUI.Panel(panel.transform, "Accent", accent); GalleryUI.Place(mark.rectTransform, 0.015f, 0.28f, 0.021f, 0.72f);
            var text = GalleryUI.Text(panel.transform, "Message", message, 16, GalleryUI.Paper, TextAlignmentOptions.Center); GalleryUI.Stretch(text.rectTransform, 18, 4, 18, 4);
            yield return new WaitForSecondsRealtime(3);
            if (panel != null) { panel.gameObject.SetActive(false); panel.transform.SetParent(null, false); Destroy(panel.gameObject); }
        }

        private void RebuildShopContent()
        {
            if (_shopContent == null || _store == null) return;
            GalleryUI.Clear(_shopContent);
            _shopMoney.text = "可用资金  " + CollectibleDatabase.FormatMoney(_store.State.money);
            foreach (var definition in GameStore.UpgradeDefs)
            {
                var def = definition;
                int level = _store.GetUpgradeLevel(def.id); bool maxed = level >= def.maxLevel;
                long cost = maxed ? 0 : def.GetCost(level);
                var card = ShopCell("Upgrade_" + def.id, def.name, $"{def.tag}  /  Lv.{level:D2}—{def.maxLevel:D2}", def.desc,
                    maxed ? def.effectText(level) : $"{def.effectText(level)} → {def.nextEffectText(level)}");
                var buy = GalleryUI.Button(card, "Purchase", maxed ? "已满级" : $"升级\n{CollectibleDatabase.FormatMoney(cost, true)}", true, 16);
                GalleryUI.Place((RectTransform)buy.transform, 0.76f, 0.16f, 0.97f, 0.84f);
                buy.interactable = !maxed && _store.State.money >= cost;
                buy.onClick.AddListener(() => { if (_store.TryBuyUpgrade(def.id)) { ProceduralAudioEngine.Instance?.PlayUpgrade(); ShowToast($"已强化 · {def.name}", GalleryUI.Gold); } });
            }
            foreach (var definition in GameStore.ConsumableDefs)
            {
                var def = definition; long cost = def.GetCost(_store.State.totalEarned);
                var card = ShopCell("Consumable_" + def.id, def.name, "一次性道具 / 立即生效", def.desc, "购买后自动使用");
                var buy = GalleryUI.Button(card, "Purchase", "使用\n" + CollectibleDatabase.FormatMoney(cost, true), true, 16);
                GalleryUI.Place((RectTransform)buy.transform, 0.76f, 0.16f, 0.97f, 0.84f);
                bool hasBlessTarget = _room != null && !_room.IsSettling && _room.ActiveDolls.Exists(d => d != null && d.tier == 0);
                buy.interactable = _store.State.money >= cost && (def.id != "gold_bless" || hasBlessTarget);
                buy.onClick.AddListener(() =>
                {
                    if (!_store.TryBuyConsumable(def.id)) return;
                    if (def.id == "gold_bless" && _room != null) { int count = _room.ApplyPendingBlessings(_store); ShowToast($"点金已生效 · {count} 只表层娃娃品质提升", GalleryUI.Gold); }
                    else ShowToast("幸运加成已激活 · 具体余量见顶部提示", GalleryUI.Gold);
                    ProceduralAudioEngine.Instance?.PlayUpgrade();
                });
            }
            Reflow(_shopContent);
        }
        private Transform ShopCell(string name, string title, string tag, string desc, string effect)
        {
            var panel = GalleryUI.Panel(_shopContent, name, GalleryUI.Surface);
            var text = GalleryUI.Text(panel.transform, "Tag", tag, 12, GalleryUI.Gold); GalleryUI.Place(text.rectTransform, 0.035f, 0.76f, 0.73f, 0.94f);
            text = GalleryUI.Text(panel.transform, "Title", title, 22, GalleryUI.Paper); GalleryUI.Place(text.rectTransform, 0.035f, 0.52f, 0.73f, 0.77f);
            text = GalleryUI.Text(panel.transform, "Description", desc, 14, GalleryUI.Muted); GalleryUI.Place(text.rectTransform, 0.035f, 0.25f, 0.73f, 0.51f);
            text = GalleryUI.Text(panel.transform, "Effect", effect, 13, GalleryUI.Paper); GalleryUI.Place(text.rectTransform, 0.035f, 0.06f, 0.73f, 0.25f);
            return panel.transform;
        }
        private void RebuildCollectionContent()
        {
            if (_collectionContent == null || _store == null) return;
            GalleryUI.Clear(_collectionContent);
            _collectionStat.text = $"已入藏 {_store.UnlockedCollectionCount:D2} / {CollectibleDatabase.AllItems.Count:D2}  ·  每一件都值得被记住";
            for (int i = 0; i < _filterButtons.Count; i++)
            {
                int value = i == 0 ? 0 : i + 2; bool selected = value == _filter;
                _filterButtons[i].GetComponent<Image>().color = selected ? GalleryUI.Gold : GalleryUI.Surface;
                _filterButtons[i].GetComponentInChildren<TMP_Text>().color = selected ? GalleryUI.Deep : GalleryUI.Paper;
            }
            foreach (var item in CollectibleDatabase.AllItems)
            {
                if (_filter != 0 && (int)item.rarity != _filter) continue;
                var record = _store.GetCollectionRecord(item.id); bool unlocked = record != null;
                var panel = GalleryUI.Panel(_collectionContent, "Collection_" + item.id, unlocked ? GalleryUI.Paper : GalleryUI.Surface);
                var label = GalleryUI.Text(panel.transform, "Index", $"{item.id.Substring(1)}  /  {(int)item.rarity}★", 13, unlocked ? GalleryUI.Ink : GalleryUI.Muted); GalleryUI.Place(label.rectTransform, 0.07f, 0.87f, 0.93f, 0.96f);
                var icon = GalleryUI.Panel(panel.transform, "Artwork", unlocked ? Color.white : new Color(0.25f, 0.31f, 0.34f, 0.7f));
                GalleryUI.Place(icon.rectTransform, 0.12f, 0.31f, 0.88f, 0.87f); icon.sprite = CollectibleIconFactory.GetIcon(item); icon.type = Image.Type.Simple; icon.preserveAspect = true;
                label = GalleryUI.Text(panel.transform, "Title", unlocked ? item.name : "待发现 · " + item.category, 18, unlocked ? GalleryUI.Ink : GalleryUI.Muted); GalleryUI.Place(label.rectTransform, 0.07f, 0.19f, 0.93f, 0.31f);
                label = GalleryUI.Text(panel.transform, "Record", unlocked ? $"最高 {CollectibleDatabase.FormatMoney(record.bestPrice, true)} · ×{record.count}" : "尚未入藏", 13, unlocked ? GalleryUI.Ink : GalleryUI.Muted); GalleryUI.Place(label.rectTransform, 0.07f, 0.065f, 0.93f, 0.18f);
                var rarity = GalleryUI.Panel(panel.transform, "RarityRule", Color.Lerp(CollectibleDatabase.Rarities[item.rarity].primaryColor, GalleryUI.Paper, 0.3f)); GalleryUI.Place(rarity.rectTransform, 0.07f, 0.032f, 0.93f, 0.042f);
            }
            Reflow(_collectionContent);
        }
        private static void Reflow(RectTransform content)
        {
            Canvas.ForceUpdateCanvases(); content.GetComponent<GalleryResponsiveGrid>()?.Reflow(); LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        private void BuildEntireUI()
        {
            _canvasRoot = GalleryUI.Node(transform, "GalleryHUDCanvas");
            var canvas = _canvasRoot.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = _canvasRoot.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            _canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
            _safeRoot = GalleryUI.Node(_canvasRoot, "SafeArea"); GalleryUI.Stretch(_safeRoot);
            BuildHeader(); BuildControls(); BuildShop(); BuildCollection(); BuildVictory(); BuildGacha(); BuildConfirmation();
            _toastRoot = GalleryUI.Node(_safeRoot, "Notices"); GalleryUI.Place(_toastRoot, 0.27f, 0.78f, 0.73f, 0.88f);
            var stack = _toastRoot.gameObject.AddComponent<VerticalLayoutGroup>(); stack.spacing = 6; stack.childControlHeight = true; stack.childForceExpandHeight = false;
        }
        private void BuildHeader()
        {
            var bar = GalleryUI.Panel(_safeRoot, "TopHUD", new Color(0.035f, 0.075f, 0.11f, 0.94f));
            var rt = bar.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 1); rt.offsetMin = new Vector2(18, -105); rt.offsetMax = new Vector2(-18, -16);
            var label = GalleryUI.Text(bar.transform, "Brand", "亿万收藏馆", 25, GalleryUI.Paper); GalleryUI.Place(label.rectTransform, 0.018f, 0.42f, 0.155f, 0.86f);
            label = GalleryUI.Text(bar.transform, "Subtitle", "娃娃屋  /  COLLECTION", 11, GalleryUI.Gold); GalleryUI.Place(label.rectTransform, 0.018f, 0.16f, 0.155f, 0.4f);
            label = GalleryUI.Text(bar.transform, "MoneyCaption", "可用资金", 12, GalleryUI.Muted); GalleryUI.Place(label.rectTransform, 0.17f, 0.65f, 0.35f, 0.88f);
            _moneyText = GalleryUI.Text(bar.transform, "Money", "¥0", 29, GalleryUI.Paper); GalleryUI.Place(_moneyText.rectTransform, 0.17f, 0.12f, 0.37f, 0.63f);
            _escapePctText = GalleryUI.Text(bar.transform, "Goal", "", 15, GalleryUI.Paper); GalleryUI.Place(_escapePctText.rectTransform, 0.39f, 0.58f, 0.61f, 0.88f);
            var track = GalleryUI.Panel(bar.transform, "GoalTrack", GalleryUI.Surface); GalleryUI.Place(track.rectTransform, 0.39f, 0.4f, 0.61f, 0.45f);
            _escapeFill = GalleryUI.Panel(track.transform, "Progress", GalleryUI.Gold); GalleryUI.Stretch(_escapeFill.rectTransform); _escapeFill.type = Image.Type.Filled; _escapeFill.fillMethod = Image.FillMethod.Horizontal; _escapeFill.fillOrigin = 0;
            _roomCount = GalleryUI.Text(bar.transform, "RoomStock", "", 12, GalleryUI.Muted); GalleryUI.Place(_roomCount.rectTransform, 0.39f, 0.09f, 0.61f, 0.34f);
            _escapeButton = GalleryUI.Button(bar.transform, "Escape", "目标达成 · 开启金库", true, 17); GalleryUI.Place((RectTransform)_escapeButton.transform, 0.385f, 0.1f, 0.615f, 0.9f); _escapeButton.onClick.AddListener(TriggerEscapeVictory); _escapeButton.gameObject.SetActive(false);
            var camera = GalleryUI.Button(bar.transform, "Camera", "全景机位", false, 14); GalleryUI.Place((RectTransform)camera.transform, 0.635f, 0.2f, 0.745f, 0.8f);
            _cameraLabel = camera.GetComponentInChildren<TMP_Text>(); camera.onClick.AddListener(() => { if (_cameraCtrl != null) { _cameraCtrl.CycleMode(); _cameraLabel.text = _cameraCtrl.GetModeLabel(); } });
            var shop = GalleryUI.Button(bar.transform, "Shop", "强化", false, 16); GalleryUI.Place((RectTransform)shop.transform, 0.755f, 0.2f, 0.825f, 0.8f); shop.onClick.AddListener(() => SetShopOpen(true));
            var collection = GalleryUI.Button(bar.transform, "Collection", "图鉴", false, 14); GalleryUI.Place((RectTransform)collection.transform, 0.835f, 0.2f, 0.93f, 0.8f); collection.onClick.AddListener(() => SetCollectionOpen(true)); _collectionCount = collection.GetComponentInChildren<TMP_Text>();
            var mute = GalleryUI.Button(bar.transform, "Sound", "音效 开", false, 12); GalleryUI.Place((RectTransform)mute.transform, 0.94f, 0.2f, 0.988f, 0.8f); _muteLabel = mute.GetComponentInChildren<TMP_Text>(); mute.onClick.AddListener(() => { ProceduralAudioEngine.Instance?.ToggleMute(); RefreshHUD(); });
            _feverText = GalleryUI.Text(_safeRoot, "Fever", "", 15, GalleryUI.Gold); GalleryUI.Place(_feverText.rectTransform, 0.025f, 0.855f, 0.25f, 0.885f);
        }
        private void BuildControls()
        {
            var joy = GalleryUI.Panel(_safeRoot, "MovementDock", new Color(0.04f, 0.09f, 0.13f, 0.86f)); GalleryUI.Place(joy.rectTransform, 0.012f, 0.02f, 0.218f, 0.165f);
            var padBounds = GalleryUI.Node(joy.transform, "PadBounds"); GalleryUI.Place(padBounds, 0.04f, 0.12f, 0.38f, 0.88f);
            var pad = GalleryUI.Panel(padBounds, "MovePad", GalleryUI.Surface, true); GalleryUI.Stretch(pad.rectTransform);
            var aspect = pad.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            var knob = GalleryUI.Panel(pad.transform, "Handle", GalleryUI.Gold); knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); knob.rectTransform.sizeDelta = new Vector2(34, 34);
            _joystick = pad.gameObject.AddComponent<VirtualJoystick>(); _joystick.background = pad.rectTransform; _joystick.handle = knob.rectTransform; _joystick.maxRadius = 32;
            _joystick.OnDirectionChanged += value => { if (_crane != null) _crane.SetExternalMoveInput(value); };
            var text = GalleryUI.Text(joy.transform, "Help", "WASD / 摇杆移动\n拖动旋转 · 滚轮缩放", 14, GalleryUI.Muted); GalleryUI.Place(text.rectTransform, 0.43f, 0.2f, 0.96f, 0.8f);
            var dock = GalleryUI.Node(_safeRoot, "DropDock"); GalleryUI.Place(dock, 0.37f, 0.025f, 0.61f, 0.17f);
            _status = GalleryUI.Text(dock, "Status", "天车就绪 · 瞄准娃娃", 15, GalleryUI.Paper, TextAlignmentOptions.Center); GalleryUI.Place(_status.rectTransform, 0, 0.68f, 1, 0.99f);
            var drop = GalleryUI.Button(dock, "Drop", "下爪抓取    /    SPACE", true, 22); GalleryUI.Place((RectTransform)drop.transform, 0.04f, 0.08f, 0.96f, 0.62f); drop.onClick.AddListener(() => _crane?.TryStartDrop());
            var stash = GalleryUI.Panel(_safeRoot, "StashDock", new Color(0.04f, 0.09f, 0.13f, 0.94f)); GalleryUI.Place(stash.rectTransform, 0.705f, 0.02f, 0.988f, 0.18f);
            text = GalleryUI.Text(stash.transform, "Caption", "娃娃仓库 / 开启珍藏", 13, GalleryUI.Muted); GalleryUI.Place(text.rectTransform, 0.04f, 0.77f, 0.96f, 0.96f);
            _stashCount = GalleryUI.Text(stash.transform, "Count", "", 25, GalleryUI.Paper); GalleryUI.Place(_stashCount.rectTransform, 0.04f, 0.48f, 0.96f, 0.77f);
            _pityText = GalleryUI.Text(stash.transform, "Pity", "", 12, GalleryUI.Muted); GalleryUI.Place(_pityText.rectTransform, 0.04f, 0.32f, 0.96f, 0.49f);
            _open1 = GalleryUI.Button(stash.transform, "OpenOne", "单抽", false, 17); GalleryUI.Place((RectTransform)_open1.transform, 0.04f, 0.06f, 0.325f, 0.31f); _open1.onClick.AddListener(() => OpenGacha(1));
            _open10 = GalleryUI.Button(stash.transform, "OpenTen", "十连", true, 17); GalleryUI.Place((RectTransform)_open10.transform, 0.35f, 0.06f, 0.64f, 0.31f); _open10.onClick.AddListener(() => OpenGacha(10));
            _open100 = GalleryUI.Button(stash.transform, "OpenHundred", "百连", false, 17); GalleryUI.Place((RectTransform)_open100.transform, 0.665f, 0.06f, 0.96f, 0.31f); _open100.onClick.AddListener(() => OpenGacha(100));
        }
        private RectTransform Modal(string name, out GameObject root, string title, string eyebrow, float x0 = 0.07f, float y0 = 0.06f, float x1 = 0.93f, float y1 = 0.94f)
        {
            var overlay = GalleryUI.Panel(_safeRoot, name, new Color(0.02f, 0.045f, 0.07f, 0.92f), true); GalleryUI.Stretch(overlay.rectTransform); root = overlay.gameObject;
            var sheet = GalleryUI.Panel(overlay.transform, "Sheet", GalleryUI.Navy, true); GalleryUI.Place(sheet.rectTransform, x0, y0, x1, y1);
            var text = GalleryUI.Text(sheet.transform, "Eyebrow", eyebrow, 12, GalleryUI.Gold); GalleryUI.Place(text.rectTransform, 0.035f, 0.935f, 0.82f, 0.975f);
            text = GalleryUI.Text(sheet.transform, "Title", title, 31, GalleryUI.Paper); GalleryUI.Place(text.rectTransform, 0.035f, 0.855f, 0.82f, 0.935f);
            GalleryUI.Rule(sheet.transform, 0.835f, GalleryUI.Line);
            return sheet.rectTransform;
        }
        private Button ModalClose(Transform sheet, Action action)
        {
            var close = GalleryUI.Button(sheet, "Close", "返回", false, 16); GalleryUI.Place((RectTransform)close.transform, 0.88f, 0.89f, 0.965f, 0.955f); close.onClick.AddListener(() => action()); return close;
        }
        private void BuildShop()
        {
            var sheet = Modal("ShopModal", out _shopModal, "工坊强化", "WORKSHOP  /  为下一次抓取做好准备"); ModalClose(sheet, () => SetShopOpen(false));
            _shopMoney = GalleryUI.Text(sheet, "Balance", "", 20, GalleryUI.Gold); GalleryUI.Place(_shopMoney.rectTransform, 0.035f, 0.765f, 0.965f, 0.825f);
            _shopScroll = GalleryUI.ScrollGrid(sheet, "ShopScroll", out _shopContent, out var grid); GalleryUI.Place((RectTransform)_shopScroll.transform, 0.025f, 0.035f, 0.975f, 0.75f);
            var responsive = _shopContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 530; responsive.maxColumns = 2; responsive.fixedHeight = 170;
            _shopModal.SetActive(false);
        }
        private void BuildCollection()
        {
            var sheet = Modal("CollectionModal", out _collectionModal, "私人珍藏", "THE ARCHIVE  /  48件原创藏品"); ModalClose(sheet, () => SetCollectionOpen(false));
            _collectionStat = GalleryUI.Text(sheet, "CollectionStats", "", 16, GalleryUI.Muted); GalleryUI.Place(_collectionStat.rectTransform, 0.035f, 0.78f, 0.76f, 0.83f);
            var reset = GalleryUI.Button(sheet, "Reset", "重置存档…", false, 13); GalleryUI.Place((RectTransform)reset.transform, 0.79f, 0.78f, 0.965f, 0.825f); reset.onClick.AddListener(RequestReset);
            string[] labels = { "全部", "3★ 精良", "4★ 史诗", "5★ 传说", "6★ 神话" };
            for (int i = 0; i < labels.Length; i++)
            {
                int value = i == 0 ? 0 : i + 2;
                var button = GalleryUI.Button(sheet, "Filter_" + value, labels[i], false, 15); GalleryUI.Place((RectTransform)button.transform, 0.035f + i * 0.185f, 0.701f, 0.205f + i * 0.185f, 0.76f);
                button.onClick.AddListener(() => { _filter = value; RebuildCollectionContent(); _collectionScroll.verticalNormalizedPosition = 1; }); _filterButtons.Add(button);
            }
            _collectionScroll = GalleryUI.ScrollGrid(sheet, "CollectionScroll", out _collectionContent, out var grid); GalleryUI.Place((RectTransform)_collectionScroll.transform, 0.025f, 0.035f, 0.975f, 0.68f);
            var responsive = _collectionContent.GetComponent<GalleryResponsiveGrid>(); responsive.preferredWidth = 220; responsive.maxColumns = 6; responsive.aspect = 0.86f;
            _collectionModal.SetActive(false);
        }
        private void BuildVictory()
        {
            var sheet = Modal("VictoryModal", out _victoryModal, "收藏之旅，抵达新章", "100,000,000  /  GOAL ACHIEVED", 0.2f, 0.15f, 0.8f, 0.85f);
            _victoryStats = GalleryUI.Text(sheet, "Stats", "", 21, GalleryUI.Paper, TextAlignmentOptions.Center); GalleryUI.Place(_victoryStats.rectTransform, 0.07f, 0.22f, 0.93f, 0.79f);
            var keep = GalleryUI.Button(sheet, "Continue", "继续收藏", true, 19); GalleryUI.Place((RectTransform)keep.transform, 0.07f, 0.07f, 0.48f, 0.17f); keep.onClick.AddListener(() => { _victoryModal.SetActive(false); LockInputs(); });
            var restart = GalleryUI.Button(sheet, "Restart", "重新开始…", false, 17); GalleryUI.Place((RectTransform)restart.transform, 0.52f, 0.07f, 0.93f, 0.17f); restart.onClick.AddListener(RequestReset);
            _victoryModal.SetActive(false);
        }
        private void BuildConfirmation()
        {
            var sheet = Modal("ResetConfirmation", out _confirmModal, "确认重新开始", "SAVE DATA  /  请谨慎操作", 0.25f, 0.28f, 0.75f, 0.74f);
            _confirmText = GalleryUI.Text(sheet, "Warning", "", 21, GalleryUI.Paper, TextAlignmentOptions.Center); GalleryUI.Place(_confirmText.rectTransform, 0.07f, 0.27f, 0.93f, 0.8f);
            var cancel = GalleryUI.Button(sheet, "Cancel", "保留收藏", true, 18); GalleryUI.Place((RectTransform)cancel.transform, 0.07f, 0.08f, 0.48f, 0.22f); cancel.onClick.AddListener(CancelConfirmation);
            var confirm = GalleryUI.Button(sheet, "ConfirmReset", "确认清空并重开", false, 16); GalleryUI.Place((RectTransform)confirm.transform, 0.52f, 0.08f, 0.93f, 0.22f); confirm.onClick.AddListener(ConfirmReset);
            _confirmModal.SetActive(false);
        }
        private void BuildGacha()
        {
            var overlay = GalleryUI.Panel(_safeRoot, "GachaOverlay", GachaVisualStyle.Backdrop, true); GalleryUI.Stretch(overlay.rectTransform);
            _gachaStage = overlay.gameObject.AddComponent<GachaStageUI>(); _gachaStage.overlayRoot = overlay.gameObject;
            var root = GalleryUI.Node(overlay.transform, "StageRoot"); GalleryUI.Stretch(root); _gachaStage.stageShakeRoot = root;
            var halo = GalleryUI.Panel(root, "StageHalo", new Color(0.2f, 0.25f, 0.6f, 0.24f)); halo.sprite = GachaVisualStyle.Disc; GalleryUI.Place(halo.rectTransform, 0.12f, 0.06f, 0.88f, 0.96f);
            var eyebrow = GalleryUI.Text(root, "StageCaption", "娃娃爆开 · 全息宝藏", 18, GachaVisualStyle.Text); GalleryUI.Place(eyebrow.rectTransform, 0.045f, 0.94f, 0.76f, 0.98f);
            _gachaStage.btnSkip = GachaButton(root, "SkipPresentation", "跳过演出", GachaVisualStyle.Panel, GachaVisualStyle.Text, 16); GalleryUI.Place((RectTransform)_gachaStage.btnSkip.transform, 0.84f, 0.94f, 0.955f, 0.985f);
            var burst = GalleryUI.Node(root, "PlushBurst"); GalleryUI.Place(burst, 0.03f, 0.04f, 0.97f, 0.92f); _gachaStage.burstPanel = burst.gameObject;
            _gachaStage.burstBadgeText = GalleryUI.Text(burst, "BatchCaption", "", 34, GachaVisualStyle.Text, TextAlignmentOptions.Center); GalleryUI.Place(_gachaStage.burstBadgeText.rectTransform, 0.1f, 0.8f, 0.9f, 0.9f);
            var aura = GalleryUI.Panel(burst, "PlushAura", Color.white); aura.sprite = GachaVisualStyle.Disc; GalleryUI.Place(aura.rectTransform, 0.25f, 0.17f, 0.75f, 0.82f); _gachaStage.burstAuraImage = aura;
            var plushBounds = GalleryUI.Node(burst, "PlushBounds"); GalleryUI.Place(plushBounds, 0.32f, 0.21f, 0.68f, 0.77f);
            var plushButton = GalleryUI.Button(plushBounds, "BurstPlush", ""); GalleryUI.Stretch((RectTransform)plushButton.transform);
            var aspect = plushButton.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 1;
            _gachaStage.burstDollButton = plushButton; _gachaStage.burstDollImage = plushButton.GetComponent<Image>(); _gachaStage.burstDollImage.type = Image.Type.Simple;
            _gachaStage.burstHintText = GalleryUI.Text(burst, "BurstHint", "", 21, GachaVisualStyle.Muted, TextAlignmentOptions.Center); GalleryUI.Place(_gachaStage.burstHintText.rectTransform, 0.1f, 0.07f, 0.9f, 0.18f);
            var panel = GalleryUI.Node(root, "GachaResults"); GalleryUI.Place(panel, 0, 0, 1, 0.935f); _gachaStage.cardsPanel = panel.gameObject;
            _gachaStage.bannerTitleText = GalleryUI.Text(panel, "DropBanner", "本批战利品", 30, GachaVisualStyle.Text, TextAlignmentOptions.Center); GalleryUI.Place(_gachaStage.bannerTitleText.rectTransform, 0.08f, 0.9f, 0.92f, 0.98f);
            _gachaStage.summaryCountsText = GalleryUI.Text(panel, "Counts", "", 17, GachaVisualStyle.Muted, TextAlignmentOptions.Center); GalleryUI.Place(_gachaStage.summaryCountsText.rectTransform, 0.045f, 0.85f, 0.955f, 0.9f);
            var scroll = GalleryUI.ScrollGrid(panel, "CardsScroll", out var content, out var grid); GalleryUI.Place((RectTransform)scroll.transform, 0.04f, 0.19f, 0.96f, 0.84f);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.08f); scroll.viewport.offsetMax = new Vector2(-52, -8);
            var bar = scroll.verticalScrollbar; var track = bar.GetComponent<Image>(); track.color = CollectibleDatabase.Hex("#243354"); track.sprite = GachaVisualStyle.RoundedPanel; track.type = Image.Type.Sliced;
            var trackRect = (RectTransform)bar.transform; trackRect.offsetMin = new Vector2(-38, 10); trackRect.offsetMax = new Vector2(-10, -10);
            var thumb = bar.targetGraphic as Image; thumb.color = CollectibleDatabase.Hex("#7DD3FC"); thumb.sprite = GachaVisualStyle.RoundedPanel; thumb.type = Image.Type.Sliced;
            var barColors = bar.colors; barColors.normalColor = Color.white; barColors.highlightedColor = Color.white; barColors.pressedColor = CollectibleDatabase.Hex("#BAE6FD"); bar.colors = barColors;
            _gachaStage.cardsScrollRect = scroll; _gachaStage.cardsContent = content; _gachaStage.cardsGrid = grid;
            _gachaStage.scrollProgressText = GalleryUI.Text(panel, "VisibleRange", "", 14, GachaVisualStyle.Muted, TextAlignmentOptions.Center); GalleryUI.Place(_gachaStage.scrollProgressText.rectTransform, 0.045f, 0.15f, 0.955f, 0.185f);
            var footer = GalleryUI.Panel(panel, "PayoutBar", GachaVisualStyle.Panel, true); footer.sprite = GachaVisualStyle.RoundedPanel; footer.type = Image.Type.Sliced; GalleryUI.Place(footer.rectTransform, 0.075f, 0.025f, 0.925f, 0.145f);
            var payoutLabel = GalleryUI.Text(footer.transform, "PayoutLabel", "本批拍卖变现", 14, GachaVisualStyle.Muted); GalleryUI.Place(payoutLabel.rectTransform, 0.025f, 0.64f, 0.37f, 0.94f);
            // 金额与按钮同在固定底栏，卡阵滚动不会带走结算信息。
            _gachaStage.totalMoneyText = GalleryUI.Text(panel, "PayoutValue", "待揭晓…", 31, CollectibleDatabase.Hex("#FDE047")); GalleryUI.Place(_gachaStage.totalMoneyText.rectTransform, 0.098f, 0.04f, 0.355f, 0.105f);
            _gachaStage.critBadgeText = GalleryUI.Text(footer.transform, "BidBonus", "", 12, CollectibleDatabase.Hex("#FDA4AF"), TextAlignmentOptions.Right); GalleryUI.Place(_gachaStage.critBadgeText.rectTransform, 0.39f, 0.68f, 0.965f, 0.95f);
            _gachaStage.btnRevealAll = GachaButton(footer.transform, "RevealAll", "一键全翻", CollectibleDatabase.Hex("#28334E"), GachaVisualStyle.Text, 17); GalleryUI.Place((RectTransform)_gachaStage.btnRevealAll.transform, 0.39f, 0.12f, 0.565f, 0.64f);
            _gachaStage.btnOpenAgain = GachaButton(footer.transform, "OpenAgain", "再拆一批", CollectibleDatabase.Hex("#FBBF24"), CollectibleDatabase.Hex("#291C08"), 17); GalleryUI.Place((RectTransform)_gachaStage.btnOpenAgain.transform, 0.58f, 0.12f, 0.755f, 0.64f); _gachaStage.btnOpenAgainText = _gachaStage.btnOpenAgain.GetComponentInChildren<TMP_Text>();
            _gachaStage.btnClaimClose = GachaButton(footer.transform, "ClaimFinish", "收钱回房间", CollectibleDatabase.Hex("#059669"), Color.white, 17); GalleryUI.Place((RectTransform)_gachaStage.btnClaimClose.transform, 0.77f, 0.12f, 0.965f, 0.64f);
            _gachaStage.presentationFX = root.gameObject.AddComponent<GachaPresentationFX>(); _gachaStage.presentationFX.Initialize(root);
            _gachaStage.Initialize(_store, OnStageClosed, OnReceipt);
        }

        private static Button GachaButton(Transform parent, string name, string label, Color background, Color textColor, int size)
        {
            var button = GalleryUI.Button(parent, name, label, false, size);
            var image = button.GetComponent<Image>(); image.sprite = GachaVisualStyle.RoundedPanel; image.type = Image.Type.Sliced; image.color = background;
            button.GetComponentInChildren<TMP_Text>().color = textColor;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f); colors.pressedColor = new Color(0.85f, 0.85f, 0.85f); button.colors = colors;
            return button;
        }

        /// <summary>只读结构诊断，运行中的各模态框分别打开后检查。</summary>
        public string Diagnostic()
        {
            var lines = new List<string>();
            lines.Add(_canvasRoot != null && _canvasRoot.GetComponent<GraphicRaycaster>() != null ? "PASS HUD画布与射线组件" : "FAIL HUD未初始化");
            lines.Add(_confirmModal != null ? "PASS 重置确认独立模态框" : "FAIL 缺少重置确认");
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
