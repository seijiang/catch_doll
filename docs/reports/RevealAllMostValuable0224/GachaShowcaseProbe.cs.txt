// 仅用于隔离 QA 构建（TrialCutQA_1227）：验证“一键全翻/跳过”时，5★/6★ 出货弹出的是【面价最贵】的那张，而不是最高星级的第一张。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll;
using CatchDoll.Data;
using CatchDoll.UI;
using CatchDoll.World;
using TMPro;

public sealed class GachaShowcaseProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    string dir; int failures; int runtimeErrors;
    GameBootstrap boot; GameHUDController hud; GachaStageUI stage;
    readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-showcaseQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("全翻最贵卡验收").AddComponent<GachaShowcaseProbe>();
        DontDestroyOnLoad(p.gameObject); p.dir = a[i + 1]; Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
        var d = new SaveData { money = 12345678L, escaped = false, freeModeInitialized = false, clawTutorialSeen = true };
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
        Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) p.runtimeErrors++; };
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Info(string s) { Note("INFO " + s); }
    void Update() { if (Time.realtimeSinceStartup > 170f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures + " runtimeErrors=" + runtimeErrors); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    Button Btn(string name) => hud.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

    static bool Celebratable(PullResult r) => r != null && r.rarity >= RarityTier.Legend5;
    static int MaxPriceIndex(IReadOnlyList<PullResult> b)
    {
        int best = -1;
        for (int i = 0; i < b.Count; i++)
        {
            var r = b[i]; if (!Celebratable(r)) continue;
            if (best < 0 || r.finalPrice > b[best].finalPrice || (r.finalPrice == b[best].finalPrice && r.rarity > b[best].rarity)) best = i;
        }
        return best;
    }
    static int FirstTopRarityIndex(IReadOnlyList<PullResult> b)
    {
        int top = 0, best = -1;
        for (int i = 0; i < b.Count; i++) if (Celebratable(b[i]) && (int)b[i].rarity > top) top = (int)b[i].rarity;
        for (int i = 0; i < b.Count; i++) if ((int)b[i].rarity == top && top > 0) { best = i; break; }
        return best;
    }
    static string Describe(IReadOnlyList<PullResult> b, params int[] mark)
    {
        var parts = new List<string>();
        for (int i = 0; i < b.Count; i++) parts.Add($"{(mark.Contains(i) ? "*" : "")}#{i}({b[i].rarity} {b[i].item.name} ¥{b[i].finalPrice:N0})");
        return string.Join(" | ", parts);
    }
    void ResetForAttempt(int seed, int tier, int count)
    {
        var s = boot.Store.State;
        s.dollStash.Clear();
        for (int i = 0; i < count; i++) s.dollStash.Add(new StashedDoll { tier = tier, themeIndex = 0, name = "高星QA" + i });
        s.feverCharges = 0; s.pity5Counter = 0; s.pity6Counter = 0;
        s.money = 12345678L; s.totalEarned = 12345678L; s.escaped = false;
        UnityEngine.Random.InitState(seed);
        hud.OpenGacha(count);
    }
    IEnumerator CloseStage()
    {
        if (stage != null && stage.IsOpen) stage.Close();
        yield return new WaitForSecondsRealtime(.3f);
    }
    bool FocusVisible() => stage != null && stage.rareFocusRoot != null && stage.rareFocusRoot.activeSelf;
    string FocusName() => stage != null && stage.rareFocusNameText != null ? stage.rareFocusNameText.text : "<null>";
    string FocusPrice() => stage != null && stage.rareFocusPriceText != null ? stage.rareFocusPriceText.text : "<null>";
    string Banner() => stage != null && stage.bannerTitleText != null ? stage.bannerTitleText.text : "<null>";

    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.6f);
        var start = Btn("StartGame"); if (start != null) start.onClick.Invoke();
        yield return new WaitForSecondsRealtime(1.2f);
        hud.SuppressEndingAutoStartForTests = true;
        stage = hud.GachaStage;
        Check(stage != null, "GachaStage 可用");
        if (stage != null) yield return PhaseA();
        if (stage != null) yield return PhaseB();
        if (stage != null) yield return PhaseC();
        if (stage != null) yield return PhaseD();
        Application.Quit(failures == 0 ? 0 : 3);
    }

    // PhaseA：封口态直接点“一键全翻”，应弹面价最贵的 5/6★（旧逻辑会弹最高星级第一张，本批特意选两者不同的种子）。
    IEnumerator PhaseA()
    {
        Info("===== PhaseA：封口态直接一键全翻 =====");
        int seed = -1, mi = -1, oi = -1;
        for (int s = 1; s <= 80 && seed < 0; s++)
        {
            ResetForAttempt(s, 2, 10);
            yield return new WaitForSecondsRealtime(.16f);
            if (!stage.IsOpen || stage.Batch == null || stage.Batch.Count != 10) { Info("seed " + s + " 未开卡"); yield return CloseStage(); continue; }
            var b = stage.Batch; mi = MaxPriceIndex(b); oi = FirstTopRarityIndex(b);
            if (mi >= 0 && oi >= 0 && mi != oi) { seed = s; break; }
            yield return CloseStage();
        }
        Check(seed > 0, "找到“旧逻辑最高星第一张 ≠ 面价最贵”的 10 连批次 seed=" + seed + " expectedIdx=" + mi + " oldIdx=" + oi);
        if (seed <= 0) yield break;
        var batch = stage.Batch; var expected = batch[mi]; var old = batch[oi];
        Info("批次（*=面价最贵，old=旧逻辑最高星第一张）：" + Describe(batch, mi, oi));
        Info($"最贵=#{mi} {expected.rarity} {expected.item.name} ¥{expected.finalPrice:N0}；旧逻辑=#{oi} {old.rarity} {old.item.name} ¥{old.finalPrice:N0}");
        Check(Celebratable(expected) && Celebratable(old) && expected.finalPrice > old.finalPrice, "对照前提：两者均可庆祝且最贵卡面价更高");
        Check(stage.burstCta != null && stage.burstCta.gameObject.activeInHierarchy && stage.burstCta.interactable, "封口态“点击拆开”按钮可点");
        Check(!FocusVisible(), "全翻前没有 RareFocus");

        // 真实流程：封口态先点礼盒/拆开（进入逐张翻牌的同帧、第一张还没翻出来）→ 立刻点底栏「一键全翻」。
        stage.burstCta.onClick.Invoke();
        Check(stage.btnRevealAll != null && stage.btnRevealAll.gameObject.activeInHierarchy && stage.btnRevealAll.interactable, "拆开后、尚未翻牌时“一键全翻”按钮可点");
        Info("全翻前已翻开=" + stage.RevealedCardCount + "/10");
        stage.btnRevealAll.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.16f);
        yield return new WaitForEndOfFrame();
        Check(stage.RevealedCardCount == 10, "全翻后 10/10 全部翻开：" + stage.RevealedCardCount);
        Check(FocusVisible(), "全翻后 RareFocus 弹出");
        Check(FocusName() == expected.item.name, "弹出的是面价最贵卡：" + FocusName() + "（期望 " + expected.item.name + "）");
        Check(FocusPrice() == CollectibleDatabase.FormatMoney(expected.finalPrice), "弹出卡金额=最贵面价：" + FocusPrice() + "（期望 " + CollectibleDatabase.FormatMoney(expected.finalPrice) + "）");
        Check(Banner().Contains(expected.item.name), "出货横幅名字=最贵卡：" + Banner());
        Check(FocusName() != old.item.name, "不再弹旧逻辑的最高星第一张：" + old.item.name);
        Check(batch[0].item.name == stage.Batch[0].item.name && batch[mi].finalPrice == stage.Batch[mi].finalPrice, "批次顺序/价格未被重排");
        yield return Shot("A-revealall-most-expensive");
        yield return CloseStage();
    }

    // PhaseB：先逐张翻出第一张 5/6★（已庆祝/已设 _bannerRank），再点“一键全翻” → 仍应强制弹面价最贵那张。
    IEnumerator PhaseB()
    {
        Info("===== PhaseB：已翻出第一张高星后，再一键全翻 =====");
        int seed = -1, mi = -1;
        for (int s = 1; s <= 100 && seed < 0; s++)
        {
            ResetForAttempt(s, 2, 10);
            yield return new WaitForSecondsRealtime(.16f);
            if (!stage.IsOpen || stage.Batch == null || stage.Batch.Count != 10) { yield return CloseStage(); continue; }
            var b = stage.Batch; mi = MaxPriceIndex(b);
            if (mi > 0 && Celebratable(b[0]) && (int)b[0].rarity >= (int)b[mi].rarity) { seed = s; break; }
            yield return CloseStage();
        }
        Check(seed > 0, "找到“第一张已高星，但面价最贵是后面另一张”的批次 seed=" + seed + " expectedIdx=" + mi);
        if (seed <= 0) yield break;
        var batch = stage.Batch; var expected = batch[mi]; var first = batch[0];
        Info("批次（*=面价最贵）：" + Describe(batch, mi));
        Info($"第一张=#{0} {first.rarity} {first.item.name} ¥{first.finalPrice:N0}；最贵=#{mi} {expected.rarity} {expected.item.name} ¥{expected.finalPrice:N0}");
        Check(mi > 0 && expected.finalPrice > first.finalPrice, "对照前提：最贵卡在第一张之后且更贵");
        Check((int)first.rarity >= (int)expected.rarity, "对照前提：第一张星级≥最贵卡星级（同/更高星，旧逻辑会跳过替换，必须强制弹出）");
        Check(stage.burstCta != null && stage.burstCta.gameObject.activeInHierarchy, "封口态拆开按钮可点");

        stage.burstCta.onClick.Invoke(); // 真实“点击拆开”进入逐张翻牌
        float t = 0f; bool firstCelebrated = false;
        while (t < 10f)
        {
            t += Time.unscaledDeltaTime;
            if (stage.RevealedCardCount >= 1 && stage.bannerTitleText != null && stage.bannerTitleText.text.Contains("出货")) { firstCelebrated = true; break; }
            if (stage.RevealedCardCount >= 9) break;
            yield return null;
        }
        Check(firstCelebrated, "逐张翻牌中第一张高星已触发出货横幅/RareFocus");
        Check(stage.RevealedCardCount < 10, "此时尚未全翻（已翻 " + stage.RevealedCardCount + "/10）");
        string beforeFocus = FocusName();
        Info($"全翻前已弹出：{beforeFocus}；整批面价最贵：{expected.item.name} ¥{expected.finalPrice:N0}");
        Check(stage.btnRevealAll != null && stage.btnRevealAll.gameObject.activeInHierarchy && stage.btnRevealAll.interactable, "逐张翻牌中途“一键全翻”按钮可点");
        stage.btnRevealAll.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.16f);
        yield return new WaitForEndOfFrame();
        Check(stage.RevealedCardCount == 10, "中途全翻后 10/10 全部翻开：" + stage.RevealedCardCount);
        Check(FocusVisible(), "中途全翻后 RareFocus 弹出");
        Check(FocusName() == expected.item.name, "仍强制切到面价最贵卡：" + FocusName() + "（期望 " + expected.item.name + "）");
        Check(FocusPrice() == CollectibleDatabase.FormatMoney(expected.finalPrice), "弹出金额=最贵面价：" + FocusPrice());
        Check(Banner().Contains(expected.item.name), "横幅更新为最贵卡：" + Banner());
        Check(FocusName() != first.item.name, "同/更高星第一张已被最贵卡替换（第一张=" + first.item.name + "）");
        yield return Shot("B-partial-then-revealall-most-expensive");
        yield return CloseStage();
    }

    // PhaseC：没有 5★/6★ 的小批次（全 3★/4★；用 2 连避开 10 连第 10 张的 5★ 保底）时，全翻不应误弹任何卡。
    IEnumerator PhaseC()
    {
        Info("===== PhaseC：无 5★/6★ 的 2 连批次回退 =====");
        int seed = -1;
        for (int s = 1; s <= 60 && seed < 0; s++)
        {
            ResetForAttempt(s, 0, 2);
            yield return new WaitForSecondsRealtime(.16f);
            if (!stage.IsOpen || stage.Batch == null || stage.Batch.Count != 2) { yield return CloseStage(); continue; }
            if (stage.Batch.All(r => r.rarity < RarityTier.Legend5)) { seed = s; break; }
            yield return CloseStage();
        }
        Check(seed > 0, "找到无 5★/6★ 的 2 连批次 seed=" + seed);
        if (seed <= 0) yield break;
        var batch = stage.Batch;
        Info("批次：" + Describe(batch));
        Check(batch.All(r => r.rarity < RarityTier.Legend5), "批次确实无 5★/6★");
        Check(stage.burstCta != null && stage.burstCta.gameObject.activeInHierarchy, "2 连封口态拆开按钮可点");
        stage.burstCta.onClick.Invoke();
        Check(stage.btnRevealAll != null && stage.btnRevealAll.gameObject.activeInHierarchy && stage.btnRevealAll.interactable, "2 连拆开后“一键全翻”按钮可点");
        stage.btnRevealAll.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.18f);
        yield return new WaitForEndOfFrame();
        Check(stage.RevealedCardCount == 2, "无高星全翻 2/2 翻开：" + stage.RevealedCardCount);
        Check(!FocusVisible(), "无 5★/6★ 时不会弹出 RareFocus");
        Check(!Banner().Contains("出货"), "无 5★/6★ 时横幅不显示出货：" + Banner());
        yield return Shot("C-no-high-full-reveal");
        yield return CloseStage();
        Check(runtimeErrors == 0, "无运行时错误 runtimeErrors=" + runtimeErrors);
    }

    // PhaseD：含多张 6★ 的 10 连，旧逻辑会选“第一张 6★”，现在应选面价最贵的 6★（验证 6★ 场景）。
    IEnumerator PhaseD()
    {
        Info("===== PhaseD：多张 6★ 的 10 连 → 面价最贵 6★ =====");
        int seed = -1, mi = -1, oi = -1;
        for (int s = 1; s <= 80 && seed < 0; s++)
        {
            ResetForAttempt(s, 2, 10);
            yield return new WaitForSecondsRealtime(.16f);
            if (!stage.IsOpen || stage.Batch == null || stage.Batch.Count != 10) { yield return CloseStage(); continue; }
            var b = stage.Batch; int c6 = b.Count(r => r.rarity == RarityTier.Mythic6);
            mi = MaxPriceIndex(b); oi = FirstTopRarityIndex(b);
            if (c6 >= 2 && mi >= 0 && oi >= 0 && mi != oi && b[mi].rarity == RarityTier.Mythic6 && b[oi].rarity == RarityTier.Mythic6) { seed = s; break; }
            yield return CloseStage();
        }
        Check(seed > 0, "找到含多张 6★ 且最贵 6★ ≠ 第一张 6★ 的 10 连 seed=" + seed);
        if (seed <= 0) yield break;
        var batch = stage.Batch; var expected = batch[mi]; var old = batch[oi];
        Info("批次（*=最贵6★，old=第一张6★）：" + Describe(batch, mi, oi));
        Info($"最贵=#{mi} {expected.rarity} {expected.item.name} ¥{expected.finalPrice:N0}；旧逻辑=#{oi} {old.rarity} {old.item.name} ¥{old.finalPrice:N0}");
        Check(batch.Count(r => r.rarity == RarityTier.Mythic6) >= 2, "批次含至少两张 6★：" + batch.Count(r => r.rarity == RarityTier.Mythic6));
        Check(expected.rarity == RarityTier.Mythic6 && old.rarity == RarityTier.Mythic6 && expected.finalPrice > old.finalPrice && mi != oi, "最贵 6★ 与第一张 6★ 不同且更贵");
        stage.burstCta.onClick.Invoke();
        Check(stage.btnRevealAll != null && stage.btnRevealAll.gameObject.activeInHierarchy && stage.btnRevealAll.interactable, "6★ 批次拆开后“一键全翻”可点");
        stage.btnRevealAll.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.16f);
        yield return new WaitForEndOfFrame();
        Check(stage.RevealedCardCount == 10, "6★ 批次全翻 10/10：" + stage.RevealedCardCount);
        Check(FocusVisible(), "6★ 批次全翻 RareFocus 弹出");
        Check(FocusName() == expected.item.name, "6★ 批次弹出面价最贵 6★：" + FocusName() + "（期望 " + expected.item.name + "）");
        Check(FocusPrice() == CollectibleDatabase.FormatMoney(expected.finalPrice), "6★ 弹出金额=最贵面价：" + FocusPrice() + "（期望 " + CollectibleDatabase.FormatMoney(expected.finalPrice) + "）");
        Check(FocusName() != old.item.name, "不再是第一张 6★：" + old.item.name);
        Check(Banner().Contains(expected.item.name), "6★ 横幅=最贵卡：" + Banner());
        yield return Shot("D-revealall-most-expensive-6star");
        yield return CloseStage();
    }
}
