using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 玻璃前黄铜操控台：摇杆/大按钮与站立操作员的简化动画。
    /// 抓娃娃（俯瞰）时由 Lead 调 SetOperate(true) 显示操作员；本组件自行读取 WASD 轴与抓取状态驱动摇杆/按钮/手臂，
    /// 不需要 Lead 传输入。Time.timeScale<=0（暂停）时冻结姿态，不读输入。
    /// </summary>
    public class ConsoleOperatorController : MonoBehaviour
    {
        [Header("引用")]
        public FirstPersonPlayerController player;
        public CraneController crane;
        public Transform joystickPivot;
        public Transform buttonCap;
        public Transform operatorRoot;
        public Transform operatorBody;
        public Transform joystickArm;
        public Transform buttonArm;
        public Renderer buttonRenderer;
        public Material buttonIdleMaterial;
        public Material buttonPressedMaterial;

        [Header("动画参数")]
        public float joystickTilt = 18f;
        public float buttonTravel = 0.035f;
        public float armTilt = 7f;
        public float armPressTravel = 0.05f;
        public float buttonHold = 0.22f;

        public bool IsOperating { get; private set; }
        public Transform OperatorRoot => operatorRoot != null ? operatorRoot : transform;
        public Vector2 JoystickInput => _input;
        public bool ButtonPressed => _press > 0.5f;

        private Quaternion _joystickRest = Quaternion.identity;
        private Vector3 _buttonCapRest;
        private Quaternion _joystickArmRestRot = Quaternion.identity;
        private Quaternion _buttonArmRestRot = Quaternion.identity;
        private Vector3 _buttonArmRestPos;
        private Vector3 _bodyRestPos;
        private Vector2 _input;
        private float _press;
        private float _pressTimer;
        private bool _hasButtonCapRest;

        private void Awake()
        {
            if (player == null) player = FindObjectOfType<FirstPersonPlayerController>();
            if (crane == null) crane = FindObjectOfType<CraneController>();
            if (joystickPivot != null) _joystickRest = joystickPivot.localRotation;
            if (buttonCap != null) { _buttonCapRest = buttonCap.localPosition; _hasButtonCapRest = true; }
            if (joystickArm != null) _joystickArmRestRot = joystickArm.localRotation;
            if (buttonArm != null) { _buttonArmRestRot = buttonArm.localRotation; _buttonArmRestPos = buttonArm.localPosition; }
            if (operatorBody != null) _bodyRestPos = operatorBody.localPosition;
            if (operatorRoot != null) operatorRoot.gameObject.SetActive(false);
            IsOperating = false;
        }

        /// <summary>进入/退出抓取模式时由 Lead 调用；true 时在操控台后显示操作员并开始摇杆/按钮动画。</summary>
        public void SetOperate(bool operate)
        {
            IsOperating = operate;
            if (operatorRoot != null && operatorRoot.gameObject != null && operatorRoot.gameObject.activeSelf != operate)
                operatorRoot.gameObject.SetActive(operate);
            if (!operate)
            {
                _input = Vector2.zero;
                _press = 0f;
                _pressTimer = 0f;
            }
        }

        private void Update()
        {
            bool inputAllowed = IsOperating && Time.timeScale > 0f;
            Vector2 targetInput = Vector2.zero;
            bool targetPressed = false;
            float dt = Mathf.Max(0f, Time.deltaTime);

            if (inputAllowed)
            {
                targetInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (targetInput.sqrMagnitude > 1f) targetInput.Normalize();
                // 空格按下：短暂按下反馈；下爪/收爪/回收等非 Idle 状态持续按住。
                if (Input.GetKeyDown(KeyCode.Space)) _pressTimer = buttonHold;
                if (_pressTimer > 0f) _pressTimer = Mathf.Max(0f, _pressTimer - dt);
                targetPressed = _pressTimer > 0f || (crane != null && crane.CurrentState != CraneState.Idle);
            }
            else
            {
                _pressTimer = 0f;
            }

            float k = 1f - Mathf.Exp(-16f * dt);
            _input = Vector2.Lerp(_input, targetInput, k);
            _press = Mathf.Lerp(_press, targetPressed ? 1f : 0f, 1f - Mathf.Exp(-24f * dt));
            if (Mathf.Abs(_input.x) < 0.001f) _input.x = 0f;
            if (Mathf.Abs(_input.y) < 0.001f) _input.y = 0f;
            if (_press < 0.002f) _press = 0f;
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (joystickPivot != null)
            {
                // 前后推杆绕 X、左右拨杆绕 Z；与 CraneController 的相机水平轴方向一致（W 向玻璃/前方）。
                joystickPivot.localRotation = _joystickRest * Quaternion.Euler(_input.y * joystickTilt, 0f, -_input.x * joystickTilt);
            }
            if (buttonCap != null && _hasButtonCapRest)
            {
                buttonCap.localPosition = _buttonCapRest + Vector3.down * (buttonTravel * _press);
            }
            if (buttonRenderer != null)
            {
                Material want = _press > 0.5f ? buttonPressedMaterial : buttonIdleMaterial;
                if (want != null && buttonRenderer.sharedMaterial != want) buttonRenderer.sharedMaterial = want;
            }
            if (operatorRoot == null || !operatorRoot.gameObject.activeSelf) return;

            if (operatorBody != null)
            {
                // 轻微呼吸/重心晃动，让简化人形在抓取时有生气。
                float sway = Mathf.Sin(Time.time * 1.7f) * 0.012f;
                float swayX = Mathf.Sin(Time.time * 0.9f) * 0.008f + _input.x * 0.02f;
                operatorBody.localPosition = _bodyRestPos + new Vector3(swayX, sway * 0.5f, _input.y * 0.03f);
                operatorBody.localRotation = Quaternion.Euler(_input.y * 3.5f, 0f, -_input.x * 3.5f);
            }
            if (joystickArm != null)
            {
                joystickArm.localRotation = _joystickArmRestRot * Quaternion.Euler(_input.y * armTilt, 0f, -_input.x * armTilt * 1.2f);
            }
            if (buttonArm != null)
            {
                buttonArm.localRotation = _buttonArmRestRot * Quaternion.Euler(armTilt * _press, 0f, 0f);
                buttonArm.localPosition = _buttonArmRestPos + Vector3.down * (armPressTravel * _press);
            }
        }
    }
}
