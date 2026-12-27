// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）；不进入正式工程或玩家包。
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

public sealed class SaveModeProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    string dir, mode;
    string[] args;
    GameBootstrap boot;
    GameHUDController hud;
    int failures;
    int preCollection = -1, preUpgrades = -1, preMoney = -1;
    readonly List<string> lines = new List<string>();

    static readonly string TxtKeepFree = "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，并继续留在自由模式。\n\n确定要重新开始吗？";
    static readonly string TxtKeepNormal = "重新开始会清空资金、强化、娃娃仓库和其他进度，\n图鉴会保留，将从新档继续游戏。\n\n确定要重新开始吗？";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-saveQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("存档/自由模式验收").AddComponent<SaveModeProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.args = a; p.dir = a[i + 1]; p.mode = a.Length > i + 2 ? a[i + 2] : "";
        Directory.CreateDirectory(p.dir);
        p.Seed();
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(string key, bool ok, string detail = "")
    {
        if (!ok) failures++;
        Note((ok ? "PASS " : "FAIL ") + key + (detail.Length > 0 ? " | " + detail : ""));
    }
    void Update() { if (Time.realtimeSinceStartup > 100f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures + " mode=" + mode); }

    SaveData SeedData(out bool freeMode)
    {
        freeMode = mode == "restartFree";
        return new SaveData
        {
            money = 12345678L, totalEarned = 987654L, totalCaught = 10, totalOpened = 20,
            pity5Counter = 5, pity6Counter = 19, feverCharges = 3, countR3 = 4, countR4 = 3, countR5 = 2, countR6 = 1,
            bestPullPrice = 88888L, bestPullName = "旧最高价", playTimeSeconds = 321.5f,
            escaped = freeMode, freeModeInitialized = freeMode, pendingBlessings = 2,
            upgrades = new List<UpgradeSaveEntry> { new UpgradeSaveEntry { id = "clawSize", level = 3 }, new UpgradeSaveEntry { id = "luck", level = 2 } },
            dollStash = new List<StashedDoll> { new StashedDoll { tier = 0, themeIndex = 1, name = "旧仓库A" }, new StashedDoll { tier = 2, themeIndex = 2, name = "旧仓库B" } },
            collection = new List<CollectionRecord>
            {
                new CollectionRecord { itemId = "i301", count = 3, bestPrice = 88888L, bestCond = "传说品相" },
                new CollectionRecord { itemId = "i302", count = 2, bestPrice = 12345L, bestCond = "优质品相" }
            },
            worldBlessings = new List<DollBlessingSave> { new DollBlessingSave { worldId = 1, tier = 2 } }
        };
    }

    void Seed()
    {
        if (mode == "postEndingFree" || mode == "persistFree")
        {
            // 不碰上一进程留下的免费模式存档；只读快照用于对照。
            try
            {
                string json = PlayerPrefs.GetString(GameStore.PrefKey, "");
                if (!string.IsNullOrEmpty(json))
                {
                    var d = JsonUtility.FromJson<SaveData>(json);
                    preCollection = d.collection != null ? d.collection.Count : 0;
                    preUpgrades = d.upgrades != null ? d.upgrades.FindAll(u => u != null && u.level > 0).Count : 0;
                    preMoney = (int)Math.Min(int.MaxValue, d.money);
                    Note("前一态 money=" + d.money + " upgrades=" + preUpgrades + " collection=" + preCollection + " escaped=" + d.escaped + " freeInit=" + d.freeModeInitialized);
                }
            }
            catch (Exception e) { Note("读取前一态失败 " + e.Message); }
            return;
        }
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
        if (mode == "firstFree")
        {
            var d = SeedData(out _);
            d.escaped = true; d.freeModeInitialized = false; d.money = CollectibleDatabase.GoalMoney + 12345L; d.totalCaught = 10;
            PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
            PlayerPrefs.SetString(GiantDollRoom.GeneratedCountSaveKey, "1900");
            PlayerPrefs.SetString(GiantDollRoom.WorldSaveKey, "0,1,2");
        }
        else if (mode == "restartFree")
        {
            var d = SeedData(out _); d.money = 123456789L; PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
            PlayerPrefs.SetString(GiantDollRoom.GeneratedCountSaveKey, "1900");
            PlayerPrefs.SetString(GiantDollRoom.WorldSaveKey, "0,1");
        }
        else if (mode == "restartNormal")
        {
            var d = SeedData(out _); d.escaped = false; d.freeModeInitialized = false;
            PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
            PlayerPrefs.SetString(GiantDollRoom.GeneratedCountSaveKey, "1900");
        }
        else if (mode == "endingFlag")
        {
            var d = SeedData(out _); d.money = CollectibleDatabase.GoalMoney - 1; d.escaped = false; d.freeModeInitialized = false;
            PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        }
        PlayerPrefs.Save();
    }

    Button ButtonNamed(string name)
    {
        return hud.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name && b.gameObject.activeInHierarchy && b.interactable);
    }
    void Click(string name)
    {
        var b = ButtonNamed(name);
        if (b == null) { Check("找到按钮 " + name, false); return; }
        b.onClick.Invoke();
    }
    string ActiveText(string name)
    {
        var t = hud.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(x => x.name == name && x.gameObject.activeInHierarchy);
        return t != null ? t.text : "";
    }
    string StartLabel()
    {
        var b = ButtonNamed("StartGame");
        if (b == null) return "?";
        var t = b.GetComponentInChildren<TMP_Text>(true);
        return t != null ? t.text : "?";
    }
    bool AnyActiveTextContains(string part)
    {
        return hud.GetComponentsInChildren<TMP_Text>(true).Any(t => t != null && t.gameObject.activeInHierarchy && (t.text ?? "").Contains(part));
    }
    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        GameLocalization.SetLanguage(GameLanguage.Chinese, false);
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        yield return new WaitForSecondsRealtime(.45f);
        if (mode == "firstFree") yield return FirstFree();
        else if (mode == "restartFree") yield return Restart(true);
        else if (mode == "restartNormal") yield return Restart(false);
        else if (mode == "postEndingFree") yield return PostEndingFree();
        else if (mode == "persistFree") yield return PersistFree();
        else if (mode == "endingFlag") yield return EndingFlag();
        else { Check("未知 mode", false, mode); }
        Application.Quit(failures == 0 ? 0 : 3);
    }

    bool CollectionIsIntact()
    {
        var col = boot.Store.State.collection;
        if (col == null || col.Count != 2) return false;
        var a = col.FirstOrDefault(c => c.itemId == "i301"); var b = col.FirstOrDefault(c => c.itemId == "i302");
        return a != null && a.count == 3 && a.bestPrice == 88888L && a.bestCond == "传说品相"
            && b != null && b.count == 2 && b.bestPrice == 12345L && b.bestCond == "优质品相";
    }
    bool UpgradesCleared()
    {
        return GameStore.UpgradeDefs.All(d => boot.Store.GetUpgradeLevel(d.id) == 0)
            && boot.Store.State.upgrades.Count == 0;
    }
    bool ProgressCleared()
    {
        var s = boot.Store.State;
        return s.money == 50000L && s.totalEarned == 0 && s.totalCaught == 0 && s.totalOpened == 0
            && s.pity5Counter == 0 && s.pity6Counter == 0 && s.feverCharges == 0 && s.pendingBlessings == 0
            && s.countR3 == 0 && s.countR4 == 0 && s.countR5 == 0 && s.countR6 == 0
            && s.bestPullPrice == 0 && string.IsNullOrEmpty(s.bestPullName)
            && s.dollStash.Count == 0 && UpgradeClearedIds()
            && s.settledDollIds.Count == 0 && s.worldBlessings.Count == 0 && s.playTimeSeconds < 5f;
    }
    bool UpgradeClearedIds() => GameStore.UpgradeDefs.All(d => boot.Store.GetUpgradeLevel(d.id) == 0);

    IEnumerator FirstFree()
    {
        Note("首次进入自由模式清理 起始 money=" + boot.Store.State.money + " upgrades=" + preUpgrades);
        Check("首次到自由模式：资金/强化/仓库等已清", ProgressCleared(), "money=" + boot.Store.State.money + " stash=" + boot.Store.State.dollStash.Count);
        Check("首次到自由模式：图鉴完整保留", CollectionIsIntact());
        Check("首次到自由模式：escaped=true freeInit=true", boot.Store.State.escaped && boot.Store.State.freeModeInitialized);
        Check("首次到自由模式：World/Generated 键已清", !PlayerPrefs.HasKey(GiantDollRoom.WorldSaveKey) && !PlayerPrefs.HasKey(GiantDollRoom.GeneratedCountSaveKey));
        Check("首次到自由模式：房间回到初始娃娃数", boot.dollRoom.TotalGenerated == boot.dollRoom.targetDollCount, boot.dollRoom.TotalGenerated + "/" + boot.dollRoom.targetDollCount);
        Check("首次到自由模式：开始按钮=自由模式", StartLabel() == "自由模式", StartLabel());
        Check("首次到自由模式：无开场/无结尾", !hud.IsOpeningActive && !hud.IsEndingActive);
        Click("StartGame"); yield return new WaitForSecondsRealtime(.85f);
        Check("首次到自由模式：进入后无目标、仅金额", hud.IsFreeMode && !hud.IsGoalPanelVisible && ActiveText("Money").Contains("50,000") && ActiveText("Money").Length > 0, ActiveText("Money"));
        // 给下一进程留下自由模式内赚到的钱与一次强化；不应再次被清理。
        boot.Store.State.money = 1000000; boot.Store.Notify(); bool bought = boot.Store.TryBuyUpgrade("clawSize");
        Check("自由模式内可正常消费强化", bought && boot.Store.GetUpgradeLevel("clawSize") == 1 && boot.Store.State.money == 996000L, "money=" + boot.Store.State.money);
        yield return new WaitForSecondsRealtime(.25f);
    }

    IEnumerator PostEndingFree()
    {
        Note("结尾后首次启动 前一态 money=" + preMoney + " collection=" + preCollection + " upg=" + preUpgrades);
        Check("结尾后首次进自由模式：旧资金/强化等已清", ProgressCleared(), "money=" + boot.Store.State.money + " totalCaught=" + boot.Store.State.totalCaught);
        Check("结尾后首次进自由模式：图鉴保留且数量一致", boot.Store.State.collection.Count == preCollection && boot.Store.State.collection.Count > 0, "now=" + boot.Store.State.collection.Count + " before=" + preCollection);
        Check("结尾后首次进自由模式：escaped=true freeInit=true", boot.Store.State.escaped && boot.Store.State.freeModeInitialized);
        Check("结尾后首次进自由模式：World/Generated 键已清", !PlayerPrefs.HasKey(GiantDollRoom.WorldSaveKey) && !PlayerPrefs.HasKey(GiantDollRoom.GeneratedCountSaveKey));
        Check("结尾后首次进自由模式：开始按钮=自由模式、无开场/结尾", !hud.IsOpeningActive && !hud.IsEndingActive && StartLabel() == "自由模式", StartLabel());
        Click("StartGame"); yield return new WaitForSecondsRealtime(.85f);
        Check("结尾后首次进自由模式：无目标、只显示金额 ¥50,000", hud.IsFreeMode && !hud.IsGoalPanelVisible && ActiveText("Money").Contains("50,000"), ActiveText("Money"));
        boot.Store.State.money = 1000000; boot.Store.Notify(); bool bought = boot.Store.TryBuyUpgrade("clawSize");
        Check("自由模式内可正常获得钱/强化", bought && boot.Store.GetUpgradeLevel("clawSize") == 1 && boot.Store.State.money == 996000L, "money=" + boot.Store.State.money);
        yield return new WaitForSecondsRealtime(.25f);
    }

    IEnumerator PersistFree()
    {
        Note("自由模式再次启动 前一态 money=" + preMoney + " upg=" + preUpgrades);
        Check("自由模式再启动不重复清理：钱与强化保留", boot.Store.State.money == preMoney && boot.Store.GetUpgradeLevel("clawSize") == 1, "money=" + boot.Store.State.money + " before=" + preMoney + " lv=" + boot.Store.GetUpgradeLevel("clawSize"));
        Check("自由模式再启动仍为自由模式", boot.Store.State.escaped && boot.Store.State.freeModeInitialized && hud.IsFreeMode && StartLabel() == "自由模式", StartLabel());
        Check("自由模式再启动无开场/结尾", !hud.IsOpeningActive && !hud.IsEndingActive);
        Check("自由模式再启动图鉴仍保留", boot.Store.State.collection.Count == preCollection && boot.Store.State.collection.Count > 0, "now=" + boot.Store.State.collection.Count + " before=" + preCollection);
        yield return null;
    }

    IEnumerator Restart(bool freeMode)
    {
        long startMoney = freeMode ? 123456789L : 12345678L;
        Note("重新开始测试 freeMode=" + freeMode + " money=" + boot.Store.State.money + " upg=" + boot.Store.GetUpgradeLevel("clawSize") + " collection=" + boot.Store.State.collection.Count);
        string startLabel = StartLabel();
        Check("起始开始按钮=" + (freeMode ? "自由模式" : "开始游戏"), startLabel == (freeMode ? "自由模式" : "开始游戏"), startLabel);
        Click("StartGame"); yield return new WaitForSecondsRealtime(.9f);
        Check("起始模式=" + (freeMode ? "自由" : "普通"), hud.IsFreeMode == freeMode && hud.IsGoalPanelVisible == !freeMode && boot.Store.State.money == startMoney && boot.Store.State.escaped == freeMode, "free=" + hud.IsFreeMode + " goal=" + hud.IsGoalPanelVisible + " money=" + boot.Store.State.money + " escaped=" + boot.Store.State.escaped);
        Check("起始房间 TotalGenerated=1900", boot.dollRoom.TotalGenerated == 1900, boot.dollRoom.TotalGenerated.ToString());
        hud.PauseGame(); yield return new WaitForSecondsRealtime(.35f);
        Check("ESC 菜单已打开", hud.IsPaused && GameObject.Find("PauseMenu") != null);
        Click("Restart"); yield return new WaitForSecondsRealtime(.35f);
        bool confirmOpen = ButtonNamed("ConfirmReset") != null;
        Check("重新开始确认框已打开", confirmOpen);
        Check("确认文案=保留图鉴+" + (freeMode ? "继续自由模式" : "从新档继续"), AnyActiveTextContains(freeMode ? TxtKeepFree : TxtKeepNormal));
        Click("ConfirmReset"); yield return new WaitForSecondsRealtime(.45f);
        Note("确认后 immediate money=" + boot.Store.State.money + " escaped=" + boot.Store.State.escaped + " freeInit=" + boot.Store.State.freeModeInitialized + " goalPanel=" + hud.IsGoalPanelVisible + " isFree=" + hud.IsFreeMode);
        Check("重新开始：只保留图鉴", CollectionIsIntact());
        Check("重新开始：资金/强化/仓库等清零", ProgressCleared(), "money=" + boot.Store.State.money + " totalCaught=" + boot.Store.State.totalCaught + " stash=" + boot.Store.State.dollStash.Count + " upgLv=" + boot.Store.GetUpgradeLevel("clawSize"));
        Check("重新开始：模式保持 " + (freeMode ? "自由模式" : "普通模式"), boot.Store.State.escaped == freeMode && boot.Store.State.freeModeInitialized == freeMode && hud.IsFreeMode == freeMode && hud.IsGoalPanelVisible == !freeMode, "escaped=" + boot.Store.State.escaped + " freeInit=" + boot.Store.State.freeModeInitialized + " isFree=" + hud.IsFreeMode + " goalPanel=" + hud.IsGoalPanelVisible);
        Check("重新开始：房间回到初始娃娃数", boot.dollRoom.TotalGenerated == boot.dollRoom.targetDollCount, boot.dollRoom.TotalGenerated + "/" + boot.dollRoom.targetDollCount);
        var door = UnityEngine.Object.FindObjectOfType<EntranceDoorController>();
        Check("重新开始：大门保持 " + (freeMode ? "打开" : "关闭"), door != null && door.IsOpen == freeMode, door != null ? door.IsOpen.ToString() : "null");
        // 验证真正可恢复操作并保持模式
        hud.ResumeGame(); yield return new WaitForSecondsRealtime(.55f);
        Check("重新开始后继续游戏：模式不变且无暂停", !hud.IsPaused && boot.Flow.CurrentMode == GameFlowController.FlowMode.FreeRoam, "flow=" + boot.Flow.CurrentMode);
        Check("重新开始后继续游戏：HUD 目标=" + (freeMode ? "隐藏" : "显示") + "、金额 ¥50,000", hud.IsGoalPanelVisible == !freeMode && ActiveText("Money").Contains("50,000"), "goal=" + hud.IsGoalPanelVisible + " money=" + ActiveText("Money") + " goalText=" + ActiveText("Goal"));
        // 落盘后再从 PlayerPrefs 读回
        boot.Store.Save();
        var reread = new GameStore();
        Check("重新开始已落盘：escaped/freeInit/金额/强化", reread.State.escaped == freeMode && reread.State.freeModeInitialized == freeMode && reread.State.money == 50000L && GameStore.UpgradeDefs.All(d => reread.GetUpgradeLevel(d.id) == 0), "escaped=" + reread.State.escaped + " init=" + reread.State.freeModeInitialized + " money=" + reread.State.money + " upg=" + reread.State.upgrades.Count);
        Check("重新开始已落盘：图鉴保留", reread.State.collection.Count == 2);
        if (freeMode)
        {
            // 自由模式重新开始后，继续玩到再攒钱/强化并退出，验证下一次不会把新模式进度再次清掉。
            boot.Store.State.money = 1000000; boot.Store.Notify(); boot.Store.TryBuyUpgrade("clawSize");
            PlayerPrefs.Save();
        }
    }

    IEnumerator EndingFlag()
    {
        Note("结尾标记测试 起始 money=" + boot.Store.State.money + " goal=" + CollectibleDatabase.GoalMoney);
        Check("起始为普通模式", !boot.Store.State.escaped && !boot.Store.State.freeModeInitialized && hud.IsGoalPanelVisible);
        Click("StartGame"); yield return new WaitForSecondsRealtime(.85f);
        boot.Store.State.money = CollectibleDatabase.GoalMoney; hud.RefreshHUD();
        yield return new WaitForSecondsRealtime(.65f);
        var after = new GameStore();
        Check("达标自动进入结尾", hud.IsEndingActive && FindObjectOfType<EndingSequenceUI>() != null);
        Check("结尾占位：escaped=true freeInit=false，下次启动清理", after.State.escaped && !after.State.freeModeInitialized, "escaped=" + after.State.escaped + " init=" + after.State.freeModeInitialized);
        Check("结尾占位：图鉴未被提前清", after.State.collection.Count == 2);
    }
}
