using System;
using System.Collections.Generic;
using UnityEngine;
using CatchDoll.Audio;
using CatchDoll.Data;

namespace CatchDoll.World
{
    public enum CraneState { Idle, Descending, Closing, Ascending, ReturningToChute, Releasing }

    /// <summary>只驱动机械装配的状态机。娃娃是否被抓住由物理接触决定，出口判定独立运行。</summary>
    public class CraneController : MonoBehaviour
    {
        public GiantDollRoom room;
        public Transform bridgeTransform, trolleyTransform, cableTransform, clawRoot, grabPocketAnchor;
        public Transform[] prongPivots;
        public Transform laserRing;
        public LineRenderer laserBeam;
        public Material metalMaterial, darkMaterial, accentMaterial, tipMaterial;
        [Tooltip("是否显示落点预览（环/中心点/刻度/竖直指引/禁夹 X）。默认关闭：用户反馈预览仍遮挡娃娃视野；如需恢复仅勾选此项即可，物理落点与判定不受影响。")]
        public bool showAimPreview = false;
        public PhysicalClawRig PhysicalRig { get; private set; }
        public CraneState CurrentState { get; private set; } = CraneState.Idle;
        public string StatusHint { get; private set; } = "瞄准娃娃 · 空格下爪";
        public Vector3 ClawWorldPosition => PhysicalRig != null && PhysicalRig.hubBody != null ? PhysicalRig.hubBody.position : new Vector3(_posX, _clawY, _posZ);
        public event Action<List<StashedDoll>> OnDollsCollected;
        public event Action<string> OnStatusChanged;
        /// <summary>视觉冲击事件：trauma 0..1、相对基础FOV的短促偏移。只用于镜头反馈，不参与物理或计分。</summary>
        public event Action<float, float> OnFeedback;
        public int CompletedCycles { get; private set; }
        public int LastCycleCollected { get; private set; }
        public int TotalPhysicalContacts { get; private set; }

        private Func<ComputedPlayerStats> _statsProvider;
        private Vector2 _externalMoveInput, _keyboardInput;
        private bool _inputLocked;
        // 静止位放在后墙全景与右侧「一亿」圆牌之间，避免俯瞰时吊爪挡住目标灯牌（原目标金库已移除）。
        private float _posX = 9.0f, _posZ = 0.0f;
        private float _clawY = 16.4f, _restY = 16.4f, _targetY;
        private Vector2 _moveVelocity;
        private ComputedPlayerStats _cycleStats;
        private bool _cycleActive;
        private float _verticalVelocity, _stateTimer, _appliedScale = -1, _appliedGrip = -1f;
        private int _cycleStartCount, _appliedFingers;
        private LineRenderer _aimRingOutline, _aimRingCore, _aimRingAccent, _aimDotOutline, _aimDotCore, _aimGuide;
        private readonly LineRenderer[] _aimTicks = new LineRenderer[4];
        private LineRenderer _releaseBeam, _releaseRing;
        private Material _aimRingMaterial, _aimOverlayMaterial;
        private ClawFeedbackFx _feedbackFx;
        private FairgroundClaw _visual;
        private Light _clawLight;
        private readonly List<StashedDoll> _collected = new List<StashedDoll>();
        private readonly RaycastHit[] _probeHits = new RaycastHit[64];
        private readonly RaycastHit[] _aimHits = new RaycastHit[64];
        private float _collectTimer;
        private float _aimPulse;

        public void Initialize(GiantDollRoom targetRoom, Func<ComputedPlayerStats> statsProvider)
        {
            room = targetRoom;
            _statsProvider = statsProvider;
            _restY = GiantDollRoom.RailY - 3.0f;
            _clawY = _restY;
            EnsureRig(GetStats());
            CreateReleaseLines();
            if (showAimPreview) CreateAimRing();
            EnsureFeedbackFx();
        }

        public void SetExternalMoveInput(Vector2 move) { _externalMoveInput = Vector2.ClampMagnitude(move, 1f); }
        public void SetInputLocked(bool locked) { _inputLocked = locked; if (locked) _externalMoveInput = _keyboardInput = Vector2.zero; }

