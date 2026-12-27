using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CatchDoll.Data
{
    public enum RarityTier
    {
        Rare3 = 3,
        Epic4 = 4,
        Legend5 = 5,
        Mythic6 = 6
    }

    [Serializable]
    public class RarityVisualConfig
    {
        public RarityTier tier;
        public string displayName;
        public string englishTag;
        public Color primaryColor;
        public Color secondaryColor;
        public Color frameDarkColor;
        public Color glowColor;
        public float baseWeight;
        public float priceWeightExponent; // 同星级内物品权重 = (同星最高价 / basePrice)^该指数；0=等概率
    }

    [Serializable]
    public class ConditionGrade
    {
        public string id;
        public string label;
        public double multiplier;
        public float weight;
        public Color color;
    }

    [Serializable]
    public class CollectibleDef
    {
        public string id;
        public RarityTier rarity;
        public string name;
        public string category;
        /// <summary>固定价值：同一物品在任何形态/批次/开卡下都是这个价值；卡片面价 = round(basePrice × valueMult)。</summary>
        public long basePrice;
        /// <summary>为 true 时成交价格永远等于 basePrice，不受任何强化（售价倍率 / 富豪竞价加价）影响。默认 false。</summary>
        public bool price_unchanged;
        public string desc;
        public string glyph;
        public Color accent;
        public Color sub;
        public string icon;       // 可选：deepseek-flash 生成的自定义图标（data:image/png;base64,...）；非空时优先于图集 glyph
    }

    /// <summary>娃娃形态：只决定出货星数下限与外观强调，不参与定价或暴击。</summary>
    [Serializable]
    public class DollFormDef
    {
        public int tier;          // 0 普通 / 1 优质 / 2 稀有
        public string name;       // 普通 / 优质 / 稀有
        public RarityTier minRarity; // 3 / 4 / 5 星下限
        public string tag;        // 装饰用小标签
        public Color accent;      // 形态主色
        public Color glow;        // 光环 / 粒子色
    }

    [Serializable]
    public class PullResult
    {
        public CollectibleDef item;
        public RarityTier rarity;
        public ConditionGrade condition; // 兼容占位：恒为 NeutralCondition（成色随机与定价已取消，UI 不再展示）
        public long baseRolledPrice;
        public long finalPrice;   // 卡片面价（= round(固定价值 × valueMult)，不含整批加价）
        public long critBonus;    // 富豪竞价整批加价额：触发时 = finalPrice，否则 0
        public bool isNew;
        public bool isCrit;
        public int dollTier;
    }

    /// <summary>catalog.json 单件记录：颜色以 #RRGGBB 字符串存储，便于本地配表网站直接编辑。</summary>
    [Serializable]
    public class CatalogItemRecord
    {
        public string id;
        public int rarity;
        public string name;
        public string category;
        public long basePrice;
        public bool price_unchanged;
        public string desc;
        public string glyph;
        public string accent;
        public string sub;
        public string icon;       // 可选；缺省/空串时用 glyph 图集
    }

    [Serializable]
    public class CatalogFileRecord
    {
        public CatalogItemRecord[] items;
    }

    /// <summary>
    /// 48 件藏品目录、形态定义、稀有度配色、固定物品价值与严格星级价格带。
    /// 定价规则（2026-12-16 固定价值改版）：同一物品在任何形态/批次/开卡下价值固定，
    /// 卡片面价 = round(basePrice × valueMult)；成色（condition）与行情抖动（jitter）随机已移除。
    /// 运行时优先从 Resources/Catalog/catalog.json 加载，缺省或校验失败时回退内置列表。
    /// 经济口径：ExpectedFullClearBase = 1800 只 × 形态占比加权的固定价值期望。
    /// </summary>
    public static class CollectibleDatabase
    {
        public const long DefaultGoalMoney = 100_000_000L; // 默认 1 个亿目标；实际值由 game-config 的 expectedAmount（单位亿）设置
        private static long _goalMoney = DefaultGoalMoney;
        public static long GoalMoney { get { return _goalMoney; } }
        public static long NextGoalMoney { get { return _goalMoney * 10L; } }
        public static long GoalYi { get { return _goalMoney / 100_000_000L; } }
        public static string GoalYiText { get { return GoalYi.ToString(System.Globalization.CultureInfo.InvariantCulture); } }
        /// <summary>预期金额（亿）→ 元；非法值回退默认 1 亿。由 GameConfig.Apply 从 game-config.expectedAmount 设置。</summary>
        public static void SetExpectedAmount(long yi)
        {
            if (yi < 1) yi = 1;
            if (yi > 1_000_000) yi = 1_000_000;
            _goalMoney = yi * 100_000_000L;
        }
        public static string GoalTagline { get { return GoalYi == 1 ? "抓空娃娃山，凑齐一亿就逃跑" : "抓空娃娃山，凑齐" + GoalYiText + "亿就逃跑"; } }
        public static string GoalRoundSign { get { return GoalYi == 1 ? "一亿" : GoalYiText + "亿"; } }
        public static string GoalReachedToast { get { return GoalYiText + "亿到手！大门钥匙已到手"; } }
        public static string RestartToast { get { return "重新开始！新的 " + GoalYiText + " 亿挑战来了"; } }
        public static string NextGoalLabel { get { return "新目标：" + (GoalYi * 10L).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 亿"; } }
        public const int InitialDollCount = 1800;    // 与 GiantDollRoom.targetDollCount 初始值保持一致
        public const double FullClearMarginFactor = 1.15; // 期望全抓完相对（目标 + 全升级成本）的最低余量

        public const int CatalogItemCount = 48;
        public const string CatalogResourcePath = "Catalog/catalog";
        public const string CatalogAssetPath = "Assets/Resources/Catalog/catalog.json";

        /// <summary>世界生成时普通 / 优质 / 稀有形态的占比（与 GiantDollRoom.GeneratePile 的随机阈值一致）。</summary>
        public static readonly double[] FormSpawnWeights = { 0.85, 0.12, 0.03 };

        public static readonly DollFormDef[] Forms =
        {
            new DollFormDef
            {
                tier = 0, name = "普通", minRarity = RarityTier.Rare3, tag = "STANDARD",
                accent = Hex("#A99E8A"), glow = Hex("#4F9C88")
            },
            new DollFormDef
            {
                tier = 1, name = "优质", minRarity = RarityTier.Epic4, tag = "PREMIUM",
                accent = Hex("#C9A35B"), glow = Hex("#E4C47E")
            },
            new DollFormDef
            {
                tier = 2, name = "稀有", minRarity = RarityTier.Legend5, tag = "RARE",
                accent = Hex("#C24C58"), glow = Hex("#E4C47E")
            }
        };

        // 星级配色采用「午夜玻璃珍品店」色板：3★ 玉青 / 4★ 暮紫 / 5★ 黄铜 / 6★ 绛红。
        public static readonly Dictionary<RarityTier, RarityVisualConfig> Rarities = new Dictionary<RarityTier, RarityVisualConfig>
        {
            [RarityTier.Rare3] = new RarityVisualConfig
            {
                tier = RarityTier.Rare3,
                displayName = "3★ 精良",
                englishTag = "RARE",
                primaryColor = Hex("#6FA8A0"),
                secondaryColor = Hex("#3F6F68"),
                frameDarkColor = Hex("#10231F"),
                glowColor = new Color(0.435f, 0.659f, 0.627f, 0.75f),
                baseWeight = 64f,
                priceWeightExponent = 0.5f
            },
            [RarityTier.Epic4] = new RarityVisualConfig
            {
                tier = RarityTier.Epic4,
                displayName = "4★ 史诗",
                englishTag = "EPIC",
                primaryColor = Hex("#9A82B8"),
                secondaryColor = Hex("#5E4A78"),
                frameDarkColor = Hex("#201A2B"),
                glowColor = new Color(0.604f, 0.510f, 0.722f, 0.85f),
                baseWeight = 25f,
                priceWeightExponent = 0.5f
            },
            [RarityTier.Legend5] = new RarityVisualConfig
            {
                tier = RarityTier.Legend5,
                displayName = "5★ 传说",
                englishTag = "LEGEND",
                primaryColor = Hex("#D8B25C"),
                secondaryColor = Hex("#8A6A2E"),
                frameDarkColor = Hex("#2A2113"),
                glowColor = new Color(0.847f, 0.698f, 0.361f, 0.95f),
                baseWeight = 9.0f,
                priceWeightExponent = 0.5f
            },
            [RarityTier.Mythic6] = new RarityVisualConfig
            {
                tier = RarityTier.Mythic6,
                displayName = "6★ 神话",
                englishTag = "MYTHIC",
                primaryColor = Hex("#C24C58"),
                secondaryColor = Hex("#7E2A34"),
                frameDarkColor = Hex("#2A1216"),
                glowColor = new Color(0.761f, 0.298f, 0.345f, 1.0f),
                baseWeight = 2.0f,
                priceWeightExponent = 0.5f
            }
        };

        /// <summary>
        /// 兼容占位：成色随机与成色定价已取消（固定价值改版），PullResult.condition 恒指向该中性占位，
        /// label 为空、不参与任何定价；旧 UI 读取 label 时会自然回退为只显示类别。
        /// </summary>
        public static readonly ConditionGrade NeutralCondition = new ConditionGrade
        {
            id = "fixed", label = "", multiplier = 1.0, weight = 1f, color = new Color(1f, 1f, 1f, 0f)
        };

        /// <summary>当前生效的 48 件藏品目录；由静态构造函数从内置默认列表与 catalog.json 中择一填充。</summary>
        public static readonly List<CollectibleDef> AllItems;

        private static Dictionary<string, CollectibleDef> _byId;
        private static Dictionary<RarityTier, List<CollectibleDef>> _byRarity;
        private static readonly long[] _bandMin = new long[7];
        private static readonly long[] _bandMax = new long[7];

        static CollectibleDatabase()
        {
            AllItems = BuildDefaultCatalog();
            var loaded = TryLoadCatalogFromResources();
            if (loaded != null) AllItems = loaded;
            RebuildIndex();
        }

        // ================= 形态辅助 =================

        private static int FormIndex(int tier)
        {
            return Mathf.Clamp(tier, 0, Forms.Length - 1);
        }

        public static string GetFormName(int tier)
        {
            return Forms[FormIndex(tier)].name;
        }

        public static Color GetFormAccent(int tier)
        {
            return Forms[FormIndex(tier)].accent;
        }

        public static Color GetFormGlow(int tier)
        {
            return Forms[FormIndex(tier)].glow;
        }

        public static RarityTier GetFormMinRarity(int tier)
        {
            return Forms[FormIndex(tier)].minRarity;
        }

        // ================= 索引与价格带 =================

        private static void EnsureIndex()
        {
            if (_byId != null) return;
            RebuildIndex();
        }

        private static void RebuildIndex()
        {
            _byId = new Dictionary<string, CollectibleDef>(StringComparer.Ordinal);
            _byRarity = new Dictionary<RarityTier, List<CollectibleDef>>
            {
                [RarityTier.Rare3] = new List<CollectibleDef>(),
                [RarityTier.Epic4] = new List<CollectibleDef>(),
                [RarityTier.Legend5] = new List<CollectibleDef>(),
                [RarityTier.Mythic6] = new List<CollectibleDef>()
            };
            for (int r = 0; r < _bandMin.Length; r++) { _bandMin[r] = long.MaxValue; _bandMax[r] = long.MinValue; }
            foreach (var it in AllItems)
            {
                if (it == null) continue;
                if (Rarities.TryGetValue(it.rarity, out var rarityStyle))
                {
                    // accent/sub 以星级表为唯一来源；catalog 中同字段仅作兼容/导出派生值。
                    it.accent = rarityStyle.primaryColor;
                    it.sub = rarityStyle.secondaryColor;
                }
                if (!string.IsNullOrEmpty(it.id)) _byId[it.id] = it;
                int r = (int)it.rarity;
                if (r >= (int)RarityTier.Rare3 && r <= (int)RarityTier.Mythic6)
                {
                    _byRarity[it.rarity].Add(it);
                    if (it.basePrice < _bandMin[r]) _bandMin[r] = it.basePrice;
                    if (it.basePrice > _bandMax[r]) _bandMax[r] = it.basePrice;
                }
            }
            for (int r = 0; r < _bandMin.Length; r++)
            {
                if (_bandMin[r] == long.MaxValue) { _bandMin[r] = 0; _bandMax[r] = 0; }
            }
        }

        /// <summary>已应用的星级表条数；0 表示使用代码默认色板/权重。</summary>
        public static int RarityConfigApplied { get; private set; }

        /// <summary>
        /// 应用 game-config.json 的 rarities：accent/sub → 星级主/次色（并派生到所有同星物品的备用图标色），
        /// baseWeight → 基础星级权重，priceWeightExponent → 同星价格反比权重指数。
        /// 非法字段保留该星级默认值，不破坏运行时。
        /// </summary>
        public static int ApplyRarityConfig(RarityConfigRecord[] records)
        {
            RarityConfigApplied = 0;
            if (records == null) return 0;
            foreach (var rec in records)
            {
                if (rec == null) continue;
                RarityTier tier;
                if (rec.rarity < (int)RarityTier.Rare3 || rec.rarity > (int)RarityTier.Mythic6) continue;
                tier = (RarityTier)rec.rarity;
                if (!Rarities.TryGetValue(tier, out var style)) continue;
                if (ColorUtility.TryParseHtmlString(rec.accent, out var accent)) style.primaryColor = accent;
                if (ColorUtility.TryParseHtmlString(rec.sub, out var sub)) style.secondaryColor = sub;
                if (!double.IsNaN(rec.baseWeight) && !double.IsInfinity(rec.baseWeight) && rec.baseWeight > 0)
                    style.baseWeight = (float)Math.Min(10000.0, Math.Max(0.01, rec.baseWeight));
                if (!double.IsNaN(rec.priceWeightExponent) && !double.IsInfinity(rec.priceWeightExponent))
                    style.priceWeightExponent = (float)Math.Min(2.0, Math.Max(0.0, rec.priceWeightExponent));
                RarityConfigApplied++;
            }
            if (RarityConfigApplied > 0)
            {
                foreach (var it in AllItems)
                {
                    if (it == null) continue;
                    if (Rarities.TryGetValue(it.rarity, out var style))
                    {
                        it.accent = style.primaryColor;
                        it.sub = style.secondaryColor;
                    }
                }
            }
            return RarityConfigApplied;
        }

        public static CollectibleDef GetById(string id)
        {
            EnsureIndex();
            return id != null && _byId.TryGetValue(id, out var d) ? d : null;
        }

        /// <summary>返回该星级所有物品 basePrice 的最小 / 最大值构成的价格带；无物品时均为 0。</summary>
        public static void GetPriceBand(RarityTier rarity, out long minPrice, out long maxPrice)
        {
            EnsureIndex();
            int r = (int)rarity;
            if (r >= (int)RarityTier.Rare3 && r <= (int)RarityTier.Mythic6)
            {
                minPrice = _bandMin[r];
                maxPrice = _bandMax[r];
            }
            else
            {
                minPrice = 0;
                maxPrice = 0;
            }
        }

        /// <summary>固定价值口径：某星级单件期望面价 = 该星级物品按「同星价格权重」加权后的 basePrice 期望。</summary>
        public static double ExpectedBasePriceForRarity(RarityTier rarity)
        {
            EnsureIndex();
            var list = _byRarity[rarity];
            if (list.Count == 0) return 0;
            double exponent = Rarities[rarity].priceWeightExponent;
            if (double.IsNaN(exponent) || double.IsInfinity(exponent) || exponent <= 0.0001) exponent = 0;
            if (exponent <= 0)
            {
                double sum = 0;
                foreach (var it in list) sum += it.basePrice;
                return sum / list.Count;
            }
            long maxPrice = 0;
            foreach (var it in list) if (it.basePrice > maxPrice) maxPrice = it.basePrice;
            double weightSum = 0, weighted = 0;
            foreach (var it in list)
            {
                double w = Math.Pow(maxPrice / (double)Math.Max(1L, it.basePrice), exponent);
                weightSum += w;
                weighted += w * it.basePrice;
            }
            return weightSum > 0 ? weighted / weightSum : 0;
        }

        /// <summary>无暴击、valueMult=1、无幸运加成时，某形态单件的期望面价（固定价值；星数池按该形态下限过滤）。</summary>
        public static double ExpectedBasePriceForForm(int formTier)
        {
            EnsureIndex();
            int floor = (int)Forms[FormIndex(formTier)].minRarity;
            double weightSum = 0, acc = 0;
            for (int r = (int)RarityTier.Rare3; r <= (int)RarityTier.Mythic6; r++)
            {
                if (r < floor) continue;
                double w = Rarities[(RarityTier)r].baseWeight;
                if (w <= 0) continue;
                weightSum += w;
                acc += w * ExpectedBasePriceForRarity((RarityTier)r);
            }
            return weightSum > 0 ? acc / weightSum : 0;
        }

        /// <summary>
        /// 期望全抓完基础总值（无售价升级、无幸运升级、无暴击；固定价值口径）。
        /// 口径：InitialDollCount 只娃娃，形态占比 FormSpawnWeights，每个形态按星级权重池取固定价值均值。
        /// </summary>
        public static double ExpectedFullClearValue()
        {
            EnsureIndex();
            double weightSum = 0, perDoll = 0;
            for (int f = 0; f < Forms.Length; f++)
            {
                double w = f < FormSpawnWeights.Length ? FormSpawnWeights[f] : 0;
                if (w <= 0) continue;
                weightSum += w;
                perDoll += w * ExpectedBasePriceForForm(f);
            }
            if (weightSum <= 0) return 0;
            return perDoll / weightSum * InitialDollCount;
        }

        public static long ExpectedFullClearBase()
        {
            return (long)Math.Round(ExpectedFullClearValue());
        }

        // ================= 抽卡定价（固定价值） =================

        /// <summary>
        /// 固定价值定价：面价 = 物品固定价值 basePrice × valueMult（非有限或非正倍率按 1 处理）。
        /// 同一物品在同一 valueMult 下永远得到同一个价格；与形态、批次、开卡顺序无关。
        /// </summary>
        public static double ComputeFixedPrice(CollectibleDef item, float valueMult)
        {
            if (item == null) return 0;
            if (item.price_unchanged) return Math.Max(0L, item.basePrice);
            if (float.IsNaN(valueMult) || float.IsInfinity(valueMult) || valueMult <= 0) valueMult = 1f;
            double price = item.basePrice * (double)valueMult;
            return price < 0 ? 0 : price;
        }

        /// <summary>
        /// 兼容旧调用签名：固定价值语义下成色 cond 与抖动 jitter 不再参与定价，等价于 ComputeFixedPrice(item, valueMult)。
        /// 保留签名仅避免外部旧调用点编译中断；新代码请使用 ComputeFixedPrice。
        /// </summary>
        public static double ComputeBandPrice(CollectibleDef item, ConditionGrade cond, float jitter, float valueMult)
        {
            return ComputeFixedPrice(item, valueMult);
        }

        /// <param name="luckBonus">幸运权重输入（升级 + 狂热券）；只影响星级/物品抽取概率，不影响物品价值。</param>
        /// <param name="valueMult">售价倍率；面价 = round(固定价值 × valueMult)。</param>
        /// <param name="minRarity">保底等额外星级下限。</param>
        /// <param name="dollTier">娃娃形态 0/1/2，只决定星级下限，不改变价格/权重。</param>
        public static PullResult RollItem(float luckBonus, float valueMult, RarityTier? minRarity, int dollTier)
        {
            EnsureIndex();
            // 公共入口对损坏存档/外部调用的非有限值防护，正常升级参数不受影响。
            if (float.IsNaN(luckBonus) || float.IsInfinity(luckBonus)) luckBonus = 0;
            luckBonus = Mathf.Clamp(luckBonus, 0, 100);
            if (float.IsNaN(valueMult) || float.IsInfinity(valueMult) || valueMult <= 0) valueMult = 1;
            valueMult = Mathf.Clamp(valueMult, 0.01f, 100f);
            dollTier = FormIndex(dollTier);

            // 稀有度池：权重只由幸运决定；形态与保底只作为星级下限过滤。
            float w3 = Mathf.Max(14f, Rarities[RarityTier.Rare3].baseWeight - luckBonus * 2.2f);
            float w4 = Rarities[RarityTier.Epic4].baseWeight + luckBonus * 1.15f;
            float w5 = Rarities[RarityTier.Legend5].baseWeight + luckBonus * 1.1f;
            float w6 = Rarities[RarityTier.Mythic6].baseWeight + luckBonus * 0.45f;

            int floor = (int)Forms[dollTier].minRarity;
            if (minRarity.HasValue) floor = Math.Max(floor, (int)minRarity.Value);
            floor = Mathf.Clamp(floor, (int)RarityTier.Rare3, (int)RarityTier.Mythic6);

            var poolWeights = new List<(RarityTier r, float w)>
            {
                (RarityTier.Rare3, w3),
                (RarityTier.Epic4, w4),
                (RarityTier.Legend5, w5),
                (RarityTier.Mythic6, w6)
            };
            poolWeights.RemoveAll(x => (int)x.r < floor);
            if (poolWeights.Count == 0) poolWeights.Add((RarityTier.Mythic6, Mathf.Max(0.01f, w6)));

            float totalW = 0f;
            foreach (var pw in poolWeights) totalW += Mathf.Max(0f, pw.w);
            if (totalW <= 0f)
            {
                poolWeights.Clear();
                poolWeights.Add((RarityTier.Mythic6, 1f));
                totalW = 1f;
            }
            float pick = UnityEngine.Random.Range(0f, totalW);
            RarityTier rarity = poolWeights[poolWeights.Count - 1].r;
            foreach (var pw in poolWeights)
            {
                pick -= Mathf.Max(0f, pw.w);
                if (pick <= 0f)
                {
                    rarity = pw.r;
                    break;
                }
            }

            var items = _byRarity[rarity];
            CollectibleDef chosenItem;
            float priceExp = Rarities[rarity].priceWeightExponent;
            if (!float.IsNaN(priceExp) && !float.IsInfinity(priceExp) && priceExp > 0.0001f && items.Count > 1)
            {
                // 同星级按价格反比加权：越贵权重越低（指数 0 = 等概率；1 = 严格 1/basePrice）。
                long maxPrice = 0;
                foreach (var it in items) if (it.basePrice > maxPrice) maxPrice = it.basePrice;
                double total = 0;
                foreach (var it in items) total += Math.Pow(maxPrice / (double)Math.Max(1L, it.basePrice), priceExp);
                double roll = UnityEngine.Random.value * total;
                chosenItem = items[items.Count - 1];
                foreach (var it in items)
                {
                    roll -= Math.Pow(maxPrice / (double)Math.Max(1L, it.basePrice), priceExp);
                    if (roll <= 0) { chosenItem = it; break; }
                }
            }
            else
            {
                chosenItem = items[UnityEngine.Random.Range(0, items.Count)];
            }

            // 固定价值：同一物品任何形态/批次/开卡下同价；成色与行情抖动的随机抽取已移除。
            long price = (long)Math.Round(ComputeFixedPrice(chosenItem, valueMult));
            if (price < 0) price = 0;

            return new PullResult
            {
                item = chosenItem,
                rarity = rarity,
                condition = NeutralCondition,
                baseRolledPrice = price,
                finalPrice = price,
                critBonus = 0,
                dollTier = dollTier
            };
        }

        public static string FormatMoney(long amount, bool compact = false)
        {
            if (compact)
            {
                if (amount >= 100_000_000L)
                    return $"¥{amount / 100_000_000.0:F2}亿";
                if (amount >= 10_000L)
                {
                    double w = amount / 10_000.0;
                    return amount >= 1_000_000L ? $"¥{w:F1}万" : $"¥{w:F2}万";
                }
                return $"¥{amount:N0}";
            }
            return $"¥{amount:N0}";
        }

        public static string StarsString(RarityTier r)
        {
            return new string('★', (int)r);
        }

        // ================= 目录校验 / 导入导出 =================

        /// <summary>校验当前生效目录；返回空字符串表示通过，否则逐行列出问题。</summary>
        public static string ValidateCatalog()
        {
            EnsureIndex();
            return ValidateItems(AllItems);
        }

        /// <summary>解析并校验任意 catalog.json 文本（不改变当前生效目录）；返回空字符串表示通过。</summary>
        public static string ValidateCatalogJson(string json)
        {
            var parsed = ParseCatalogJson(json, out string parseError);
            if (parsed == null) return parseError ?? "目录 JSON 解析失败";
            return ValidateItems(parsed);
        }

        private static string ValidateItems(List<CollectibleDef> items)
        {
            var errors = new List<string>();
            if (items == null) return "目录为空";
            if (items.Count == 0) errors.Add("目录至少需要 1 件藏品");
            if (items.Count > 200) errors.Add($"目录最多支持 200 件藏品，当前 {items.Count} 件");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var bandMin = new long?[7];
            var bandMax = new long?[7];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it == null) { errors.Add($"第 {i + 1} 项为空"); continue; }
                string id = it.id == null ? "" : it.id.Trim();
                string label = id.Length > 0 ? id : $"第 {i + 1} 项";
                if (id.Length == 0) errors.Add($"第 {i + 1} 项缺少 id");
                else if (!seen.Add(id)) errors.Add($"重复 id：{id}");
                if (string.IsNullOrWhiteSpace(it.name)) errors.Add($"{label}：缺少名称 name");
                if (string.IsNullOrWhiteSpace(it.category)) errors.Add($"{label}：缺少类别 category");
                if (string.IsNullOrWhiteSpace(it.desc)) errors.Add($"{label}：缺少描述 desc");
                if (string.IsNullOrWhiteSpace(it.glyph)) errors.Add($"{label}：缺少 glyph（缺字）");
                int r = (int)it.rarity;
                if (r < (int)RarityTier.Rare3 || r > (int)RarityTier.Mythic6) errors.Add($"{label}：星级 {r} 越界（需 3–6 星）");
                if (it.basePrice <= 0) errors.Add($"{label}：basePrice 必须大于 0");
                if (it.accent.a <= 0f) errors.Add($"{label}：accent 颜色无效");
                if (it.sub.a <= 0f) errors.Add($"{label}：sub 颜色无效");
                if (!string.IsNullOrEmpty(it.icon) && !IsValidIconDataUrl(it.icon, out string iconError)) errors.Add($"{label}：{iconError}");
                if (r >= (int)RarityTier.Rare3 && r <= (int)RarityTier.Mythic6)
                {
                    if (!bandMin[r].HasValue || it.basePrice < bandMin[r].Value) bandMin[r] = it.basePrice;
                    if (!bandMax[r].HasValue || it.basePrice > bandMax[r].Value) bandMax[r] = it.basePrice;
                }
            }

            for (int r = (int)RarityTier.Rare3; r <= (int)RarityTier.Mythic6; r++)
            {
                if (!bandMin[r].HasValue) { errors.Add($"{r}★ 没有任何物品"); continue; }
                if (r < (int)RarityTier.Mythic6 && bandMin[r + 1].HasValue && bandMax[r].Value >= bandMin[r + 1].Value)
                    errors.Add($"价格带重叠：{r}★ 上限 {bandMax[r].Value} 不低于 {r + 1}★ 下限 {bandMin[r + 1].Value}");
            }
            return errors.Count == 0 ? "" : string.Join("\n", errors);
        }

        /// <summary>
        /// 解析 catalog.json 文本为目录列表；仅做结构/颜色解析，完整语义校验需再调用 ValidateItems。
        /// </summary>
        public static List<CollectibleDef> ParseCatalogJson(string json, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "目录 JSON 为空"; return null; }
            CatalogFileRecord file;
            try
            {
                file = JsonUtility.FromJson<CatalogFileRecord>(json);
            }
            catch (Exception e)
            {
                error = "目录 JSON 解析失败：" + e.Message;
                return null;
            }
            if (file == null || file.items == null) { error = "目录 JSON 缺少 items 数组"; return null; }
            var list = new List<CollectibleDef>(file.items.Length);
            for (int i = 0; i < file.items.Length; i++)
            {
                var rec = file.items[i];
                if (rec == null) { error = $"第 {i + 1} 项为空"; return null; }
                if (!ColorUtility.TryParseHtmlString(rec.accent, out var accent))
                {
                    error = $"{rec.id}：accent 颜色无法解析（{rec.accent}）";
                    return null;
                }
                if (!ColorUtility.TryParseHtmlString(rec.sub, out var sub))
                {
                    error = $"{rec.id}：sub 颜色无法解析（{rec.sub}）";
                    return null;
                }
                list.Add(new CollectibleDef
                {
                    id = rec.id,
                    rarity = (RarityTier)rec.rarity,
                    name = rec.name,
                    category = rec.category,
                    basePrice = rec.basePrice,
                    price_unchanged = rec.price_unchanged,
                    desc = rec.desc,
                    glyph = rec.glyph,
                    accent = accent,
                    sub = sub,
                    icon = rec.icon ?? ""
                });
            }
            return list;
        }

        /// <summary>可选自定义图标：仅接受 PNG data URL，解码后 384×384 左右、不超过 512KB；非法时回退 glyph 图集。</summary>
        public static bool IsValidIconDataUrl(string icon, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(icon)) return true;
            const string prefix = "data:image/png;base64,";
            if (!icon.StartsWith(prefix, StringComparison.Ordinal)) { error = "icon 必须为 data:image/png;base64,... 的自定义图标"; return false; }
            string b64 = icon.Substring(prefix.Length);
            if (b64.Length == 0 || b64.Length > 720000) { error = "icon 自定义图标数据为空或过大（限制 512KB PNG）"; return false; }
            try
            {
                byte[] bytes = Convert.FromBase64String(b64);
                if (bytes.Length < 8 || bytes.Length > 540000) { error = "icon 自定义图标数据为空或过大（限制 512KB PNG）"; return false; }
                if (bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47) { error = "icon 自定义图标必须是 PNG 图片"; return false; }
                return true;
            }
            catch (FormatException) { error = "icon 自定义图标 base64 无法解析"; return false; }
        }

        private static List<CollectibleDef> TryLoadCatalogFromResources()
        {
            try
            {
                var asset = Resources.Load<TextAsset>(CatalogResourcePath);
                if (asset == null || string.IsNullOrEmpty(asset.text)) return null;
                var parsed = ParseCatalogJson(asset.text, out string parseError);
                if (parsed == null)
                {
                    Debug.LogWarning("[CollectibleDatabase] catalog.json 加载失败，回退内置目录：" + parseError);
                    return null;
                }
                string validation = ValidateItems(parsed);
                if (validation.Length > 0)
                {
                    Debug.LogWarning("[CollectibleDatabase] catalog.json 校验失败，回退内置目录：\n" + validation);
                    return null;
                }
                return parsed;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CollectibleDatabase] catalog.json 加载异常，回退内置目录：" + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 重新读取 Resources/Catalog/catalog.json 并替换当前目录（Unity Editor 配表热重载用）。
        /// 先解析+完整校验，失败时保持旧目录不变并返回错误文本；成功返回空串。
        /// </summary>
        public static string ReloadFromResources()
        {
            var asset = Resources.Load<TextAsset>(CatalogResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text)) return "catalog.json 未找到或为空";
            var parsed = ParseCatalogJson(asset.text, out string parseError);
            if (parsed == null) return parseError ?? "catalog.json 解析失败";
            string validation = ValidateItems(parsed);
            if (validation.Length > 0) return validation;
            AllItems.Clear();
            AllItems.AddRange(parsed);
            RebuildIndex();
            return "";
        }

        /// <summary>把当前目录导出为与 Assets/Resources/Catalog/catalog.json 相同格式的 JSON（2 空格缩进）。</summary>
        public static string ExportCatalogJson()
        {
            EnsureIndex();
            var sb = new StringBuilder(16384);
            sb.Append("{\n  \"items\": [\n");
            for (int i = 0; i < AllItems.Count; i++)
            {
                var it = AllItems[i];
                sb.Append("    {\n");
                sb.Append("      \"id\": ").Append(JsonString(it.id)).Append(",\n");
                sb.Append("      \"rarity\": ").Append((int)it.rarity).Append(",\n");
                sb.Append("      \"name\": ").Append(JsonString(it.name)).Append(",\n");
                sb.Append("      \"category\": ").Append(JsonString(it.category)).Append(",\n");
                sb.Append("      \"basePrice\": ").Append(it.basePrice.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(",\n");
                sb.Append("      \"price_unchanged\": ").Append(it.price_unchanged ? "true" : "false").Append(",\n");
                sb.Append("      \"desc\": ").Append(JsonString(it.desc)).Append(",\n");
                sb.Append("      \"glyph\": ").Append(JsonString(it.glyph)).Append(",\n");
                sb.Append("      \"accent\": ").Append(JsonString(ToHex(it.accent))).Append(",\n");
                sb.Append("      \"sub\": ").Append(JsonString(ToHex(it.sub)));
                if (!string.IsNullOrEmpty(it.icon)) sb.Append(",\n      \"icon\": ").Append(JsonString(it.icon));
                sb.Append("\n");
                sb.Append("    }").Append(i < AllItems.Count - 1 ? "," : "").Append("\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static string JsonString(string value)
        {
            if (value == null) return "null";
            var sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // ================= 默认目录（与 catalog.json 保持一致） =================

        private static List<CollectibleDef> BuildDefaultCatalog()
        {
            // 固定价值目录（2026-12-16 改版）：basePrice 即同一物品的固定价值/卡片面价（valueMult=1）。
            // 由旧随机定价的期望重算而来：newBase = round(lo + (hi-lo) * (0.55*oldPos + 0.35*E[成色归一] + 0.10*0.5))，
            // 旧目录 E[成色归一]=0.22557692307692306；结果保留旧 EFC≈1.66 亿与 3★<4★<5★<6★ 严格价格带。
            return new List<CollectibleDef>
            {
                // ================= 3★ 精良：固定价值区间 4,660 ~ 10,204 =================
                Item("i301", RarityTier.Rare3, "复古游戏卡带", "怀旧潮玩", 4660, "八位机时代的绝版金卡，外壳磨得发亮，仍能读出像素小人的呼吸。据说这是某间午夜游戏厅最后一盘未开封的存货。", "cassette", "#6FA8A0", "#3F6F68"),
                Item("i302", RarityTier.Rare3, "蓝釉招财猫", "工艺摆件", 5045, "老窑烧出的蓝釉小猫高举左手，铃铛里塞着一枚旧铜钱。据说把它放在收银台边，深夜也会替主人招来一点好运。", "cat", "#6FA8A0", "#3F6F68"),
                Item("i303", RarityTier.Rare3, "海盐汽水盲盒", "潮流手办", 5430, "透明瓶身里浮着细小的气泡，摇晃时会发出海浪退潮般的沙沙声。打开盲盒的人总会先闻到一股咸咸的夏日海风。", "bottle", "#6FA8A0", "#3F6F68"),
                Item("i304", RarityTier.Rare3, "发条铁皮机器人", "复古玩具", 5892, "拧紧发条后，它会迈着僵硬的方步前进，胸口偶尔迸出几点橙色火星。旧货摊主说，它的出厂年份比微波炉还早。", "robot", "#6FA8A0", "#3F6F68"),
                Item("i305", RarityTier.Rare3, "极光玻璃弹珠", "奇珍异宝", 6354, "球心封着一缕翠绿与紫罗兰交织的极光，转动时像有小型星云在玻璃里流动。孩子们曾用它赢下整条巷子的玻璃珠。", "orb", "#6FA8A0", "#3F6F68"),
                Item("i306", RarityTier.Rare3, "霓虹唱片黑胶", "影音典藏", 6893, "千禧年夜店限量发行的彩胶唱片，沟槽里压着一段从未公开的混音。夜深时放到唱机上，封套边缘会映出淡淡的虹光。", "vinyl", "#6FA8A0", "#3F6F68"),
                Item("i307", RarityTier.Rare3, "银壳拍立得", "经典器械", 7432, "银色金属机身带着细密划痕，快门声却依旧清脆利落。每张吐出的相纸都会慢慢浮出一点旧街区的暖色。", "camera", "#6FA8A0", "#3F6F68"),
                Item("i308", RarityTier.Rare3, "冰晶雪花八音盒", "机械艺品", 7971, "打开盒盖，一枚六角冰晶会缓缓旋转，奏出冬夜圆舞曲。雪花是用真正的冰洲石薄片打磨而成。", "musicbox", "#6FA8A0", "#3F6F68"),
                Item("i309", RarityTier.Rare3, "青花瓷茶宠", "东方器物", 8510, "青花小兽盘在茶盘一角，浇上热茶便会从釉色里泛出一层浅浅的绯色。老茶客说它喝过的茶比人还多。", "vase", "#6FA8A0", "#3F6F68"),
                Item("i310", RarityTier.Rare3, "深海蓝托帕石", "天然原矿", 9049, "从深海矿脉切出的冰蓝裸石，切割面干净得像一汪不会起风的水。对光时可见内部细如游丝的天然冰裂。", "gem", "#6FA8A0", "#3F6F68"),
                Item("i311", RarityTier.Rare3, "航天员徽章套装", "纪念徽章", 9588, "三枚纯银珐琅徽章纪念同一艘飞船的入轨、对接与返航，背面的编号各不相同。收藏者常把它们并排摆在绒布盒里。", "badge", "#6FA8A0", "#3F6F68"),
                Item("i312", RarityTier.Rare3, "镀铬赛博耳机", "潮流数码", 10204, "镜面镀铬外壳反射着桌灯，耳罩内衬却柔软得像旧沙发。它是某位调音师离职时带走的限量监听款。", "headset", "#6FA8A0", "#3F6F68"),

                // ================= 4★ 史诗：固定价值区间 25,250 ~ 51,738 =================
                Item("i401", RarityTier.Epic4, "紫晶占星怀表", "机械表具", 25250, "表盖内嵌一片紫晶，月相盘随着发条缓慢运行，能显示当夜的潮汐与星座。每到整点，表芯会发出极轻的一声钟响。", "watch", "#9A82B8", "#5E4A78"),
                Item("i402", RarityTier.Epic4, "暗夜机甲手办", "潮流手办", 27098, "电镀紫与枪灰相间的限量涂装，关节可动，指节处刻着细密的装甲编号。底座背面印着一位已退休原型师的签名。", "mecha", "#9A82B8", "#5E4A78"),
                Item("i403", RarityTier.Epic4, "薰衣草琉璃香水", "宫廷奢品", 29254, "百年工坊吹制的水晶瓶身，盛着琥珀色的薰衣草香精，瓶塞是手工打磨的琉璃珠。开瓶时先是花香，随后是一缕冷冽的松木。", "perfume", "#9A82B8", "#5E4A78"),
                Item("i404", RarityTier.Epic4, "电音全息合成器", "传奇乐器", 31718, "琴键上方悬浮着会随音高流动的全息波形，面板上有传奇制作人的亲笔签名。它的模拟滤波器据说是用旧电台零件改的。", "synth", "#9A82B8", "#5E4A78"),
                Item("i405", RarityTier.Epic4, "星云魔方密匣", "神秘古玩", 34182, "钛合金盒面刻着星图，转动每一面都会听到极轻的机括声。传说只有按正确星序拼合，暗格才会弹出一枚银色钥匙。", "cube", "#9A82B8", "#5E4A78"),
                Item("i406", RarityTier.Epic4, "幻蝶标本油画", "当代艺术", 36646, "画框里封着一只完整的蓝闪蝶，磷粉在暗处会泛出幽紫微光。画家在翅膀下藏了一行极小的拉丁文题记。", "butterfly", "#9A82B8", "#5E4A78"),
                Item("i407", RarityTier.Epic4, "夜光紫玉扳指", "东方古玉", 39110, "春带彩紫玉打磨的扳指，白天温润如脂，入夜后会透出一层朦胧的紫光。内壁留着上一位主人的指温弧度。", "ring", "#9A82B8", "#5E4A78"),
                Item("i408", RarityTier.Epic4, "浮空磁悬地球仪", "黑科技品", 41574, "球体悬在黄铜底座上方缓缓自转，星图经纬是用极细的银线蚀刻而成。底座里藏着一枚老式罗盘。", "globe", "#9A82B8", "#5E4A78"),
                Item("i409", RarityTier.Epic4, "黑曜石武士面具", "民俗珍品", 44038, "匠人用整块黑曜石打磨出眉骨与颧线，边缘以紫金描出云纹。面具内侧还留着淡淡的松烟香。", "mask", "#9A82B8", "#5E4A78"),
                Item("i410", RarityTier.Epic4, "紫罗兰星光蓝宝", "顶级珠宝", 46502, "六射星线在紫罗兰底色上流动，转动角度时像有一朵小花在宝石里开合。它来自一座早已封矿的老坑。", "gem2", "#9A82B8", "#5E4A78"),
                Item("i411", RarityTier.Epic4, "限量联名潮流鞋", "球鞋藏品", 49120, "全球仅三百双的联名配色，鞋盒里附着一张手写数字卡和原厂缎带。鞋底的紫罗兰色胶边仍带着未下地的光泽。", "sneaker", "#9A82B8", "#5E4A78"),
                Item("i412", RarityTier.Epic4, "秘银炼金术天平", "奇珍古玩", 51738, "黄铜与秘银打造的古老天平，托盘灵敏度至今能称出一粒灰尘的重量。底座刻着炼金术士的箴言：轻与重皆是幻象。", "scale", "#9A82B8", "#5E4A78"),

                // ================= 5★ 传说：固定价值区间 141,423 ~ 290,803 =================
                Item("i501", RarityTier.Legend5, "24K黄金招财熊", "潮玩之王", 141423, "千足金箔满覆的联名金熊，掌心托着一枚可转动的玉璧。出窑时金箔在灯光下会泛起近乎液态的暖光。", "bear", "#D8B25C", "#8A6A2E"),
                Item("i502", RarityTier.Legend5, "陀飞轮镂空金表", "高定腕表", 152203, "玫瑰金表壳内悬浮着每分钟旋转一周的陀飞轮，夹板手工倒角并饰以日内瓦纹。表背刻着制表师的编号与签名。", "tourbillon", "#D8B25C", "#8A6A2E"),
                Item("i503", RarityTier.Legend5, "法老黄金圣甲虫", "文明瑰宝", 164523, "古埃及圣甲虫以纯金铸成，背甲嵌着青金石与绿松石拼接的尼罗河星图。底部滚痕显示它曾被某位祭司握在手心。", "scarab", "#D8B25C", "#8A6A2E"),
                Item("i504", RarityTier.Legend5, "皇家金丝珐琅蛋", "沙皇遗珍", 178383, "皇家工坊以金丝掐出藤蔓纹样，蛋壳覆以酒红珐琅釉，内藏一只会扇动翅膀的微型发条凤凰。转动底部旋钮，蛋内会响起八音盒。", "egg", "#D8B25C", "#8A6A2E"),
                Item("i505", RarityTier.Legend5, "纯金初代游戏机", "极客圣杯", 192243, "电子娱乐史上唯一一台纯金机壳的家用游戏机，手柄与卡带槽同样镀金。据说它开机时散热风扇的声音被录进了博物馆档案。", "console", "#D8B25C", "#8A6A2E"),
                Item("i506", RarityTier.Legend5, "太阳神黄金面具", "失落遗物", 206103, "印加祭司的炽阳礼冠以整块黄金锤揲成形，额心镶着一枚红宝石。灯光下眉眼的金箔会随角度明灭，像正午的日轮。", "sunmask", "#D8B25C", "#8A6A2E"),
                Item("i507", RarityTier.Legend5, "天外来客铁陨石", "宇宙奇珍", 219963, "切面上布满维斯台登纹，那是太空里花了百万年才缓慢结晶的纹路。入手冰凉沉重，仿佛握住一小块沉默的星核。", "meteor", "#D8B25C", "#8A6A2E"),
                Item("i508", RarityTier.Legend5, "鎏金青铜飞马尊", "国宝重器", 233823, "青铜铸马昂首欲飞，鬃毛与羽翼间错金银丝，纹路细过发丝。底座内壁有工匠留下的年号与一个模糊的指印。", "pegasus", "#D8B25C", "#8A6A2E"),
                Item("i509", RarityTier.Legend5, "金钻皇冠权杖", "王室御用", 247683, "权杖顶端镶着一百零八颗黄钻，围绕一颗主石排成星芒。杖身以黑檀木为芯，外覆镂空金套，握在手里却意外地轻。", "scepter", "#D8B25C", "#8A6A2E"),
                Item("i510", RarityTier.Legend5, "百克拉艳彩黄钻", "绝世名钻", 261543, "百克拉的艳彩黄钻，内部纯净得几乎看不见瑕疵，转动时火彩像被点燃的蜂蜜。附带一份古老的欧洲拍卖行证书。", "diamond", "#D8B25C", "#8A6A2E"),
                Item("i511", RarityTier.Legend5, "金龙盘玉传国印", "御制玺印", 275403, "羊脂白玉方印，印钮是一条盘踞的赤金游龙，龙鳞以微雕层层刻出。印面只刻着两个字，却无人能辨认其篆体。", "seal", "#D8B25C", "#8A6A2E"),
                Item("i512", RarityTier.Legend5, "黄金超跑车模", "殿堂模型", 290803, "1:8 比例的孤品车模，车身覆以纯金箔，引擎盖与尾翼使用真实碳纤维。每一扇车门都能以接近实车的方式开启。", "car", "#D8B25C", "#8A6A2E"),

                // ================= 6★ 神话：固定价值区间 1,049,348 ~ 2,419,948 =================
                Item("i601", RarityTier.Mythic6, "绯红星核红宝石", "镇馆之宝", 1049348, "抹谷无烧鸽血红，内部仿佛囚着一团静止的星云火焰。转动时红色火彩层层翻涌，像一颗仍在呼吸的恒星核心。", "ruby", "#C24C58", "#7E2A34"),
                Item("i602", RarityTier.Mythic6, "赤焰龙皇翡翠雕", "东方神品", 1141748, "极罕的红翡原石雕成腾龙，龙身鳞片借着玉色由赤转橙，龙眼嵌两颗极小的火欧珀。匠人用了整整三年才顺着玉纹刻完最后一爪。", "dragon", "#C24C58", "#7E2A34"),
                Item("i603", RarityTier.Mythic6, "女皇红钻加冕冠", "传世王冠", 1241848, "九枚红钻拱卫中央主钻，冠圈以酒红丝绒衬里，金丝掐出皇室百合纹。传说每位戴上它的人都会听见遥远的加冕钟声。", "crown", "#C24C58", "#7E2A34"),
                Item("i604", RarityTier.Mythic6, "涅槃火凤琉璃灯", "神话奇物", 1349648, "琉璃灯芯裹着一缕永不熄灭的绯红神焰，灯罩上的火凤在光影中展翅盘旋。据说它曾在一场大火里独自燃烧了三天三夜。", "phoenix", "#C24C58", "#7E2A34"),
                Item("i605", RarityTier.Mythic6, "红魔限量超跑钥", "终极藏品", 1465148, "一枚红宝石压制的超跑钥匙，附带一份可转让的限量超跑所有权证书。钥匙背面刻着编号 001 与引擎的签名拓印。", "key", "#C24C58", "#7E2A34"),
                Item("i606", RarityTier.Mythic6, "时间奇点红金仪", "禁忌造物", 1588348, "由齿轮、水晶与赤金环组成的复杂仪器，据说能推演宇宙纪元的起落。当所有环同时对齐，中心会凝出一粒微小的红光。", "orrery", "#C24C58", "#7E2A34"),
                Item("i607", RarityTier.Mythic6, "创世盲盒初代娃", "潮玩神迹", 1719248, "全球仅存的一号初代盲盒娃娃，漆面如新，连出厂纸盒与编号卡都完好无损。它是整个潮玩世界的起点，也是无数藏家梦中的圣杯。", "god_doll", "#C24C58", "#7E2A34"),
                Item("i608", RarityTier.Mythic6, "猩红新星反物质", "星际奇观", 1857848, "磁约束力场中跃动的红矮星碎片，被封装在双层水晶球里。靠近时能感到细微的静电让汗毛轻轻竖起。", "starcore", "#C24C58", "#7E2A34"),
                Item("i609", RarityTier.Mythic6, "赤霄名剑陨铁锻", "绝代神兵", 1996448, "以天外陨铁反复折叠锻打的古剑，剑刃上流淌着熔岩般的赤纹，剑格镶着一颗暗红宝石。出鞘时空气里会留下一丝铁锈与雪松的味道。", "sword", "#C24C58", "#7E2A34"),
                Item("i610", RarityTier.Mythic6, "黑金无限黑钻卡", "财富图腾", 2135048, "一张没有任何额度上限的黑金卡片，象征顶级拍卖行的永久席位。卡面在灯下只隐约浮出一行烫金编号，其余全是沉默的黑色。", "blackcard", "#C24C58", "#7E2A34"),
                Item("i611", RarityTier.Mythic6, "命运之轮红圣杯", "神话圣遗", 2273648, "百年拍卖行的压轴圣杯，杯身以红玛瑙与鎏金交错镶嵌，杯沿刻着无法破译的古老铭文。据说用它盛过的酒会映出饮者最渴望的未来。", "chalice", "#C24C58", "#7E2A34"),
                Item("i612", RarityTier.Mythic6, "亿万密室逃生钥", "终极秘宝", 2419948, "巨型娃娃屋的传说钥匙，以红金双色金属锻造，钥匙柄上嵌着整间珍品店的微缩浮雕。只有集齐满室珍品的人，才有资格听见它转动时的轻响。", "escape_key", "#C24C58", "#7E2A34")
            };
        }

        private static CollectibleDef Item(string id, RarityTier r, string name, string cat, long basePrice, string desc, string glyph, string accHex, string subHex)
        {
            return new CollectibleDef
            {
                id = id,
                rarity = r,
                name = name,
                category = cat,
                basePrice = basePrice,
                desc = desc,
                glyph = glyph,
                accent = Hex(accHex),
                sub = Hex(subHex)
            };
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static string ToHex(Color color)
        {
            return ColorUtility.ToHtmlStringRGB(color);
        }
    }
}
