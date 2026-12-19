using UnityEngine;
using UnityEngine.EventSystems;

namespace CatchDoll.World
{
    public enum CameraViewMode
    {
        Overview = 0,
        ClawFollow = 1,
        TopDown = 2
    }

    /// <summary>
    /// 观察窗侧的受限轨道机位：全景、夹持跟随与顶视瞄准，避免绕到不透明墙后。
    /// 机位预设（全景/爪尖/顶视）是 Inspector 可编辑的序列化字段：编辑模式改 overview 字段时 OnValidate 立刻把相机摆到预览机位；
    /// Play 中改字段在全景模式下即时同步目标，爪尖/顶视字段在下次按 C 切换/重置时生效。
    /// 机位自身只做帧率无关的平滑；夹紧/入仓等事件通过短促冲量叠加，衰减后回到玩家留下的机位。
    /// </summary>
    public class OrbitCameraController : MonoBehaviour
    {
        public CraneController crane;
        public CameraViewMode CurrentMode { get; private set; } = CameraViewMode.Overview;

        // ---- 默认机位常量（对外兼容；也是 Inspector 字段初始值与场景构建器写入值的来源）----
        // 默认全景（俯瞰抓取）机位：焦点向右偏一点，使操控台/操作员落在画面左下空档（避开底部中央的下爪按钮）；
        // pitch 32 / focusY 4.4 / distance 45 → 相机高度约 28.2m，比 35/4.8/47 的 31.8m 更低更平视，
        // 同时仍看全招牌/金额/锁轮/娃娃堆/左下操作员/操控台。
        public static readonly Vector3 OverviewFocus = new Vector3(4.5f, 4.4f, -0.5f);
        public const float OverviewYaw = -14f, OverviewPitch = 32f, OverviewDistance = 45f;
        public const float ClawFollowPitch = 48f, ClawFollowDistance = 26f;
        public const float TopDownPitch = 82f, TopDownDistance = 31f;

        [Header("默认全景（俯瞰抓取）机位 · 可在 Inspector 直接调")]
        [Tooltip("俯瞰机位焦点（世界坐标）。X 越大镜头越偏右、操控台越靠画面左下；Y 越小越看底部/越平视。默认 (4.5, 4.4, -0.5)。")]
        public Vector3 overviewFocus = OverviewFocus;
        [Tooltip("俯瞰机位水平环绕角（度）。默认 -14（相机在右前方俯视）。")]
        public float overviewYaw = OverviewYaw;
        [Tooltip("俯瞰机位俯仰角（度）。越小相机越低、越平视；默认 32。")]
        public float overviewPitch = OverviewPitch;
        [Tooltip("俯瞰机位距离（米）。越大画面越小越远；默认 45。")]
        public float overviewDistance = OverviewDistance;

        [Header("爪尖跟随机位（按 C 切到「爪尖」时生效）")]
        [Tooltip("爪尖跟随俯仰角（度）。默认 48。")]
        public float clawFollowPitch = ClawFollowPitch;
        [Tooltip("爪尖跟随距离（米）。默认 26。")]
        public float clawFollowDistance = ClawFollowDistance;

        [Header("顶视瞄准机位（按 C 切到「俯瞰」时生效）")]
        [Tooltip("顶视俯仰角（度）。默认 82。")]
        public float topDownPitch = TopDownPitch;
        [Tooltip("顶视距离（米）。默认 31。")]
        public float topDownDistance = TopDownDistance;

        [Header("窄宽比自适应取景（运行时只扩 FOV，不改场景序列化值；16:9 及更宽时完全不生效）")]
        [Tooltip("基准宽高比：宽高比 ≥ 此值时不改 FOV（16:9 严格保持用户 FOV 46 与机位）。")]
        public float aspectReference = 16f / 9f;
        [Tooltip("窄宽比补偿的额外安全余量（1 = 恰好保持 16:9 的水平视野；>1 略更广，给爪/落点留边）。")]
        public float narrowAspectMargin = 1.07f;
        [Tooltip("窄宽比补偿后的竖直 FOV 上限（度）。")]
        public float narrowAspectMaxFov = 68f;
        [Tooltip("关闭则始终只用基准 FOV（旧行为）。")]
        public bool narrowAspectCompensation = true;

