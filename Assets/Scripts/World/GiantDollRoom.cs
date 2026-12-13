using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.World
{
    /// <summary>有限存量娃娃堆。初始按间距排布后经物理沉降；不在游玩过程中补货。</summary>
    public class GiantDollRoom : MonoBehaviour
    {
        public const float RoomWidth = 42f, RoomDepth = 34f, RoomHeight = 22f, RailY = 19.6f;
        public static readonly Vector3 ChuteCenter = new Vector3(-15.5f, 0f, -11.5f);
        public const float ChuteWidth = 7.4f, ChuteDepth = 7.4f, ChuteRimHeight = 2.6f;
        public int targetDollCount = 1800;
        public float dollBaseRadius = 0.62f;
        public Transform dollContainer, vaultDoorLeft, vaultDoorRight;
        public Light vaultGlowLight;
        public readonly List<PlushDoll> ActiveDolls = new List<PlushDoll>(2000);
        public bool IsSettling { get; private set; }
        public float SettlingProgress { get; private set; }
        public int CollectedCount { get; private set; }
        private const string WorldSaveKey = "BigCatchDoll_PhysicalWorld_v2";
        private readonly HashSet<int> _removedIds = new HashSet<int>();
        private int _loadedCaught;
        private bool _started, _vaultOpened;
        private float _vaultAnim;
        private Material _fabricMaterial;
        private PhysicMaterial _plushMaterial;
        private Coroutine _settleRoutine;
        private bool _manualSimulation;
        private static readonly string[] Names = { "莓果小熊", "晴空长耳兔", "抹茶猫", "芋泥小猪", "蜂蜜小熊", "薄荷企鹅", "蜜桃长耳兔", "星夜猫" };

        public const string DollReceiptPrefix = "pile_713063_v2_";
        private List<DollBlessingSave> _blessingSaves = new List<DollBlessingSave>();
        private readonly Dictionary<int, int> _blessingTiers = new Dictionary<int, int>();

        public void PrepareWorld(int savedCaught, IEnumerable<string> settledIds = null, List<DollBlessingSave> blessings = null)
        {
            _loadedCaught = Mathf.Clamp(savedCaught, 0, targetDollCount);
            var previous = new List<int>();
            foreach (string text in PlayerPrefs.GetString(WorldSaveKey, "").Split(','))
                if (int.TryParse(text, out int id) && id >= 0 && id < targetDollCount) previous.Add(id);
            _removedIds.Clear();
            // 主存档中的已结算凭据才是权威：崩溃在移除娃娃与入库之间时，不能白白损失娃娃。
            if (settledIds != null)
                foreach (string receipt in settledIds)
                    if (receipt != null && receipt.StartsWith(DollReceiptPrefix, System.StringComparison.Ordinal) &&
                        int.TryParse(receipt.Substring(DollReceiptPrefix.Length), out int id) && id >= 0 && id < targetDollCount) _removedIds.Add(id);
            _loadedCaught = Mathf.Max(_loadedCaught, _removedIds.Count);
            // 没有稳定凭据的旧档只能保留等量有限余量；新档不会采用未结算的额外移除记录。
            foreach (int id in previous) { if (_removedIds.Count >= _loadedCaught) break; _removedIds.Add(id); }
            for (int i = 0; _removedIds.Count < _loadedCaught; i++) _removedIds.Add(i);
            if (_removedIds.Count == 0) PlayerPrefs.DeleteKey(WorldSaveKey);
            else PlayerPrefs.SetString(WorldSaveKey, string.Join(",", _removedIds));
            _blessingSaves = blessings ?? new List<DollBlessingSave>();
            _blessingTiers.Clear();
            foreach (var blessing in _blessingSaves)
                if (blessing != null && blessing.worldId >= 0 && blessing.worldId < targetDollCount)
                {
                    _blessingTiers.TryGetValue(blessing.worldId, out int prior);
                    _blessingTiers[blessing.worldId] = Mathf.Max(prior, blessing.tier);
                }
        }

        private void Awake() { EnsureAssets(); }
        private void Start()
        {
            _started = true;
            if (ActiveDolls.Count == 0) GeneratePile(false);
        }
        private void OnDisable()
        {
            if (_manualSimulation) { Physics.simulationMode = SimulationMode.FixedUpdate; _manualSimulation = false; }
        }
        private void Update()
        {
            if (!_vaultOpened || _vaultAnim >= 1f) return;
            _vaultAnim = Mathf.Min(1f, _vaultAnim + Time.deltaTime * 0.35f);
            ApplyVaultPose();
        }
        public void RestoreVaultState(bool opened)
        {
            _vaultOpened = opened; _vaultAnim = opened ? 1f : 0f;
            ApplyVaultPose();
        }
        private void ApplyVaultPose()
        {
            float ease = 1f - Mathf.Pow(1f - _vaultAnim, 3f);
            if (vaultDoorLeft != null) { var p = vaultDoorLeft.localPosition; p.x = Mathf.Lerp(-3.1f, -8.8f, ease); vaultDoorLeft.localPosition = p; }
            if (vaultDoorRight != null) { var p = vaultDoorRight.localPosition; p.x = Mathf.Lerp(3.1f, 8.8f, ease); vaultDoorRight.localPosition = p; }
            if (vaultGlowLight != null) vaultGlowLight.intensity = Mathf.Lerp(1.5f, 5f, ease);
        }
        public void OpenVaultDoor() { _vaultOpened = true; }

        private void EnsureAssets()
        {
            if (_fabricMaterial != null) return;
            _fabricMaterial = new Material(Shader.Find("CatchDoll/PlushFabric")) { name = "共用哑光绒面", enableInstancing = true };
            _plushMaterial = new PhysicMaterial("低弹性织物")
            {
                dynamicFriction = 0.64f, staticFriction = 0.76f, bounciness = 0.005f,
                frictionCombine = PhysicMaterialCombine.Average, bounceCombine = PhysicMaterialCombine.Minimum
            };
            if (dollContainer == null)
            {
                var go = new GameObject("有限存量娃娃堆"); go.transform.SetParent(transform, false); dollContainer = go.transform;
            }
        }

        /// <summary>仅用于用户确认重开；正常抓取与读档从不调用此方法补货。</summary>
        public void SpawnInitialSandpile()
        {
            _removedIds.Clear(); _loadedCaught = 0;
            _blessingSaves.Clear(); _blessingTiers.Clear();
            RestoreVaultState(false);
            PlayerPrefs.DeleteKey(WorldSaveKey);
            GeneratePile(true);
        }

        private void GeneratePile(bool reset)
        {
            EnsureAssets();
            if (_settleRoutine != null) StopCoroutine(_settleRoutine);
            if (_manualSimulation) { Physics.simulationMode = SimulationMode.FixedUpdate; _manualSimulation = false; }
            ClearAllDolls();
            CollectedCount = reset ? 0 : _removedIds.Count;
            var oldRandom = Random.state;
            Random.InitState(713063);
            int id = 0;
            for (int layer = 0; layer < 12 && id < targetDollCount; layer++)
            {
                float spread = layer < 3 ? 1.5f : Mathf.Max(0.2f, 1.03f - (layer - 3) * 0.11f);
                for (int z = -7; z <= 7 && id < targetDollCount; z++)
                    for (int x = -12; x <= 12 && id < targetDollCount; x++)
                    {
                        float px = x * 1.55f + (layer % 2) * 0.35f;
                        float pz = z * 2.12f + (layer % 2) * 0.25f;
                        float nx = (px - 2f) / 19f, nz = (pz - 1f) / 15f;
                        if (layer >= 3 && nx * nx + nz * nz > spread * spread) continue;
                        if (IsInsideChuteExclusion(px, pz, 1.5f)) continue;
                        float radius = dollBaseRadius * Random.Range(0.97f, 1.02f);
                        int theme = Random.Range(0, 8);
                        float roll = Random.value;
                        int tier = roll < 0.03f ? 2 : roll < 0.15f ? 1 : 0;
                        Quaternion rotation = Quaternion.Euler(Random.Range(84f, 96f), Random.Range(-4f, 4f) + ((x + z) % 2 == 0 ? 0 : 180), Random.Range(-4f, 4f));
                        Vector3 pos = new Vector3(px, 0.76f + layer * 1.45f, pz);
                        if (!_removedIds.Contains(id)) SpawnDoll(pos, rotation, radius, theme, tier, id);
                        id++;
                    }
            }
            Random.state = oldRandom;
            if (id < targetDollCount) Debug.LogWarning("娃娃生成几何容量 " + id + " 小于目标 " + targetDollCount + "，没有重叠补生成。");
            if (Application.isPlaying && _started) _settleRoutine = StartCoroutine(SettlePile());
        }

        private IEnumerator SettlePile()
        {
            IsSettling = true; SettlingProgress = 0;
            // 分帧预沉降，不冻结主线程数秒；完成后恢复自动物理，不强制休眠悬空物体。
            Physics.simulationMode = SimulationMode.Script; _manualSimulation = true;
            const int steps = 300;
            for (int i = 0; i < steps; i++)
            {
                Physics.Simulate(1f / 60f);
                SettlingProgress = (i + 1f) / steps;
                if (i % 6 == 5) yield return null;
            }
            Physics.simulationMode = SimulationMode.FixedUpdate; _manualSimulation = false;
            IsSettling = false; _settleRoutine = null;
        }

        public PlushDoll SpawnDoll(Vector3 pos, Quaternion rotation, float radius, int theme, int tier, int id = -1)
        {
            EnsureAssets();
            if (id >= 0 && _blessingTiers.TryGetValue(id, out int savedTier)) tier = Mathf.Max(tier, savedTier);
            var go = new GameObject("毛绒_" + id + "_" + Names[theme % 8]);
            go.layer = PhysicalClawRig.DollLayer;
            go.transform.SetParent(dollContainer, false);
            go.transform.SetPositionAndRotation(pos, rotation);
            float scale = radius / 0.5f;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0, -0.12f * scale, 0);
            capsule.height = 1.08f * scale; capsule.radius = 0.46f * scale; capsule.sharedMaterial = _plushMaterial;
            var head = go.AddComponent<SphereCollider>();
            head.center = new Vector3(0, 0.58f * scale, 0.02f * scale); head.radius = 0.38f * scale; head.sharedMaterial = _plushMaterial;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.38f * Mathf.Pow(scale / 1.24f, 3);
            body.drag = 0.08f; body.angularDrag = 0.32f;
            body.centerOfMass = new Vector3(0, -0.05f * scale, 0);
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.sleepThreshold = 0.025f;
            body.maxDepenetrationVelocity = 1.2f;
            body.solverIterations = 8; body.solverVelocityIterations = 4;
            var visual = new GameObject("共用绒面模型"); visual.transform.SetParent(go.transform, false); visual.transform.localScale = Vector3.one * scale;
            visual.AddComponent<MeshFilter>().sharedMesh = PlushMeshFactory.Get(theme % 8, tier);
            var renderer = visual.AddComponent<MeshRenderer>(); renderer.sharedMaterial = _fabricMaterial;
            var doll = go.AddComponent<PlushDoll>(); doll.worldId = id;
            doll.InitMeta(tier, theme % 8, tier == 2 ? "绯红珍藏娃" : tier == 1 ? "鎏金珍藏娃" : Names[theme % 8], radius, renderer, null);
            ActiveDolls.Add(doll);
            return doll;
        }

        public bool IsInsideChuteExclusion(float x, float z, float margin)
        {
            return Mathf.Abs(x - ChuteCenter.x) < ChuteWidth * 0.5f + margin && Mathf.Abs(z - ChuteCenter.z) < ChuteDepth * 0.5f + margin;
        }
        public bool IsInsideChuteCollectZone(Vector3 p)
        {
            return p.y >= 0.05f && p.y <= 1.15f && Mathf.Abs(p.x - ChuteCenter.x) <= ChuteWidth * 0.5f - 0.7f && Mathf.Abs(p.z - ChuteCenter.z) <= ChuteDepth * 0.5f - 0.7f;
        }
        public void RemoveCollectedDoll(PlushDoll doll)
        {
            if (doll == null || doll.isCollected) return;
            doll.isCollected = true; ActiveDolls.Remove(doll); CollectedCount++;
            if (doll.worldId >= 0)
            {
                _removedIds.Add(doll.worldId);
                PlayerPrefs.SetString(WorldSaveKey, string.Join(",", _removedIds));
            }
            doll.gameObject.SetActive(false); Destroy(doll.gameObject);
        }
        public void ClearAllDolls()
        {
            foreach (var doll in ActiveDolls)
            {
                if (doll == null) continue;
                doll.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(doll.gameObject); else DestroyImmediate(doll.gameObject);
            }
            ActiveDolls.Clear();
        }
        public int BlessSurfaceDollsToHighTier(int count = 24)
        {
            var candidates = new List<PlushDoll>(ActiveDolls);
            candidates.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            int n = 0;
            foreach (var doll in candidates)
            {
                if (doll.tier != 0 || n >= count) continue;
                int tier = n % 4 == 0 ? 2 : 1;
                doll.PromoteToTier(tier, null, null, null);
                if (doll.worldId >= 0)
                {
                    _blessingTiers[doll.worldId] = tier;
                    _blessingSaves.Add(new DollBlessingSave { worldId = doll.worldId, tier = tier });
                }
                doll.GetComponentInChildren<MeshFilter>().sharedMesh = PlushMeshFactory.Get(doll.themeIndex, tier);
                n++;
            }
            return n;
        }
        public int ApplyPendingBlessings(GameStore store)
        {
            if (store == null || store.State.pendingBlessings <= 0 || ActiveDolls.Count == 0) return 0;
            int promoted = BlessSurfaceDollsToHighTier(store.State.pendingBlessings);
            store.State.pendingBlessings = 0;
            store.Notify(); // 品质记录与待执行凭据一起提交，重启不会丢失已购买效果或重复领取。
            return promoted;
        }

        public string GetPhysicsDiagnostics()
        {
            int awake = 0, escaped = 0, fast = 0;
            float maxSpeed = 0, top = 0;
            foreach (var d in ActiveDolls)
            {
                if (d == null) continue;
                if (!d.rb.IsSleeping()) awake++;
                float speed = d.rb.velocity.magnitude; maxSpeed = Mathf.Max(maxSpeed, speed); if (speed > 8f) fast++;
                Vector3 p = d.rb.position; top = Mathf.Max(top, p.y);
                if (Mathf.Abs(p.x) > RoomWidth / 2f + 1 || Mathf.Abs(p.z) > RoomDepth / 2f + 1 || p.y < -1) escaped++;
            }
            return $"总数={ActiveDolls.Count},清醒={awake},越界={escaped},高速={fast},最大速度={maxSpeed:F2},堆顶={top:F2},沉降={SettlingProgress:P0}";
        }
    }
}
