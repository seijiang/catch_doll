using System;
using UnityEngine;

namespace CatchDoll.Data
{
    [Serializable]
    public class UpgradeConfigRecord
    {
        public string id;
        public string name;
        public string tag;
        public string desc;
        public int maxLevel;
        public long baseCost;
        public double costScale;
        public double step;
    }

    [Serializable]
    public class ConsumableConfigRecord
    {
        public string id;
        public string name;
        public string tag;
        public string desc;
        public long baseCost;
    }

    [Serializable]
    public class RarityConfigRecord
    {
        public int rarity;
        public string accent;
        public string sub;
        public double baseWeight;
        public double priceWeightExponent;
    }

    [Serializable]
    public class CategoryConfigRecord
    {
        public string id;     // 稳定类别 id（物品表下拉框按 id 引用）
        public string zh;     // 类别中文（物品 catalog.category 显示值即此 zh）
        public string en;     // 类别英文（本地化翻译 物品.category 用；不再放 localization.json）
    }

    [Serializable]
    public class GameConfigFile
    {
        public long expectedAmount; // 预期金额（亿，正整数，默认 1）；解锁结局的目标金额
        public CategoryConfigRecord[] categories;
        public RarityConfigRecord[] rarities;
        public UpgradeConfigRecord[] upgrades;
        public ConsumableConfigRecord[] consumables;
    }

    /// <summary>
    /// 读取 Resources/Config/game-config.json（由 tools/config-editor 网页配表工坊写入），
    /// 覆盖强化/道具表的名称、标签、描述、等级、成本、倍率与每级步进；缺失或解析失败保留代码默认。
    /// </summary>
    public static class GameConfig
    {
        public static bool Loaded { get; private set; }
        public static string LastError { get; private set; } = "";

        public static void Apply(UpgradeDef[] upgrades, ConsumableDef[] consumables)
        {
            Loaded = false; LastError = "";
            TextAsset asset = Resources.Load<TextAsset>("Config/game-config");
            if (asset == null || string.IsNullOrEmpty(asset.text)) return;
            GameConfigFile file;
            try { file = JsonUtility.FromJson<GameConfigFile>(asset.text); }
            catch (Exception e) { LastError = e.Message; Debug.LogWarning("game-config.json 解析失败，使用代码默认值：" + e.Message); return; }
            if (file == null) return;
            // 预期金额（亿）：0/缺省视为默认 1 亿；例如 5 → GoalMoney 500,000,000。热重载同样会更新。
            CollectibleDatabase.SetExpectedAmount(file.expectedAmount);
            int applied = 0;
            if (file.upgrades != null)
            {
                foreach (var rec in file.upgrades)
                {
                    if (rec == null || string.IsNullOrEmpty(rec.id) || upgrades == null) continue;
                    UpgradeDef def = Array.Find(upgrades, u => u.id == rec.id);
                    if (def == null) continue;
                    if (!string.IsNullOrEmpty(rec.name)) def.name = rec.name;
                    if (!string.IsNullOrEmpty(rec.tag)) def.tag = rec.tag;
                    if (!string.IsNullOrEmpty(rec.desc)) def.desc = rec.desc;
                    if (rec.maxLevel > 0) def.maxLevel = rec.maxLevel;
                    if (rec.baseCost > 0) def.baseCost = rec.baseCost;
                    if (rec.costScale > 0.0001) def.costScale = rec.costScale;
                    if (rec.step > 0.000001) def.step = rec.step;
                    RebindEffect(def);
                    applied++;
                }
            }
            if (file.consumables != null)
            {
                foreach (var rec in file.consumables)
                {
                    if (rec == null || string.IsNullOrEmpty(rec.id) || consumables == null) continue;
                    ConsumableDef def = Array.Find(consumables, c => c.id == rec.id);
                    if (def == null) continue;
                    if (!string.IsNullOrEmpty(rec.name)) def.name = rec.name;
                    if (!string.IsNullOrEmpty(rec.tag)) def.tag = rec.tag;
                    if (!string.IsNullOrEmpty(rec.desc)) def.desc = rec.desc;
                    if (rec.baseCost > 0) def.baseCost = rec.baseCost;
                    applied++;
                }
            }
            // 星级表：accent/sub 统一按星级派生到物品；baseWeight 与同星价格权重指数参与抽取与期望计算。
            if (file.rarities != null && file.rarities.Length > 0) applied += CollectibleDatabase.ApplyRarityConfig(file.rarities);
            Loaded = applied > 0;
        }

        /// <summary>按当前 step 重新生成强化效果文案，保证网页修改每级数值后商店与计算使用同一份数据。</summary>
        private static void RebindEffect(UpgradeDef def)
        {
            double step = def.step;
            switch (def.id)
            {
                case "clawSize":
                    def.effectText = lv => $"爪径 ×{1f + lv * (float)step:F2} · {GameStore.GetFingerCount(lv)} 瓣";
                    def.nextEffectText = lv => $"×{1f + (lv + 1) * (float)step:F2} · {GameStore.GetFingerCount(lv + 1)} 瓣";
                    break;
                case "valueMult":
                    def.effectText = lv => $"售价 +{Mathf.RoundToInt(lv * (float)step * 100f)}%";
                    def.nextEffectText = lv => $"+{Mathf.RoundToInt((lv + 1) * (float)step * 100f)}%";
                    break;
                case "clawGrip":
                    def.effectText = lv => $"夹持力 ×{1f + lv * (float)step:F2}";
                    def.nextEffectText = lv => $"×{1f + (lv + 1) * (float)step:F2}";
                    break;
                case "luck":
                    def.effectText = lv => $"幸运权重 +{lv * (float)step:F2}";
                    def.nextEffectText = lv => $"+{(lv + 1) * (float)step:F2}";
                    break;
                case "clawSpeed":
                    def.effectText = lv => $"速度 ×{1f + lv * (float)step:F2}";
                    def.nextEffectText = lv => $"×{1f + (lv + 1) * (float)step:F2}";
                    break;
                case "critSell":
                    def.effectText = lv => $"整批加价概率 {lv * (float)step * 100f:F1}%";
                    def.nextEffectText = lv => $"{(lv + 1) * (float)step * 100f:F1}%（+面价）";
                    break;
            }
        }
    }
}
