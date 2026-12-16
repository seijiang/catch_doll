using System.Collections.Generic;
using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.World
{
    /// <summary>
    /// 出口传送门（原左前收货口位置）的视觉反馈：旋转刻度环、光柱呼吸、上升光尘，
    /// 以及娃娃入仓时的吸收脉冲（扩散环 + 光柱/灯光闪动 + 刻度加速）。物理收集区与碰撞完全不动。
    /// 自动订阅 CraneController.OnDollsCollected；Lead 也可手动调 Pulse(count)。
    /// </summary>
    public class PortalVisualController : MonoBehaviour
    {
        [Header("引用")]
        public CraneController crane;
        public Transform tickRing;
        public Transform tickRingInner;
        public Transform beamRoot;
        public Light portalLight;
        public Transform[] motes;

        [Header("脉冲")]
        public float baseLightIntensity = 4.5f;
        public float pulseLightBoost = 6.5f;
        public float pulseDecay = 1.9f;
        public float waveDuration = 0.85f;
        public float waveRadiusMin = 1.1f;
        public float waveRadiusMax = 4.7f;
        public float waveLocalY = 2.95f;
        public int waveCount = 3;
        // 奶油草莓：柔粉常态、脉冲时转奶黄。
        public Color lightBaseColor = new Color(1f, 0.82f, 0.90f, 1f);
        public Color lightPulseColor = new Color(1f, 0.95f, 0.76f, 1f);
        public Color waveCoolColor = new Color(1f, 0.72f, 0.84f, 1f);
        public Color waveWarmColor = new Color(1f, 0.92f, 0.66f, 1f);

        [Header("刻度/光尘")]
        public float tickSpeed = 9f;
        public float pulseTickSpeed = 150f;
        public float innerTickSpeed = -15f;
        public float moteBaseY = 2.95f;

        public float PulseStrength => _pulse;
        public bool IsPulsing => _pulse > 0.04f;

        private readonly float[] _waveTimers = new float[3];
        private readonly float[] _waveStrength = new float[3];
        private LineRenderer[] _waveLines;
        private Material _lineMaterial;
        private Vector3 _beamRestScale = Vector3.one;
        private float[] _moteBaseScale;
        private float[] _moteRadius;
        private float[] _motePhase;
        private float _pulse;
        private bool _subscribed;
        private bool _built;

        private void Awake()
        {
            if (crane == null) crane = FindObjectOfType<CraneController>();
            if (beamRoot != null) _beamRestScale = beamRoot.localScale;
            CacheMotes();
            BuildWaveLines();
            SyncLightBase();
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void TrySubscribe()
        {
            if (crane == null) crane = FindObjectOfType<CraneController>();
            if (_subscribed || crane == null) return;
            crane.OnDollsCollected += HandleDollsCollected;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (crane != null) crane.OnDollsCollected -= HandleDollsCollected;
            _subscribed = false;
        }

        private void HandleDollsCollected(List<StashedDoll> dolls)
        {
            Pulse(dolls != null ? dolls.Count : 1);
        }

        /// <summary>触发一次入仓吸收脉冲；count 用于加强多只同时入仓的反馈。</summary>
        public void Pulse(int count = 1)
        {
            int n = Mathf.Clamp(count, 1, 8);
            _pulse = Mathf.Clamp01(_pulse + 0.5f + 0.11f * n);
            if (!_built) BuildWaveLines();
            if (_waveLines == null || _waveLines.Length == 0) return;
            // 复用最老的一圈扩散波。
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < _waveTimers.Length; i++)
            {
                float progress = _waveTimers[i] / Mathf.Max(0.01f, waveDuration);
                if (progress > oldest) { oldest = progress; slot = i; }
            }
            _waveTimers[slot] = 0f;
            _waveStrength[slot] = Mathf.Clamp01(0.7f + 0.12f * n);
            if (_waveLines[slot] != null) _waveLines[slot].enabled = true;
            SyncLightBase();
        }

        private void SyncLightBase()
        {
            // 构建器/Lead 可能把初始灯光强度写在场景里；这里把场景值作为基准下限，保证脉冲不会比常态更暗。
            if (portalLight != null && baseLightIntensity <= 0f) baseLightIntensity = Mathf.Max(1f, portalLight.intensity);
        }

        private void CacheMotes()
        {
            if (motes == null) { _moteBaseScale = new float[0]; _moteRadius = new float[0]; _motePhase = new float[0]; return; }
            _moteBaseScale = new float[motes.Length];
            _moteRadius = new float[motes.Length];
            _motePhase = new float[motes.Length];
            for (int i = 0; i < motes.Length; i++)
            {
                Transform m = motes[i];
                if (m == null) continue;
                _moteBaseScale[i] = m.localScale.x;
                Vector3 p = m.localPosition;
                _moteRadius[i] = Mathf.Max(0.4f, new Vector2(p.x, p.z).magnitude);
                _motePhase[i] = i * 0.173f;
            }
        }

        private void BuildWaveLines()
        {
            if (_built) return;
            _built = true;
            if (_lineMaterial == null)
            {
                _lineMaterial = Resources.Load<Material>("AimLine");
                if (_lineMaterial == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader != null) _lineMaterial = new Material(shader) { name = "传送门脉冲线材质" };
                }
            }
            int count = Mathf.Clamp(waveCount, 1, 6);
            _waveLines = new LineRenderer[count];
            if (_lineMaterial == null) return;
            var root = new GameObject("入仓吸收脉冲环").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("脉冲环" + i);
                go.transform.SetParent(root, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _lineMaterial;
                line.useWorldSpace = true;
                line.loop = true;
                line.positionCount = 56;
                line.widthMultiplier = 0.14f;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _waveLines[i] = line;
                _waveTimers[i] = waveDuration;
                _waveStrength[i] = 0f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float t = Time.time;

            if (tickRing != null) tickRing.Rotate(0f, (tickSpeed + pulseTickSpeed * _pulse) * dt, 0f, Space.Self);
            if (tickRingInner != null) tickRingInner.Rotate(0f, (innerTickSpeed - pulseTickSpeed * 0.55f * _pulse) * dt, 0f, Space.Self);

            _pulse = Mathf.MoveTowards(_pulse, 0f, pulseDecay * (0.35f + 0.65f * _pulse) * dt);

            if (beamRoot != null)
            {
                float s = 1f + 0.12f * _pulse + 0.018f * Mathf.Sin(t * 1.9f);
                beamRoot.localScale = new Vector3(_beamRestScale.x * s, _beamRestScale.y, _beamRestScale.z * s);
                beamRoot.localRotation = Quaternion.Euler(0f, t * 6f, 0f);
            }
            if (portalLight != null)
            {
                portalLight.intensity = baseLightIntensity + pulseLightBoost * _pulse + 0.55f * Mathf.Sin(t * 1.7f);
                portalLight.color = Color.Lerp(lightBaseColor, lightPulseColor, Mathf.Clamp01(_pulse));
            }

            UpdateMotes(t);
            UpdateWaves(dt, t);
        }

        private void UpdateMotes(float t)
        {
            if (motes == null || _moteBaseScale == null) return;
            float boost = 1f + 0.7f * _pulse;
            for (int i = 0; i < motes.Length; i++)
            {
                Transform m = motes[i];
                if (m == null) continue;
                float speed = 0.11f + (i % 5) * 0.022f;
                float cycle = Mathf.Repeat(t * speed * boost + _motePhase[i] + i * 0.137f, 1f);
                float rise = 4.2f + (i % 3) * 0.75f;
                float radius = _moteRadius[i] * (1f - 0.22f * cycle) * (1f - 0.10f * _pulse);
                float angle = i * 2.399f + t * 0.22f * boost;
                m.localPosition = new Vector3(Mathf.Cos(angle) * radius, moteBaseY + cycle * rise, Mathf.Sin(angle) * radius);
                float fade = Mathf.Sin(Mathf.Clamp01(cycle) * Mathf.PI);
                float scale = _moteBaseScale[i] * (0.25f + 0.9f * fade) * (1f + 0.55f * _pulse);
                m.localScale = Vector3.one * Mathf.Max(0.0001f, scale);
                m.localRotation = Quaternion.Euler(0f, angle * 40f, 0f);
            }
        }

        private void UpdateWaves(float dt, float t)
        {
            if (_waveLines == null) return;
            Vector3 center = transform.position + Vector3.up * waveLocalY;
            Color tint = Color.Lerp(waveCoolColor, waveWarmColor, Mathf.Clamp01(_pulse));
            for (int i = 0; i < _waveLines.Length; i++)
            {
                LineRenderer line = _waveLines[i];
                if (line == null) continue;
                if (!line.enabled) continue;
                _waveTimers[i] += dt;
                float progress = _waveTimers[i] / Mathf.Max(0.05f, waveDuration);
                if (progress >= 1f)
                {
                    line.enabled = false;
                    _waveStrength[i] = 0f;
                    continue;
                }
                float ease = 1f - (1f - progress) * (1f - progress);
                float radius = Mathf.Lerp(waveRadiusMin, waveRadiusMax, ease);
                float alpha = Mathf.Pow(1f - progress, 1.4f) * _waveStrength[i];
                float width = Mathf.Lerp(0.20f, 0.055f, progress);
                Color color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(alpha));
                line.startColor = color;
                line.endColor = color;
                line.widthMultiplier = width;
                for (int p = 0; p < 56; p++)
                {
                    float a = p * Mathf.PI * 2f / 56f;
                    line.SetPosition(p, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + 0.02f * Mathf.Sin(t * 4f + p * 0.4f), center.z + Mathf.Sin(a) * radius));
                }
            }
        }
    }
}
