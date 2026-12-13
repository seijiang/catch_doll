using System;
using System.Collections.Generic;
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
    }

    [Serializable]
    public class ConditionGrade
    {
        public string id;
        public string label;
        public float multiplier;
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
        public long basePrice;
        public string desc;
        public string glyph;
        public Color accent;
        public Color sub;
    }

    [Serializable]
    public class PullResult
    {
        public CollectibleDef item;
        public RarityTier rarity;
        public ConditionGrade condition;
        public long baseRolledPrice;
        public long finalPrice;
        public bool isNew;
        public bool isCrit;
        public int dollTier;
    }

    /// <summary>
    /// 48 件藏品目录、稀有度配色、成色分级与随机抽卡定价逻辑
    /// 首次约两小时为种子模拟校准目标，非实机时长保证；假设与分布见经济报告。
    /// </summary>
    public static class CollectibleDatabase
    {
        public const long GoalMoney = 100_000_000L; // 1 个亿目标

        public static readonly Dictionary<RarityTier, RarityVisualConfig> Rarities = new Dictionary<RarityTier, RarityVisualConfig>
        {
            [RarityTier.Rare3] = new RarityVisualConfig
            {
                tier = RarityTier.Rare3,
                displayName = "3★ 精良",
                englishTag = "RARE",
                primaryColor = Hex("#38BDF8"),
                secondaryColor = Hex("#0284C7"),
                frameDarkColor = Hex("#0F243D"),
                glowColor = new Color(0.22f, 0.74f, 0.97f, 0.85f),
                baseWeight = 64f
            },
            [RarityTier.Epic4] = new RarityVisualConfig
            {
                tier = RarityTier.Epic4,
                displayName = "4★ 史诗",
                englishTag = "EPIC",
                primaryColor = Hex("#C084FC"),
                secondaryColor = Hex("#7E22CE"),
                frameDarkColor = Hex("#22103D"),
                glowColor = new Color(0.75f, 0.52f, 0.99f, 0.9f),
                baseWeight = 25f
            },
            [RarityTier.Legend5] = new RarityVisualConfig
            {
                tier = RarityTier.Legend5,
                displayName = "5★ 传说",
                englishTag = "LEGEND",
                primaryColor = Hex("#FBBF24"),
                secondaryColor = Hex("#B45309"),
                frameDarkColor = Hex("#361E06"),
                glowColor = new Color(0.98f, 0.75f, 0.14f, 0.95f),
                baseWeight = 9.0f
            },
            [RarityTier.Mythic6] = new RarityVisualConfig
            {
                tier = RarityTier.Mythic6,
                displayName = "6★ 神话",
                englishTag = "MYTHIC",
                primaryColor = Hex("#FF3B5C"),
                secondaryColor = Hex("#BE123C"),
                frameDarkColor = Hex("#2F0612"),
                glowColor = new Color(1.0f, 0.23f, 0.36f, 1.0f),
                baseWeight = 2.0f
            }
        };

        public static readonly ConditionGrade[] Conditions =
        {
            new ConditionGrade { id = "worn",  label = "微瑕品",   multiplier = 0.86f, weight = 16f, color = Hex("#94A3B8") },
            new ConditionGrade { id = "fine",  label = "良品",     multiplier = 1.00f, weight = 46f, color = Hex("#E2E8F0") },
            new ConditionGrade { id = "mint",  label = "全新品",   multiplier = 1.18f, weight = 25f, color = Hex("#6EE7B7") },
            new ConditionGrade { id = "gem",   label = "完美十品", multiplier = 1.45f, weight = 10f, color = Hex("#FCD34D") },
            new ConditionGrade { id = "first", label = "初版编号", multiplier = 1.90f, weight = 3f,  color = Hex("#FF6B8B") }
        };

        public static readonly List<CollectibleDef> AllItems = new List<CollectibleDef>
        {
            // ================= 3★ 精良；换算前基准价 1,200 ~ 4,800 =================
            Item("i301", RarityTier.Rare3, "复古游戏卡带",   "怀旧潮玩", 1200, "八位机时代绝版金卡",   "cassette", "#38BDF8", "#0284C7"),
            Item("i302", RarityTier.Rare3, "蓝釉招财猫",     "工艺摆件", 1450, "左手招财的瓷窑小猫",   "cat",      "#60A5FA", "#1D4ED8"),
            Item("i303", RarityTier.Rare3, "海盐汽水盲盒",   "潮流手办", 1700, "隐藏气泡声的透明小瓶", "bottle",   "#22D3EE", "#0891B2"),
            Item("i304", RarityTier.Rare3, "发条铁皮机器人", "复古玩具", 2000, "上紧发条会冒火星",     "robot",    "#38BDF8", "#0369A1"),
            Item("i305", RarityTier.Rare3, "极光玻璃弹珠",   "奇珍异宝", 2300, "阳光下折射北极星云",   "orb",      "#7DD3FC", "#0284C7"),
            Item("i306", RarityTier.Rare3, "霓虹唱片黑胶",   "影音典藏", 2650, "千禧夜店限量彩胶",     "vinyl",    "#38BDF8", "#1E40AF"),
            Item("i307", RarityTier.Rare3, "银壳拍立得",     "经典器械", 3000, "快门声清脆的街头神机", "camera",   "#93C5FD", "#1D4ED8"),
            Item("i308", RarityTier.Rare3, "冰晶雪花八音盒", "机械艺品", 3350, "奏响冬夜圆舞曲",       "musicbox", "#67E8F9", "#0E7490"),
            Item("i309", RarityTier.Rare3, "青花瓷茶宠",     "东方器物", 3700, "遇热显色的窑变小兽",   "vase",     "#60A5FA", "#1E3A8A"),
            Item("i310", RarityTier.Rare3, "深海蓝托帕石",   "天然原矿", 4050, "切割完美的冰蓝裸石",   "gem",      "#38BDF8", "#0369A1"),
            Item("i311", RarityTier.Rare3, "航天员徽章套装", "纪念徽章", 4400, "纯银珐琅太空任务章",   "badge",    "#7DD3FC", "#1D4ED8"),
            Item("i312", RarityTier.Rare3, "镀铬赛博耳机",   "潮流数码", 4800, "高解析度监听限量款",   "headset",  "#22D3EE", "#0369A1"),

            // ================= 4★ 史诗；换算前基准价 6,800 ~ 24,000 =================
            Item("i401", RarityTier.Epic4, "紫晶占星怀表",   "机械表具", 6800,  "表盘内嵌月相运行仪",   "watch",     "#C084FC", "#6B21A8"),
            Item("i402", RarityTier.Epic4, "暗夜机甲手办",   "潮流手办", 8000,  "电镀紫金属涂装版",     "mecha",     "#A855F7", "#581C87"),
            Item("i403", RarityTier.Epic4, "薰衣草琉璃香水", "宫廷奢品", 9400,  "百年工坊吹制水晶瓶",   "perfume",   "#D8B4FE", "#7E22CE"),
            Item("i404", RarityTier.Epic4, "电音全息合成器", "传奇乐器", 11000, "传奇制作人签名款",     "synth",     "#C084FC", "#4C1D95"),
            Item("i405", RarityTier.Epic4, "星云魔方密匣",   "神秘古玩", 12600, "暗含机关的钛合金盒",   "cube",      "#E879F9", "#701A75"),
            Item("i406", RarityTier.Epic4, "幻蝶标本油画",   "当代艺术", 14200, "微光磷粉在暗处闪烁",   "butterfly", "#C084FC", "#6D28D9"),
            Item("i407", RarityTier.Epic4, "夜光紫玉扳指",   "东方古玉", 15800, "细腻温润的春带彩玉",   "ring",      "#D8B4FE", "#5B21B6"),
            Item("i408", RarityTier.Epic4, "浮空磁悬地球仪", "黑科技品", 17400, "星图经纬实时自转",     "globe",     "#A855F7", "#4C1D95"),
            Item("i409", RarityTier.Epic4, "黑曜石武士面具", "民俗珍品", 19000, "紫金描边手工锻打",     "mask",      "#C084FC", "#581C87"),
            Item("i410", RarityTier.Epic4, "紫罗兰星光蓝宝", "顶级珠宝", 20600, "自带六射星线的珍石",   "gem2",      "#E879F9", "#6B21A8"),
            Item("i411", RarityTier.Epic4, "限量联名潮流鞋", "球鞋藏品", 22300, "全球 300 双倒钩配色",  "sneaker",   "#C084FC", "#7E22CE"),
            Item("i412", RarityTier.Epic4, "秘银炼金术天平", "奇珍古玩", 24000, "精准至毫克的古董秤",   "scale",     "#D8B4FE", "#5B21B6"),

            // ================= 5★ 传说；换算前基准价 38,000 ~ 135,000 =================
            Item("i501", RarityTier.Legend5, "24K黄金招财熊",  "潮玩之王", 38000,  "千足金箔满覆联名熊",   "bear",       "#FDE047", "#B45309"),
            Item("i502", RarityTier.Legend5, "陀飞轮镂空金表", "高定腕表", 45000,  "日内瓦印记复杂机芯",   "tourbillon", "#FBBF24", "#92400E"),
            Item("i503", RarityTier.Legend5, "法老黄金圣甲虫", "文明瑰宝", 53000,  "青金石镶嵌古埃及圣物", "scarab",     "#FCD34D", "#B45309"),
            Item("i504", RarityTier.Legend5, "皇家金丝珐琅蛋", "沙皇遗珍", 62000,  "内藏微型发条凤凰",     "egg",        "#FDE047", "#A16207"),
            Item("i505", RarityTier.Legend5, "纯金初代游戏机", "极客圣杯", 71000,  "电子娱乐史唯一纯金机", "console",    "#FBBF24", "#92400E"),
            Item("i506", RarityTier.Legend5, "太阳神黄金面具", "失落遗物", 80000,  "印加祭司的炽阳礼冠",   "sunmask",    "#FDE047", "#B45309"),
            Item("i507", RarityTier.Legend5, "天外来客铁陨石", "宇宙奇珍", 89000,  "切面闪耀维斯台登纹",   "meteor",     "#FCD34D", "#78350F"),
            Item("i508", RarityTier.Legend5, "鎏金青铜飞马尊", "国宝重器", 98000,  "盛世工匠错金银绝艺",   "pegasus",    "#FBBF24", "#92400E"),
            Item("i509", RarityTier.Legend5, "金钻皇冠权杖",   "王室御用", 107000, "镶嵌 108 颗黄钻权杖",  "scepter",    "#FDE047", "#B45309"),
            Item("i510", RarityTier.Legend5, "百克拉艳彩黄钻", "绝世名钻", 116000, "火彩灼目的太阳之泪",   "diamond",    "#FEF08A", "#CA8A04"),
            Item("i511", RarityTier.Legend5, "金龙盘玉传国印", "御制玺印", 125000, "羊脂白玉配赤金龙钮",   "seal",       "#FBBF24", "#92400E"),
            Item("i512", RarityTier.Legend5, "黄金超跑车模",   "殿堂模型", 135000, "纯金与碳纤维 1:8 孤品","car",        "#FDE047", "#B45309"),

            // ================= 6★ 神话；换算前基准价 260,000 ~ 1,150,000 =================
            Item("i601", RarityTier.Mythic6, "绯红星核红宝石", "镇馆之宝", 260000,  "抹谷无烧满火鸽血红",   "ruby",       "#FF3B5C", "#881337"),
            Item("i602", RarityTier.Mythic6, "赤焰龙皇翡翠雕", "东方神品", 320000,  "罕见红翡雕琢腾龙",     "dragon",     "#FB7185", "#9F1239"),
            Item("i603", RarityTier.Mythic6, "女皇红钻加冕冠", "传世王冠", 385000,  "九枚赤钻拱卫皇室之巅", "crown",      "#FF3B5C", "#BE123C"),
            Item("i604", RarityTier.Mythic6, "涅槃火凤琉璃灯", "神话奇物", 455000,  "永不熄灭的绯红神焰",   "phoenix",    "#F43F5E", "#881337"),
            Item("i605", RarityTier.Mythic6, "红魔限量超跑钥", "终极藏品", 530000,  "附带红宝石定制超跑",   "key",        "#FF4D6D", "#9F1239"),
            Item("i606", RarityTier.Mythic6, "时间奇点红金仪", "禁忌造物", 610000,  "据说能推演宇宙纪元",   "orrery",     "#FB7185", "#881337"),
            Item("i607", RarityTier.Mythic6, "创世盲盒初代娃", "潮玩神迹", 695000,  "全球仅存 1 号传说娃",  "god_doll",   "#FF3B5C", "#BE123C"),
            Item("i608", RarityTier.Mythic6, "猩红新星反物质", "星际奇观", 785000,  "磁约束跃动的红矮星",   "starcore",   "#FF2A55", "#881337"),
            Item("i609", RarityTier.Mythic6, "赤霄名剑陨铁锻", "绝代神兵", 875000,  "剑刃流淌熔岩赤纹",     "sword",      "#FB7185", "#9F1239"),
            Item("i610", RarityTier.Mythic6, "黑金无限黑钻卡", "财富图腾", 965000,  "象征顶级拍卖行席位",   "blackcard",  "#FF3B5C", "#881337"),
            Item("i611", RarityTier.Mythic6, "命运之轮红圣杯", "神话圣遗", 1055000, "拍卖场百年压轴圣杯",   "chalice",    "#FF4D6D", "#BE123C"),
            Item("i612", RarityTier.Mythic6, "亿万密室逃生钥", "终极秘宝", 1150000, "巨型娃娃屋的传说钥匙", "escape_key", "#FF3B5C", "#F59E0B")
        };

        private static Dictionary<string, CollectibleDef> _byId;
        private static Dictionary<RarityTier, List<CollectibleDef>> _byRarity;

        private static void EnsureIndex()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, CollectibleDef>();
            _byRarity = new Dictionary<RarityTier, List<CollectibleDef>>
            {
                [RarityTier.Rare3] = new List<CollectibleDef>(),
                [RarityTier.Epic4] = new List<CollectibleDef>(),
                [RarityTier.Legend5] = new List<CollectibleDef>(),
                [RarityTier.Mythic6] = new List<CollectibleDef>()
            };
            foreach (var it in AllItems)
            {
                _byId[it.id] = it;
                _byRarity[it.rarity].Add(it);
            }
        }

        public static CollectibleDef GetById(string id)
        {
            EnsureIndex();
            return id != null && _byId.TryGetValue(id, out var d) ? d : null;
        }

        public static PullResult RollItem(float luckBonus, float valueMult, RarityTier? minRarity, int dollTier)
        {
            EnsureIndex();
            // 公共入口对损坏存档/外部调用的非有限值防护，正常升级参数不受影响。
            if (float.IsNaN(luckBonus) || float.IsInfinity(luckBonus)) luckBonus = 0;
            luckBonus = Mathf.Clamp(luckBonus, 0, 100);
            if (float.IsNaN(valueMult) || float.IsInfinity(valueMult) || valueMult <= 0) valueMult = 1;
            valueMult = Mathf.Clamp(valueMult, 0.01f, 100f);
            dollTier = Mathf.Clamp(dollTier, 0, 2);

            float w3 = Mathf.Max(14f, Rarities[RarityTier.Rare3].baseWeight - luckBonus * 2.2f - dollTier * 15f);
            float w4 = Rarities[RarityTier.Epic4].baseWeight + luckBonus * 1.15f + (dollTier == 1 ? 14f : dollTier == 2 ? 4f : 0f);
            float w5 = Rarities[RarityTier.Legend5].baseWeight + luckBonus * 1.1f + (dollTier == 1 ? 18f : dollTier == 2 ? 22f : 0f);
            float w6 = Rarities[RarityTier.Mythic6].baseWeight + luckBonus * 0.45f + (dollTier == 1 ? 4f : dollTier == 2 ? 22f : 0f);

            var poolWeights = new List<(RarityTier r, float w)>
            {
                (RarityTier.Rare3, w3),
                (RarityTier.Epic4, w4),
                (RarityTier.Legend5, w5),
                (RarityTier.Mythic6, w6)
            };

            if (minRarity.HasValue)
            {
                poolWeights.RemoveAll(x => (int)x.r < (int)minRarity.Value);
            }

            float totalW = 0f;
            foreach (var pw in poolWeights) totalW += pw.w;
            float pick = UnityEngine.Random.Range(0f, totalW);
            RarityTier rarity = poolWeights[poolWeights.Count - 1].r;
            foreach (var pw in poolWeights)
            {
                pick -= pw.w;
                if (pick <= 0f)
                {
                    rarity = pw.r;
                    break;
                }
            }

            var items = _byRarity[rarity];
            var chosenItem = items[UnityEngine.Random.Range(0, items.Count)];

            // 抽成色评级
            float totalCondW = 0f;
            foreach (var c in Conditions) totalCondW += c.weight;
            float cPick = UnityEngine.Random.Range(0f, totalCondW);
            ConditionGrade cond = Conditions[1];
            foreach (var c in Conditions)
            {
                cPick -= c.weight;
                if (cPick <= 0f)
                {
                    cond = c;
                    break;
                }
            }

            // 市场竞拍微小波动 (0.92 ~ 1.12)
            float jitter = UnityEngine.Random.Range(0.92f, 1.12f);
            long price = (long)Math.Round(chosenItem.basePrice * cond.multiplier * jitter * valueMult);

            return new PullResult
            {
                item = chosenItem,
                rarity = rarity,
                condition = cond,
                baseRolledPrice = price,
                finalPrice = price,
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

        private static CollectibleDef Item(string id, RarityTier r, string name, string cat, long basePrice, string desc, string glyph, string accHex, string subHex)
        {
            return new CollectibleDef
            {
                id = id,
                rarity = r,
                name = name,
                category = cat,
                // 以实测单爪吞吐校准约两小时成长节奏；只调整目录价格，不干预物理成功率。
                basePrice = (long)Math.Round(basePrice * 2.8),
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
    }
}