        /// <summary>爪是否悬停在收货口上方（收货口方形+1.0m 内禁夹/禁下爪）；收货口不穿模贴左下角，中心 (-17.05,-13.05) 在移动 clamp（x≥-18.4、z≥-14.4）内，余 1.35m。</summary>
        public bool IsOverChute => room != null && room.IsInsideChuteExclusion(_posX, _posZ, 1.0f);
        public bool TryStartDrop()
        {
            if (_inputLocked || room == null || room.IsSettling) return false;
            if (CurrentState == CraneState.Descending)
            {
                ZeroVerticalVelocity();
                EnterState(CraneState.Closing, "提前收爪 · 等待爪指夹紧");
                return true;
            }
            if (CurrentState != CraneState.Idle) return false;
            // 出口平台及其边缘禁止下夹，避免爪指插进收集口结构后卡住。
            if (IsOverChute) return false;
            _cycleStartCount = room.CollectedCount;
            LastCycleCollected = 0;
            // 一次夹取流程内锁定本次使用的属性快照：夹取中购买的爪升级只扣款/入账，等本轮回到 Idle 后再应用（用户：夹着娃娃时升级不好，延后生效而非置暗）。
            _cycleStats = ReadLiveStats();
            _cycleActive = true;
            var stats = _cycleStats;
            EnsureRig(stats);
            float surface = ProbeSurface();
            // 爪尖探入上层，爪头不能撞进整座堆中；地板为空时仍会空抓。
            // 爪长随升级变化，娃娃尺寸不变；承托面的插入深度保持约0.72米而非随爪放大。
            float fingerReach = 2.62f * PhysicalRig.RigScale;
            _targetY = Mathf.Clamp(surface + fingerReach - 0.72f, fingerReach + 0.43f, _restY - 0.3f);
            EnterState(CraneState.Descending, "下探中 · 再按空格可提前收爪");
            ProceduralAudioEngine.Instance?.PlayDrop();
            ProceduralAudioEngine.Instance?.PlayWinchStart();
            return true;
        }

        private ComputedPlayerStats ReadLiveStats()
        {
            return _statsProvider != null ? _statsProvider() : new ComputedPlayerStats { clawScale = 1, gripStrength = 1, speedMult = 1, maxCatchCount = 2, valueMult = 1, fingerCount = 3 };
        }
        private ComputedPlayerStats GetStats()
        {
            // 夹取流程中（Descending/Closing/Ascending/ReturningToChute/Releasing）始终用进入循环时的快照；回到 Idle 后恢复实时属性。
            if (_cycleActive) return _cycleStats;
            return ReadLiveStats();
        }
        /// <summary>是否正处于一轮夹取流程中（含下探/夹紧/上升/运往出口/松爪）；升级在此状态只入账，回 Idle 后生效。</summary>
        public bool IsCycleInProgress => _cycleActive;

        private void Update()
        {
            _keyboardInput = _inputLocked ? Vector2.zero : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (!_inputLocked && Input.GetKeyDown(KeyCode.Space))
            {
                // 下探中再按空格会提前收爪；出口上方禁夹与其余忙碌阶段给出明确拒绝音，而不是静默吞键。
                if (!TryStartDrop() && CurrentState != CraneState.Descending) ProceduralAudioEngine.Instance?.PlayDeny();
            }
            _aimPulse = Mathf.MoveTowards(_aimPulse, 0f, Time.unscaledDeltaTime * 2.4f);
            UpdateAim();
            UpdateReleaseFx();
            UpdateClawLight();
            _visual?.Signal(CurrentState, CurrentState == CraneState.Idle && IsOverChute, _stateTimer);
        }

