using UnityEngine;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>全局关闭/切换柔光淡出钩子（由 HUD 注册；详情等非 HUD 持有的弹层关闭时也可触发；不改 active 同步语义）。</summary>
    public static class CandyScreenFx
    {
        public static System.Action OnPulse;
        public static void Pulse() { try { OnPulse?.Invoke(); } catch { } }
    }

    /// <summary>全局动效偏好（设置面板「动效：开/关」；关闭后大幅减少粒子/闪光/常驻呼吸，保留可读性；纯运行时状态，不写存档键）。</summary>
    public static class CandyMotion
    {
        public static bool Reduced;
    }

    /// <summary>
    /// 弹层/菜单淡入（只改 CanvasGroup.alpha，不改 RectTransform/文本/层级，保证几何与文本断言稳定；关闭仍即时隐藏）。
    /// 挂在弹层根节点；SetActive(true) 时从 0 淡入到 1（约 0.16s，真实时间）。
    /// </summary>
    public class CandyFadeIn : MonoBehaviour
    {
        public float duration = 0.16f;
        public float fromAlpha = 0.0f;
        private CanvasGroup _group;
        private float _t;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _t = CandyMotion.Reduced ? 1f : 0f;
            _group.alpha = CandyMotion.Reduced ? 1f : fromAlpha;
        }

        private void OnDisable()
        {
            if (_group != null) _group.alpha = 1f;
        }

        private void Update()
        {
            if (_group == null) return;
            if (CandyMotion.Reduced) { _t = 1f; if (_group.alpha != 1f) _group.alpha = 1f; return; }
            if (_t >= 1f) { if (_group.alpha != 1f) _group.alpha = 1f; return; }
            _t = Mathf.Min(1f, _t + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, duration));
            float e = 1f - Mathf.Pow(1f - _t, 2f);
            _group.alpha = Mathf.Lerp(fromAlpha, 1f, e);
        }
    }

    /// <summary>
    /// 入场错峰动效（只改 localScale/CanvasGroup.alpha，不改 RectTransform 锚点/文本/层级）：
    /// 开始页卡片框/Logo 组/主 CTA 用 back-out 弹入；副标/次按钮淡入。父子相对 bounds 不变，
    /// 初值也保证按钮仍在卡片内且互不重叠，因此同步执行的布局断言保持稳定。
    /// </summary>
    public class CandyIntro : MonoBehaviour
    {
        public float delay = 0f;
        public float duration = 0.42f;
        public float fromScale = 1f;
        public bool backOut = true;
        public bool useAlpha = false;
        public float fromAlpha = 0f;
        /// <summary>可选：入场纵向位移（像素，负值=从下往上 6px 滑入；不改锚点，结束复位）。</summary>
        public float slideY = 0f;
        private CanvasGroup _group;
        private Vector3 _baseScale = Vector3.one;
        private RectTransform _rt;
        private Vector2 _basePos;
        private float _t;
        private bool _done;
        /// <summary>入场是否已结束（同物体上的 CandyButtonFx 在入场期间不接管 scale，避免互相拉扯）。</summary>
        public bool Finished { get { return _done; } }

        private void Awake()
        {
            _baseScale = transform.localScale;
            _rt = transform as RectTransform;
            if (_rt != null) _basePos = _rt.anchoredPosition;
            if (useAlpha) { _group = GetComponent<CanvasGroup>(); if (_group == null) _group = gameObject.AddComponent<CanvasGroup>(); }
        }

        private void OnEnable()
        {
            _t = 0f; _done = false;
            if (_rt == null) _rt = transform as RectTransform;
            if (_rt != null) _basePos = _rt.anchoredPosition;
            if (useAlpha) { _group = GetComponent<CanvasGroup>(); if (_group == null) _group = gameObject.AddComponent<CanvasGroup>(); }
            if (CandyMotion.Reduced) { _done = true; Apply(1f); return; }
            Apply(0f);
        }

        private void OnDisable()
        {
            transform.localScale = _baseScale;
            if (_rt != null) _rt.anchoredPosition = _basePos;
            if (_group != null) _group.alpha = 1f;
        }

        private void Update()
        {
            if (_done) return;
            if (CandyMotion.Reduced) { _done = true; Apply(1f); return; }
            _t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float u = Mathf.Clamp01((_t - delay) / Mathf.Max(0.01f, duration));
            if (_t >= delay + duration) { _done = true; u = 1f; }
            Apply(u);
        }

        private void Apply(float u)
        {
            if (fromScale != 1f)
            {
                float e;
                if (backOut)
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    float p = u - 1f;
                    e = 1f + c3 * p * p * p + c1 * p * p;
                }
                else e = 1f - Mathf.Pow(1f - u, 2f);
                float s = Mathf.LerpUnclamped(fromScale, 1f, e);
                transform.localScale = _baseScale * s;
            }
            if (useAlpha && _group != null)
            {
                float e = u * u * (3f - 2f * u);
                _group.alpha = Mathf.Lerp(fromAlpha, 1f, e);
            }
            if (slideY != 0f && _rt != null)
            {
                float e = u * u * (3f - 2f * u);
                _rt.anchoredPosition = _basePos + new Vector2(0f, slideY * (1f - e));
            }
        }
    }

    /// <summary>
    /// 纯装饰节点的常驻轻动效（呼吸缩放/明暗/慢转）；只用在装饰层，不改任何被测几何/文字。
    /// 以基数缓存初始 localScale/color/rotation，OnDisable 还原。
    /// </summary>
    public class CandyPulse : MonoBehaviour
    {
        public float scaleAmp = 0.06f;
        public float alphaAmp = 0f;
        public float speed = 2.2f;
        public float phase = 0f;
        public bool rotate = false;
        public float rotateSpeed = 6f;
        public bool rotateReverse = false;
        private Graphic _graphic;
        private Vector3 _baseScale;
        private Color _baseColor;
        private Quaternion _baseRot;
        private bool _cached;

        private void Cache()
        {
            if (_cached) return;
            _cached = true;
            _baseScale = transform.localScale;
            _baseRot = transform.localRotation;
            _graphic = GetComponent<Graphic>();
            if (_graphic != null) _baseColor = _graphic.color;
        }

        private void OnEnable() { Cache(); }
        /// <summary>外部改了 Graphic.color 后刷新基准色（详情弹层按星级切换光晕色时用）。</summary>
        public void RefreshBase() { _cached = false; Cache(); }

        private void OnDisable()
        {
            if (!_cached) return;
            transform.localScale = _baseScale;
            transform.localRotation = _baseRot;
            if (_graphic != null) _graphic.color = _baseColor;
        }

        private void Update()
        {
            Cache();
            if (CandyMotion.Reduced)
            {
                transform.localScale = _baseScale; transform.localRotation = _baseRot;
                if (_graphic != null) _graphic.color = _baseColor;
                return;
            }
            float t = Time.unscaledTime;
            if (scaleAmp != 0f) transform.localScale = _baseScale * (1f + scaleAmp * Mathf.Sin(t * speed + phase));
            if (rotate) transform.localRotation = _baseRot * Quaternion.Euler(0f, 0f, (rotateReverse ? -1f : 1f) * t * rotateSpeed);
            if (_graphic != null && alphaAmp != 0f)
            {
                var c = _baseColor;
                c.a = Mathf.Clamp01(_baseColor.a * (1f - alphaAmp * (0.5f + 0.5f * Mathf.Sin(t * speed + phase))));
                _graphic.color = c;
            }
        }
    }
}
