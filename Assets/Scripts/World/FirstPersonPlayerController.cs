using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 午夜玻璃珍品店·自由区第一人称控制：WASD + 鼠标视角、CharacterController 碰撞、简单手臂与摆动、
    /// 操控台邻近判定。只负责自由区内的移动/视角；模式切换、相机启用/禁用由 GameFlow（Lead）负责。
    /// 约定：SetControlEnabled(false) 时解锁并显示光标（manageCursor=true 时），暂停/菜单/抓取态必须调用。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonPlayerController : MonoBehaviour
    {
        [Header("引用")]
        public Camera playerCamera;
        public Transform armRoot;
        public Transform leftArm;
        public Transform rightArm;

        [Header("手臂 休闲/操作 姿态")]
        public float armRestScale = 0.82f;
        public Vector3 rightArmRestOffset = new Vector3(0.10f, -0.05f, 0f);
        public Vector3 leftArmRestOffset = new Vector3(-0.09f, -0.03f, 0.02f);

        [Header("视角")]
        public float lookSensitivity = 2.1f;
        public float minPitch = -72f;
        public float maxPitch = 76f;
        public float eyeHeight = 1.62f;
        public float eyeForward = 0.06f;
        public float startYaw = 0f;
        public float startPitch = -3f;
        public float fieldOfView = 68f;

        [Header("移动")]
        public float moveSpeed = 3.3f;
        public float acceleration = 22f;
        public float gravity = -20f;
        public float bobAmplitude = 0.032f;
        public float bobFrequency = 9.5f;
        public float armSway = 0.02f;

        [Header("操控台")]
        public Vector3 consoleInteractPoint = new Vector3(0f, 0f, -20f);
        public float consoleInteractRadius = 2.4f;

        [Header("大门")]
        [Tooltip("入口大门交互点（世界坐标）；玩家水平距离 ≤ gateInteractRadius 时 IsNearGate=true（GameFlow 用它在有钥匙时提示「F 用钥匙打开大门」）。")]
        public Vector3 gateInteractPoint = new Vector3(0f, 0f, -29.4f);
        [Tooltip("大门交互半径（米）。1.55：出生点距交互点 1.90m 不触发；需转身向门走约 0.35m 才进入判定，走到门口即可触发。")]
        public float gateInteractRadius = 1.55f;

        [Header("控制")]
        public bool manageCursor = true;
        public bool controlEnabledOnStart = false;

        /// <summary>玩家是否处于操控台可接管范围（Lead 用它在 HUD 显示「F 接管操控台」并响应 F）。</summary>
        public bool IsNearConsole { get; private set; }
        /// <summary>玩家是否处于入口大门交互范围（GameFlow 在有钥匙且未通关时显示「F 用钥匙打开大门」）。</summary>
        public bool IsNearGate { get; private set; }
        public bool ControlEnabled => _controlEnabled;
        public bool IsMoving => _isMoving;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public Camera PlayerCamera => playerCamera;

        private CharacterController _controller;
        private float _yaw;
        private float _pitch;
        private bool _controlEnabled;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _bobPhase;
        private float _bobWeight;
        private float _strafe;
        private float _interactBlend;
        private float _lookSwayX;
        private float _lookSwayY;
        private bool _isMoving;
        private Vector3 _cameraRestLocal;
        private Vector3 _armRestLocal;
        private Quaternion _armRestRot = Quaternion.identity;
        private Vector3 _leftArmBaseLocal;
        private Vector3 _rightArmBaseLocal;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
            if (armRoot == null)
            {
                Transform found = transform.Find("PlayerCamera/FirstPersonArms");
                if (found != null) armRoot = found;
            }
            _cameraRestLocal = playerCamera != null ? playerCamera.transform.localPosition : new Vector3(0f, eyeHeight, eyeForward);
            _armRestLocal = armRoot != null ? armRoot.localPosition : Vector3.zero;
            _armRestRot = armRoot != null ? armRoot.localRotation : Quaternion.identity;
            if (armRoot != null)
            {
                if (leftArm == null) { Transform t = armRoot.Find("LeftArm"); if (t != null) leftArm = t; }
                if (rightArm == null) { Transform t = armRoot.Find("RightArm"); if (t != null) rightArm = t; }
            }
            _leftArmBaseLocal = leftArm != null ? leftArm.localPosition : Vector3.zero;
            _rightArmBaseLocal = rightArm != null ? rightArm.localPosition : Vector3.zero;
            _yaw = startYaw;
            _pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
            _controlEnabled = false;
            ApplyPose();
            IsNearConsole = ComputeNearConsole();
            IsNearGate = ComputeNearGate();
            if (armRoot != null) armRoot.localPosition = _armRestLocal;
            if (controlEnabledOnStart) SetControlEnabled(true);
        }

        private void OnEnable()
        {
            if (_controlEnabled && manageCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            if (manageCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _isMoving = false;
        }

        /// <summary>启停第一人称操作；关闭时解锁并显示光标，且不读取任何键鼠输入。</summary>
        public void SetControlEnabled(bool enabled)
        {
            _controlEnabled = enabled;
            if (!enabled)
            {
                _planarVelocity = Vector3.zero;
                _strafe = 0f;
                _isMoving = false;
                _lookSwayX = 0f;
                _lookSwayY = 0f;
            }
            if (manageCursor)
            {
                Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !enabled;
            }
        }

        /// <summary>传送到自由区某处；position 为脚底附近的地面点（y 会额外留 0.06 余量防卡地），yaw 为朝向角（0=面向玻璃/操控台）。</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _bobPhase = 0f;
            _bobWeight = 0f;
            _strafe = 0f;
            _yaw = yaw;
            _pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
            if (_controller != null)
            {
                bool wasEnabled = _controller.enabled;
                _controller.enabled = false;
                transform.position = new Vector3(position.x, position.y + 0.06f, position.z);
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                _controller.enabled = wasEnabled;
            }
            else
            {
                transform.position = new Vector3(position.x, position.y + 0.06f, position.z);
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }
            ApplyPose();
            IsNearConsole = ComputeNearConsole();
            IsNearGate = ComputeNearGate();
        }

        private bool ComputeNearConsole()
        {
            Vector3 p = transform.position;
            float dx = p.x - consoleInteractPoint.x;
            float dz = p.z - consoleInteractPoint.z;
            if (Mathf.Abs(p.y - consoleInteractPoint.y) > 2.5f) return false;
            return dx * dx + dz * dz <= consoleInteractRadius * consoleInteractRadius;
        }

        private bool ComputeNearGate()
        {
            Vector3 p = transform.position;
            float dx = p.x - gateInteractPoint.x;
            float dz = p.z - gateInteractPoint.z;
            if (Mathf.Abs(p.y - gateInteractPoint.y) > 2.5f) return false;
            return dx * dx + dz * dz <= gateInteractRadius * gateInteractRadius;
        }

        private void ApplyPose()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = _cameraRestLocal;
                playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void Update()
        {
            // 暂停（timeScale<=0）或未启用控制时完全不读鼠标/键盘，只刷新操控台/大门邻近状态。
            IsNearConsole = ComputeNearConsole();
            IsNearGate = ComputeNearGate();
            if (Time.timeScale <= 0f || !_controlEnabled)
            {
                _strafe = 0f;
                _isMoving = false;
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            // 鼠标视角：只转 yaw/pitch，不旋转滚转。
            float mx = Input.GetAxisRaw("Mouse X");
            float my = Input.GetAxisRaw("Mouse Y");
            _yaw += mx * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch - my * lookSensitivity, minPitch, maxPitch);
            if (_yaw > 360f) _yaw -= 360f; else if (_yaw < -360f) _yaw += 360f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _lookSwayX = Mathf.Lerp(_lookSwayX, Mathf.Clamp(-mx * 0.0022f, -0.02f, 0.02f), 1f - Mathf.Exp(-10f * dt));
            _lookSwayY = Mathf.Lerp(_lookSwayY, Mathf.Clamp(my * 0.0018f, -0.015f, 0.015f), 1f - Mathf.Exp(-10f * dt));

            // WASD 移动：沿当前朝向水平移动；空中不加速度控制，落地后恢复。
            float ix = Input.GetAxisRaw("Horizontal");
            float iy = Input.GetAxisRaw("Vertical");
            Vector3 input = new Vector3(ix, 0f, iy);
            if (input.sqrMagnitude > 1f) input.Normalize();
            _strafe = Mathf.Lerp(_strafe, input.x, 1f - Mathf.Exp(-10f * dt));
            Vector3 wish = (transform.right * input.x + transform.forward * input.z) * moveSpeed;
            Vector3 planar = new Vector3(_planarVelocity.x, 0f, _planarVelocity.z);
            planar = Vector3.MoveTowards(planar, wish, acceleration * dt);
            _planarVelocity = planar;
            _isMoving = planar.sqrMagnitude > 0.04f;

            if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += gravity * dt;
            Vector3 motion = planar + Vector3.up * _verticalVelocity;
            _controller.Move(motion * dt);

            // 步频与操控台交互权重。
            float speedRatio = Mathf.Clamp01(planar.magnitude / Mathf.Max(0.01f, moveSpeed));
            _bobWeight = Mathf.MoveTowards(_bobWeight, _isMoving && _controller.isGrounded ? 1f : 0f, dt * 5.5f);
            if (_isMoving && _controller.isGrounded) _bobPhase += dt * bobFrequency * Mathf.Lerp(0.65f, 1f, speedRatio);
            _interactBlend = Mathf.MoveTowards(_interactBlend, IsNearConsole ? 1f : 0f, dt * 3.5f);
        }

        private void LateUpdate()
        {
            if (playerCamera == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = 1f - Mathf.Exp(-16f * dt);
            float breathe = Mathf.Sin(Time.unscaledTime * 1.55f) * 0.006f;
            float bobY = Mathf.Sin(_bobPhase * 2f) * bobAmplitude * _bobWeight;
            float bobX = Mathf.Cos(_bobPhase) * bobAmplitude * 0.55f * _bobWeight;

            float roll = -_strafe * 0.9f * _bobWeight;
            Quaternion targetRot = Quaternion.Euler(_pitch, 0f, roll);
            playerCamera.transform.localRotation = Quaternion.Slerp(playerCamera.transform.localRotation, targetRot, k);

            // 相机呼吸/步行起伏：只叠视觉偏移，不改变 CharacterController 位置。
            Vector3 camLocal = _cameraRestLocal + new Vector3(bobX * 0.55f, bobY + breathe - _interactBlend * 0.018f, 0f);
            playerCamera.transform.localPosition = Vector3.Lerp(playerCamera.transform.localPosition, camLocal, k);

            // 第一人称手臂：走路反向轻摆 + 视角惯性 + 靠近操控台时微微前伸抬起。
            if (armRoot != null)
            {
                Vector3 armTarget = _armRestLocal + new Vector3(
                    _lookSwayX + bobX * 0.35f,
                    -bobY * 0.55f + _lookSwayY + _interactBlend * 0.035f,
                    _interactBlend * 0.015f);
                armRoot.localPosition = Vector3.Lerp(armRoot.localPosition, armTarget, k);
                Quaternion armRot = _armRestRot * Quaternion.Euler(
                    -_interactBlend * 6f - bobY * 30f,
                    _lookSwayX * 120f,
                    _strafe * 2.2f * _bobWeight + bobX * 40f);
                armRoot.localRotation = Quaternion.Slerp(armRoot.localRotation, armRot, k);

                // 休闲时双臂收小并收到画面两侧下角；靠近操控台时回到「手扶摇杆/按钮」的构图。
                float rest = 1f - _interactBlend;
                float armScale = Mathf.Lerp(armRestScale, 1f, _interactBlend);
                if (rightArm != null)
                {
                    rightArm.localPosition = _rightArmBaseLocal + rightArmRestOffset * rest;
                    rightArm.localScale = new Vector3(armScale, armScale, armScale);
                }
                if (leftArm != null)
                {
                    leftArm.localPosition = _leftArmBaseLocal + leftArmRestOffset * rest;
                    leftArm.localScale = new Vector3(armScale, armScale, armScale);
                }
            }
        }
    }
}