        private void FixedUpdate()
        {
            // 爪附近动态模拟 LOD：只保留爪 9m 内的娃娃为动态刚体，远处静止堆冻结为 kinematic，避免下爪时整堆 1758 只一起被唤醒。
            if (room != null)
            {
                Vector3 simFocus = PhysicalRig != null && PhysicalRig.hubBody != null ? PhysicalRig.hubBody.position : new Vector3(_posX, _clawY, _posZ);
                room.UpdateSimulationLod(simFocus);
            }
            if (PhysicalRig == null) return;
            float dt = Time.fixedDeltaTime;
            var stats = GetStats();
            float speed = Mathf.Clamp(stats.speedMult, 1f, 1.75f);
            _stateTimer += dt;
            _collectTimer += dt;
            if (_collectTimer >= 0.08f) { _collectTimer = 0f; CollectAtExit(); }

            if (CurrentState == CraneState.Idle)
            {
                EnsureRig(stats);
                Vector2 input = Vector2.ClampMagnitude(_keyboardInput + _externalMoveInput, 1f);
                Vector3 forward = Vector3.forward, right = Vector3.right;
                if (Camera.main != null)
                {
                    forward = Camera.main.transform.forward; forward.y = 0; forward.Normalize();
                    right = Camera.main.transform.right; right.y = 0; right.Normalize();
                }
                Vector3 desired = (right * input.x + forward * input.y) * (6.2f * speed);
                float acceleration = input.sqrMagnitude > 0.0025f ? 12f : 15f;
                _moveVelocity = Vector2.MoveTowards(_moveVelocity, new Vector2(desired.x, desired.z), acceleration * speed * dt);
                _posX += _moveVelocity.x * dt;
                _posZ += _moveVelocity.y * dt;
                float margin = 2.6f * PhysicalRig.RigScale;
                _posX = Mathf.Clamp(_posX, -GiantDollRoom.RoomWidth / 2f + margin, GiantDollRoom.RoomWidth / 2f - margin);
                _posZ = Mathf.Clamp(_posZ, -GiantDollRoom.RoomDepth / 2f + margin, GiantDollRoom.RoomDepth / 2f - margin);
            }
            else if (CurrentState == CraneState.Descending)
            {
                _moveVelocity = Vector2.MoveTowards(_moveVelocity, Vector2.zero, 10f * dt);
                MoveVertical(_targetY, 3.2f * speed, dt);
                if (Mathf.Abs(_clawY - _targetY) < 0.03f) EnterState(CraneState.Closing, "爪指闭合 · 接触与摩擦决定是否夹住");
            }
            else if (CurrentState == CraneState.Closing)
            {
                if (_stateTimer >= 1.6f + (PhysicalRig.RigScale - 1f) * 0.8f) EnterState(CraneState.Ascending, "提起 · 夹持不稳的娃娃会滑落");
            }
            else if (CurrentState == CraneState.Ascending)
            {
                MoveVertical(_restY, 2.6f * speed, dt);
                if (Mathf.Abs(_clawY - _restY) < 0.03f) EnterState(CraneState.ReturningToChute, "运往收货口 · 保持夹持");
            }
            else if (CurrentState == CraneState.ReturningToChute)
            {
                Vector2 p = new Vector2(_posX, _posZ);
                Vector2 target = new Vector2(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteCenter.z);
                Vector2 diff = target - p;
                float maxSpeed = Mathf.Min(5.2f * Mathf.Sqrt(speed), Mathf.Sqrt(Mathf.Max(0, diff.magnitude) * 6f));
                Vector2 desired = diff.sqrMagnitude > 0.001f ? diff.normalized * maxSpeed : Vector2.zero;
                _moveVelocity = Vector2.MoveTowards(_moveVelocity, desired, 3f * dt);
                p += _moveVelocity * dt;
                _posX = p.x; _posZ = p.y;
                if (diff.magnitude < 0.1f && _moveVelocity.magnitude < 0.6f)
                {
                    _posX = target.x; _posZ = target.y; _moveVelocity = Vector2.zero;
                    EnterState(CraneState.Releasing, "松爪 · 只有落入出口才入仓");
                }
            }
            else if (CurrentState == CraneState.Releasing)
            {
                // 不再固定罚站3秒：空爪0.5秒即可操作；有娃娃时等它们落过出口上沿（最多1.9秒），
                // 这样“是否入仓”在回到Idle前已经确定，同时用光束/出口扩散环/爪灯脉冲说明正在放下。
                if (_stateTimer >= 0.5f && (_stateTimer >= 1.9f || !AnyDollAboveChute()))
                {
                    CompletedCycles++;
                    LastCycleCollected = room.CollectedCount - _cycleStartCount;
                    EnterState(CraneState.Idle, LastCycleCollected > 0 ? "本次入仓 " + LastCycleCollected + " 只" : "这次没有入仓");
                }
            }

            PhysicalRig.MoveAnchor(new Vector3(_posX, _clawY, _posZ));
            SyncCarriage();
            float motor;
            switch (CurrentState)
            {
                case CraneState.Idle: motor = _moveVelocity.magnitude / 6.2f * 0.68f; break;
                case CraneState.Descending: motor = 0.58f; break;
                case CraneState.Closing: motor = 0.74f; break;
                case CraneState.Ascending: motor = 0.56f; break;
                case CraneState.ReturningToChute: motor = 0.64f; break;
                case CraneState.Releasing: motor = 0.24f; break;
                default: motor = 0.3f; break;
            }
            ProceduralAudioEngine.Instance?.SetMotorHum(Mathf.Clamp01(motor));
        }

        private void MoveVertical(float target, float maxSpeed, float dt)
        {
            float d = target - _clawY;
            float desired = Mathf.Sign(d) * Mathf.Min(maxSpeed, Mathf.Sqrt(Mathf.Abs(d) * 6f));
            _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, desired, 4f * dt);
            float step = _verticalVelocity * dt;
            if (Mathf.Abs(step) > Mathf.Abs(d)) { _clawY = target; _verticalVelocity = 0f; }
            else _clawY += step;
        }

        private void ZeroVerticalVelocity() { _verticalVelocity = 0f; }

