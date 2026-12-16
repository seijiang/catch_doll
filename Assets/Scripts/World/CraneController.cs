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
        // 静止位放在招牌与右侧「一亿」圆牌之间，避免俯瞰时吊爪挡住金库招牌与目标金额。
        private float _posX = 9.0f, _posZ = 0.0f;
        private float _clawY = 16.4f, _restY = 16.4f, _targetY;
        private Vector2 _moveVelocity;
        private float _verticalVelocity, _stateTimer, _appliedScale = -1, _appliedGrip = -1f;
        private int _cycleStartCount, _appliedFingers;
        private LineRenderer _aimRingLine, _aimDotLine, _releaseBeam, _releaseRing;
        private Material _aimRingMaterial;
        private Light _clawLight;
        private readonly List<StashedDoll> _collected = new List<StashedDoll>();
        private readonly RaycastHit[] _probeHits = new RaycastHit[64];
        private float _collectTimer;

        public void Initialize(GiantDollRoom targetRoom, Func<ComputedPlayerStats> statsProvider)
        {
            room = targetRoom;
            _statsProvider = statsProvider;
            _restY = GiantDollRoom.RailY - 3.0f;
            _clawY = _restY;
            EnsureRig(GetStats());
            CreateAimRing();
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
            var stats = GetStats();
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

        private ComputedPlayerStats GetStats()
        {
            return _statsProvider != null ? _statsProvider() : new ComputedPlayerStats { clawScale = 1, gripStrength = 1, speedMult = 1, maxCatchCount = 2, valueMult = 1, fingerCount = 3 };
        }

        private void Update()
        {
            _keyboardInput = _inputLocked ? Vector2.zero : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (!_inputLocked && Input.GetKeyDown(KeyCode.Space))
            {
                // 下探中再按空格会提前收爪；出口上方禁夹与其余忙碌阶段给出明确拒绝音，而不是静默吞键。
                if (!TryStartDrop() && CurrentState != CraneState.Descending) ProceduralAudioEngine.Instance?.PlayDeny();
            }
            UpdateAim();
            UpdateReleaseFx();
            UpdateClawLight();
        }

        private void FixedUpdate()
        {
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
            StatusHint = hint;
            OnStatusChanged?.Invoke(hint);
            if (state == CraneState.Closing) { PhysicalRig.SetClosed(true, GetStats().gripStrength); ProceduralAudioEngine.Instance?.PlayGrab(); OnFeedback?.Invoke(0.13f, 0f); }
            if (state == CraneState.Releasing || state == CraneState.Idle) PhysicalRig.SetClosed(false, GetStats().gripStrength);
            if (state == CraneState.Releasing) { ProceduralAudioEngine.Instance?.PlayRelease(); OnFeedback?.Invoke(0.06f, 0.32f); }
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
            _appliedScale = scale; _appliedFingers = fingers; _appliedGrip = grip;
            // 视觉工作灯只照亮附近娃娃与爪体，不改变任何刚体或碰撞体。
            var lightGo = new GameObject("爪体工作灯"); lightGo.transform.SetParent(clawRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, -1.05f * scale, 0f);
            _clawLight = lightGo.AddComponent<Light>(); _clawLight.type = LightType.Point;
            _clawLight.color = new Color(1f, 0.84f, 0.62f, 1f); _clawLight.range = 8.5f * scale; _clawLight.intensity = 0.8f; _clawLight.shadows = LightShadows.None;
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
                OnFeedback?.Invoke(Mathf.Min(0.38f, 0.20f + 0.08f * _collected.Count), -(1.5f + 0.35f * Mathf.Min(_collected.Count, 3)));
                OnDollsCollected?.Invoke(new List<StashedDoll>(_collected));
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

        private void CreateAimRing()
        {
            if (_aimRingLine != null) return;
            if (laserRing != null) laserRing.gameObject.SetActive(false);
            if (laserBeam != null) laserBeam.gameObject.SetActive(false);
            // AimLine.mat 放在 Resources 中随包携带，避免独立构建裁剪掉 Sprites/Default 后瞄准圈变粉。
            var sharedAimMaterial = Resources.Load<Material>("AimLine");
            var aimShader = Shader.Find("Sprites/Default");
            _aimRingMaterial = sharedAimMaterial != null ? sharedAimMaterial : (aimShader != null ? new Material(aimShader) { name = "瞄准圈发光材质" } : accentMaterial);
            var go = new GameObject("细线瞄准圈"); go.transform.SetParent(transform, false);
            _aimRingLine = go.AddComponent<LineRenderer>();
            _aimRingLine.sharedMaterial = _aimRingMaterial;
            _aimRingLine.useWorldSpace = true; _aimRingLine.loop = true;
            _aimRingLine.positionCount = 64; _aimRingLine.widthMultiplier = 0.07f;
            _aimRingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aimRingLine.receiveShadows = false;
            var dot = new GameObject("瞄准中心点"); dot.transform.SetParent(transform, false);
            _aimDotLine = dot.AddComponent<LineRenderer>();
            _aimDotLine.sharedMaterial = _aimRingMaterial;
            _aimDotLine.useWorldSpace = true; _aimDotLine.loop = true;
            _aimDotLine.positionCount = 24; _aimDotLine.widthMultiplier = 0.085f;
            _aimDotLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aimDotLine.receiveShadows = false;
            // 松爪反馈：从爪体到出口的一束绿色下落光 + 出口口沿的扩散环，无碰撞体。
            var beam = new GameObject("松爪下落光束"); beam.transform.SetParent(transform, false);
            _releaseBeam = beam.AddComponent<LineRenderer>(); _releaseBeam.sharedMaterial = _aimRingMaterial;
            _releaseBeam.useWorldSpace = true; _releaseBeam.loop = false; _releaseBeam.positionCount = 2; _releaseBeam.widthMultiplier = 0.12f;
            _releaseBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _releaseBeam.receiveShadows = false; _releaseBeam.enabled = false;
            var ring = new GameObject("出口松爪扩散环"); ring.transform.SetParent(transform, false);
            _releaseRing = ring.AddComponent<LineRenderer>(); _releaseRing.sharedMaterial = _aimRingMaterial;
            _releaseRing.useWorldSpace = true; _releaseRing.loop = true; _releaseRing.positionCount = 48; _releaseRing.widthMultiplier = 0.11f;
            _releaseRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _releaseRing.receiveShadows = false; _releaseRing.enabled = false;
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
            _releaseBeam.SetPosition(0, hub + Vector3.down * (0.8f * _appliedScale));
            _releaseBeam.SetPosition(1, mouth);
            float fade = 1f - Mathf.Clamp01(t / 1.15f);
            Color beamColor = new Color(0.35f, 1f, 0.80f, 0.9f * fade);
            _releaseBeam.startColor = _releaseBeam.endColor = beamColor;
            _releaseBeam.widthMultiplier = Mathf.Lerp(0.17f, 0.035f, Mathf.Clamp01(t / 1.15f));
            if (_releaseRing != null)
            {
                float cyc = Mathf.Repeat(t, 0.65f) / 0.65f;
                float radius = Mathf.Lerp(1.0f, 5.2f, cyc);
                Color ringColor = new Color(0.40f, 1f, 0.80f, (1f - cyc) * 0.95f);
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

        private void UpdateAim()
        {
            if (_aimRingLine == null) return;
            bool show = CurrentState == CraneState.Idle && !_inputLocked;
            _aimRingLine.enabled = show;
            bool blocked = show && IsOverChute;
            if (_aimDotLine != null) _aimDotLine.enabled = show && !blocked;
            if (!show) return;
            float y = ProbeSurface() + 0.06f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            float radius = (1.30f + 0.045f * pulse) * _appliedScale;
            Color ringColor = Color.Lerp(new Color(0.22f, 0.82f, 1f, 0.78f), new Color(0.78f, 0.97f, 1f, 1f), pulse * 0.55f);
            if (blocked) ringColor = Color.Lerp(new Color(0.62f, 0.24f, 0.22f, 0.55f), new Color(0.92f, 0.42f, 0.34f, 0.95f), pulse * 0.65f);
            _aimRingLine.startColor = _aimRingLine.endColor = ringColor;
            _aimRingLine.widthMultiplier = Mathf.Lerp(0.055f, 0.085f, pulse);
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                _aimRingLine.SetPosition(i, new Vector3(_posX + Mathf.Cos(a) * radius, y, _posZ + Mathf.Sin(a) * radius));
            }
            if (_aimDotLine != null)
            {
                float dotRadius = 0.16f * _appliedScale;
                _aimDotLine.startColor = _aimDotLine.endColor = new Color(0.9f, 0.99f, 1f, 0.95f);
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    _aimDotLine.SetPosition(i, new Vector3(_posX + Mathf.Cos(a) * dotRadius, y + 0.01f, _posZ + Mathf.Sin(a) * dotRadius));
                }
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
