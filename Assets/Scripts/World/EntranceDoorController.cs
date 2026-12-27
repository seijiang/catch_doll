using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 入口大门：双开门扇各自绕外侧竖门轴（左门扇根外沿 / 右门扇根外沿）朝门厅外侧（-Z）旋转推开，
    /// 门板、嵌板、把手、把手珠、门缝铜线随门扇根一起绕轴转；门框/门头/门槛不动。
    /// 门洞内露出「门外暖光」发光面并让暖光点光源随进度渐亮。门本身不参与碰撞，也不改变可行走区域。
    /// 由 GameFlow 在玩家持钥匙按 F 时调用 Open()；读档/重置/重开用 SetOpenImmediate()。
    /// </summary>
    public class EntranceDoorController : MonoBehaviour
    {
        [Header("门扇（左右根容器；绕外门轴转开，不动门框/门头/门槛）")]
        [Tooltip("左门扇根（例如 门扇根L）；关闭时位于门扇中心，绕其左侧外沿门轴朝门外（-Z）推开。")]
        public Transform leftLeaf;
        [Tooltip("右门扇根（例如 门扇根R）；关闭时位于门扇中心，绕其右侧外沿门轴朝门外（-Z）推开。")]
        public Transform rightLeaf;

        [Header("推拉门（绕门轴旋转，不左右平移）")]
        [Tooltip("门轴到门扇根中心（关闭时）的水平距离（米）：门扇宽 1.14、门扇根在 ±0.60、门轴在外侧边 ±1.17 → 0.57。")]
        [Range(0.1f, 0.7f)] public float hingeInset = 0.57f;
        [Tooltip("向外推开的终角度（度）。默认 102°：左/右门扇分别绕外侧门轴朝门外（-Z）转开，略过 90°。")]
        [Range(60f, 130f)] public float openAngle = 102f;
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
        /// <summary>实际生效的门轴内缩距离（旧场景缺字段时回退 0.57m）。</summary>
        public float EffectiveHingeInset => hingeInset > 0.001f ? hingeInset : 0.57f;
        /// <summary>实际生效的终开角（度）。</summary>
        public float EffectiveOpenAngle => openAngle > 1f ? openAngle : 102f;

        private float _progress;
        private bool _opening;
        private Vector3 _leftRest, _rightRest;
        private Quaternion _leftRestRot = Quaternion.identity, _rightRestRot = Quaternion.identity;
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

        /// <summary>平滑开门：从当前进度继续绕轴推开；已完全打开则忽略，开门中重复调用安全。</summary>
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

        /// <summary>直接设为打开/关闭（读档恢复、重开、重置用）：立即设进度 0/1 并应用门扇转角、暖光与灯光。</summary>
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
                if (leftLeaf != null) { _leftRest = leftLeaf.localPosition; _leftRestRot = leftLeaf.localRotation; }
                if (rightLeaf != null) { _rightRest = rightLeaf.localPosition; _rightRestRot = rightLeaf.localRotation; }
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

        /// <summary>绕外侧竖门轴旋转一扇门：门轴点固定在门框外沿，门扇中心/自由边沿圆弧朝门外（-Z）推开。</summary>
        private static void ApplySwing(Transform leaf, Vector3 restPos, Quaternion restRot, Vector3 hingeLocal, float yawDegrees)
        {
            Quaternion swing = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 offset = restPos - hingeLocal;
            leaf.localPosition = hingeLocal + swing * offset;
            leaf.localRotation = swing * restRot;
        }

        private void ApplyProgress()
        {
            CacheRest();
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_progress));
            float inset = EffectiveHingeInset;
            float degrees = EffectiveOpenAngle * eased;
            if (leftLeaf != null)
            {
                Vector3 hinge = _leftRest + new Vector3(-inset, 0f, 0f); // 左外沿门轴
                ApplySwing(leftLeaf, _leftRest, _leftRestRot, hinge, degrees); // +Y：自由边由 +X 转向 -Z（门外）
            }
            if (rightLeaf != null)
            {
                Vector3 hinge = _rightRest + new Vector3(inset, 0f, 0f); // 右外沿门轴
                ApplySwing(rightLeaf, _rightRest, _rightRestRot, hinge, -degrees); // -Y：自由边由 -X 转向 -Z（门外）
            }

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