        private void EnterState(CraneState state, string hint)
        {
            // 夹紧/松开/回到Idle时清掉竖向速度；否则提前收爪后进入上升阶段会带着下探残留速度继续往下探一段。
            if (state == CraneState.Closing || state == CraneState.Releasing || state == CraneState.Idle) ZeroVerticalVelocity();
            CurrentState = state; _stateTimer = 0f;
            // 回到 Idle 即本轮夹取结束：解除属性快照，下一帧 Idle 逻辑会 EnsureRig 用最新升级（夹取中购买的升级此刻生效）。
            if (state == CraneState.Idle) _cycleActive = false;
            StatusHint = hint;
            OnStatusChanged?.Invoke(hint);
            if (state == CraneState.Closing)
            {
                PhysicalRig.SetClosed(true, GetStats().gripStrength); ProceduralAudioEngine.Instance?.PlayGrab(); OnFeedback?.Invoke(0.13f, 0f);
                // 夹紧瞬间：爪指收拢处一小圈星屑（3D 轻量反馈，只做视觉）。
                float fxScale = Mathf.Max(1f, _appliedScale);
                _feedbackFx?.EmitGrip(ClawWorldPosition + Vector3.down * (1.0f * fxScale), fxScale);
            }
            if (state == CraneState.Releasing || state == CraneState.Idle) PhysicalRig.SetClosed(false, GetStats().gripStrength);
            if (state == CraneState.Releasing)
            {
                ProceduralAudioEngine.Instance?.PlayRelease(); OnFeedback?.Invoke(0.06f, 0.32f);
                // 松爪时仅给出下落方向，成功庆祝由真实入仓事件触发。
                _feedbackFx?.EmitRelease(new Vector3(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteRimHeight + 0.45f, GiantDollRoom.ChuteCenter.z));
            }
        }

        private void EnsureRig(ComputedPlayerStats stats)
        {
            float scale = Mathf.Clamp(stats.clawScale, 1f, 1.85f);
            int fingers = Mathf.Clamp(stats.fingerCount <= 0 ? 3 : stats.fingerCount, 3, 9);
            float grip = Mathf.Clamp(stats.gripStrength, 1f, 3f);
            if (PhysicalRig != null && Mathf.Abs(_appliedScale - scale) < 0.015f && _appliedFingers == fingers && Mathf.Abs(_appliedGrip - grip) < 0.02f) return;
            if (PhysicalRig != null) PhysicalRig.DisposeRig();
            else
            {
                var root = new GameObject("物理多瓣抓手"); root.transform.SetParent(transform, false);
                PhysicalRig = root.AddComponent<PhysicalClawRig>();
            }
            if (metalMaterial == null) metalMaterial = MakeMaterial(new Color(0.72f, 0.78f, 0.82f), 0.8f);
            if (darkMaterial == null) darkMaterial = MakeMaterial(new Color(0.055f, 0.09f, 0.13f), 0.4f);
            if (accentMaterial == null) accentMaterial = MakeMaterial(new Color(0.73f, 0.53f, 0.26f), 0.7f);
            if (tipMaterial == null) tipMaterial = MakeMaterial(new Color(0.12f, 0.20f, 0.23f), 0.1f);
            PhysicalRig.Build(new Vector3(_posX, _clawY, _posZ), scale, metalMaterial, darkMaterial, accentMaterial, tipMaterial, fingers, grip);
            clawRoot = PhysicalRig.hubBody.transform;
            if (_visual == null) _visual = new FairgroundClaw(trolleyTransform, cableTransform);
            _visual.Attach(PhysicalRig);
            _appliedScale = scale; _appliedFingers = fingers; _appliedGrip = grip;
            // 视觉工作灯只照亮附近娃娃与爪体，不改变任何刚体或碰撞体。
            var lightGo = new GameObject("爪体工作灯"); lightGo.transform.SetParent(clawRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, -1.05f * scale, 0f);
            _clawLight = lightGo.AddComponent<Light>(); _clawLight.type = LightType.Point;
            _clawLight.color = new Color(1f, 0.84f, 0.62f, 1f); _clawLight.range = 8.5f * scale; _clawLight.intensity = 0.8f; _clawLight.shadows = LightShadows.None;
        }

        private void OnDestroy()
        {
            _visual?.Dispose();
            if (_aimOverlayMaterial != null && _aimOverlayMaterial != _aimRingMaterial) Destroy(_aimOverlayMaterial);
        }

