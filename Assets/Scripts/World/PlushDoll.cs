using UnityEngine;

namespace CatchDoll.World
{
    public enum DollShapeType { Bear, Bunny, Cat, Pig, Penguin }

    /// <summary>被动复合刚体。移动只来自重力和接触力，不参与选中、吸附或位置纠正。</summary>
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
        }

        public void PromoteToTier(int newTier, Material bodyMat, Material bellyMat, GameObject crownPrefab)
        {
            if (newTier <= tier || isCollected) return;
            tier = newTier;
            dollName = newTier == 2 ? "绯红珍藏娃" : "鎏金珍藏娃";
            // 仅改变展示，不向满房刚体施加额外冲量。
            if (_bodyRenderer != null && bodyMat != null) _bodyRenderer.sharedMaterial = bodyMat;
            if (_crownObj != null) _crownObj.SetActive(true);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.gameObject.layer != PhysicalClawRig.ClawLayer) return;
            LastClawContactTime = Time.time;
            ClawContactCount++;
        }
    }
}
