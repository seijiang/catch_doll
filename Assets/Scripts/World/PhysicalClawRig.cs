using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 三瓣弧形爪：每瓣一个动态刚体，通过有限力弹簧铰链闭合。
    /// 悬挂使用受限位移/转动关节近似钢缆，不对娃娃添加关节或外部牵引力。
    /// </summary>
    public class PhysicalClawRig : MonoBehaviour
    {
        public const int ClawLayer = 8;
        public const int DollLayer = 9;
        public Rigidbody anchorBody;
        public Rigidbody hubBody;
        public HingeJoint[] fingers;
        public Transform cable;
        public float RigScale { get; private set; } = 1f;
        public bool IsClosed { get; private set; }
        public float AverageFingerAngle
        {
            get
            {
                if (fingers == null || fingers.Length == 0) return 0f;
                float sum = 0f;
                foreach (var finger in fingers) if (finger != null) sum += finger.angle;
                return sum / fingers.Length;
            }
        }
        private Material _metal, _dark, _gold, _rubber;
        private float _grip = 1f;

        /// <summary>按升级构建机械爪；fingerCount 由 clawSize 阶段决定（3/6/9瓣），grip 决定承托垫面积与弹簧扭矩。</summary>
        public void Build(Vector3 position, float scale, Material metal, Material dark, Material gold, Material rubber, int fingerCount = 3, float grip = 1f)
        {
            _metal = metal; _dark = dark; _gold = gold; _rubber = rubber;
            RigScale = Mathf.Clamp(scale, 0.9f, 1.85f);
            int fingerTotal = Mathf.Clamp(fingerCount, 3, 9);
            float buildGrip = Mathf.Clamp(grip, 1f, 3f);
            var anchor = new GameObject("钢缆运动锚点");
            anchor.transform.SetParent(transform, false);
            anchor.transform.position = position;
            anchorBody = anchor.AddComponent<Rigidbody>();
            anchorBody.isKinematic = true;
            anchorBody.interpolation = RigidbodyInterpolation.Interpolate;

            var hub = new GameObject("悬挂爪头");
            hub.layer = ClawLayer;
            hub.transform.SetParent(transform, false);
            hub.transform.position = position;
            hubBody = hub.AddComponent<Rigidbody>();
            hubBody.mass = 12f;
            hubBody.drag = 0.35f;
            hubBody.angularDrag = 2f;
            hubBody.interpolation = RigidbodyInterpolation.Interpolate;
            hubBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            hubBody.solverIterations = 16;
            hubBody.solverVelocityIterations = 8;
            hubBody.maxDepenetrationVelocity = 1.5f;
            var cap = hub.AddComponent<CapsuleCollider>();
            cap.radius = 0.5f * RigScale;
            cap.height = 0.9f * RigScale;
            var suspension = hub.AddComponent<ConfigurableJoint>();
            suspension.connectedBody = anchorBody;
            suspension.autoConfigureConnectedAnchor = false;
            suspension.anchor = Vector3.zero;
            suspension.connectedAnchor = Vector3.zero;
            suspension.xMotion = ConfigurableJointMotion.Limited;
            suspension.yMotion = ConfigurableJointMotion.Locked;
            suspension.zMotion = ConfigurableJointMotion.Limited;
            suspension.linearLimit = new SoftJointLimit { limit = 0.22f * RigScale };
            suspension.xDrive = suspension.zDrive = new JointDrive { positionSpring = 1800f, positionDamper = 140f, maximumForce = 2500f };
            suspension.angularXMotion = ConfigurableJointMotion.Limited;
            suspension.angularYMotion = ConfigurableJointMotion.Locked;
            suspension.angularZMotion = ConfigurableJointMotion.Limited;
            suspension.lowAngularXLimit = new SoftJointLimit { limit = -12f };
            suspension.highAngularXLimit = new SoftJointLimit { limit = 12f };
            suspension.angularZLimit = new SoftJointLimit { limit = 12f };
            suspension.rotationDriveMode = RotationDriveMode.XYAndZ;
            suspension.angularXDrive = suspension.angularYZDrive = new JointDrive { positionSpring = 180f, positionDamper = 35f, maximumForce = 300f };
            suspension.projectionMode = JointProjectionMode.PositionAndRotation;
            suspension.projectionDistance = 0.06f;
            suspension.projectionAngle = 8f;
            VisualPrimitive(hub.transform, "钛合金爪座", PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(1.22f, 0.32f, 1.22f), _metal);
            VisualPrimitive(hub.transform, "深色液压环", PrimitiveType.Cylinder, new Vector3(0, -0.23f, 0), new Vector3(1.35f, 0.12f, 1.35f), _dark);
            VisualPrimitive(hub.transform, "铜质缆索接头", PrimitiveType.Cylinder, new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.2f, 0.5f), _gold);

            var gripMaterial = new PhysicMaterial("爪尖橡胶")
            {
                staticFriction = 0.85f + 0.07f * (buildGrip - 1f), dynamicFriction = 0.72f + 0.07f * (buildGrip - 1f), bounciness = 0f,
                frictionCombine = PhysicMaterialCombine.Average,
                bounceCombine = PhysicMaterialCombine.Minimum
            };
            fingers = new HingeJoint[fingerTotal];
            var supportPads = new System.Collections.Generic.List<Collider>();
            var points = new[] { Vector3.zero, new Vector3(0.56f, -0.9f, 0), new Vector3(0.76f, -1.7f, 0), new Vector3(0.50f, -2.23f, 0), new Vector3(0.04f, -2.40f, 0) };
            for (int i = 0; i < fingers.Length; i++)
            {
                Quaternion yaw = Quaternion.Euler(0f, i * 360f / fingerTotal + 30f, 0f);
                var go = new GameObject("受力爪瓣_" + i);
                go.layer = ClawLayer;
                go.transform.SetParent(transform, false);
                Vector3 localAnchor = yaw * new Vector3(0.55f * RigScale, -0.22f * RigScale, 0);
                go.transform.position = position + localAnchor;
                go.transform.rotation = yaw;
                var body = go.AddComponent<Rigidbody>();
                body.mass = 0.9f * RigScale;
                body.drag = 0.15f;
                body.angularDrag = 0.4f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.solverIterations = 16;
                body.solverVelocityIterations = 8;
                body.maxDepenetrationVelocity = 1.5f;
                for (int p = 0; p < points.Length - 1; p++)
                {
                    Vector3 a = points[p] * RigScale, b = points[p + 1] * RigScale;
                    var link = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    link.name = "弧形爪指段_" + p;
                    link.layer = ClawLayer;
                    link.transform.SetParent(go.transform, false);
                    link.transform.localPosition = (a + b) * 0.5f;
                    link.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                    float width = (p >= 2 ? 0.28f : 0.19f) * RigScale;
                    link.transform.localScale = new Vector3(width, ((b - a).magnitude + width) * 0.5f, width);
                    link.GetComponent<Renderer>().sharedMaterial = p >= 2 ? _rubber : _metal;
                    link.GetComponent<Collider>().sharedMaterial = gripMaterial;
                }
                // 可见的橡胶承托面与BoxCollider一致，不使用隐藏托盘或娃娃约束。
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "防滑承托垫"; pad.layer = ClawLayer;
                pad.transform.SetParent(go.transform, false);
                pad.transform.localPosition = new Vector3(0.16f, -2.38f, 0) * RigScale;
                pad.transform.localRotation = Quaternion.Euler(0, 0, 20);
                float padWidth = Mathf.Lerp(0.32f, 0.7f, Mathf.InverseLerp(1f, 1.84f, RigScale));
                padWidth *= Mathf.Lerp(1f, 1.32f, Mathf.InverseLerp(1f, 3f, buildGrip));
                pad.transform.localScale = new Vector3(0.65f, 0.14f, padWidth) * RigScale;
                pad.GetComponent<Renderer>().sharedMaterial = _rubber;
                pad.GetComponent<Collider>().sharedMaterial = gripMaterial;
                supportPads.Add(pad.GetComponent<Collider>());
                var joint = go.AddComponent<HingeJoint>();
                joint.connectedBody = hubBody;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = localAnchor;
                joint.axis = Vector3.forward;
                joint.useLimits = true;
                joint.limits = new JointLimits { min = -18f, max = 30f, bounciness = 0f, contactDistance = 1f };
                joint.enableCollision = false;
                joint.useSpring = true;
                joint.spring = new JointSpring { spring = 100f, damper = 9f, targetPosition = 26f };
                fingers[i] = joint;
            }
            // 机械装配自身不互相挤压，仍与世界和娃娃产生正常接触。
            var ownColliders = GetComponentsInChildren<Collider>();
            for (int a = 0; a < ownColliders.Length; a++)
                for (int b = a + 1; b < ownColliders.Length; b++)
                    Physics.IgnoreCollision(ownColliders[a], ownColliders[b]);
            // 3/6 瓣中小尺寸保留承托垫相碰，空爪不能把垫子互相穿过去来封死孔径。
            // 但 9 瓣或满级大爪（RigScale>1.62）时垫片在闭爪路径上会互相顶死（实测 9 瓣/满级 6 瓣出现整轮 0 抓），
            // 此时仅让垫片彼此不碰撞；垫片与娃娃、外界的碰撞仍完全保留，抓取只数仍由接触/承托/滑落决定。
            if (fingerTotal <= 6 && RigScale <= 1.62f)
                for (int a = 0; a < supportPads.Count; a++)
                    for (int b = a + 1; b < supportPads.Count; b++) Physics.IgnoreCollision(supportPads[a], supportPads[b], false);
            SetClosed(false, 1f);
        }

        private void VisualPrimitive(Transform parent, string name, PrimitiveType primitive, Vector3 pos, Vector3 size, Material mat)
        {
            var part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.layer = ClawLayer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos * RigScale;
            part.transform.localScale = size * RigScale;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
        }

        public void SetClosed(bool close, float grip)
        {
            IsClosed = close;
            _grip = Mathf.Clamp(grip, 1f, 3f);
            if (fingers == null) return;
            foreach (var finger in fingers)
            {
                if (finger == null) continue;
                finger.spring = new JointSpring
                {
                    spring = (close ? 100f * _grip : 80f) * RigScale * RigScale,
                    damper = 12f * RigScale,
                    targetPosition = close ? -8f : 26f
                };
                finger.useSpring = true;
                finger.GetComponent<Rigidbody>().WakeUp();
            }
        }

        public void MoveAnchor(Vector3 position)
        {
            if (anchorBody != null) anchorBody.MovePosition(position);
        }

        public void DisposeRig()
        {
            // 升级只在空闲时重建机械装配，绝不移动任何娃娃。
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        }
    }
}
