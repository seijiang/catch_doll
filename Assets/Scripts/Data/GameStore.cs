using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Data
{
    [Serializable]
    public class StashedDoll
    {
        public int tier; // 形态：0 普通 / 1 优质 / 2 稀有（只决定出货星数下限 3/4/5）
        public int themeIndex;
        public string name;
        // 可选稳定出口凭据（例如固定房间种子+娃娃索引）；跨存档重复上报时防止重复入库。
        public string collectionId;
    }

    [Serializable]
    public class CollectionRecord
    {
        public string itemId;
        public int count;
        public long bestPrice;
        public string bestCond;
    }

    [Serializable]
    public class UpgradeSaveEntry
    {
        public string id;
        public int level;
    }

    [Serializable]
    public class DollBlessingSave
    {
        public int worldId;
        public int tier;
    }

    [Serializable]
    public class SaveData
    {
        public long money = 50_000; // 开局可承担数次基础升级；旧存档资金保持原值。
        public long totalEarned = 0;
        public bool escaped = false;
        /// <summary>首次进入自由模式的一次性清理是否已完成（保留图鉴，清掉资金/强化等进度）。</summary>
        public bool freeModeInitialized = false;
        /// <summary>首次按 F 进入操控台的三步娃娃教学是否已完成（「知道了」置 true；重新开始/首启自由模式保留）。</summary>
        public bool clawTutorialSeen = false;
        public int totalCaught = 0;
        public int totalOpened = 0;
        public int pity5Counter = 0;
        public int pity6Counter = 0;
        public int feverCharges = 0;
        public int countR3 = 0;
        public int countR4 = 0;
        public int countR5 = 0;
        public int countR6 = 0;
        public long bestPullPrice = 0;
        public string bestPullName = "";
        public float playTimeSeconds = 0f;
        public List<StashedDoll> dollStash = new List<StashedDoll>();
        public List<UpgradeSaveEntry> upgrades = new List<UpgradeSaveEntry>();
        public List<CollectionRecord> collection = new List<CollectionRecord>();
        public List<string> settledDollIds = new List<string>();
        public int pendingBlessings;
        public List<DollBlessingSave> worldBlessings = new List<DollBlessingSave>();
    }

    public class UpgradeDef
    {
        public string id;
        public string name;
        public string tag;
        public string desc;
        public int maxLevel;
        public long baseCost;
        public double costScale;
        public double step; // 每级步进（网页配表可调；默认值见 UpgradeDefs）
        public Func<int, string> effectText;
        public Func<int, string> nextEffectText;

        public long GetCost(int currentLevel)
        {
            return (long)Math.Round(baseCost * Math.Pow(costScale, currentLevel));
        }
    }

    public class ConsumableDef
    {
        public string id;
        public string name;
        public string tag;
        public string desc;
        public long baseCost;

        public long GetCost(long totalEarned)
        {
            double factor = Math.Max(1.0, Math.Min(60.0, 1.0 + totalEarned / 1_500_000.0));
            return (long)Math.Round((baseCost * factor) / 1000.0) * 1000L;
        }
    }

    public struct ComputedPlayerStats
    {
        public float clawScale;
        public int maxCatchCount; // 仅兼容旧 UI 的容量参考，不是实际抓取数上限或保成功参数。
        public int fingerCount;   // 爪瓣数：3 / 6 / 9，由 clawSize 等级决定（Lv≥4 / Lv≥8 增加爪瓣）。
        public float valueMult;
        public float luckBonus;
        public float speedMult;
        public float critChance;
        public float gripStrength;
    }

    /// <summary>
    /// 全局游戏经济状态管理器：负责资金、娃娃暂存仓、升级树、图鉴、保底计数与本地 JSON 持久化
    /// </summary>
    public class GameStore
    {
        /// <summary>进度存档主键；供编辑器删除存档工具复用，避免字符串漂移。</summary>
        public const string PrefKey = "BigCatchDoll_UnitySave_v1";

        /// <summary>爪瓣数：clawSize Lv0–3 = 3 瓣，Lv4 起升级为 6 瓣（实测 9 瓣在闭合时不稳定，不再采用）。</summary>
        public static int GetFingerCount(int clawSizeLevel)
        {
            if (clawSizeLevel >= 4) return 6;
            return 3;
        }

        public static readonly UpgradeDef[] UpgradeDefs =
        {
            new UpgradeDef
            {
                id = "clawSize",
                name = "巨型钛金爪",
                tag = "CLAW",
                desc = "扩大机械爪张开跨度与承托面；Lv4 起升级为 6 瓣爪（3→6 瓣），能否抓住仍由接触、夹持与滑落决定",
                maxLevel = 12,
                baseCost = 4000,
                costScale = 1.80,
                step = 0.05,
                // 商店效果文案精简：箭头后的下一级不再重复前缀（避免长差量换行到 3 行/被裁切）。
                effectText = lv => $"爪径 ×{1f + lv * 0.05f:F2} · {GetFingerCount(lv)} 瓣",
                nextEffectText = lv => $"×{1f + (lv + 1) * 0.05f:F2} · {GetFingerCount(lv + 1)} 瓣"
            },
            new UpgradeDef
            {
                id = "valueMult",
                name = "顶级拍卖行渠道",
                tag = "VALUE",
                desc = "提升所有藏品拍卖成交价百分比，直冲 1 亿元大关的核心引擎",
                maxLevel = 15,
                baseCost = 3500,
                costScale = 1.72,
                step = 0.26,
                effectText = lv => $"售价 +{lv * 26}%",
                nextEffectText = lv => $"+{(lv + 1) * 26}%"
            },
            new UpgradeDef
            {
                id = "clawGrip",
                name = "超导液压锁扣",
                tag = "GRIP",
                desc = "增强爪瓣闭合扭矩与承托垫面积/摩擦；实际抓取只数仍由接触与滑落决定",
                maxLevel = 12,
                baseCost = 4500,
                costScale = 1.80,
                step = 0.08,
                effectText = lv => $"夹持力 ×{1f + lv * 0.08f:F2}",
                nextEffectText = lv => $"×{1f + (lv + 1) * 0.08f:F2}"
            },
            new UpgradeDef
            {
                id = "luck",
                name = "欧皇透视雷达",
                tag = "LUCK",
                desc = "提升高星藏品出货权重：5★ 传说与 6★ 神话出现率更高",
                maxLevel = 12,
                baseCost = 5000,
                costScale = 1.80,
                step = 0.65,
                effectText = lv => $"幸运权重 +{lv * 0.65f:F2}",
                nextEffectText = lv => $"+{(lv + 1) * 0.65f:F2}"
            },
            new UpgradeDef
            {
                id = "clawSpeed",
                name = "涡轮龙门电机",
                tag = "SPEED",
                desc = "全面提升天车平移、下探、拉升与运送速度，节奏丝滑飞快",
                maxLevel = 8,
                baseCost = 4000,
                costScale = 1.78,
                step = 0.09,
                effectText = lv => $"速度 ×{1f + lv * 0.09f:F2}",
                nextEffectText = lv => $"×{1f + (lv + 1) * 0.09f:F2}"
            },
            new UpgradeDef
            {
                id = "critSell",
                name = "富豪竞价加价",
                tag = "CRIT",
                desc = "每件藏品独立判定富豪举牌；触发时不改卡片面价，而是在本批总额外再加价等同于该件面价的一笔金额（整批加价）",
                maxLevel = 10,
                baseCost = 6000,
                costScale = 1.82,
                step = 0.035,
                effectText = lv => $"整批加价概率 {lv * 3.5f:F1}%",
                nextEffectText = lv => $"{(lv + 1) * 3.5f:F1}%（+面价）"
            }
        };

        public static readonly ConsumableDef[] ConsumableDefs =
        {
            new ConsumableDef
            {
                id = "fever_charm",
                name = "狂热幸运券 (下15抽)",
                tag = "FEVER",
                desc = "接下来15抽幸运提升\n仅影响藏品",
                baseCost = 8000
            },
            new ConsumableDef
            {
                id = "gold_bless",
                name = "神娃点金脉冲",
                tag = "GOLD",
                desc = "升级24只普通娃娃",
                baseCost = 28000
            }
        };

        static GameStore()
        {
            GameConfig.Apply(UpgradeDefs, ConsumableDefs);
        }

        public SaveData State { get; private set; }
        private readonly Dictionary<string, int> _upgradeMap = new Dictionary<string, int>();
        private readonly Dictionary<string, CollectionRecord> _collectionMap = new Dictionary<string, CollectionRecord>();
        private readonly HashSet<StashedDoll> _receivedDolls = new HashSet<StashedDoll>();
        private readonly HashSet<string> _settledDollIds = new HashSet<string>();
        private readonly string _saveKey;
        private readonly bool _persistenceEnabled;

        public event Action OnStateChanged;

        public GameStore() : this(PrefKey, true) { }

        // 无持久化模式用于隔离模拟；测试不得读写玩家正式 PlayerPrefs。
        public GameStore(string saveKey, bool persistenceEnabled)
        {
            if (string.IsNullOrEmpty(saveKey)) throw new ArgumentException("存档键不能为空", nameof(saveKey));
            _saveKey = saveKey;
            _persistenceEnabled = persistenceEnabled;
            Load();
        }

        public void Load()
        {
            State = null;
            if (_persistenceEnabled && PlayerPrefs.HasKey(_saveKey))
            {
                try
                {
                    string json = PlayerPrefs.GetString(_saveKey, "");
                    if (!string.IsNullOrEmpty(json))
                        State = JsonUtility.FromJson<SaveData>(json);
                }
                catch
                {
                    State = null;
                }
            }

            if (State == null)
            {
                State = new SaveData();
            }

            NormalizeState();
            RebuildMaps();
        }

        private void NormalizeState()
        {
            State.money = Math.Max(0, State.money);
            State.totalEarned = Math.Max(0, State.totalEarned);
            State.totalCaught = Math.Max(0, State.totalCaught);
            State.totalOpened = Math.Max(0, State.totalOpened);
            State.pity5Counter = Mathf.Clamp(State.pity5Counter, 0, 9);
            State.pity6Counter = Mathf.Clamp(State.pity6Counter, 0, 44);
            State.feverCharges = Math.Max(0, State.feverCharges);
            State.countR3 = Math.Max(0, State.countR3);
            State.countR4 = Math.Max(0, State.countR4);
            State.countR5 = Math.Max(0, State.countR5);
            State.countR6 = Math.Max(0, State.countR6);
            State.bestPullPrice = Math.Max(0, State.bestPullPrice);
            if (float.IsNaN(State.playTimeSeconds) || float.IsInfinity(State.playTimeSeconds) || State.playTimeSeconds < 0)
                State.playTimeSeconds = 0;
            if (State.dollStash == null) State.dollStash = new List<StashedDoll>();
            if (State.upgrades == null) State.upgrades = new List<UpgradeSaveEntry>();
            if (State.collection == null) State.collection = new List<CollectionRecord>();
            if (State.settledDollIds == null) State.settledDollIds = new List<string>();
            State.pendingBlessings = Math.Max(0, State.pendingBlessings);
            if (State.worldBlessings == null) State.worldBlessings = new List<DollBlessingSave>();
            State.worldBlessings.RemoveAll(b => b == null || b.worldId < 0 || b.tier < 1 || b.tier > 2);
            var stashIds = new HashSet<string>();
            State.dollStash.RemoveAll(d => d == null || (!string.IsNullOrEmpty(d.collectionId) && !stashIds.Add(d.collectionId)));
            foreach (var d in State.dollStash) d.tier = Mathf.Clamp(d.tier, 0, 2);
        }

        private static long AddMoney(long a, long b)
        {
            return a > long.MaxValue - b ? long.MaxValue : a + b;
        }

        private void RebuildMaps()
        {
            _upgradeMap.Clear();
            foreach (var def in UpgradeDefs) _upgradeMap[def.id] = 0;
            if (State.upgrades != null)
            {
                foreach (var u in State.upgrades)
                {
                    if (u == null || string.IsNullOrEmpty(u.id)) continue;
                    var def = Array.Find(UpgradeDefs, x => x.id == u.id);
                    if (def != null)
                        _upgradeMap[u.id] = Mathf.Max(_upgradeMap[u.id], Mathf.Clamp(u.level, 0, def.maxLevel));
                }
            }

            _collectionMap.Clear();
            if (State.collection != null)
            {
                foreach (var c in State.collection)
                {
                    if (c == null || string.IsNullOrEmpty(c.itemId) || c.count <= 0 || CollectibleDatabase.GetById(c.itemId) == null) continue;
                    c.bestPrice = Math.Max(0, c.bestPrice);
                    if (_collectionMap.TryGetValue(c.itemId, out var existing))
                    {
                        // 重复 JSON 记录不叠加制造藏品；保留最大计数和最高估价。
                        existing.count = Math.Max(existing.count, c.count);
                        if (c.bestPrice > existing.bestPrice) { existing.bestPrice = c.bestPrice; existing.bestCond = c.bestCond; }
                    }
                    else _collectionMap[c.itemId] = c;
                }
            }
            _receivedDolls.Clear();
            _settledDollIds.Clear();
            foreach (var id in State.settledDollIds)
                if (!string.IsNullOrEmpty(id)) _settledDollIds.Add(id);
            foreach (var d in State.dollStash)
            {
                _receivedDolls.Add(d);
                if (!string.IsNullOrEmpty(d.collectionId)) _settledDollIds.Add(d.collectionId);
            }
        }

        public void Save()
        {
            State.upgrades.Clear();
            foreach (var kv in _upgradeMap)
                State.upgrades.Add(new UpgradeSaveEntry { id = kv.Key, level = kv.Value });

            State.collection.Clear();
            foreach (var kv in _collectionMap)
                State.collection.Add(kv.Value);

            State.settledDollIds.Clear();
            State.settledDollIds.AddRange(_settledDollIds);
            if (!_persistenceEnabled) return;
            string json = JsonUtility.ToJson(State);
            PlayerPrefs.SetString(_saveKey, json);
            PlayerPrefs.Save();
        }

        public void Notify()
        {
            Save();
            OnStateChanged?.Invoke();
        }

        public int GetUpgradeLevel(string id)
        {
            return _upgradeMap.TryGetValue(id, out int lv) ? lv : 0;
        }

        public CollectionRecord GetCollectionRecord(string itemId)
        {
            return _collectionMap.TryGetValue(itemId, out var rec) ? rec : null;
        }

        public int UnlockedCollectionCount => _collectionMap.Count;

        public ComputedPlayerStats GetComputedStats()
        {
            int uSize = GetUpgradeLevel("clawSize");
            int uVal = GetUpgradeLevel("valueMult");
            int uGrip = GetUpgradeLevel("clawGrip");
            int uLuck = GetUpgradeLevel("luck");
            int uSpd = GetUpgradeLevel("clawSpeed");
            int uCrit = GetUpgradeLevel("critSell");

            float stepSize = UpgradeStep("clawSize"), stepVal = UpgradeStep("valueMult"), stepGrip = UpgradeStep("clawGrip");
            float stepLuck = UpgradeStep("luck"), stepSpd = UpgradeStep("clawSpeed"), stepCrit = UpgradeStep("critSell");
            return new ComputedPlayerStats
            {
                clawScale = 1f + uSize * stepSize,
                maxCatchCount = 2 + uGrip * 2, // 兼容旧 UI 的参考值；不得用于选择娃娃或强制成功。
                fingerCount = GetFingerCount(uSize),
                valueMult = 1f + uVal * stepVal,
                luckBonus = uLuck * stepLuck + (State.feverCharges > 0 ? 6f : 0f),
                speedMult = 1f + uSpd * stepSpd,
                critChance = uCrit * stepCrit,
                // 物理爪增长控制在实测稳定区间（满级 1.60 / 1.96）：旧 1.84 / 2.44 会让大垫片在闭爪时互相顶死，整轮 0 抓。
                gripStrength = 1f + uGrip * stepGrip
            };
        }

        private static float UpgradeStep(string id)
        {
            foreach (var def in UpgradeDefs) if (def.id == id) return (float)def.step;
            return 0f;
        }

        /// <summary>全部升级从 0 级买满的总成本（基于当前 UpgradeDefs 的 GetCost 逐级累加）。</summary>
        public static long TotalUpgradeCost()
        {
            long total = 0;
            foreach (var def in UpgradeDefs)
            {
                for (int lv = 0; lv < def.maxLevel; lv++)
                    total = AddMoney(total, def.GetCost(lv));
            }
            return total;
        }

        /// <summary>期望全抓完基础总值相对「1 亿目标 + 全部升级成本」的覆盖比值（要求 ≥ 1.15）。</summary>
        public static double FullClearCoverageRatio()
        {
            long required = CollectibleDatabase.GoalMoney + TotalUpgradeCost();
            if (required <= 0) return 0;
            return CollectibleDatabase.ExpectedFullClearValue() / required;
        }

        /// <summary>
        /// 校验经济余量：ExpectedFullClearBase ≥ 1.15 × (1 亿 + 全部升级成本)。
        /// 返回空字符串表示通过，否则给出缺口说明。
        /// </summary>
        public static string ValidateEconomy()
        {
            long upgradeCost = TotalUpgradeCost();
            long requiredBase = CollectibleDatabase.GoalMoney + upgradeCost;
            double required = requiredBase * CollectibleDatabase.FullClearMarginFactor;
            double actual = CollectibleDatabase.ExpectedFullClearValue();
            if (actual + 0.5 >= required) return "";
            return $"经济余量不足：期望全抓完 {actual:N2} < 1.15×({CollectibleDatabase.GoalYiText}亿+升级成本) {required:N2}，缺口 {required - actual:N2}（当前升级总成本 {upgradeCost:N0}）";
        }

        public void AddCaughtDolls(List<StashedDoll> dolls)
        {
            if (dolls == null || dolls.Count == 0) return;
            int accepted = 0;
            foreach (var d in dolls)
            {
                if (d == null || _receivedDolls.Contains(d)) continue;
                if (!string.IsNullOrEmpty(d.collectionId) && !_settledDollIds.Add(d.collectionId)) continue;
                _receivedDolls.Add(d);
                d.tier = Mathf.Clamp(d.tier, 0, 2);
                State.dollStash.Add(d);
                accepted++;
            }
            if (accepted == 0) return;
            State.totalCaught = (int)Math.Min(int.MaxValue, (long)State.totalCaught + accepted);
            Notify();
        }

        public List<StashedDoll> ConsumeDolls(int requestedCount)
        {
            int actual = Mathf.Clamp(requestedCount, 0, State.dollStash.Count);
            if (actual == 0) return new List<StashedDoll>();
            var taken = new List<StashedDoll>(actual);
            for (int i = 0; i < actual; i++)
                taken.Add(State.dollStash[i]);
            State.dollStash.RemoveRange(0, actual);
            Notify();
            return taken;
        }

        public (List<PullResult> results, long totalEarned, bool critApplied) ExecuteGachaPull(int requestedCount)
        {
            int actual = Mathf.Clamp(requestedCount, 0, State.dollStash.Count);
            var results = new List<PullResult>(actual);
            if (actual == 0) return (results, 0L, false);
            var dolls = State.dollStash.GetRange(0, actual);
            var stats = GetComputedStats();

            int localPity5 = State.pity5Counter;
            int localPity6 = State.pity6Counter;

            for (int i = 0; i < dolls.Count; i++)
            {
                var d = dolls[i];
                RarityTier? minR = null;
                if (localPity6 >= 44)
                {
                    minR = RarityTier.Mythic6;
                }
                else if (localPity5 >= 9)
                {
                    minR = RarityTier.Legend5;
                }

                // 券按每个实际拆开的娃娃消耗；不能把剩余1张券扩展到整批100抽。
                float pullLuck = GetUpgradeLevel("luck") * 0.65f + (i < State.feverCharges ? 6f : 0f);
                var pull = CollectibleDatabase.RollItem(pullLuck, stats.valueMult, minR, d.tier);
                // price_unchanged 物品成交价固定为 basePrice：既不吃 valueMult，也不参与富豪竞价整批加价。
                pull.isCrit = !pull.item.price_unchanged && stats.critChance > 0f && UnityEngine.Random.value < stats.critChance;
                if (pull.rarity >= RarityTier.Legend5)
                {
                    localPity5 = 0;
                }
                else
                {
                    localPity5++;
                }

                if (pull.rarity >= RarityTier.Mythic6) localPity6 = 0;
                else localPity6++;

                results.Add(pull);
            }

            bool critApplied = false;
            long earned = 0;
            // 所有随机结果生成成功后才提交库存、保底、图鉴、资金；对外只通知一次。
            State.dollStash.RemoveRange(0, actual);

            foreach (var r in results)
            {
                critApplied |= r.isCrit;
                // 暴击改为「整批加价」：卡片面价保持固定价值（round(basePrice × valueMult)），触发时只在本批总额外再加一份等同面价的金额。
                r.finalPrice = r.baseRolledPrice;
                r.critBonus = r.isCrit ? r.finalPrice : 0L;
                earned = AddMoney(earned, r.finalPrice);
                earned = AddMoney(earned, r.critBonus);
                if (State.totalOpened < int.MaxValue) State.totalOpened++;

                if (State.feverCharges > 0) State.feverCharges--;

                if (r.rarity >= RarityTier.Legend5) State.pity5Counter = 0;
                else State.pity5Counter++;

                if (r.rarity >= RarityTier.Mythic6) State.pity6Counter = 0;
                else State.pity6Counter++;

                switch (r.rarity)
                {
                    case RarityTier.Rare3: if (State.countR3 < int.MaxValue) State.countR3++; break;
                    case RarityTier.Epic4: if (State.countR4 < int.MaxValue) State.countR4++; break;
                    case RarityTier.Legend5: if (State.countR5 < int.MaxValue) State.countR5++; break;
                    case RarityTier.Mythic6: if (State.countR6 < int.MaxValue) State.countR6++; break;
                }

                if (r.finalPrice > State.bestPullPrice)
                {
                    State.bestPullPrice = r.finalPrice;
                    State.bestPullName = r.item.name;
                }

                if (!_collectionMap.TryGetValue(r.item.id, out var rec))
                {
                    r.isNew = true;
                    _collectionMap[r.item.id] = new CollectionRecord
                    {
                        itemId = r.item.id,
                        count = 1,
                        bestPrice = r.finalPrice,
                        bestCond = r.condition.label
                    };
                }
                else
                {
                    if (rec.count < int.MaxValue) rec.count++;
                    if (r.finalPrice > rec.bestPrice)
                    {
                        rec.bestPrice = r.finalPrice;
                        rec.bestCond = r.condition.label;
                    }
                }
            }

            State.money = AddMoney(State.money, earned);
            State.totalEarned = AddMoney(State.totalEarned, earned);
            Notify();
            return (results, earned, critApplied);
        }

        public bool TryBuyUpgrade(string id)
        {
            UpgradeDef def = Array.Find(UpgradeDefs, u => u.id == id);
            if (def == null) return false;
            int lv = GetUpgradeLevel(id);
            if (lv >= def.maxLevel) return false;
            long cost = def.GetCost(lv);
            if (State.money < cost) return false;

            State.money -= cost;
            _upgradeMap[id] = lv + 1;
            Notify();
            return true;
        }

        public bool TryBuyConsumable(string id)
        {
            ConsumableDef def = Array.Find(ConsumableDefs, c => c.id == id);
            if (def == null) return false;
            long cost = def.GetCost(State.totalEarned);
            if (State.money < cost) return false;

            State.money -= cost;
            if (id == "fever_charm") State.feverCharges = (int)Math.Min(int.MaxValue, (long)State.feverCharges + 15);
            if (id == "gold_bless") State.pendingBlessings = (int)Math.Min(int.MaxValue, (long)State.pendingBlessings + 24);
            Notify();
            return true;
        }

        public bool CanAffordAnyUpgrade()
        {
            foreach (var def in UpgradeDefs)
            {
                int lv = GetUpgradeLevel(def.id);
                if (lv < def.maxLevel && State.money >= def.GetCost(lv))
                    return true;
            }
            return false;
        }

        public void MarkEscaped()
        {
            if (State.money < CollectibleDatabase.GoalMoney) return;
            State.escaped = true;
            State.freeModeInitialized = false; // 下次启动进入自由模式时执行一次性清理
            Notify();
        }

        public void MarkClawTutorialSeen()
        {
            if (State.clawTutorialSeen) return;
            State.clawTutorialSeen = true;
            Notify();
        }

        public void AddPlayTime(float dt)
        {
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            State.playTimeSeconds = Mathf.Clamp(State.playTimeSeconds + dt, 0, float.MaxValue);
        }

        /// <summary>
        /// 首次进入自由模式：保留图鉴，清空上一次通关留下的资金、强化、仓库、账本与统计，只执行一次。
        /// 旧存档（escaped=true 但没有 freeModeInitialized 字段）也会在此补做一次清理。
        /// </summary>
        public bool PrepareFreeModeOnLaunch()
        {
            if (!State.escaped || State.freeModeInitialized) return false;
            RestartProgress(true);
            return true;
        }

        /// <summary>
        /// 重新开始：只保留图鉴（collection，含每件藏品的数量/最高价/最佳品相），其余回到新档初始状态。
        /// keepFreeMode=true 时保持自由模式（escaped 继续为 true）；普通模式传 false。
        /// </summary>
        public void RestartProgress(bool keepFreeMode)
        {
            bool keepTutorialSeen = State.clawTutorialSeen;
            var keptCollection = new List<CollectionRecord>();
            foreach (var c in _collectionMap.Values)
            {
                if (c == null || c.count <= 0) continue;
                keptCollection.Add(new CollectionRecord
                {
                    itemId = c.itemId,
                    count = c.count,
                    bestPrice = c.bestPrice,
                    bestCond = c.bestCond
                });
            }
            State = new SaveData
            {
                collection = keptCollection,
                escaped = keepFreeMode,
                freeModeInitialized = keepFreeMode,
                clawTutorialSeen = keepTutorialSeen
            };
            RebuildMaps();
            Notify();
        }

        public void ResetSave()
        {
            State = new SaveData();
            RebuildMaps();
            Notify();
        }
    }
}
