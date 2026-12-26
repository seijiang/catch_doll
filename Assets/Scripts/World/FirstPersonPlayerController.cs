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

        [Header("手臂 待机微动")]
        [Tooltip("待机时手臂轻微呼吸 + 手指松弛微动（纯视觉，不影响输入/玩法/姿态插值）。")]
        public bool armIdleMotion = true;
        public float armIdleBreath = 0.0045f;
        public float armIdleTilt = 1.7f;

        [Header("操控台落手（自由区靠近时；由构建器赋值，可留空）")]
        [Tooltip("左：摇杆枢轴（取子节点“摇杆球头”）；右：按钮盖。走近操控台且面向它时，双手沿摇杆球/按钮的视线对齐：左手 Grip 包住摇杆球、右手 Press 压按钮。")]
        public Transform consoleJoystick;
        public Transform consoleButton;
        [Tooltip("屏幕对齐时摇杆球心/按钮顶面所在的相机前深度（米；不超过控件真实深度 → 手总在球/按钮前，不会反被遮住）。")]
        public float joystickHandDepth = 0.72f;
        public float buttonHandDepth = 0.74f;
        [Tooltip("只有真正走近操控台（摇杆球相机前深度 ≤ 此值）才完全握杆/按键；更远时保持默认的双手下角 Rest/Ready 姿态（避免手臂横在屏幕中部/悬空）。")]
        public float consoleGripFullDepth = 0.93f;
        [Tooltip("摇杆球相机前深度 ≥ 此值时完全不落手；两者之间平滑过渡（默认：玩家距操控台前沿约 0.34–0.55m 内才落手）。")]
        public float consoleGripFadeDepth = 1.08f;
        [Tooltip("面向操控台的夹角阈值（水平前向与指向操控台方向点积）：低于此值不落手。")]
        public float consoleGripFacingDot = 0.35f;
        [Tooltip("落手时手臂根相对相机局部的朝向（Euler）：左握摇杆（手从前下方向上包球、前臂落向左下角）、右按按钮（手指朝下压按钮、前臂落向右下角）。")]
        public Vector3 leftGripRotation = new Vector3(-42f, 8f, -6f);
        public Vector3 rightPressRotation = new Vector3(8f, -8f, 5f);
        [Tooltip("落点屏幕对齐的微调（相机局部，米；x 右 / y 上 / z 前）：把手的可见中心对准球心/按钮顶中心（±20px 内）。")]
        public Vector3 joystickGripOffset = new Vector3(0.014f, 0.002f, 0f);
        public Vector3 buttonPressOffset = new Vector3(0.007f, 0.004f, 0f);
        [Tooltip("按键时按钮下沉量（米）：0.003–0.004；离开操控台/接管后恢复。")]
        public float buttonPressSink = 0.004f;

        [Header("指姿（Rest 放松微屈 / Ready 准备微展 / Action：左=Grip 握杆、右=Press 按键）")]
        [Tooltip("构建器赋值：左手 [Rest, Ready, Grip] 三个指姿组；空则不做指姿切换。")]
        public Transform[] leftPoseGroups;
        [Tooltip("构建器赋值：右手 [Rest, Ready, Press] 三个指姿组。")]
        public Transform[] rightPoseGroups;
        [Tooltip("指姿切换过渡时长（秒）：手臂位置/朝向先平滑，指姿在过渡中点切换并带轻微收放。")]
        public float poseSwitchDuration = 0.12f;
        [Tooltip("待机时指姿组纵向微缩放幅度（手指慢伸/收，模拟慢张合；与横向/腕摆/前臂轻摆叠加；两帧间隔 0.3s 可读）。")]
        public float idleFingerStretch = 0.072f;
        [Tooltip("待机时指姿组横向微缩放幅度（手指轻微张开/并拢）。")]
        public float idleFingerSpread = 0.050f;
        [Tooltip("待机时前臂/手整体轻摆幅度（米；随手部上下浮动）。")]
        public float idleForearmBob = 0.007f;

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

        /// <summary>开场演出专用：躺在低处缓慢起身。只影响相机本地姿态，不改角色位置与碰撞。</summary>
        public void SetOpeningPose(bool active)
        {
            _openingPose = active;
            _openingProgress = 0f;
            if (armRoot != null) armRoot.gameObject.SetActive(!active);
            if (!active) ApplyPose();
        }

        public void SetOpeningProgress(float progress)
        {
            if (!_openingPose) return;
            _openingProgress = Mathf.Clamp01(progress);
        }

        /// <summary>
        /// 结尾动画专用镜头：从玩家当前位置平滑转向大门，并随开门逐渐推近门洞。
        /// 不改碰撞/门本体；结束时调用 EndEndingPose 恢复第一人称控制姿态。
        /// </summary>
        public void BeginEndingPose()
        {
            if (playerCamera == null) return;
            _endingPose = true;
            _endingProgress = 0f;
            _endingFromPos = transform.position;
            _endingToPos = new Vector3(gateInteractPoint.x, transform.position.y, gateInteractPoint.z + 1.05f);
            _endingFromYaw = _yaw;
            _endingFromCamLocal = playerCamera.transform.localPosition;
            _endingFromCamEuler = playerCamera.transform.localEulerAngles;
            _endingToCamLocal = _cameraRestLocal;
            _endingToCamEuler = new Vector3(0f, 0f, 0f);
            if (_controller != null) _controller.enabled = false;
            if (armRoot != null) armRoot.gameObject.SetActive(false);
            _controlEnabled = false;
            _planarVelocity = Vector3.zero; _strafe = 0f; _isMoving = false;
        }

        public void SetEndingProgress(float progress)
        {
            if (!_endingPose) return;
            _endingProgress = Mathf.Clamp01(progress);
        }

        public void EndEndingPose()
        {
            if (!_endingPose) return;
            _endingPose = false;
            _endingProgress = 0f;
            _yaw = 180f; _pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = _cameraRestLocal;
                playerCamera.transform.localRotation = Quaternion.identity;
            }
            if (armRoot != null) armRoot.gameObject.SetActive(true);
            if (_controller != null) _controller.enabled = true;
            IsNearConsole = ComputeNearConsole();
            IsNearGate = ComputeNearGate();
        }

        public bool EndingPoseActive => _endingPose;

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
        private bool _openingPose;
        private float _openingProgress;
        private bool _endingPose;
        private float _endingProgress;
        private Vector3 _endingFromPos, _endingToPos, _endingFromCamLocal, _endingFromCamEuler, _endingToCamLocal, _endingToCamEuler;
        private float _endingFromYaw;
        private Vector3 _cameraRestLocal;
        private Vector3 _armRestLocal;
        private Quaternion _armRestRot = Quaternion.identity;
        private Vector3 _leftArmBaseLocal;
        private Vector3 _rightArmBaseLocal;
        private Transform _joystickBall;
        // 指姿状态（左=0 / 右=1）：当前/目标指姿索引、切换计时、是否已在中点切换；待机手指微张合相位。
        private readonly int[] _poseCurrent = { -1, -1 };
        private readonly int[] _poseTarget = { 0, 0 };
        private readonly float[] _poseTimer = { 0f, 0f };
        private readonly bool[] _poseSwitched = { false, false };
        // 按钮下沉状态（仅自由区落手时临时下压 buttonCap 2–3mm；不改 ConsoleOperatorController）
        private Vector3 _buttonRestLocal;
        private bool _buttonRestCaptured;
        private float _buttonSinkT;
        private bool _buttonSunk;
        // 操控台落手自身平滑（0.08s 快速到位，不依赖起步较慢的 _interactBlend）；最近一次对齐目标位置。
        private float _consoleAlign;
        private Vector3 _lastAlignedL, _lastAlignedR;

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
            _joystickBall = consoleJoystick != null ? consoleJoystick.Find("摇杆球头") : null;
            if (consoleButton != null) { _buttonRestLocal = consoleButton.localPosition; _buttonRestCaptured = true; }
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
            if (_endingPose)
            {
                float p = Mathf.SmoothStep(0f, 1f, _endingProgress);
                // 镜头先快速转向大门，再在整个开门过程中持续缓慢推近。
                float yawP = 1f - Mathf.Pow(1f - _endingProgress, 2.8f);
                transform.position = Vector3.Lerp(_endingFromPos, _endingToPos, p);
                transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_endingFromYaw, 180f, yawP), 0f);
                if (playerCamera != null)
                {
                    playerCamera.transform.localPosition = Vector3.Lerp(_endingFromCamLocal, _endingToCamLocal, p);
                    playerCamera.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(_endingFromCamEuler), Quaternion.Euler(_endingToCamEuler), p);
                }
                return;
            }
            if (_openingPose)
            {
                if (playerCamera != null)
                {
                    float p = Mathf.SmoothStep(0f, 1f, _openingProgress);
                    Vector3 low = _cameraRestLocal + new Vector3(0f, -eyeHeight * 0.82f, -0.14f);
                    Quaternion lowRot = Quaternion.Euler(-24f, 0f, 58f);
                    playerCamera.transform.localPosition = Vector3.Lerp(low, _cameraRestLocal, p);
                    playerCamera.transform.localRotation = Quaternion.Slerp(lowRot, Quaternion.Euler(_pitch, 0f, 0f), p);
                }
                return;
            }
            if (playerCamera == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = 1f - Mathf.Exp(-16f * dt);
            float breathe = Mathf.Sin(Time.unscaledTime * 1.55f) * 0.006f;
            float bobY = Mathf.Sin(_bobPhase * 2f) * bobAmplitude * _bobWeight;
            float bobX = Mathf.Cos(_bobPhase) * bobAmplitude * 0.55f * _bobWeight;

            // 移动时镜头不再做横移倾斜（roll）与侧向摆动：用户反馈往左走出现向左下的小旋转，难受。
            // 只保留很轻的垂直步行起伏/呼吸；水平与滚转始终为 0，视角只由鼠标控制。
            Quaternion targetRot = Quaternion.Euler(_pitch, 0f, 0f);
            playerCamera.transform.localRotation = Quaternion.Slerp(playerCamera.transform.localRotation, targetRot, k);

            // 相机呼吸/步行起伏：只叠视觉偏移，不改变 CharacterController 位置。
            Vector3 camLocal = _cameraRestLocal + new Vector3(0f, bobY * 0.65f + breathe - _interactBlend * 0.018f, 0f);
            playerCamera.transform.localPosition = Vector3.Lerp(playerCamera.transform.localPosition, camLocal, k);

            // 第一人称手臂：走路反向轻摆 + 视角惯性 + 待机呼吸/腕部微摆 + 指姿（Rest/Ready/Grip/Press）+ 待机手指慢张合
            // + 走近操控台时沿摇杆球/按钮的射线对齐（左手 Grip 包住摇杆球、右手 Press 压按钮、按钮下沉 2–3mm）。
            if (armRoot != null)
            {
                float t = Time.unscaledTime;
                float idleBreath = armIdleMotion ? Mathf.Sin(t * 1.35f) : 0f;
                float idleSway = armIdleMotion ? Mathf.Sin(t * 0.92f + 0.6f) : 0f;
                Vector3 armTarget = _armRestLocal + new Vector3(
                    _lookSwayX + bobX * 0.35f + idleSway * 0.0016f,
                    -bobY * 0.55f + _lookSwayY + _interactBlend * 0.018f + idleBreath * armIdleBreath,
                    _interactBlend * 0.008f + idleBreath * 0.0012f);
                armRoot.localPosition = Vector3.Lerp(armRoot.localPosition, armTarget, k);
                Quaternion armRot = _armRestRot * Quaternion.Euler(
                    -_interactBlend * 3f - bobY * 30f,
                    _lookSwayX * 120f,
                    _strafe * 2.2f * _bobWeight + bobX * 40f);
                armRoot.localRotation = Quaternion.Slerp(armRoot.localRotation, armRot, k);

                // 操控台对齐权重（0=休闲锚点；1=双手沿摇杆球/按钮的视线对齐到操控台前；跟玩家与操控台距离无关，只看是否在操控台交互范围内且面向它）
                float align = Mathf.Clamp01(ComputeConsoleAlign(out Vector3 leftAligned, out Vector3 rightAligned));
                float rest = 1f - align;
                float armScale = Mathf.Lerp(armRestScale, 1f, align);
                float idleW = armIdleMotion ? rest : 0f;
                // 目标指姿：0=Rest 放松微屈，1=Ready 准备微展，2=Action（左 Grip 握杆 / 右 Press 按键）
                int wantPose = align > 0.55f ? 2 : (align > 0.15f ? 1 : 0);
                Quaternion leftGripRot = Quaternion.Euler(leftGripRotation);
                Quaternion rightPressRot = Quaternion.Euler(rightPressRotation);
                if (leftArm != null)
                {
                    Quaternion restRot = Quaternion.Euler(
                        Mathf.Sin(t * 1.35f + 0.95f) * armIdleTilt * idleW, 0f,
                        Mathf.Sin(t * 0.92f + 1.85f) * 1.6f * idleW);
                    // 待机前臂/手轻摆（上下浮动 + 轻微内外摆）：与指张合叠加，两帧间隔 0.3s 更可见（落手对齐时收敛为 0）
                    Vector3 restPos = _leftArmBaseLocal + leftArmRestOffset * rest
                        + new Vector3(Mathf.Sin(t * 1.35f + 1.25f) * idleForearmBob * 0.45f, Mathf.Sin(t * 1.35f + 0.95f) * idleForearmBob, 0f) * rest;
                    leftArm.localPosition = Vector3.Lerp(restPos, leftAligned, align);
                    leftArm.localRotation = Quaternion.Slerp(restRot, leftGripRot, align);
                    leftArm.localScale = new Vector3(armScale, armScale, armScale);
                }
                if (rightArm != null)
                {
                    Quaternion restRot = Quaternion.Euler(
                        Mathf.Sin(t * 1.35f + 0.35f) * armIdleTilt * idleW, 0f,
                        Mathf.Sin(t * 0.92f + 1.10f) * 1.6f * idleW);
                    Vector3 restPos = _rightArmBaseLocal + rightArmRestOffset * rest
                        + new Vector3(Mathf.Sin(t * 1.35f + 0.65f) * idleForearmBob * 0.45f, Mathf.Sin(t * 1.35f + 0.35f) * idleForearmBob, 0f) * rest;
                    rightArm.localPosition = Vector3.Lerp(restPos, rightAligned, align);
                    rightArm.localRotation = Quaternion.Slerp(restRot, rightPressRot, align);
                    rightArm.localScale = new Vector3(armScale, armScale, armScale);
                }
                // 指姿切换（左=0 / 右=1）：Rest↔Ready↔Action；过渡中带轻微收放，避免生硬瞬切
                UpdatePoseGroups(leftPoseGroups, 0, wantPose, t);
                UpdatePoseGroups(rightPoseGroups, 1, wantPose, t);
                // 右手按按钮时让按钮下沉 2–3mm（仅落手按压期间；离开/接管后恢复，不改操作员逻辑）
                UpdateConsoleButtonPress(wantPose == 2 && align > 0.55f);
            }
        }

        /// <summary>
        /// 操控台对齐权重与双手手臂根在相机局部空间的目标位置：把摇杆球心 / 按钮顶面放在相机前固定深度的同一视线上
        /// （深度不超过控件真实深度 → 手总在球/按钮前，不被反遮），再减去 Grip/Press 锚点 → 手臂根位置。
        /// 仅在操控台交互范围内（_interactBlend）、面向操控台、控件在镜头前时生效；否则返回 0（保持休闲锚点），不改输入/玩法。
        /// </summary>
        private float ComputeConsoleAlign(out Vector3 leftLocal, out Vector3 rightLocal)
        {
            leftLocal = Vector3.zero; rightLocal = Vector3.zero;
            float targetAlign = 0f;
            Vector3 joyPoint = Vector3.zero, btnPoint = Vector3.zero;
            if (playerCamera != null && playerCamera.gameObject.activeInHierarchy && consoleButton != null && (consoleJoystick != null || _joystickBall != null))
            {
                Transform cam = playerCamera.transform;
                Vector3 joyWorld = _joystickBall != null ? _joystickBall.position : consoleJoystick.position + Vector3.up * 0.40f;
                Vector3 btnWorld = consoleButton.position + Vector3.up * 0.035f;      // 按钮顶面
                Vector3 camPos = cam.position;
                Vector3 joyDir = cam.InverseTransformPoint(joyWorld);                 // 相机局部向量（x 右 / y 上 / z 前）
                Vector3 btnDir = cam.InverseTransformPoint(btnWorld);
                if (joyDir.z >= 0.30f && btnDir.z >= 0.30f)                           // 控件在身后/贴脸 → 不对齐
                {
                    Vector3 fwd = cam.forward; fwd.y = 0f; fwd.Normalize();
                    Vector3 toMid = (joyWorld + btnWorld) * 0.5f - camPos; toMid.y = 0f;
                    float facing = toMid.sqrMagnitude > 1e-4f ? Vector3.Dot(fwd, toMid.normalized) : 0f;
                    float facingW = Mathf.Clamp01((facing - consoleGripFacingDot) / 0.30f);
                    // 距离门控：只有真正贴近操控台（摇杆球在相机前 ≤ consoleGripFullDepth）才落手；更远时保持双手下角 Rest/Ready。
                    // 注意 Unity 的 Mathf.SmoothStep(a,b,t) 是在 a..b 之间插值（不是 GLSL 的 edge 0..1）；必须先用 InverseLerp 归一化再 SmoothStep，否则 joyDir.z > fade 时 depthW 会变成负数。
                    float depthT = Mathf.InverseLerp(consoleGripFullDepth, consoleGripFadeDepth, joyDir.z);
                    float depthW = 1f - Mathf.SmoothStep(0f, 1f, depthT);
                    targetAlign = facingW * depthW;
                    if (targetAlign > 0.001f)
                    {
                        // 屏幕对齐：同一视线、固定深度（不超过真实深度）→ 手始终覆盖/贴住摇杆球与按钮的屏幕位置；手大小稳定、手臂不从空中截断。
                        joyPoint = joyDir * (Mathf.Min(joystickHandDepth, joyDir.z) / joyDir.z) + joystickGripOffset;
                        btnPoint = btnDir * (Mathf.Min(buttonHandDepth, btnDir.z) / btnDir.z) + buttonPressOffset;
                    }
                }
            }
            // 自身快速平滑：不依赖 _interactBlend（0.29s 起步）；从「未落手」直接进入落手（如传送到台前）时瞬切到位，避免截图/首帧拍到半途；
            // 离开落手时仍平滑退回（0.065s 到位）。
            if (_consoleAlign < 0.05f && targetAlign > 0.5f) _consoleAlign = targetAlign;
            else _consoleAlign = Mathf.MoveTowards(_consoleAlign, targetAlign, Time.unscaledDeltaTime / 0.065f);
            if (_consoleAlign <= 0.0005f) return 0f;
            if (targetAlign > 0.001f)
            {
                Quaternion leftRot = Quaternion.Euler(leftGripRotation);
                Quaternion rightRot = Quaternion.Euler(rightPressRotation);
                _lastAlignedL = joyPoint - leftRot * FirstPersonHandMeshFactory.GripAnchorLocal(false);
                _lastAlignedR = btnPoint - rightRot * FirstPersonHandMeshFactory.PressAnchorLocal(true);
            }
            leftLocal = _lastAlignedL;
            rightLocal = _lastAlignedR;
            return _consoleAlign;
        }

        /// <summary>指姿切换 + 待机手指慢张合（纯视觉）：arm=0 左 / 1 右；wantPose：0 Rest、1 Ready、2 Action（左 Grip / 右 Press）。</summary>
        private void UpdatePoseGroups(Transform[] groups, int arm, int wantPose, float t)
        {
            if (groups == null || groups.Length == 0) return;
            wantPose = Mathf.Clamp(wantPose, 0, groups.Length - 1);
            float total = Mathf.Max(0.08f, poseSwitchDuration);
            if (_poseCurrent[arm] < 0)
            {
                _poseCurrent[arm] = wantPose; _poseTarget[arm] = wantPose; _poseTimer[arm] = 0f; _poseSwitched[arm] = true;
                SetActivePoseGroup(groups, _poseCurrent[arm]);
            }
            else if (wantPose != _poseTarget[arm])
            {
                _poseTarget[arm] = wantPose;
                _poseTimer[arm] = total;
                _poseSwitched[arm] = false;
            }
            float dip = 0f;
            if (_poseTimer[arm] > 0f)
            {
                _poseTimer[arm] = Mathf.Max(0f, _poseTimer[arm] - Time.unscaledDeltaTime);
                float p = 1f - _poseTimer[arm] / total;           // 0→1
                dip = Mathf.Sin(p * Mathf.PI) * 0.075f;           // 过渡中段轻微收拢（如手指收放的弹性）
                if (!_poseSwitched[arm] && p >= 0.5f) { _poseSwitched[arm] = true; _poseCurrent[arm] = _poseTarget[arm]; SetActivePoseGroup(groups, _poseCurrent[arm]); }
                if (_poseTimer[arm] <= 0f && _poseCurrent[arm] != _poseTarget[arm]) { _poseCurrent[arm] = _poseTarget[arm]; SetActivePoseGroup(groups, _poseCurrent[arm]); }
            }
            Transform cur = groups[Mathf.Clamp(_poseCurrent[arm], 0, groups.Length - 1)];
            if (cur == null) return;
            // 待机手指慢张合：仅非靠台（Rest/Ready）且开启待机微动时；纵向 0.060 / 横向 0.040 微缩放 + 腕部俯仰 1.8°/侧摆 1.1°；
            // 双频叠加（慢主频 2.05rad/s + 次频 4.30rad/s）→ 任意相位下两帧间隔 0.3s 都能看出指张合变化，整体仍像慢呼吸。
            float breathing = (armIdleMotion ? 1f : 0f) * (1f - Mathf.Clamp01(_consoleAlign)) * (_poseTarget[arm] <= 1 ? 1f : 0f);
            float phase = arm == 0 ? 0.0f : 0.9f;
            float b1 = 0.62f * Mathf.Sin(t * 2.05f + phase) + 0.38f * Mathf.Sin(t * 4.30f + phase * 1.7f + 0.8f);
            float b2 = 0.62f * Mathf.Sin(t * 2.05f + phase + 0.65f) + 0.38f * Mathf.Sin(t * 4.30f + phase * 1.7f + 1.9f);
            float sx = 1f + idleFingerSpread * b2 * breathing - dip * 0.5f;
            float sy = 1f - 0.35f * Mathf.Abs(dip);
            float sz = 1f + idleFingerStretch * b1 * breathing - dip;
            cur.localScale = new Vector3(sx, sy, sz);
            cur.localRotation = Quaternion.Euler(b1 * 1.8f * breathing, 0f, b2 * 1.1f * breathing);
        }

        private static void SetActivePoseGroup(Transform[] groups, int index)
        {
            for (int i = 0; i < groups.Length; i++)
                if (groups[i] != null) groups[i].gameObject.SetActive(i == index);
        }

        /// <summary>右手落手按压时让按钮盖下沉 2–3mm；离开操控台/接管操控台后恢复原位（不改 ConsoleOperatorController；其 Update 仍每帧写回自身逻辑）。</summary>
        private void UpdateConsoleButtonPress(bool pressing)
        {
            if (consoleButton == null) return;
            if (!_buttonRestCaptured) { _buttonRestLocal = consoleButton.localPosition; _buttonRestCaptured = true; }
            bool canPress = pressing && playerCamera != null && playerCamera.gameObject.activeInHierarchy;
            _buttonSinkT = Mathf.MoveTowards(_buttonSinkT, canPress ? 1f : 0f, Time.unscaledDeltaTime / 0.07f);
            if (_buttonSinkT > 0.001f)
            {
                consoleButton.localPosition = _buttonRestLocal + Vector3.down * (buttonPressSink * _buttonSinkT);
                _buttonSunk = true;
            }
            else if (_buttonSunk)
            {
                consoleButton.localPosition = _buttonRestLocal;
                _buttonSunk = false;
            }
        }
    }
}
