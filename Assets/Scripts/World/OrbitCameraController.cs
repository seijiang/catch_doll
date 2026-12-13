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
    /// </summary>
    public class OrbitCameraController : MonoBehaviour
    {
        public CraneController crane;
        public CameraViewMode CurrentMode { get; private set; } = CameraViewMode.Overview;

        private float _yaw = -14f;
        private float _pitch = 43f;
        private float _distance = 43f;

        private float _targetYaw = -14f;
        private float _targetPitch = 43f;
        private float _targetDistance = 43f;
        private Vector3 _lookTarget = new Vector3(0f, 4.5f, 0f);
        private bool _dragging;
        private Vector3 _lastMousePos;
        private bool _locked;

        public void SetInputLocked(bool locked)
        {
            _locked = locked;
            if (locked) _dragging = false;
        }

        public string GetModeLabel()
        {
            switch (CurrentMode)
            {
                case CameraViewMode.ClawFollow: return "爪尖特写";
                case CameraViewMode.TopDown: return "高空俯瞰";
                default: return "全景机位";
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
                    _targetYaw = -14f;
                    _targetPitch = 43f;
                    _targetDistance = 43f;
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
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.18f, 32f, 84f);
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
                desiredFocus = new Vector3(0.5f, 4.8f, -0.5f);
            }

            float dt = Time.unscaledDeltaTime;
            _yaw = Mathf.Lerp(_yaw, _targetYaw, dt * 8f);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, dt * 8f);
            _distance = Mathf.Lerp(_distance, _targetDistance, dt * 8f);
            _lookTarget = Vector3.Lerp(_lookTarget, desiredFocus, dt * 7f);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pos = _lookTarget - rot * Vector3.forward * _distance;
            pos.y = Mathf.Max(2.8f, pos.y);

            transform.position = pos;
            transform.LookAt(_lookTarget);
        }
    }
}
