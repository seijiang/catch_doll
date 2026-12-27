// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）：验证完整价格显示与 price_unchanged 固定成交价。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll;
using CatchDoll.Data;
using CatchDoll.UI;
using TMPro;

public sealed class PriceProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Instance;
    string dir; string[] args; bool english;
    GameBootstrap boot; GameHUDController hud; int failures;
    readonly List<string> lines = new List<string>();
    Transform canvasRoot; GameObject layer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-priceQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("价格/固定成交价验收").AddComponent<PriceProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.args = a; p.dir = a[i + 1]; p.english = a.Contains("-enTrial");
        Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
        var d = new SaveData
        {
            money = 12345678L, escaped = false, freeModeInitialized = false,
            collection = new List<CollectionRecord>
            {
                new CollectionRecord { itemId = "i613", count = 12, bestPrice = 19371213L, bestCond = "神话品相" },
                new CollectionRecord { itemId = "i504", count = 2, bestPrice = 178383L, bestCond = "传说品相" },
                new CollectionRecord { itemId = "i301", count = 5, bestPrice = 4660L, bestCond = "精良品相" }
            }
        };
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Update() { if (Time.realtimeSinceStartup > 110f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    static bool Fits(TMP_Text t) => t != null && !t.isTextOverflowing && !t.isTextTruncated && !string.IsNullOrEmpty(t.text);
    TMP_Text FindActive(string name, string contains)
    {
        return hud.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t != null && t.name == name && t.gameObject.activeInHierarchy && (contains == null || (t.text ?? "").Contains(contains)));
    }
    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(english ? GameLanguage.English : GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.5f);
        canvasRoot = (Transform)typeof(GameHUDController).GetField("_canvasRoot", BF).GetValue(hud);
        var holoShader = (Shader)typeof(GachaStageUI).GetField("_shader", BF).GetValue(hud.GachaStage);

        // ---- 1) 数据：仅折扇 price_unchanged=true；其余默认 false ----
        var fan = CollectibleDatabase.GetById("i613");
        var ordinary = CollectibleDatabase.GetById("i504");
        int trueCount = CollectibleDatabase.AllItems.Count(x => x != null && x.price_unchanged);
        Check(fan != null && fan.price_unchanged, "折扇 i613.price_unchanged=true (id=" + (fan != null ? fan.id : "null") + ")");
        Check(trueCount == 1 && ordinary != null && !ordinary.price_unchanged && CollectibleDatabase.AllItems.Where(x => x.id != "i613").All(x => !x.price_unchanged), "仅折扇为 true，其余 51 件默认 false；trueCount=" + trueCount);

        // ---- 2) 定价函数：固定价不吃 valueMult；普通物品照常吃 ----
        long fanBase = fan.basePrice;
        Check(CollectibleDatabase.ComputeFixedPrice(fan, 1f) == fanBase && CollectibleDatabase.ComputeFixedPrice(fan, 1.5f) == fanBase && CollectibleDatabase.ComputeFixedPrice(fan, 4.9f) == fanBase && CollectibleDatabase.ComputeFixedPrice(fan, 0.01f) == fanBase, "折扇 ComputeFixedPrice 在 1/1.5/4.9/0.01 倍率下恒为 ¥" + fanBase);
        Check(CollectibleDatabase.ComputeBandPrice(fan, CollectibleDatabase.NeutralCondition, 0.63f, 4.9f) == fanBase, "折扇兼容入口 ComputeBandPrice 也恒为固定价");
        Check((long)Math.Round(CollectibleDatabase.ComputeFixedPrice(ordinary, 3f)) == (long)Math.Round(ordinary.basePrice * 3d), "普通物品（i504）仍按 basePrice × valueMult 计算");

        // ---- 3) RollItem 实际随机抽取路径：mult=3.7，抽到折扇时 finalPrice 仍固定；其它按倍率 ----
        int fanRolls = 0, otherRolls = 0, badFan = 0, badOther = 0;
        for (int k = 0; k < 4000; k++)
        {
            var r = CollectibleDatabase.RollItem(0f, 3.7f, RarityTier.Mythic6, 2);
            if (r.item.id == "i613")
            {
                fanRolls++;
                if (r.finalPrice != fanBase || r.baseRolledPrice != fanBase) badFan++;
            }
            else
            {
                otherRolls++;
                if (r.finalPrice != (long)Math.Round(r.item.basePrice * 3.7d)) badOther++;
            }
        }
        Check(fanRolls > 0 && badFan == 0, "RollItem 真实抽到折扇 " + fanRolls + " 次，finalPrice/baseRolledPrice 均=¥" + fanBase + "（mult=3.7），bad=" + badFan);
        Check(otherRolls > 0 && badOther == 0, "RollItem 其它 6★ " + otherRolls + " 次仍按 ×3.7 计算，bad=" + badOther);

        // ---- 4) UI：折扇最高价完整数字，不用万/亿 ----
        var startBtn = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "StartGame");
        startBtn.onClick.Invoke(); yield return new WaitForSecondsRealtime(.85f);
        Check(!hud.IsFreeMode && hud.IsGoalPanelVisible, "进入普通模式");

        // 4a) 图鉴最高成交记录 + 图鉴详情
        hud.PauseGame(); yield return new WaitForSecondsRealtime(.3f);
        typeof(GameHUDController).GetMethod("SetCollectionOpen", BF).Invoke(hud, new object[] { true });
        yield return new WaitForSecondsRealtime(.45f);
        var recordTxt = FindActive("Record", "19,371,213");
        string recordExpect = english ? "Best ¥19,371,213 · ×12" : "最高 ¥19,371,213 · ×12";
        Check(recordTxt != null && recordTxt.text == recordExpect && !recordTxt.text.Contains("万") && !recordTxt.text.Contains("亿"), "图鉴记录完整价格: " + (recordTxt != null ? recordTxt.text : "未找到"));
        Check(Fits(recordTxt), "图鉴价格记录不溢出/省略 record=" + (recordTxt != null ? recordTxt.text : "null"));
        yield return Shot("collection-record-i613");
        typeof(GameHUDController).GetMethod("ShowCollectibleDetail", BF).Invoke(hud, new object[] { fan });
        yield return new WaitForSecondsRealtime(.4f);
        var detailPrice = FindActive("Price", "19,371,213");
        string detailExpect = english ? "Best sale ¥19,371,213 · Owned ×12" : "最高成交 ¥19,371,213 · 已收藏 ×12";
        Check(detailPrice != null && detailPrice.text == detailExpect && !detailPrice.text.Contains("万") && !detailPrice.text.Contains("亿") && Fits(detailPrice), "图鉴详情完整最高成交: " + (detailPrice != null ? detailPrice.text : "未找到"));
        yield return Shot("detail-collection-i613");
        var detail = FindObjectOfType<CardDetailOverlay>(true);
        if (detail != null) detail.Hide();
        typeof(GameHUDController).GetMethod("SetCollectionOpen", BF).Invoke(hud, new object[] { false });
        hud.ResumeGame(); yield return new WaitForSecondsRealtime(.35f);

        // 4b) 卡面：模拟单开大卡 / 十连小卡 / 1024 十连最窄卡；用真实 HoloCardItem 组件
        var fanPull = new PullResult { item = fan, rarity = RarityTier.Mythic6, condition = CollectibleDatabase.NeutralCondition, finalPrice = fanBase, baseRolledPrice = fanBase, critBonus = 0, isCrit = false, isNew = false, dollTier = 2 };
        layer = GalleryUI.Panel(canvasRoot, "PriceProbeLayer", new Color(0.96f, 0.93f, 0.88f, 0.97f), true).gameObject;
        GalleryUI.Stretch((RectTransform)layer.transform);
        layer.transform.SetAsLastSibling();
        var sizes = new[] { new Vector2(157f, 218f), new Vector2(246f, 342f), new Vector2(330f, 458f) };
        string[] sizeNames = { "1024十连最窄157", "十连大屏246", "单抽330" };
        float totalW = sizes.Sum(s => s.x) + 60f; float x = -totalW / 2f;
        for (int i = 0; i < sizes.Length; i++)
        {
            var c = HoloCardItem.Create(layer.transform);
            var rt = (RectTransform)c.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = sizes[i]; rt.anchoredPosition = new Vector2(x + sizes[i].x / 2f, 0f); x += sizes[i].x + 30f;
            c.Bind(fanPull, holoShader, true, _ => { });
            yield return null;
        }
        yield return new WaitForSecondsRealtime(.4f);
        Canvas.ForceUpdateCanvases();
        // 逐张读回已创建的三张卡（遍历 layer 下的 HoloCardItem）
        var probeCards = layer.GetComponentsInChildren<HoloCardItem>(false);
        for (int i = 0; i < probeCards.Length; i++)
        {
            var c = probeCards[i];
            Check(c.priceText != null && c.priceText.text == "¥19,371,213" && !c.priceText.text.Contains("万") && !c.priceText.text.Contains("亿"), sizeNames[i] + " 卡面价格=" + (c.priceText != null ? c.priceText.text : "null"));
            Check(Fits(c.priceText), sizeNames[i] + " 卡面价格不溢出/省略 fontSize=" + (c.priceText != null ? c.priceText.fontSize.ToString("F1") : "?") + " min=" + (c.priceText != null ? c.priceText.fontSizeMin.ToString("F1") : "?"));
        }
        yield return null; yield return Shot("cards-full-price-i613");

        // 4c) 悬停提示
        var tip = CardHoverTip.Create(layer.transform);
        tip.Show(fanPull, new Vector2(Screen.width * .5f, Screen.height * .5f));
        yield return null; yield return null;
        var hoverPrice = tip.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "HoverPrice");
        string detailPrefix = english ? "Sale price " : "成交价 ";
        Check(hoverPrice != null && hoverPrice.text == detailPrefix + "¥19,371,213" && Fits(hoverPrice), "悬停提示完整成交价: " + (hoverPrice != null ? hoverPrice.text : "未找到") + " overflow=" + (hoverPrice != null ? hoverPrice.isTextOverflowing.ToString() : "?"));
        yield return Shot("hover-tip-i613");
        tip.gameObject.SetActive(false);
        layer.SetActive(false);

        // 4d) 点击详情（ShowPull）成交价
        detail = FindObjectOfType<CardDetailOverlay>(true);
        if (detail != null)
        {
            detail.ShowPull(fanPull); yield return new WaitForSecondsRealtime(.35f);
            var dp = detail.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Price");
            Check(dp != null && dp.text.StartsWith(detailPrefix + "¥19,371,213") && !dp.text.Contains("万") && !dp.text.Contains("亿") && Fits(dp), "点击详情完整成交价: " + (dp != null ? dp.text.Replace("\n", " / ") : "未找到"));
            yield return Shot("detail-pull-i613");
            detail.Hide();
        }
        if (layer != null) Destroy(layer);
        yield return null;

        // ---- 5) 实际商店升级后开盒：valueMult/暴击都拉满，折扇仍固定价且不吃竞价加价 ----
        hud.SuppressEndingAutoStartForTests = true;
        var store = boot.Store;
        store.State.money = 5_000_000_000L;
        foreach (var id in new[] { "valueMult", "critSell", "luck" })
        {
            var def = GameStore.UpgradeDefs.First(d => d.id == id);
            for (int k = 0; k < def.maxLevel; k++) store.TryBuyUpgrade(id);
        }
        var stats = store.GetComputedStats();
        Check(store.GetUpgradeLevel("valueMult") == 15 && stats.valueMult > 1f, "售价强化拉满：valueMult=" + stats.valueMult.ToString("F2"));
        Check(store.GetUpgradeLevel("critSell") > 0 && stats.critChance > 0f, "富豪竞价强化拉满：critChance=" + stats.critChance.ToString("F2"));
        for (int k = 0; k < 6000; k++) store.State.dollStash.Add(new StashedDoll { tier = 2, themeIndex = 3, name = "验收娃" });
        int fanSeen = 0, fanBad = 0, normalSeen = 0, normalBad = 0, critNormal = 0, critFan = 0;
        long expectedNormalMult = (long)Math.Round(ordinary.basePrice * stats.valueMult);
        for (int b = 0; b < 40 && fanSeen < 3; b++)
        {
            var pull = store.ExecuteGachaPull(100);
            foreach (var r in pull.results)
            {
                if (r.item.id == "i613")
                {
                    fanSeen++;
                    if (r.finalPrice != fanBase || r.baseRolledPrice != fanBase || r.critBonus != 0 || r.isCrit) fanBad++;
                    if (r.isCrit) critFan++;
                }
                else
                {
                    normalSeen++;
                    long exp = (long)Math.Round(r.item.basePrice * (double)stats.valueMult);
                    if (r.finalPrice != exp) normalBad++;
                    if (r.isCrit && r.critBonus == r.finalPrice) critNormal++;
                }
            }
        }
        Check(fanSeen >= 1 && fanBad == 0, "实际开盒（满售价+满暴击强化）抽到折扇 " + fanSeen + " 次：finalPrice=¥" + fanBase + "、isCrit=false、critBonus=0，bad=" + fanBad + "（若按倍率本应为 ¥" + (long)Math.Round(fanBase * (double)stats.valueMult) + "）");
        Check(normalSeen > 0 && normalBad == 0 && critNormal > 0, "同批其它物品 " + normalSeen + " 件仍按倍率计价，暴击加价 " + critNormal + " 次，bad=" + normalBad);
        Check(!hud.IsEndingActive && !store.State.escaped, "验收期间强制抑制结尾，未误写 escaped");
        yield return new WaitForSecondsRealtime(.25f);
        Application.Quit(failures == 0 ? 0 : 3);
    }
}
