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
    /// 机位自身只做帧率无关的平滑；夹紧/入仓等事件通过短促冲量叠加，衰减后回到玩家留下的机位。
    /// </summary>
    public class OrbitCameraController : MonoBehaviour
    {
        public CraneController crane;
        public CameraViewMode CurrentMode { get; private set; } = CameraViewMode.Overview;

        // 默认全景（俯瞰抓取）机位：略微下俯并后拉，让玻璃前的操控台/操作员和摇杆按钮也能进入画面底部；
        // 娃娃堆与金库招牌仍保持在画面主体。焦点向右偏一点，使操控台落在画面左下（避开抓取 HUD 底部中央的下爪按钮）。
        // v7 按要求把默认机位整体下移一点：pitch 35→32、focusY 4.8→4.4、distance 47→45 → 相机高度约 31.8m→28.2m，更平视；
        // 招牌/金额/锁轮/娃娃堆/左下操作员/操控台仍全部可见（标题仍在顶栏下方约 0.19 NDC，操作员仍在左下空档）。
        // 场景初始 Main Camera 由 GiantDollSceneBuilder 读取这组常量同步生成。
        public static readonly Vector3 OverviewFocus = new Vector3(4.5f, 4.4f, -0.5f);
        public const float OverviewYaw = -14f, OverviewPitch = 32f, OverviewDistance = 45f;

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

        public float Trauma => _trauma;
        public float FovKick => _fovKick;
        public float CurrentFov => _camera != null ? _camera.fieldOfView : _baseFov;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null) _baseFov = _camera.fieldOfView;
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
                    _targetYaw = OverviewYaw;
                    _targetPitch = OverviewPitch;
                    _targetDistance = OverviewDistance;
                    break;
                case CameraViewMode.ClawFollow:
                    _targetPitch = 48f;
                    _targetDistance = 26f;
                    break;
                case CameraViewMode.TopDown:
                    _targetPitch = 82f;
                    _targetDistance = 31f;
                    break;
            }
        }

        private void LateUpdate()
        {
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
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.18f, 28f, 84f);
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
                desiredFocus = OverviewFocus;
            }

            // 指数阻尼与帧率无关；固定比例 Lerp 在30/144Hz会变成两种手感。
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, 1f - Mathf.Exp(-10f * dt));
            _pitch = Mathf.Lerp(_pitch, _targetPitch, 1f - Mathf.Exp(-10f * dt));
            _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-9f * dt));
            _lookTarget = Vector3.Lerp(_lookTarget, desiredFocus, 1f - Mathf.Exp(-7f * dt));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 basePosition = _lookTarget - rot * Vector3.forward * _distance;
            basePosition.y = Mathf.Max(2.8f, basePosition.y);

            // 事件反馈只叠加视觉偏移，使用不受暂停影响的实际时间衰减，最终精确回到玩家机位。
            _trauma = Mathf.Max(0f, _trauma - (2.4f + _trauma * 2.2f) * dt);
            _fovKick = Mathf.Lerp(_fovKick, 0f, 1f - Mathf.Exp(-8f * dt));
            if (_trauma < 0.001f) _trauma = 0f;
            if (Mathf.Abs(_fovKick) < 0.01f) _fovKick = 0f;
            float shake = _trauma * _trauma;
            float t = Time.unscaledTime * 44f;
            Vector3 localOffset = new Vector3(
                (Mathf.Sin(t * 1.7f) + Mathf.Sin(t * 2.9f + 0.7f) * 0.4f) * 0.9f,
                (Mathf.Sin(t * 2.3f + 1.1f) + Mathf.Sin(t * 3.1f + 0.3f) * 0.35f) * 0.6f,
                0f) * shake;
            float yawOffset = Mathf.Sin(t * 2.1f + 0.5f) * 0.9f * shake;
            float rollOffset = Mathf.Sin(t * 1.3f + 0.9f) * 0.6f * shake;

            transform.position = basePosition;
            transform.rotation = Quaternion.LookRotation(_lookTarget - basePosition, Vector3.up);
            transform.position += transform.rotation * localOffset;
            transform.rotation *= Quaternion.Euler(0f, yawOffset, rollOffset);
            if (_camera != null) _camera.fieldOfView = _baseFov + _fovKick;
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
