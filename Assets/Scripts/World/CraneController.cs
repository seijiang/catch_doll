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
        public int CompletedCycles { get; private set; }
        public int LastCycleCollected { get; private set; }
        public int TotalPhysicalContacts { get; private set; }

        private Func<ComputedPlayerStats> _statsProvider;
        private Vector2 _externalMoveInput, _keyboardInput;
        private bool _inputLocked;
        private float _posX = 2.5f, _posZ = 1.5f;
        private float _clawY = 16.4f, _restY = 16.4f, _targetY;
        private Vector2 _moveVelocity;
        private float _verticalVelocity, _stateTimer, _appliedScale = -1;
        private int _cycleStartCount;
        private LineRenderer _aimRingLine;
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

        public bool TryStartDrop()
        {
            if (_inputLocked || room == null || room.IsSettling) return false;
            if (CurrentState == CraneState.Descending)
            {
                EnterState(CraneState.Closing, "提前收爪 · 等待爪指夹紧");
                return true;
            }
            if (CurrentState != CraneState.Idle) return false;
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
            return true;
        }

        private ComputedPlayerStats GetStats()
        {
            return _statsProvider != null ? _statsProvider() : new ComputedPlayerStats { clawScale = 1, gripStrength = 1, speedMult = 1, maxCatchCount = 2, valueMult = 1 };
        }

        private void Update()
        {
            _keyboardInput = _inputLocked ? Vector2.zero : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (!_inputLocked && Input.GetKeyDown(KeyCode.Space)) TryStartDrop();
            UpdateAim();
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
                Vector3 desired = (right * input.x + forward * input.y) * (5.8f * speed);
                _moveVelocity = Vector2.MoveTowards(_moveVelocity, new Vector2(desired.x, desired.z), 8f * speed * dt);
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
            else if (CurrentState == CraneState.Releasing && _stateTimer >= 3f)
            {
                CompletedCycles++;
                LastCycleCollected = room.CollectedCount - _cycleStartCount;
                EnterState(CraneState.Idle, LastCycleCollected > 0 ? "本次入仓 " + LastCycleCollected + " 只 · 继续瞄准" : "这次未入仓 · 换个位置或提前收爪试试");
            }

            PhysicalRig.MoveAnchor(new Vector3(_posX, _clawY, _posZ));
            SyncCarriage();
            float motor = CurrentState == CraneState.Idle ? _moveVelocity.magnitude / 6f : (CurrentState == CraneState.Closing || CurrentState == CraneState.Releasing ? 0.15f : 0.45f);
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

        private void EnterState(CraneState state, string hint)
        {
            CurrentState = state; _stateTimer = 0f;
            StatusHint = hint;
            OnStatusChanged?.Invoke(hint);
            if (state == CraneState.Closing) { PhysicalRig.SetClosed(true, GetStats().gripStrength); ProceduralAudioEngine.Instance?.PlayGrab(); }
            if (state == CraneState.Releasing || state == CraneState.Idle) PhysicalRig.SetClosed(false, GetStats().gripStrength);
        }

        private void EnsureRig(ComputedPlayerStats stats)
        {
            float scale = Mathf.Clamp(stats.clawScale, 1f, 1.85f);
            if (PhysicalRig != null && Mathf.Abs(_appliedScale - scale) < 0.015f) return;
            if (PhysicalRig != null) PhysicalRig.DisposeRig();
            else
            {
                var root = new GameObject("物理三瓣抓手"); root.transform.SetParent(transform, false);
                PhysicalRig = root.AddComponent<PhysicalClawRig>();
            }
            if (metalMaterial == null) metalMaterial = MakeMaterial(new Color(0.72f, 0.78f, 0.82f), 0.8f);
            if (darkMaterial == null) darkMaterial = MakeMaterial(new Color(0.055f, 0.09f, 0.13f), 0.4f);
            if (accentMaterial == null) accentMaterial = MakeMaterial(new Color(0.73f, 0.53f, 0.26f), 0.7f);
            if (tipMaterial == null) tipMaterial = MakeMaterial(new Color(0.12f, 0.20f, 0.23f), 0.1f);
            PhysicalRig.Build(new Vector3(_posX, _clawY, _posZ), scale, metalMaterial, darkMaterial, accentMaterial, tipMaterial);
            clawRoot = PhysicalRig.hubBody.transform;
            _appliedScale = scale;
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
                OnDollsCollected?.Invoke(new List<StashedDoll>(_collected));
            }
        }

        private void SyncCarriage()
        {
            if (bridgeTransform != null) bridgeTransform.position = new Vector3(0, GiantDollRoom.RailY, _posZ);
            if (trolleyTransform != null) trolleyTransform.position = new Vector3(_posX, GiantDollRoom.RailY - 0.55f, _posZ);
            if (cableTransform != null)
            {
                Vector3 head = ClawWorldPosition + Vector3.up * 0.6f;
                Vector3 top = new Vector3(_posX, GiantDollRoom.RailY - 0.7f, _posZ);
                cableTransform.position = (head + top) * 0.5f;
                cableTransform.rotation = Quaternion.FromToRotation(Vector3.up, top - head);
                cableTransform.localScale = new Vector3(0.06f, Vector3.Distance(top, head) * 0.5f, 0.06f);
            }
        }

        private void CreateAimRing()
        {
            if (laserRing != null) laserRing.gameObject.SetActive(false);
            if (laserBeam != null) laserBeam.gameObject.SetActive(false);
            var go = new GameObject("细线瞄准圈"); go.transform.SetParent(transform, false);
            _aimRingLine = go.AddComponent<LineRenderer>();
            _aimRingLine.sharedMaterial = accentMaterial;
            _aimRingLine.useWorldSpace = true; _aimRingLine.loop = true;
            _aimRingLine.positionCount = 64; _aimRingLine.widthMultiplier = 0.035f;
            _aimRingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void UpdateAim()
        {
            if (_aimRingLine == null) return;
            _aimRingLine.enabled = CurrentState == CraneState.Idle && !_inputLocked;
            if (!_aimRingLine.enabled) return;
            float y = ProbeSurface() + 0.06f, r = 1.30f * _appliedScale;
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                _aimRingLine.SetPosition(i, new Vector3(_posX + Mathf.Cos(a) * r, y, _posZ + Mathf.Sin(a) * r));
            }
        }
    }
}
