using UnityEngine;
using CatchDoll.Data;
using CatchDoll.UI;
using CatchDoll.World;

namespace CatchDoll
{
    /// <summary>
    /// 开始页 → 第一人称自由区 → F 接管操控台（俯瞰抓取镜头）→ F 离开回到第一人称。
    /// 只负责模式、相机与玩家输入切换；暂停菜单、抽卡、抓取物理仍由原系统负责。
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class GameFlowController : MonoBehaviour
    {
        public enum FlowMode { Start, Opening, Ending, FreeRoam, Claw }

        public FlowMode CurrentMode { get; private set; } = FlowMode.Start;

        private GameBootstrap _bootstrap;
        private GameHUDController _hud;
        private OrbitCameraController _orbit;
        private CraneController _crane;
        private FirstPersonPlayerController _player;
        private ConsoleOperatorController _operator;
        private EntranceDoorController _entranceDoor;
        private bool _gateOpening;

        public FirstPersonPlayerController Player => _player;

        public void Initialize(GameBootstrap bootstrap, GameHUDController hud, OrbitCameraController orbit, CraneController crane)
        {
            _bootstrap = bootstrap; _hud = hud; _orbit = orbit; _crane = crane;
            _player = bootstrap != null ? bootstrap.firstPersonPlayer : null;
            _operator = bootstrap != null ? bootstrap.consoleOperator : null;
            if (_player == null) _player = FindObjectOfType<FirstPersonPlayerController>();
            if (_operator == null) _operator = FindObjectOfType<ConsoleOperatorController>();
            _entranceDoor = FindObjectOfType<EntranceDoorController>();
            if (_entranceDoor != null && _bootstrap != null && _bootstrap.Store != null)
                _entranceDoor.SetOpenImmediate(_bootstrap.Store.State.escaped);
            CurrentMode = FlowMode.Start;
            if (_player != null)
            {
                _player.SetControlEnabled(false);
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(false);
            }
            if (_orbit != null) _orbit.gameObject.SetActive(true);
            if (_operator != null) _operator.SetOperate(false);
        }

        private void Update()
        {
            if (_hud == null) return;
            UpdateRestock();
            if (_hud.IsOpeningActive)
            {
                if (CurrentMode != FlowMode.Opening) BeginOpening();
                if (_player != null) _player.SetControlEnabled(false);
                return;
            }
            if (CurrentMode == FlowMode.Opening)
            {
                EnterFreeRoamInternal();
                return;
            }
            if (CurrentMode == FlowMode.Ending)
            {
                if (_hud.IsEndingActive) { if (_player != null) _player.SetControlEnabled(false); return; }
                EnterFreeRoamInternal();
                return;
            }
            if (CurrentMode == FlowMode.Start)
            {
                // HUD 的开始按钮会把自己的开始页收起；GameFlow 随后切到第一人称自由区。
                if (!_hud.IsStartScreenVisible) EnterFreeRoamInternal();
                return;
            }
            if (CurrentMode == FlowMode.FreeRoam)
            {
                if (_gateOpening)
                {
                    if (_player != null) _player.SetControlEnabled(false);
                    _hud.SetRoamPrompt(false);
                    return;
                }
                // 重开/清档后把已打开的大门恢复关闭；通关存档保持打开。
                if (_entranceDoor != null && _entranceDoor.IsOpen && _bootstrap != null && _bootstrap.Store != null)
                {
                    var state = _bootstrap.Store.State;
                    if (!state.escaped || state.money < CollectibleDatabase.GoalMoney) _entranceDoor.SetOpenImmediate(false);
                }
                bool canControl = !_hud.IsPaused && !_hud.IsBlockingOverlayOpen;
                if (_player != null) _player.SetControlEnabled(canControl);
                bool hasKey = _bootstrap != null && _bootstrap.Store != null
                    && _bootstrap.Store.State.money >= CollectibleDatabase.GoalMoney && !_bootstrap.Store.State.escaped;
                bool nearGate = canControl && hasKey && _player != null && _player.IsNearGate;
                bool nearConsole = canControl && _player != null && _player.IsNearConsole;
                if (nearGate) _hud.SetRoamPrompt(true, "F  用钥匙打开大门");
                else _hud.SetRoamPrompt(nearConsole, null);
                if (canControl && Input.GetKeyDown(KeyCode.F))
                {
                    if (nearGate) BeginGateOpen();
                    else if (nearConsole) EnterClawModeInternal();
                }
                return;
            }
            // Claw
            if (_hud.IsPaused || _hud.IsBlockingOverlayOpen) return;
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (_crane != null && _crane.CurrentState != CraneState.Idle)
                {
                    _hud.ShowToast("等这一爪结算完再离开操控台", CollectibleDatabase.Hex("#F25D6E"));
                    return;
                }
                ExitClawMode();
            }
        }

        /// <summary>有钥匙走到大门按 F：播门打开动画，门开后进入结算；期间玩家输入/ESC 暂停均被 HUD 的 _gateSequence 阻塞。</summary>
        private void BeginGateOpen()
        {
            if (_gateOpening) return;
            if (_bootstrap == null || _bootstrap.Store == null) return;
            var state = _bootstrap.Store.State;
            if (state.money < CollectibleDatabase.GoalMoney || state.escaped) return;
            _gateOpening = true;
            if (_player != null) _player.SetControlEnabled(false);
            _hud.SetRoamPrompt(false);
            _hud.BeginGateOpenSequence();
            if (_entranceDoor != null) _entranceDoor.Open();
            StartCoroutine(GateOpenRoutine());
        }

