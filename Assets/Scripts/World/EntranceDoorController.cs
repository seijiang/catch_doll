using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 入口大门：双开门扇分别向左/右滑开（各自门板、嵌板、把手、把手珠随门扇根一起动），
    /// 门洞内露出「门外暖光」发光面并让暖光点光源随进度渐亮。门本身不参与碰撞，也不改变可行走区域。
    /// 由 GameFlow 在玩家持钥匙按 F 时调用 Open()；读档/重置/重开用 SetOpenImmediate()。
    /// </summary>
    public class EntranceDoorController : MonoBehaviour
    {
        [Header("门扇（左右根容器；只滑门扇根，不动门框/门头/门槛）")]
        [Tooltip("左门扇根（例如 门扇根L）；按它的初始 localPosition 向左滑开 openDistance。")]
        public Transform leftLeaf;
        [Tooltip("右门扇根（例如 门扇根R）；按它的初始 localPosition 向右滑开 openDistance。")]
        public Transform rightLeaf;

        [Header("开门动画")]
        [Tooltip("左右门扇各自滑开的距离（米）。默认 1.18：门洞半宽 1.15m，滑开后完全让出门洞。")]
        public float openDistance = 1.18f;
        [Tooltip("开门动画时长（秒）。默认 0.9。")]
        public float openDuration = 0.9f;

        [Header("门外暖光（可选）")]
        [Tooltip("门洞里的「门外暖光」发光面渲染器；关闭时亮度压暗、随开门进度渐亮。可留空。")]
        public Renderer outsideGlow;
        [Tooltip("关闭状态下的暖光面亮度比例（0..1，初始被门扇挡住）；默认 0.22。")]
        [Range(0f, 1f)] public float outsideGlowClosedBrightness = 0.22f;
        [Tooltip("门外暖光点光源（可留空）；关闭时强度 0，随开门进度渐亮到 outsideLightMaxIntensity。")]
        public Light outsideLight;
        [Tooltip("门外暖光点光源完全打开时的强度。默认 1.6（近门 1–2m 有暖光溢出但不把奶油墙打爆）。")]
        public float outsideLightMaxIntensity = 1.6f;

        /// <summary>是否已完全打开（进度≈1）。GameFlow 用它在开门后进入结算。</summary>
        public bool IsOpen => _progress >= 0.999f;
        /// <summary>是否正在播放开门动画。</summary>
        public bool IsOpening => _opening && !IsOpen;
        /// <summary>开门进度 0..1（0=关闭，1=完全打开；线性）。</summary>
        public float OpenProgress => _progress;

        private float _progress;
        private bool _opening;
        private Vector3 _leftRest, _rightRest;
        private bool _hasRest;
        private MaterialPropertyBlock _glowBlock;
        private Color _glowBaseEmission = Color.white;
        private bool _hasGlowBase;

        private void Awake()
        {
            CacheRest();
        }

        private void OnEnable()
        {
            CacheRest();
            ApplyProgress();
        }

        private void Start()
        {
            CacheRest();
            ApplyProgress();
        }

        /// <summary>平滑开门：从当前进度继续滑开；已完全打开则忽略，开门中重复调用安全。</summary>
        public void Open()
        {
            if (IsOpen)
            {
                _opening = false;
                ApplyProgress();
                return;
            }
            _opening = true;
        }

        /// <summary>直接设为打开/关闭（读档恢复、重开、重置用）：立即设进度 0/1 并应用位置、暖光与灯光。</summary>
        public void SetOpenImmediate(bool open)
        {
            CacheRest();
            _opening = false;
            _progress = open ? 1f : 0f;
            ApplyProgress();
        }

        /// <summary>恢复关闭状态（等价 SetOpenImmediate(false)）。</summary>
        public void ResetDoor()
        {
            SetOpenImmediate(false);
        }

        private void Update()
        {
            if (!_opening) return;
            float duration = Mathf.Max(0.05f, openDuration);
            _progress = Mathf.MoveTowards(_progress, 1f, Time.deltaTime / duration);
            if (_progress >= 1f) _opening = false;
            ApplyProgress();
        }

        private void CacheRest()
        {
            if (!_hasRest)
            {
                if (leftLeaf != null) _leftRest = leftLeaf.localPosition;
                if (rightLeaf != null) _rightRest = rightLeaf.localPosition;
                _hasRest = true;
            }
            if (!_hasGlowBase && outsideGlow != null)
            {
                Material mat = outsideGlow.sharedMaterial;
                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    _glowBaseEmission = mat.GetColor("_EmissionColor");
                    _hasGlowBase = true;
                }
            }
        }

        private void ApplyProgress()
        {
            CacheRest();
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_progress));
            Vector3 offset = new Vector3(openDistance * eased, 0f, 0f);
            if (leftLeaf != null) leftLeaf.localPosition = _leftRest - offset;
            if (rightLeaf != null) rightLeaf.localPosition = _rightRest + offset;

            if (outsideGlow != null && _hasGlowBase)
            {
                if (_glowBlock == null) _glowBlock = new MaterialPropertyBlock();
                float brightness = Mathf.Lerp(Mathf.Clamp01(outsideGlowClosedBrightness), 1f, eased);
                _glowBlock.SetColor("_EmissionColor", _glowBaseEmission * brightness);
                outsideGlow.SetPropertyBlock(_glowBlock);
            }
            if (outsideLight != null)
            {
                outsideLight.intensity = outsideLightMaxIntensity * eased;
            }
        }
    }
}