        private const float MinDragPitch = 28f;
        private const float MaxDragPitch = 84f;
        private const float MinCameraHeight = 2.8f;

        private float _yaw = OverviewYaw;
        private float _pitch = OverviewPitch;
        private float _distance = OverviewDistance;

        private float _targetYaw = OverviewYaw;
        private float _targetPitch = OverviewPitch;
        private float _targetDistance = OverviewDistance;
        private Vector3 _lookTarget = OverviewFocus;
        private bool _dragging;
        private Vector3 _lastMousePos;
        private bool _locked;

        private Camera _camera;
        private float _baseFov = 46f;
        private float _trauma;
        private float _fovKick;

        // Play 中检测 Inspector/脚本改动的字段快照（只在真的变化时同步目标，避免覆盖玩家拖拽）。
        private Vector3 _seenOverviewFocus = OverviewFocus;
        private float _seenOverviewYaw = OverviewYaw, _seenOverviewPitch = OverviewPitch, _seenOverviewDistance = OverviewDistance;

        public float Trauma => _trauma;
        public float FovKick => _fovKick;
        public float CurrentFov => _camera != null ? _camera.fieldOfView : _baseFov;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null) _baseFov = _camera.fieldOfView;
            // Play 启动时按 Inspector 字段初始化当前机位（场景里序列化的值可能已被用户在编辑器改过）。
            InitFromFields();
        }

        /// <summary>Inspector 组件齿轮 → Reset 时恢复默认机位（编辑器里用）。</summary>
        private void Reset()
        {
            overviewFocus = OverviewFocus;
            overviewYaw = OverviewYaw;
            overviewPitch = OverviewPitch;
            overviewDistance = OverviewDistance;
            clawFollowPitch = ClawFollowPitch;
            clawFollowDistance = ClawFollowDistance;
            topDownPitch = TopDownPitch;
            topDownDistance = TopDownDistance;
        }

        private void InitFromFields()
        {
            _yaw = _targetYaw = overviewYaw;
            _pitch = _targetPitch = overviewPitch;
            _distance = _targetDistance = overviewDistance;
            _lookTarget = overviewFocus;
            RememberFields();
        }

        private void RememberFields()
        {
            _seenOverviewFocus = overviewFocus;
            _seenOverviewYaw = overviewYaw;
            _seenOverviewPitch = overviewPitch;
            _seenOverviewDistance = overviewDistance;
        }

        private bool FieldsChanged()
        {
            return overviewFocus != _seenOverviewFocus
                || !Mathf.Approximately(overviewYaw, _seenOverviewYaw)
                || !Mathf.Approximately(overviewPitch, _seenOverviewPitch)
                || !Mathf.Approximately(overviewDistance, _seenOverviewDistance);
        }

        /// <summary>编辑模式预览：直接按 overview 字段把相机 transform 摆到对应机位（与运行时 LateUpdate 的公式一致）。</summary>
        private void ApplyOverviewPreview()
        {
            _yaw = _targetYaw = overviewYaw;
            _pitch = _targetPitch = overviewPitch;
            _distance = _targetDistance = overviewDistance;
            _lookTarget = overviewFocus;
            ApplyCameraPose(overviewFocus, overviewYaw, overviewPitch, overviewDistance);
        }

        private void ApplyCameraPose(Vector3 focus, float yaw, float pitch, float distance)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * distance;
            pos.y = Mathf.Max(MinCameraHeight, pos.y);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
        }

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                // Play 中改字段：全景模式下立即把目标同步到字段（之后仍可拖拽临时改变，再改字段会再次同步）；
                // 爪尖/顶视字段在下次按 C 切换或 SetMode/重置时由 ApplyModePreset 读取生效。
                if (CurrentMode == CameraViewMode.Overview)
                {
                    _targetYaw = overviewYaw;
                    _targetPitch = overviewPitch;
                    _targetDistance = overviewDistance;
                    _lookTarget = overviewFocus;
                }
                RememberFields();
                return;
            }
            // 非 Play：改 Inspector 字段立刻在 Scene 视图预览相机机位。
            ApplyOverviewPreview();
            RememberFields();
        }

        private void SyncChangedFieldsInPlay()
        {
            if (!FieldsChanged()) return;
            RememberFields();
            if (CurrentMode == CameraViewMode.Overview)
            {
                _targetYaw = overviewYaw;
                _targetPitch = overviewPitch;
                _targetDistance = overviewDistance;
                _lookTarget = overviewFocus;
            }
        }

        public void SetInputLocked(bool locked)
        {
            _locked = locked;
            if (locked) _dragging = false;
        }

        /// <summary>trauma 0..1、fovKick 为相对基础FOV的短促偏移；只允许事件反馈，不替玩家转动镜头。</summary>
        public void AddCameraImpulse(float trauma, float fovKick = 0f)
        {
            _trauma = Mathf.Max(_trauma, Mathf.Clamp01(trauma));
            if (Mathf.Abs(fovKick) > Mathf.Abs(_fovKick)) _fovKick = fovKick;
        }

        public string GetModeLabel()
        {
            switch (CurrentMode)
            {
                case CameraViewMode.ClawFollow: return "爪尖";
                case CameraViewMode.TopDown: return "俯瞰";
                default: return "全景";
            }
        }

        public CameraViewMode CycleMode()
        {
            CurrentMode = (CameraViewMode)(((int)CurrentMode + 1) % 3);
            ApplyModePreset();
            return CurrentMode;
        }

        public void SetMode(CameraViewMode mode)
        {
            CurrentMode = mode;
            ApplyModePreset();
        }

        private void ApplyModePreset()
        {
            switch (CurrentMode)
            {
                case CameraViewMode.Overview:
                    _targetYaw = overviewYaw;
                    _targetPitch = overviewPitch;
                    _targetDistance = overviewDistance;
                    break;
                case CameraViewMode.ClawFollow:
                    _targetPitch = clawFollowPitch;
                    _targetDistance = clawFollowDistance;
                    break;
                case CameraViewMode.TopDown:
                    _targetPitch = topDownPitch;
                    _targetDistance = topDownDistance;
                    break;
            }
        }

        private void LateUpdate()
        {
            SyncChangedFieldsInPlay();
            if (!_locked)
            {
                if (Input.GetKeyDown(KeyCode.C))
                {
                    CycleMode();
                }

                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && !overUI)
                {
                    _dragging = true;
                    _lastMousePos = Input.mousePosition;
                }
                if (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1))
                {
                    _dragging = false;
                }

                if (_dragging)
                {
                    Vector3 delta = Input.mousePosition - _lastMousePos;
                    _lastMousePos = Input.mousePosition;
                    _targetYaw = Mathf.Clamp(_targetYaw + delta.x * 0.2f, -48f, 48f);
                    // 俯仰下限默认 28；若在 Inspector 把 overviewPitch 设得更小，则下限跟着降，保证默认机位不被打回。
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.18f, Mathf.Min(MinDragPitch, overviewPitch), MaxDragPitch);
                }

                if (!overUI)
                {
                    float scroll = Input.mouseScrollDelta.y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        _targetDistance = Mathf.Clamp(_targetDistance - scroll * 2f, 17f, 54f);
                    }
                }
            }

            Vector3 desiredFocus;
            if (CurrentMode == CameraViewMode.ClawFollow && crane != null)
            {
                Vector3 cp = crane.ClawWorldPosition;
                desiredFocus = new Vector3(cp.x, Mathf.Max(2.5f, cp.y * 0.55f - 1.3f), cp.z);
            }
            else if (CurrentMode == CameraViewMode.TopDown && crane != null)
            {
                Vector3 cp = crane.ClawWorldPosition;
                desiredFocus = new Vector3(cp.x, 3.5f, cp.z);
            }
            else
            {
                desiredFocus = overviewFocus;
            }

            // 指数阻尼与帧率无关；固定比例 Lerp 在30/144Hz会变成两种手感。
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, 1f - Mathf.Exp(-10f * dt));
            _pitch = Mathf.Lerp(_pitch, _targetPitch, 1f - Mathf.Exp(-10f * dt));
            _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-9f * dt));
            _lookTarget = Vector3.Lerp(_lookTarget, desiredFocus, 1f - Mathf.Exp(-7f * dt));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 basePosition = _lookTarget - rot * Vector3.forward * _distance;
            basePosition.y = Mathf.Max(MinCameraHeight, basePosition.y);

            // 事件反馈只叠加视觉偏移，使用不受暂停影响的实际时间衰减，最终精确回到玩家机位。
            _trauma = Mathf.Max(0f, _trauma - (2.4f + _trauma * 2.2f) * dt);
            _fovKick = Mathf.Lerp(_fovKick, 0f, 1f - Mathf.Exp(-8f * dt));
            if (_trauma < 0.001f) _trauma = 0f;
            if (Mathf.Abs(_fovKick) < 0.01f) _fovKick = 0f;
            float shake = _trauma * _trauma;
            float t = Time.unscaledTime * 44f;
            Vector3 localOffset = new Vector3(
                (Mathf.Sin(t * 1.7f) + Mathf.Sin(t * 2.9f + 0.7f) * 0.4f) * 1.15f,
                (Mathf.Sin(t * 2.3f + 1.1f) + Mathf.Sin(t * 3.1f + 0.3f) * 0.35f) * 0.75f,
                0f) * shake;
            float yawOffset = Mathf.Sin(t * 2.1f + 0.5f) * 1.05f * shake;
            float rollOffset = Mathf.Sin(t * 1.3f + 0.9f) * 0.75f * shake;

            transform.position = basePosition;
            transform.rotation = Quaternion.LookRotation(_lookTarget - basePosition, Vector3.up);
            transform.position += transform.rotation * localOffset;
            transform.rotation *= Quaternion.Euler(0f, yawOffset, rollOffset);
            if (_camera != null)
            {
                // 运行时取景：16:9 及更宽保持基准 FOV（用户 Main Camera 的 46 完全不变）；
                // 4:3 等更窄宽高比时按「保持 16:9 时的水平视野」扩大竖直 FOV（略加余量），让爪/落点环/标题不被裁出左右边缘。
                // 只改 Camera.fieldOfView（运行时），不改场景序列化的相机数值，不覆盖用户手调的机位字段/transform。
                float fov = _baseFov + _fovKick;
                if (narrowAspectCompensation && aspectReference > 0.01f && narrowAspectMaxFov > 1f)
                {
                    float aspect = _camera.aspect;
                    if (aspect > 0.05f && aspect < aspectReference - 0.001f)
                    {
                        float tanHalf = Mathf.Tan(_baseFov * 0.5f * Mathf.Deg2Rad) * (aspectReference / aspect) * Mathf.Max(1f, narrowAspectMargin);
                        float expanded = Mathf.Min(narrowAspectMaxFov, 2f * Mathf.Atan(tanHalf) * Mathf.Rad2Deg);
                        fov = expanded + _fovKick * (expanded / Mathf.Max(1f, _baseFov));
                    }
                }
                _camera.fieldOfView = Mathf.Clamp(fov, 10f, 120f);
            }
        }

        private void OnDisable()
        {
            _dragging = false;
            _trauma = 0f;
            _fovKick = 0f;
            if (_camera != null) _camera.fieldOfView = _baseFov;
        }
    }
}
