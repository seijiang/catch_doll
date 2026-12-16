using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    public enum DollShapeType { Bear, Bunny, Cat, Pig, Penguin }

    /// <summary>被动复合刚体。移动只来自重力和接触力，不参与选中、吸附或位置纠正。
    /// 高形态（tier 1/2）额外挂一个纯视觉的叠加光环子物体（无碰撞、无刚体、不参与物理），
    /// 由 PlushMeshFactory.GetAuraMesh + Resources/DollAura（BoutiqueGlow）渲染。</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlushDoll : MonoBehaviour
    {
        public int worldId = -1;
        public int tier;
        public int themeIndex;
        public string dollName;
        public float baseRadius = 0.62f;
        [HideInInspector] public Rigidbody rb;
        [HideInInspector] public SphereCollider mainCollider;
        [HideInInspector] public bool isGrabbed;
        [HideInInspector] public bool isCollected;
        public int ClawContactCount { get; private set; }
        public float LastClawContactTime { get; private set; } = -100f;
        private Renderer _bodyRenderer;
        private GameObject _crownObj;
        private GameObject _auraRoot;
        private static Material _auraMaterial;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            mainCollider = GetComponent<SphereCollider>();
        }

        public void InitMeta(int dollTier, int themeIdx, string displayName, float radius, Renderer bodyRenderer, GameObject crownObj)
        {
            tier = dollTier;
            themeIndex = themeIdx;
            dollName = displayName;
            baseRadius = radius;
            _bodyRenderer = bodyRenderer;
            _crownObj = crownObj;
            RebuildAura();
        }

        public void PromoteToTier(int newTier, Material bodyMat, Material bellyMat, GameObject crownPrefab)
        {
            if (newTier <= tier || isCollected) return;
            tier = newTier;
            dollName = newTier == 2 ? "绯红珍藏娃" : "鎏金珍藏娃";
            // 仅改变展示，不向满房刚体施加额外冲量。
            if (_bodyRenderer != null && bodyMat != null) _bodyRenderer.sharedMaterial = bodyMat;
            if (_crownObj != null) _crownObj.SetActive(true);
            RebuildAura();
        }

        /// <summary>按当前 tier 建立/更新叠加光环；只加渲染子物体，不触碰碰撞体、刚体与质量。</summary>
        private void RebuildAura()
        {
            if (_auraRoot != null)
            {
                if (Application.isPlaying) Destroy(_auraRoot); else DestroyImmediate(_auraRoot);
                _auraRoot = null;
            }
            if (tier <= 0 || _bodyRenderer == null) return;
            if (_auraMaterial == null) _auraMaterial = Resources.Load<Material>("DollAura");
            if (_auraMaterial == null) return;
            Mesh mesh = PlushMeshFactory.GetAuraMesh(tier);
            if (mesh == null) return;
            _auraRoot = new GameObject("高形态光环");
            _auraRoot.transform.SetParent(transform, false);
            _auraRoot.transform.localPosition = Vector3.zero;
            _auraRoot.transform.localRotation = Quaternion.identity;
            _auraRoot.transform.localScale = _bodyRenderer.transform.localScale;
            _auraRoot.AddComponent<MeshFilter>().sharedMesh = mesh;
            var auraRenderer = _auraRoot.AddComponent<MeshRenderer>();
            auraRenderer.sharedMaterial = _auraMaterial;
            auraRenderer.shadowCastingMode = ShadowCastingMode.Off;
            auraRenderer.receiveShadows = false;
            auraRenderer.lightProbeUsage = LightProbeUsage.Off;
            auraRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void Update()
        {
            if (_auraRoot == null) return;
            // 只做缓速旋转与呼吸缩放：每只按 worldId 错开相位，不写刚体/位置。
            float phase = (worldId & 63) * 0.37f;
            float t = Time.time;
            float spin = t * (tier == 2 ? 20f : 12f) + phase * 57f;
            _auraRoot.transform.localRotation = Quaternion.Euler(0f, 0f, spin);
            float pulse = 1f + Mathf.Sin(t * 2.0f + phase) * 0.03f;
            Vector3 baseScale = _bodyRenderer != null ? _bodyRenderer.transform.localScale : Vector3.one * (baseRadius / 0.5f);
            _auraRoot.transform.localScale = baseScale * pulse;
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.gameObject.layer != PhysicalClawRig.ClawLayer) return;
            LastClawContactTime = Time.time;
            ClawContactCount++;
        }
    }
}