        private System.Collections.IEnumerator GateOpenRoutine()
        {
            float waited = 0f;
            while (_entranceDoor != null && !_entranceDoor.IsOpen && waited < 2.5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.12f);
            _gateOpening = false;
            _hud.ShowEscapeVictory();
        }

        /// <summary>抓空全部存量且仓库为空、金额仍未达 1 亿时补一批新娃；达到目标后不再补，让玩家去开金库。</summary>
        private void UpdateRestock()
        {
            if (_bootstrap == null) return;
            var room = _bootstrap.dollRoom;
            var store = _bootstrap.Store;
            if (room == null || store == null || room.IsSettling || room.ActiveDolls.Count > 0) return;
            if (store.State.dollStash.Count > 0) return;
            if (_hud.IsStartScreenVisible || _hud.IsPaused || _hud.IsBlockingOverlayOpen) return;
            if (_crane != null && _crane.CurrentState != CraneState.Idle) return;
            room.RestockWave(GiantDollRoom.RestockWaveDollCount);
            _hud.ShowToast("展厅补货：新一批娃娃已送达", CollectibleDatabase.Hex("#F25D6E"));
        }

        public bool EnterClawMode()
        {
            if (CurrentMode != FlowMode.FreeRoam || _hud.IsPaused || _hud.IsBlockingOverlayOpen) return false;
            EnterClawModeInternal();
            return true;
        }

        private void EnterClawModeInternal()
        {
            if (CurrentMode == FlowMode.Claw) return;
            CurrentMode = FlowMode.Claw;
            if (_player != null)
            {
                _player.SetControlEnabled(false);
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(false);
            }
            if (_orbit != null) _orbit.gameObject.SetActive(true);
            if (_operator != null) _operator.SetOperate(true);
            _hud.SetRoamPrompt(false);
            _hud.EnterClawMode();
            if (_orbit != null) _orbit.SetInputLocked(false);
            if (_crane != null) _crane.SetInputLocked(false);
        }

        public void ExitClawMode()
        {
            if (CurrentMode != FlowMode.Claw) return;
            CurrentMode = FlowMode.FreeRoam;
            if (_operator != null) _operator.SetOperate(false);
            if (_orbit != null) _orbit.gameObject.SetActive(false);
            if (_player != null)
            {
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(true);
                _player.SetControlEnabled(!_hud.IsPaused && !_hud.IsBlockingOverlayOpen);
            }
            _hud.EnterFreeRoam();
            _hud.SetRoamPrompt(false);
        }

        private void EnterFreeRoamInternal()
        {
            CurrentMode = FlowMode.FreeRoam;
            if (_operator != null) _operator.SetOperate(false);
            if (_orbit != null) _orbit.gameObject.SetActive(false);
            if (_player != null)
            {
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(true);
                _player.SetOpeningPose(false);
                _player.SetControlEnabled(!_hud.IsPaused && !_hud.IsBlockingOverlayOpen);
            }
            _hud.EnterFreeRoam();
            _hud.SetRoamPrompt(false);
        }

        /// <summary>开场演出：启用第一人称相机与低处姿态，禁用移动；演出结束或跳过后进入自由区。</summary>
        public void BeginOpening()
        {
            CurrentMode = FlowMode.Opening;
            if (_operator != null) _operator.SetOperate(false);
            if (_orbit != null) _orbit.gameObject.SetActive(false);
            if (_player != null)
            {
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(true);
                _player.SetControlEnabled(false);
                _player.SetOpeningPose(true);
            }
            _hud.SetRoamPrompt(false);
        }

        public void CompleteOpening()
        {
            if (CurrentMode == FlowMode.Opening || CurrentMode == FlowMode.Start) EnterFreeRoamInternal();
        }

        /// <summary>结尾动画：收起俯瞰/自由视角，改用第一人称真实相机跟随开门推近；期间所有输入被 HUD 的 _gateSequence 阻塞。</summary>
        public void BeginEnding()
        {
            CurrentMode = FlowMode.Ending;
            if (_operator != null) _operator.SetOperate(false);
            if (_orbit != null) _orbit.gameObject.SetActive(false);
            if (_crane != null) _crane.SetInputLocked(true);
            if (_player != null)
            {
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(true);
                _player.SetControlEnabled(false);
                _player.BeginEndingPose();
            }
            _hud.SetRoamPrompt(false);
        }

        /// <summary>测试/HUD 旧脚本入口：跳过开始页并直接进入操控台视角；正式流程仍走开始按钮与位置 F 互动。</summary>
        public void ForceStartClawForTests()
        {
            if (_hud.IsStartScreenVisible) _hud.BeginGame();
            if (CurrentMode != FlowMode.Claw)
            {
                CurrentMode = FlowMode.FreeRoam;
                EnterClawModeInternal();
            }
            if (_operator != null) _operator.SetOperate(true);
            if (_player != null)
            {
                _player.SetControlEnabled(false);
                if (_player.PlayerCamera != null) _player.PlayerCamera.gameObject.SetActive(false);
            }
            if (_orbit != null) _orbit.gameObject.SetActive(true);
            _hud.SetRoamPrompt(false);
        }

        /// <summary>测试/HUD 旧脚本入口：回到第一人称自由区。</summary>
        public void ForceFreeRoamForTests()
        {
            if (_hud.IsStartScreenVisible) _hud.BeginGame();
            if (CurrentMode == FlowMode.Start) CurrentMode = FlowMode.FreeRoam;
            ExitClawMode();
            if (CurrentMode != FlowMode.FreeRoam) EnterFreeRoamInternal();
        }
    }
}
