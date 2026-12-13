using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Data
{
    [Serializable]
    public class StashedDoll
    {
        public int tier; // 0普通 / 1鎏金 / 2绯红
        public int themeIndex;
        public string name;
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
    public class SaveData
    {
        public long money = 0;
        public long totalEarned = 0;
        public bool escaped = false;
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
        public int maxCatchCount;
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
        private const string PrefKey = "BigCatchDoll_UnitySave_v1";

        public static readonly UpgradeDef[] UpgradeDefs =
        {
            new UpgradeDef
            {
                id = "clawSize",
                name = "巨型钛金爪",
                tag = "CLAW",
                desc = "扩大机械四爪张开跨度与物理兜底容积，一爪横扫大片娃娃堆",
                maxLevel = 12,
                baseCost = 8000,
                costScale = 1.92,
                effectText = lv => $"爪径 ×{1f + lv * 0.16f:F2}",
                nextEffectText = lv => $"爪径 ×{1f + (lv + 1) * 0.16f:F2}"
            },
            new UpgradeDef
            {
                id = "valueMult",
                name = "顶级拍卖行渠道",
                tag = "VALUE",
                desc = "提升所有藏品拍卖成交价百分比，直冲 1 亿元大关的核心引擎",
                maxLevel = 15,
                baseCost = 6500,
                costScale = 1.85,
                effectText = lv => $"售价 +{lv * 26}%",
                nextEffectText = lv => $"售价 +{(lv + 1) * 26}%"
            },
            new UpgradeDef
            {
                id = "clawGrip",
                name = "超导液压锁扣",
                tag = "GRIP",
                desc = "大幅增强爪瓣闭锁扭矩与最大抓取数量，满载上升更稳不滑落",
                maxLevel = 12,
                baseCost = 9500,
                costScale = 1.95,
                effectText = lv => $"单抓上限 {2 + lv * 2} 只",
                nextEffectText = lv => $"单抓上限 {2 + (lv + 1) * 2} 只"
            },
            new UpgradeDef
            {
                id = "luck",
                name = "欧皇透视雷达",
                tag = "LUCK",
                desc = "显著提升 5★ 耀金传说与 6★ 绯红神话出货率",
                maxLevel = 12,
                baseCost = 14000,
                costScale = 2.02,
                effectText = lv => $"幸运 +{lv * 14}%",
                nextEffectText = lv => $"幸运 +{(lv + 1) * 14}%"
            },
            new UpgradeDef
            {
                id = "clawSpeed",
                name = "涡轮龙门电机",
                tag = "SPEED",
                desc = "全面提升天车平移、下探、拉升与运送速度，节奏丝滑飞快",
                maxLevel = 8,
                baseCost = 7000,
                costScale = 1.88,
                effectText = lv => $"速度 ×{1f + lv * 0.16f:F2}",
                nextEffectText = lv => $"速度 ×{1f + (lv + 1) * 0.16f:F2}"
            },
            new UpgradeDef
            {
                id = "critSell",
                name = "富豪竞价暴击",
                tag = "CRIT",
                desc = "开卡拍卖时触发豪客抬价，有概率让整批总收益直接翻倍 2×",
                maxLevel = 10,
                baseCost = 18000,
                costScale = 2.05,
                effectText = lv => $"{lv * 5}% 概率 2× 暴击",
                nextEffectText = lv => $"{(lv + 1) * 5}% 概率 2× 暴击"
            }
        };

        public static readonly ConsumableDef[] ConsumableDefs =
        {
            new ConsumableDef
            {
                id = "fever_charm",
                name = "狂热幸运券 (下15抽)",
                tag = "FEVER",
                desc = "接下来 15 次拆娃 5★/6★ 概率暴涨，满屏金红光柱！",
                baseCost = 35000
            },
            new ConsumableDef
            {
                id = "gold_bless",
                name = "神娃点金脉冲",
                tag = "GOLD",
                desc = "立即将房间内 24 只普通娃娃点化为鎏金传说娃与绯红神话娃！",
                baseCost = 28000
            }
        };

        public SaveData State { get; private set; }
        private readonly Dictionary<string, int> _upgradeMap = new Dictionary<string, int>();
        private readonly Dictionary<string, CollectionRecord> _collectionMap = new Dictionary<string, CollectionRecord>();

        public event Action OnStateChanged;

        public GameStore()
        {
            Load();
        }

        public void Load()
        {
            State = null;
            if (PlayerPrefs.HasKey(PrefKey))
            {
                try
                {
                    string json = PlayerPrefs.GetString(PrefKey, "");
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

            RebuildMaps();
        }

        private void RebuildMaps()
        {
            _upgradeMap.Clear();
            foreach (var def in UpgradeDefs) _upgradeMap[def.id] = 0;
            if (State.upgrades != null)
            {
                foreach (var u in State.upgrades)
                {
                    if (_upgradeMap.ContainsKey(u.id))
                        _upgradeMap[u.id] = u.level;
                }
            }

            _collectionMap.Clear();
            if (State.collection != null)
            {
                foreach (var c in State.collection)
                {
                    if (!string.IsNullOrEmpty(c.itemId))
                        _collectionMap[c.itemId] = c;
                }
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

            string json = JsonUtility.ToJson(State);
            PlayerPrefs.SetString(PrefKey, json);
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

            return new ComputedPlayerStats
            {
                clawScale = 1f + uSize * 0.16f,
                maxCatchCount = 2 + uGrip * 2,
                valueMult = 1f + uVal * 0.26f,
                luckBonus = uLuck * 2.2f + (State.feverCharges > 0 ? 11f : 0f),
                speedMult = 1f + uSpd * 0.16f,
                critChance = uCrit * 0.05f,
                gripStrength = 1f + uGrip * 0.25f
            };
        }

        public void AddCaughtDolls(List<StashedDoll> dolls)
        {
            if (dolls == null || dolls.Count == 0) return;
            State.dollStash.AddRange(dolls);
            State.totalCaught += dolls.Count;
            Notify();
        }

        public List<StashedDoll> ConsumeDolls(int requestedCount)
        {
            int actual = Mathf.Min(requestedCount, State.dollStash.Count);
            var taken = new List<StashedDoll>(actual);
            for (int i = 0; i < actual; i++)
                taken.Add(State.dollStash[i]);
            State.dollStash.RemoveRange(0, actual);
            Notify();
            return taken;
        }

        public (List<PullResult> results, long totalEarned, bool critApplied) ExecuteGachaPull(int requestedCount)
        {
            var dolls = ConsumeDolls(requestedCount);
            var stats = GetComputedStats();
            var results = new List<PullResult>(dolls.Count);

            int localPity5 = State.pity5Counter;
            int localPity6 = State.pity6Counter;
            bool has5InBatch = false;

            for (int i = 0; i < dolls.Count; i++)
            {
                var d = dolls[i];
                RarityTier? minR = null;
                if (localPity6 >= 44)
                {
                    minR = RarityTier.Mythic6;
                }
                else if (localPity5 >= 9 || (dolls.Count >= 10 && i == dolls.Count - 1 && !has5InBatch))
                {
                    minR = RarityTier.Legend5;
                }

                var pull = CollectibleDatabase.RollItem(stats.luckBonus, stats.valueMult, minR, d.tier);
                if (pull.rarity >= RarityTier.Legend5)
                {
                    localPity5 = 0;
                    has5InBatch = true;
                }
                else
                {
                    localPity5++;
                }

                if (pull.rarity >= RarityTier.Mythic6) localPity6 = 0;
                else localPity6++;

                results.Add(pull);
            }

            bool critApplied = UnityEngine.Random.value < stats.critChance;
            long earned = 0;

            foreach (var r in results)
            {
                r.isCrit = critApplied;
                r.finalPrice = critApplied ? r.baseRolledPrice * 2L : r.baseRolledPrice;
                earned += r.finalPrice;
                State.totalOpened++;

                if (State.feverCharges > 0) State.feverCharges--;

                if (r.rarity >= RarityTier.Legend5) State.pity5Counter = 0;
                else State.pity5Counter++;

                if (r.rarity >= RarityTier.Mythic6) State.pity6Counter = 0;
                else State.pity6Counter++;

                switch (r.rarity)
                {
                    case RarityTier.Rare3: State.countR3++; break;
                    case RarityTier.Epic4: State.countR4++; break;
                    case RarityTier.Legend5: State.countR5++; break;
                    case RarityTier.Mythic6: State.countR6++; break;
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
                    rec.count++;
                    if (r.finalPrice > rec.bestPrice)
                    {
                        rec.bestPrice = r.finalPrice;
                        rec.bestCond = r.condition.label;
                    }
                }
            }

            State.money += earned;
            State.totalEarned += earned;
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
            if (id == "fever_charm") State.feverCharges += 15;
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
            State.escaped = true;
            Notify();
        }

        public void AddPlayTime(float dt)
        {
            State.playTimeSeconds += dt;
        }

        public void ResetSave()
        {
            State = new SaveData();
            RebuildMaps();
            Notify();
        }
    }
}