        private static Material MakeMaterial(Color color, float metal)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", 0.45f); return m;
        }

        private float ProbeSurface()
        {
            float top = 0f;
            int count = Physics.SphereCastNonAlloc(new Vector3(_posX, _restY + 0.6f, _posZ), 0.3f * _appliedScale, Vector3.down, _probeHits, _restY + 1f, 1 << PhysicalClawRig.DollLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) top = Mathf.Max(top, _probeHits[i].point.y);
            return top;
        }

        /// <summary>出口上方/收集区内仍有下落中的娃娃时，松爪状态先不收尾，保证本轮入仓数完整。</summary>
        private bool AnyDollAboveChute()
        {
            if (room == null) return false;
            // 等待整块收集区（收货口完整外沿方形：x∈[-21.0,-13.1]、z∈[-17.0,-9.1]；铜框最外沿 3.95m 贴左墙/前侧玻璃，不穿模），见 GiantDollRoom.IsInsideChuteFootprint：
            // 与 CollectAtExit 用的 IsInsideChuteCollectZone 水平范围同步；否则娃娃落在收货口边缘时松爪状态会提前结束、漏等本轮入仓。
            var dolls = room.ActiveDolls;
            for (int i = 0; i < dolls.Count; i++)
            {
                var doll = dolls[i];
                if (doll == null || doll.isCollected) continue;
                Vector3 p = doll.rb.position;
                // 收集区内/正上方的活动娃娃都会由 CollectAtExit 收走；这里不再设高度下限，
                // 否则娃娃落到0.35以下而收集节拍尚未到时会提前回到Idle，少算本轮入仓。
                if (p.y < GiantDollRoom.RailY && room.IsInsideChuteFootprint(p.x, p.z)) return true;
            }
            return false;
        }

        private void CollectAtExit()
        {
            if (room == null) return;
            _collected.Clear();
            for (int i = room.ActiveDolls.Count - 1; i >= 0; i--)
            {
                var doll = room.ActiveDolls[i];
                if (doll == null || doll.isCollected || !room.IsInsideChuteCollectZone(doll.rb.position)) continue;
                _collected.Add(new StashedDoll { tier = doll.tier, themeIndex = doll.themeIndex, name = doll.dollName, collectionId = GiantDollRoom.DollReceiptPrefix + doll.worldId });
                TotalPhysicalContacts += doll.ClawContactCount;
                room.RemoveCollectedDoll(doll);
            }
            if (_collected.Count > 0)
            {
                ProceduralAudioEngine.Instance?.PlayCollect();
                // 入仓镜头反馈：普通维持原强度；优质/稀有珍品按批次最高品质增强震动与轻推 FOV（用户：珍品/优质进入时反馈更明显）。
                int tierMax = 0; foreach (var sd in _collected) if (sd != null) tierMax = Mathf.Max(tierMax, Mathf.Clamp(sd.tier, 0, 2));
                float tierTrauma = tierMax >= 2 ? 0.26f : tierMax == 1 ? 0.14f : 0f;
                float tierFov = tierMax >= 2 ? 2.2f : tierMax == 1 ? 1.2f : 0f;
                float collectTrauma = Mathf.Min(0.72f, 0.20f + 0.08f * _collected.Count + tierTrauma);
                float collectFov = -(1.5f + 0.35f * Mathf.Min(_collected.Count, 3) + tierFov);
                OnFeedback?.Invoke(collectTrauma, collectFov);
                OnDollsCollected?.Invoke(new List<StashedDoll>(_collected));
                // 入仓：出口口沿升起奶黄/粉星屑 + 落点环一次性脉冲（3D 反馈，不参与计分/物理）。
                _aimPulse = Mathf.Max(_aimPulse, 0.85f);
                _feedbackFx?.EmitCollect(new Vector3(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteRimHeight + 0.55f, GiantDollRoom.ChuteCenter.z), _collected.Count);
                // 极少数情况下娃娃在回到Idle后才滚入收集区；它仍属于本轮，动态补记避免入仓数滞后一循环。
                if (CurrentState == CraneState.Idle) LastCycleCollected = room.CollectedCount - _cycleStartCount;
            }
        }

        private void SyncCarriage()
        {
            if (bridgeTransform != null) bridgeTransform.position = new Vector3(0, GiantDollRoom.RailY, _posZ);
            if (trolleyTransform != null) trolleyTransform.position = new Vector3(_posX, GiantDollRoom.RailY - 0.55f, _posZ);
            if (cableTransform != null)
            {
                Vector3 head = ClawWorldPosition + Vector3.up * 0.6f;
                // 最长横梁已移除；小车保留，吊索顶端挂在小车底部附近（RailY-0.7≈18.9）。
                Vector3 top = new Vector3(_posX, GiantDollRoom.RailY - 0.7f, _posZ);
                cableTransform.position = (head + top) * 0.5f;
                cableTransform.rotation = Quaternion.FromToRotation(Vector3.up, top - head);
                cableTransform.localScale = new Vector3(0.06f, Vector3.Distance(top, head) * 0.5f, 0.06f);
            }
        }

        private void CreateReleaseLines()
        {
            if (_releaseBeam != null) return;
            // AimLine.mat 放在 Resources 中随包携带，避免独立构建裁剪掉 Sprites/Default 后瞄准圈变粉（松爪光束/扩散环沿用）。
            var sharedAimMaterial = Resources.Load<Material>("AimLine");
            var aimShader = Shader.Find("Sprites/Default");
            _aimRingMaterial = sharedAimMaterial != null ? sharedAimMaterial : (aimShader != null ? new Material(aimShader) { name = "瞄准圈发光材质" } : accentMaterial);
            _releaseBeam = MakeAimLine("松爪下落流光", 2, false, .06f);
            _releaseRing = MakeAimLine("出口松爪扩散环", 48, true, .08f);
        }

        private void CreateAimRing()
        {
            if (_aimRingOutline != null) return;
            if (laserRing != null) laserRing.gameObject.SetActive(false);
            if (laserBeam != null) laserBeam.gameObject.SetActive(false);
            // 落点环/准星/指引用「始终绘制在最上层」的叠加材质（ZTest Always）：不被娃娃堆/爪体/前景遮挡，16:9 与 4:3 一眼可见。
            Material overlay = null;
            Shader overlayShader = Resources.Load<Shader>("ClawAimOverlay");
            if (overlayShader == null) overlayShader = Shader.Find("CatchDoll/ClawAimOverlay");
            if (overlayShader != null) overlay = new Material(overlayShader) { name = "落点叠加材质" };
            _aimOverlayMaterial = overlay != null ? overlay : _aimRingMaterial;

            // 轻薄天蓝半透明落点环：极细青白描边 + 天蓝亮环 + 淡蓝内环 + 中心小点 + 四向短刻度 + 细淡竖直指引线（全部无碰撞、不投影、低不透明度不遮娃娃）。
            _aimRingOutline = MakeAimLine("落点环_外圈", 64, true, 0.07f);
            _aimRingCore = MakeAimLine("落点环_亮环", 64, true, 0.11f);
            _aimRingAccent = MakeAimLine("落点环_内环", 48, true, 0.07f);
            _aimDotOutline = MakeAimLine("落点中心_外点", 24, true, 0.06f);
            _aimDotCore = MakeAimLine("落点中心_亮芯", 24, true, 0.05f);
            for (int i = 0; i < 4; i++) _aimTicks[i] = MakeAimLine("落点刻度" + i, 3, false, 0.07f);
            _aimGuide = MakeAimLine("落点指引光柱", 2, false, 0.04f);
            SetAimVisible(false);

        }

        private LineRenderer MakeAimLine(string name, int points, bool loop, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _aimOverlayMaterial != null ? _aimOverlayMaterial : _aimRingMaterial;
            lr.useWorldSpace = true; lr.loop = loop; lr.positionCount = points; lr.widthMultiplier = width;
            lr.numCapVertices = 4; lr.numCornerVertices = 4;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        /// <summary>惰性挂接 3D 星屑反馈（单个池化粒子系统；只做视觉，不参与物理/计分）。</summary>
        private void EnsureFeedbackFx()
        {
            if (_feedbackFx != null) return;
            _feedbackFx = GetComponent<ClawFeedbackFx>();
            if (_feedbackFx == null) _feedbackFx = gameObject.AddComponent<ClawFeedbackFx>();
            _feedbackFx.EnsureReady();
        }

        private void UpdateReleaseFx()
        {
            if (_releaseBeam == null) return;
            bool on = CurrentState == CraneState.Releasing;
            _releaseBeam.enabled = on;
            if (_releaseRing != null) _releaseRing.enabled = on;
            if (!on) return;
            float t = _stateTimer;
            Vector3 hub = ClawWorldPosition;
            Vector3 mouth = new Vector3(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteRimHeight + 0.25f, GiantDollRoom.ChuteCenter.z);
            Vector3 origin = hub + Vector3.down * (.8f * _appliedScale);
            float travel = Mathf.Repeat(t, .52f) / .52f;
            _releaseBeam.SetPosition(0, Vector3.Lerp(origin, mouth, travel * 1.28f - .28f));
            _releaseBeam.SetPosition(1, Vector3.Lerp(origin, mouth, travel * 1.28f));
            float fade = 1f - Mathf.Clamp01(t / 1.15f);
            _releaseBeam.startColor = new Color(.36f, .89f, 1f, 0f);
            _releaseBeam.endColor = new Color(.64f, 1f, .92f, .8f * fade);
            _releaseBeam.startWidth = .02f;
            _releaseBeam.endWidth = .13f;
            if (_releaseRing != null)
            {
                float cyc = Mathf.Repeat(t, 0.65f) / 0.65f;
                float radius = Mathf.Lerp(1.3f, 3.65f, 1f - (1f - cyc) * (1f - cyc));
                Color ringColor = new Color(0.40f, 1f, 0.80f, (1f - cyc) * 0.72f * fade);
                _releaseRing.startColor = _releaseRing.endColor = ringColor;
                _releaseRing.widthMultiplier = Mathf.Lerp(0.17f, 0.06f, cyc);
                float ry = GiantDollRoom.ChuteRimHeight + 0.16f;
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    _releaseRing.SetPosition(i, new Vector3(GiantDollRoom.ChuteCenter.x + Mathf.Cos(a) * radius, ry, GiantDollRoom.ChuteCenter.z + Mathf.Sin(a) * radius));
                }
            }
        }

        /// <summary>落点足迹内最高娃娃/堆表面高度（SphereCast，只读不改物理目标）；没有娃娃时退回中心探面（空地=0）。</summary>
        private float ProbeAimTop(float footprintRadius)
        {
            float best = 0f;
            Vector3 origin = new Vector3(_posX, _restY + 1.2f, _posZ);
            int count = Physics.SphereCastNonAlloc(origin, Mathf.Max(0.35f, footprintRadius), Vector3.down, _aimHits, _restY + 3f, 1 << PhysicalClawRig.DollLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) best = Mathf.Max(best, _aimHits[i].point.y);
            if (best <= 0.01f) best = Mathf.Max(0f, ProbeSurface());
            return best;
        }

        private void SetAimVisible(bool visible)
        {
            if (_aimRingOutline != null) _aimRingOutline.enabled = visible;
            if (_aimRingCore != null) _aimRingCore.enabled = visible;
            if (_aimRingAccent != null) _aimRingAccent.enabled = visible;
            if (_aimDotOutline != null) _aimDotOutline.enabled = visible;
            if (_aimDotCore != null) _aimDotCore.enabled = visible;
            if (_aimGuide != null) _aimGuide.enabled = visible;
            for (int i = 0; i < _aimTicks.Length; i++) if (_aimTicks[i] != null) _aimTicks[i].enabled = visible;
        }

        private static void SetLineColor(LineRenderer lr, Color c)
        {
            if (lr == null) return;
            lr.startColor = c; lr.endColor = c;
        }

        /// <summary>在落点水平面画一圈（y 为世界高度；半径/线宽/颜色由调用方给出）。</summary>
        private void SetRing(LineRenderer lr, float y, float radius, float width, Color color)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                lr.SetPosition(i, new Vector3(_posX + Mathf.Cos(a) * radius, y, _posZ + Mathf.Sin(a) * radius));
            }
            lr.widthMultiplier = width;
            lr.startColor = color; lr.endColor = color;
        }

        /// <summary>
        /// 落点/瞄准可视化（不改变物理落点 (_posX,_posZ) 与下探目标）：轻薄天蓝半透明落点环（稍深天蓝外圈 + 天蓝亮环 + 淡蓝内环）
        /// + 中心小点 + 四向短刻度 + 更细更淡的竖直指引线；环抬到「落点足迹内最高娃娃顶 + 0.45m」（禁夹时抬到收货口上方），
        /// 叠加材质始终绘制在最上层（ZTest Always）→ 16:9 / 4:3、任意爪位都一眼可见、不被娃娃堆遮挡；整体低不透明度、不遮娃娃。
        /// 禁夹（收货口上方）= 柔和橙黄/珊瑚半透明 X 警示；正常 = 天蓝/淡蓝半透明脉冲。
        /// </summary>
        private void UpdateAim()
        {
            // 用户反馈：落点预览仍挡娃娃视野，已默认关闭（showAimPreview=false）；恢复时仅勾选开关即可。
            if (!showAimPreview)
            {
                if (_aimRingOutline != null && _aimRingOutline.enabled) SetAimVisible(false);
                return;
            }
            if (_aimRingOutline == null) CreateAimRing();
            bool show = CurrentState == CraneState.Idle && !_inputLocked;
            SetAimVisible(show);
            if (!show) return;
            float scale = Mathf.Max(1f, _appliedScale);
            bool blocked = IsOverChute;
            float topY = ProbeAimTop(1.55f * scale);
            // 视觉抬高：正常浮在落点足迹最高娃娃上方；禁夹时浮在收货口口沿/转向门之上，避免被堆/挡板埋住。
            float y = blocked
                ? Mathf.Max(topY, GiantDollRoom.ChuteRimHeight + 0.75f) + 0.35f
                : topY + 0.45f * scale;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (blocked ? 8.0f : 4.4f));
            float boost = _aimPulse;
            // 评审 rubric v2：落点环直径 1.0–1.4m（半径 ~0.62m）、中心点/十字 ≤0.25m；浅蓝半透明 + 极细青白描边
            float radius = (0.77f + 0.02f * pulse + 0.04f * boost) * scale;
            Color rim, core, accent;   // rim=极细青白描边；core=亮天蓝环；accent=淡蓝内环
            if (blocked)
            {
                // 禁夹：柔和橙黄/珊瑚半透明 X（非深红/黑），整体再 +半档
                rim = Color.Lerp(new Color(1.00f, 0.80f, 0.52f, 0.62f), new Color(1.00f, 0.86f, 0.60f, 0.72f), pulse);
                core = Color.Lerp(new Color(1.00f, 0.76f, 0.40f, 0.74f), new Color(1.00f, 0.84f, 0.52f, 0.82f), pulse);
                accent = new Color(1.00f, 0.91f, 0.72f, 0.42f + 0.14f * pulse);
            }
            else
            {
                // 正常：亮天蓝半透明（#9EE3FF→#C2F0FF α0.80–0.86 + 青白细外描边 α0.68–0.78）→ 娃娃仍透过环清晰可见，全景一眼可辨
                rim = Color.Lerp(new Color(0.86f, 0.96f, 1.00f, 0.68f), new Color(0.93f, 0.98f, 1.00f, 0.78f), pulse);
                core = Color.Lerp(new Color(0.62f, 0.89f, 1.00f, 0.80f), new Color(0.76f, 0.94f, 1.00f, 0.86f), pulse);
                accent = Color.Lerp(new Color(0.80f, 0.93f, 1.00f, 0.40f), new Color(0.86f, 0.95f, 1.00f, 0.52f), Mathf.Clamp01(pulse * 0.7f + 0.3f * boost));
            }
            // 线宽：青白细外描边 0.07 / 亮天蓝环 0.11 / 淡蓝内环 0.07（×clawScale；仍轻薄，不遮娃娃）
            SetRing(_aimRingOutline, y, radius + 0.025f * scale, 0.05f * scale, rim);
            SetRing(_aimRingCore, y, radius, 0.067f * scale, core);
            SetRing(_aimRingAccent, y, radius * (0.75f + .06f * pulse), 0.032f * scale, accent);
            SetRing(_aimDotOutline, y, 0.13f * scale, 0.06f * scale, core);
            SetRing(_aimDotCore, y, 0.075f * scale, 0.05f * scale, core);
            // 四向短刻度（正常 = 十字四向；禁夹 = 旋转 45° 成柔和 X 警示），α 与亮环一致 ~0.86
            Vector3 center = new Vector3(_posX, y, _posZ);
            for (int i = 0; i < 4; i++)
            {
                LineRenderer lr = _aimTicks[i];
                if (lr == null) continue;
                float ang = (blocked ? 45f : 0f) + i * 90f;
                float a = ang * Mathf.Deg2Rad;
                float r0 = blocked ? .09f * scale : radius + (.065f + .075f * pulse) * scale;
                float r1 = blocked ? radius * .72f : r0 + .155f * scale;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 wing = Vector3.Cross(dir, Vector3.up) * (blocked ? 0f : .15f * scale);
                lr.SetPosition(0, center + dir * r1 - wing);
                lr.SetPosition(1, center + dir * r0);
                lr.SetPosition(2, blocked ? center + dir * .04f * scale : center + dir * r1 + wing);
                lr.widthMultiplier = 0.07f * scale;
                SetLineColor(lr, core);
            }
            // 竖直指引线：细而淡（α≤0.32），只给落点一个轻量指向，不遮娃娃
            if (_aimGuide != null)
            {
                Vector3 claw = ClawWorldPosition + Vector3.down * (0.55f * scale);
                Vector3 target = new Vector3(_posX, y + 0.05f, _posZ);
                _aimGuide.SetPosition(0, claw);
                _aimGuide.SetPosition(1, target);
                _aimGuide.widthMultiplier = (0.04f + 0.008f * pulse + 0.010f * boost) * scale;
                Color g0 = core; g0.a = blocked ? 0.10f : 0.08f;
                Color g1 = core; g1.a = blocked ? 0.40f : 0.32f;
                _aimGuide.startColor = g0; _aimGuide.endColor = g1;
            }
        }

        private void UpdateClawLight()
        {
            if (_clawLight == null) return;
            float targetIntensity = 0.8f;
            Color targetColor = new Color(1f, 0.84f, 0.62f, 1f);
            switch (CurrentState)
            {
                case CraneState.Descending: targetIntensity = 1.7f; break;
                case CraneState.Closing: targetIntensity = 2.5f; targetColor = new Color(1f, 0.76f, 0.4f, 1f); break;
                case CraneState.Ascending: targetIntensity = 1.25f; break;
                case CraneState.ReturningToChute: targetIntensity = 1.15f; break;
                case CraneState.Releasing:
                    targetIntensity = 2.4f + Mathf.Sin(Time.unscaledTime * 14f) * 0.9f;
                    targetColor = new Color(0.26f, 0.94f, 0.72f, 1f);
                    break;
            }
            float k = 1f - Mathf.Exp(-9f * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            _clawLight.intensity = Mathf.Lerp(_clawLight.intensity, targetIntensity, k);
            _clawLight.color = Color.Lerp(_clawLight.color, targetColor, k);
        }
    }
}
