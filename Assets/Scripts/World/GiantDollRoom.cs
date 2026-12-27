using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.World
{
    /// <summary>
    /// 有限存量娃娃堆：初始生成 targetDollCount 只并经物理沉降；全部抓完仍未达标时，
    /// 由流程层调用 RestockWave 补一批新 ID 连续的娃娃（累计总数持久化到 GeneratedCountSaveKey）。
    /// </summary>
    public class GiantDollRoom : MonoBehaviour
    {
        public const float RoomWidth = 42f, RoomDepth = 34f, RoomHeight = 22f, RailY = 19.6f;
        // 收货口实物不穿模地贴住左下角：中心 (-17.05, 0, -13.05)、7.4m 见方；可见最外沿是铜框（半宽 3.7 + 铜框 0.25 = 3.95）：
        //   左沿 x = -17.05 - 3.95 = -21.00 = 左墙内表面、前沿 z = -13.05 - 3.95 = -17.00 = 前侧玻璃内表面（恰好贴住，不嵌入、不重叠）；
        //   挡板最外沿 ±3.9 → x=-20.95 / z=-16.95（与墙/玻璃留 0.05m 间隙）；右沿 x=-13.10（ChuteRightX）、后沿 z=-9.10（ChuteBackZ）均为铜框最外沿。
        public static readonly Vector3 ChuteCenter = new Vector3(-17.05f, 0f, -13.05f);
        public const float ChuteWidth = 7.4f, ChuteDepth = 7.4f, ChuteRimHeight = 2.6f;
        public const float ChuteOuterPad = 0.25f;   // 铜框最外沿超出收货口半宽 0.25m（3.7+0.25=3.95；挡板最外 3.9）

        // 收集区几何常量（世界坐标，来自场景物理边界与收货口外沿）：
        // 主房间内空：左侧围墙内表面 x=-21.0（墙中心 -21.5、厚 1）、前侧玻璃幕墙内表面 z=-17.0（物理边界中心 -17.5、厚 1）。
        // 收货口铜框最外沿恰好贴住左墙内表面/前侧玻璃内表面（不穿模）：左沿 x=-21.0=RoomLeftInnerX、前沿 z=-17.0=RoomFrontInnerZ，
        // 同时等于收货口外沿 ChuteCenter - (半宽/半深 + ChuteOuterPad)；右沿/后沿 = 铜框最外沿 ChuteCenter + (半宽/半深 + ChuteOuterPad) = -13.1 / -9.1。
        // 收集判定 = 收货口完整外沿方形：x∈[-21.0, -13.1]、z∈[-17.0, -9.1]（含铜框；不再有方形外的隐形条带，也无墙内/缝内漏收）。
        public const float RoomLeftInnerX = -21f, RoomFrontInnerZ = -17f;
        public static readonly float ChuteRightX = ChuteCenter.x + ChuteWidth * 0.5f + ChuteOuterPad;   // -13.1
        public static readonly float ChuteBackZ = ChuteCenter.z + ChuteDepth * 0.5f + ChuteOuterPad;    // -9.1
        public const int RestockWaveDollCount = 360; // 每批补货建议数量（由流程层传给 RestockWave）
        public int targetDollCount = 1800;
        public float dollBaseRadius = 0.62f;
        public Transform dollContainer, vaultDoorLeft, vaultDoorRight;
        public Light vaultGlowLight;
        public readonly List<PlushDoll> ActiveDolls = new List<PlushDoll>(2000);
        public bool IsSettling { get; private set; }
        public float SettlingProgress { get; private set; }
        public int CollectedCount { get; private set; }
        /// <summary>累计生成过的娃娃总数（初始 targetDollCount；每次 RestockWave 递增；读档从 GeneratedCountSaveKey 恢复）。</summary>
        public int TotalGenerated { get; private set; }
        /// <summary>本批世界已移除娃娃 ID 账本；属于进度存档，删除存档时一并清理。</summary>
        public const string WorldSaveKey = "BigCatchDoll_PhysicalWorld_v2";
        /// <summary>补货后的累计生成总数持久化键；SpawnInitialSandpile 会删除它。</summary>
        public const string GeneratedCountSaveKey = "BigCatchDoll_PhysicalWorld_v3_generated";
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
            // 先恢复补货后的累计生成总数（旧存档没有该键时按初始 targetDollCount 处理）。
            int persistedGenerated = targetDollCount;
            if (int.TryParse(PlayerPrefs.GetString(GeneratedCountSaveKey, ""), out int parsedGenerated) && parsedGenerated >= targetDollCount)
                persistedGenerated = parsedGenerated;
            TotalGenerated = persistedGenerated;
            _loadedCaught = Mathf.Clamp(savedCaught, 0, TotalGenerated);
            var previous = new List<int>();
            foreach (string text in PlayerPrefs.GetString(WorldSaveKey, "").Split(','))
                if (int.TryParse(text, out int id) && id >= 0 && id < TotalGenerated) previous.Add(id);
            _removedIds.Clear();
            // 主存档中的已结算凭据才是权威：崩溃在移除娃娃与入库之间时，不能白白损失娃娃。
            if (settledIds != null)
                foreach (string receipt in settledIds)
                    if (receipt != null && receipt.StartsWith(DollReceiptPrefix, System.StringComparison.Ordinal) &&
                        int.TryParse(receipt.Substring(DollReceiptPrefix.Length), out int id) && id >= 0 && id < TotalGenerated) _removedIds.Add(id);
            _loadedCaught = Mathf.Max(_loadedCaught, _removedIds.Count);
            // 没有稳定凭据的旧档只能保留等量有限余量；新档不会采用未结算的额外移除记录。
            foreach (int id in previous) { if (_removedIds.Count >= _loadedCaught) break; _removedIds.Add(id); }
            for (int i = 0; _removedIds.Count < _loadedCaught; i++) _removedIds.Add(i);
            if (_removedIds.Count == 0) PlayerPrefs.DeleteKey(WorldSaveKey);
            else PlayerPrefs.SetString(WorldSaveKey, string.Join(",", _removedIds));
            _blessingSaves = blessings ?? new List<DollBlessingSave>();
            _blessingTiers.Clear();
            foreach (var blessing in _blessingSaves)
                if (blessing != null && blessing.worldId >= 0 && blessing.worldId < TotalGenerated)
                {
                    _blessingTiers.TryGetValue(blessing.worldId, out int prior);
                    _blessingTiers[blessing.worldId] = Mathf.Max(prior, blessing.tier);
                }
        }

        private void Awake()
        {
            EnsureAssets();
            if (TotalGenerated < targetDollCount) TotalGenerated = targetDollCount;
        }
        private void Start()
        {
            _started = true;
            if (TotalGenerated < targetDollCount) TotalGenerated = targetDollCount;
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

        /// <summary>仅用于用户确认重开；正常抓取与读档从不调用此方法补货。会清零补货累计总数并删除新键。</summary>
        public void SpawnInitialSandpile()
        {
            TotalGenerated = targetDollCount;
            PlayerPrefs.DeleteKey(GeneratedCountSaveKey);
            _removedIds.Clear(); _loadedCaught = 0;
            _blessingSaves.Clear(); _blessingTiers.Clear();
            RestoreVaultState(false);
            PlayerPrefs.DeleteKey(WorldSaveKey);
            GeneratePile(true);
        }

        private struct PileSlot
        {
            public Vector3 position;
            public Quaternion rotation;
            public float radius;
            public int theme;
            public int tier;
        }

        /// <summary>固定种子生成槽位表：初始堆与每一批补货共用同一套槽位坐标/朝向/形态（保持原有初始布局不变）。</summary>
        private List<PileSlot> BuildPileLayout()
        {
            var slots = new List<PileSlot>(targetDollCount);
            var oldRandom = Random.state;
            Random.InitState(713063);
            double rareCut = CollectibleDatabase.FormSpawnWeights[2];
            double premiumCut = rareCut + CollectibleDatabase.FormSpawnWeights[1];
            for (int layer = 0; layer < 12 && slots.Count < targetDollCount; layer++)
            {
                float spread = layer < 3 ? 1.5f : Mathf.Max(0.2f, 1.03f - (layer - 3) * 0.11f);
                for (int z = -7; z <= 7 && slots.Count < targetDollCount; z++)
                    for (int x = -12; x <= 12 && slots.Count < targetDollCount; x++)
                    {
                        float px = x * 1.55f + (layer % 2) * 0.35f;
                        float pz = z * 2.12f + (layer % 2) * 0.25f;
                        float nx = (px - 2f) / 19f, nz = (pz - 1f) / 15f;
                        if (layer >= 3 && nx * nx + nz * nz > spread * spread) continue;
                        if (IsInsideChuteExclusion(px, pz, 1.5f)) continue;
                        // 随机数消耗顺序与原 GeneratePile 完全一致，保证旧存档的初始布局不漂移。
                        float radius = dollBaseRadius * Random.Range(0.97f, 1.02f);
                        int theme = Random.Range(0, 8);
                        float roll = Random.value;
                        int tier = roll < rareCut ? 2 : roll < premiumCut ? 1 : 0;
                        Quaternion rotation = Quaternion.Euler(Random.Range(84f, 96f), Random.Range(-4f, 4f) + ((x + z) % 2 == 0 ? 0 : 180), Random.Range(-4f, 4f));
                        slots.Add(new PileSlot
                        {
                            position = new Vector3(px, 0.76f + layer * 1.45f, pz),
                            rotation = rotation,
                            radius = radius,
                            theme = theme,
                            tier = tier
                        });
                    }
            }
            Random.state = oldRandom;
            if (slots.Count < targetDollCount) Debug.LogWarning("娃娃生成几何容量 " + slots.Count + " 小于目标 " + targetDollCount + "，没有重叠补生成。");
            return slots;
        }

        private void GeneratePile(bool reset)
        {
            EnsureAssets();
            if (_settleRoutine != null) StopCoroutine(_settleRoutine);
            if (_manualSimulation) { Physics.simulationMode = SimulationMode.FixedUpdate; _manualSimulation = false; }
            ClearAllDolls();
            CollectedCount = reset ? 0 : _removedIds.Count;
            var layout = BuildPileLayout();
            if (layout.Count == 0) return;
            // 初始/读档：ID [0, TotalGenerated) 中未移除的娃娃按 id 对应槽位重生；补货批次按 id 对槽位数取模，
            // 因此读档后新批次剩余娃娃仍落在其首次生成时的同一位置。
            int total = Mathf.Max(targetDollCount, TotalGenerated);
            for (int id = 0; id < total; id++)
            {
                if (_removedIds.Contains(id)) continue;
                if (id < targetDollCount && id >= layout.Count) continue; // 几何容量不足时与旧行为一致：不重叠补生成。
                PileSlot slot = layout[id % layout.Count];
                SpawnDoll(slot.position, slot.rotation, slot.radius, slot.theme, slot.tier, id);
            }
            if (Application.isPlaying && _started) _settleRoutine = StartCoroutine(SettlePile());
        }

        /// <summary>
        /// 补货：生成 count 只新娃娃，ID 从 TotalGenerated 起连续递增；新总数写入 GeneratedCountSaveKey。
        /// 正常只在房间清空后由流程层调用；若仍有在场娃娃会限制数量以避免槽位重叠。
        /// </summary>
        public void RestockWave(int count)
        {
            EnsureAssets();
            if (count <= 0) return;
            ActiveDolls.RemoveAll(d => d == null);
            count = Mathf.Min(count, targetDollCount - ActiveDolls.Count);
            if (count <= 0) return;
            var layout = BuildPileLayout();
            if (layout.Count == 0) return;
            if (TotalGenerated < targetDollCount) TotalGenerated = targetDollCount;
            if (TotalGenerated > int.MaxValue - count) return;
            if (_settleRoutine != null) { StopCoroutine(_settleRoutine); _settleRoutine = null; IsSettling = false; }
            if (_manualSimulation) { Physics.simulationMode = SimulationMode.FixedUpdate; _manualSimulation = false; }
            int startId = TotalGenerated;
            for (int i = 0; i < count; i++)
            {
                int id = startId + i;
                PileSlot slot = layout[id % layout.Count];
                SpawnDoll(slot.position, slot.rotation, slot.radius, slot.theme, slot.tier, id);
            }
            TotalGenerated = startId + count;
            PlayerPrefs.SetString(GeneratedCountSaveKey, TotalGenerated.ToString(System.Globalization.CultureInfo.InvariantCulture));
            // 与旧场景一致：补货后重新沉降，避免新娃娃悬空；读档不重复沉降。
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
            // 爪禁夹/初始与补货堆槽位排除：仍以 ChuteCenter 为中心的收货口方形 + margin（center 已随不穿模贴边改为 (-17.05,-13.05)；不额外扩大）。
            return Mathf.Abs(x - ChuteCenter.x) < ChuteWidth * 0.5f + margin && Mathf.Abs(z - ChuteCenter.z) < ChuteDepth * 0.5f + margin;
        }

        /// <summary>
        /// 收集区的水平投影（收货口完整外沿方形，不穿模贴住左下角）：左端 = 主房间左墙内表面 x=-21.0（= 铜框最外沿），右端 = 铜框右外沿 x=-13.1（-17.05+3.95）；
        /// 前端 = 前侧玻璃内表面 z=-17.0（= 铜框最外沿），后端 = 铜框后外沿 z=-9.1（-13.05+3.95）。边界含端点；不含墙外/玻璃外/右沿外/后沿外。
        /// 收货口铜框最外沿 3.95m 恰好贴住墙/玻璃内表面（不嵌入、不重叠；挡板最外 3.9m 留 0.05m 间隙），无左侧/前侧缝隙、也无隐形条带。
        /// 爪禁夹与堆槽位仍用 IsInsideChuteExclusion（ChuteCenter 方形 + margin）。
        /// </summary>
        public bool IsInsideChuteFootprint(float x, float z)
        {
            return x >= RoomLeftInnerX && x <= ChuteRightX && z >= RoomFrontInnerZ && z <= ChuteBackZ;
        }

        public bool IsInsideChuteCollectZone(Vector3 p)
        {
            // 收货口铜框最外沿恰好贴住左墙（x=-21.0）与前侧玻璃（z=-17.0），不穿模、无缝隙；
            // 收集判定 = 收货口完整外沿方形（见 IsInsideChuteFootprint）：x∈[-21.0,-13.1]、z∈[-17.0,-9.1]（含铜框/边框/墙顶）；
            // 右沿/后沿之外、左墙外、前侧玻璃外不计分；也不再有方形外的隐形条带。
            // 高度从 y=0.05 到墙顶上方一个娃娃半径（ChuteRimHeight+0.65=3.25）：房内中央/悬空/掉出世界不计。
            return p.y >= 0.05f && p.y <= ChuteRimHeight + 0.65f && IsInsideChuteFootprint(p.x, p.z);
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
            return $"总数={ActiveDolls.Count},清醒={awake},越界={escaped},高速={fast},最大速度={maxSpeed:F2},堆顶={top:F2},沉降={SettlingProgress:P0},冻结={_simFrozen.Count}";
        }

        // ======================================================================================
        //  爪附近动态模拟 LOD（性能优化，不改变抓取物理与判定）
        //  1800 只刚体在整座娃娃堆里互相接触，形成一个大接触岛：爪子碰到任意一只，PhysX 会把几乎
        //  全场 1758 只一起唤醒（实测下爪期间 1756 只清醒，帧时间 p95 从 17ms 涨到 31~36ms）。
        //  这里只把「爪水平半径 9m 内」的娃娃保持为完全动态刚体（可被夹起、可被推挤/滚动、诚实掉落），
        //  半径外已经静止/睡着的娃娃冻结为 kinematic（仍保留碰撞体，作为静态堆体），不参与无谓的求解；
        //  当爪移动到它们附近时会立刻恢复动态（带 10.5m 释放滞回，避免边界抖动）。
        //  任何可能被爪碰到的娃娃都远在 9m 激活半径内，抓取/入仓/物理诚实性不变；只节省远处睡眠堆的求解与唤醒。
        // ======================================================================================
        public static bool SimulationLodEnabled = true;
        public static float ClawSimulationRadius = 9.0f;
        private const float ClawSimulationReleaseRadius = 10.5f;
        private readonly HashSet<PlushDoll> _simFrozen = new HashSet<PlushDoll>();
        public int SimulationFrozenCount => _simFrozen.Count;
        public int SimulationDynamicCount => ActiveDolls.Count - _simFrozen.Count;

        /// <summary>由 CraneController 每个 FixedUpdate 调用：只让爪附近 9m 内的娃娃保持动态；远处静止的冻结为 kinematic。
        /// 沉降（SettlePile）期间不做冻结，保证补货/初始堆正常塌落；结束后下一次调用再按爪位置冻结远处。</summary>
        public void UpdateSimulationLod(Vector3 clawWorldPosition)
        {
            if (!SimulationLodEnabled) { UnfreezeAllDollsForDiagnostics(); return; }
            if (IsSettling || !_started) return;
            float fx = clawWorldPosition.x, fz = clawWorldPosition.z;
            float nearSq = ClawSimulationRadius * ClawSimulationRadius;
            float releaseSq = ClawSimulationReleaseRadius * ClawSimulationReleaseRadius;
            for (int i = ActiveDolls.Count - 1; i >= 0; i--)
            {
                var d = ActiveDolls[i];
                if (d == null || d.rb == null) continue;
                if (d.isCollected || d.isGrabbed) continue;
                float dx = d.rb.position.x - fx, dz = d.rb.position.z - fz;
                float d2 = dx * dx + dz * dz;
                bool frozen = _simFrozen.Contains(d);
                if (!frozen)
                {
                    // 已在动态：只有离开释放半径、且已经基本静止（睡着或速度很小）才冻结，避免把还在滚动/被碰飞的娃娃定在半空。
                    if (d2 > releaseSq && (d.rb.IsSleeping() || (d.rb.velocity.sqrMagnitude < 0.01f && d.rb.angularVelocity.sqrMagnitude < 0.09f)))
                    {
                        d.rb.velocity = Vector3.zero; d.rb.angularVelocity = Vector3.zero;
                        d.rb.isKinematic = true;
                        _simFrozen.Add(d);
                    }
                }
                else if (d2 <= nearSq)
                {
                    // 爪靠近：恢复完全动态并唤醒，保留其在堆中的当前位置与姿态。
                    d.rb.isKinematic = false;
                    _simFrozen.Remove(d);
                }
            }
        }

        /// <summary>用于验收：把全部娃娃恢复为动态（不计冻结）。例如世界重置或诊断前调用。</summary>
        public void UnfreezeAllDollsForDiagnostics()
        {
            foreach (var d in _simFrozen)
            {
                if (d != null && d.rb != null) d.rb.isKinematic = false;
            }
            _simFrozen.Clear();
        }
    }
}
