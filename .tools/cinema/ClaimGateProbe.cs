// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）：验证开盒达标后不抢结尾，以及再拆/未达标路径。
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
using TMPro;

public sealed class ClaimGateProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    string dir, mode;
    GameBootstrap boot;
    GameHUDController hud;
    int failures;
    readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-claimQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("收钱离场触发验收").AddComponent<ClaimGateProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.dir = a[i + 1]; p.mode = a.Length > i + 2 ? a[i + 2] : "";
        Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
        var d = new SaveData
        {
            money = p.mode == "again" ? CollectibleDatabase.GoalMoney - 1 : 0L,
            escaped = false, freeModeInitialized = false,
            dollStash = new List<StashedDoll>
            {
                new StashedDoll { tier = 0, themeIndex = 1, name = "验收娃A" },
                new StashedDoll { tier = 1, themeIndex = 2, name = "验收娃B" }
            }
        };
        if (p.mode == "below") d.dollStash.RemoveAt(1);
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Update() { if (Time.realtimeSinceStartup > 80f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures + " mode=" + mode); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.5f);
        var start = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "StartGame");
        Check(start.GetComponentInChildren<TMP_Text>().text == "开始游戏", "普通模式起始按钮=开始游戏");
        start.onClick.Invoke(); yield return new WaitForSecondsRealtime(.9f);
        Check(!hud.IsFreeMode && hud.IsGoalPanelVisible, "进入普通模式，目标栏显示");
        if (mode == "again") yield return Again();
        else if (mode == "below") yield return Below();
        else { Check(false, "未知 mode " + mode); }
        Application.Quit(failures == 0 ? 0 : 3);
    }
    IEnumerator RevealToResults(GachaStageUI stage, string shot)
    {
        yield return new WaitForSecondsRealtime(.42f);
        Check(stage.IsOpen && stage.RevealedCardCount == 0 && !hud.IsEndingActive, "拆封页待点击，不抢结尾 " + shot);
        stage.burstDollButton.onClick.Invoke();
        float wait = 0; bool early = false;
        while (wait < 5f && !(stage.RevealedCardCount >= stage.BatchCount && stage.btnClaimClose != null && stage.btnClaimClose.interactable && stage.btnClaimClose.gameObject.activeInHierarchy))
        {
            if (hud.IsEndingActive) { early = true; break; }
            wait += Time.unscaledDeltaTime; yield return null;
        }
        Check(!early && stage.IsOpen && !hud.IsEndingActive && stage.RevealedCardCount == stage.BatchCount, "翻牌完整播完且不抢结尾 " + shot + " " + stage.RevealedCardCount + "/" + stage.BatchCount + " t=" + wait.ToString("F2"));
        yield return new WaitForSecondsRealtime(1.0f);
        Check(stage.IsOpen && !hud.IsEndingActive, "结果页停留不触发 " + shot);
        if (shot.Length > 0) yield return Shot(shot);
    }
    IEnumerator Again()
    {
        var stage = hud.GachaStage;
        Check(boot.Store.State.dollStash.Count == 2, "种子仓库 2 只");
        hud.OpenGacha(1);
        yield return RevealToResults(stage, "again-first-results");
        Check(new GameStore().State.money >= CollectibleDatabase.GoalMoney && !new GameStore().State.escaped && !hud.IsEndingActive, "首批入账已≥1亿但未写 escaped/未进结尾 money=" + new GameStore().State.money);
        Check(stage.btnOpenAgain != null && stage.btnOpenAgain.gameObject.activeInHierarchy && stage.btnOpenAgain.interactable, "还有 1 只时「再拆」可用");
        Check(boot.Store.State.dollStash.Count == 1, "首批后仓库剩 1 只");
        stage.btnOpenAgain.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.42f);
        Check(stage.IsOpen && !hud.IsEndingActive && !new GameStore().State.escaped && stage.RevealedCardCount == 0, "点「再拆」继续开下一批，不触发结尾");
        yield return RevealToResults(stage, "again-second-results");
        Check(stage.btnClaimClose != null && stage.btnClaimClose.interactable && stage.btnClaimClose.gameObject.activeInHierarchy, "第二批结果页：收钱离场可用");
        Check(stage.btnOpenAgain == null || !stage.btnOpenAgain.gameObject.activeInHierarchy, "第二批后仓库空：无再拆");
        Check(!hud.IsEndingActive && !new GameStore().State.escaped, "第二批结果页仍未触发结尾");
        stage.btnClaimClose.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.36f);
        Check(!stage.IsOpen && hud.IsEndingActive && new GameStore().State.escaped, "第二批点「收钱离场」后才进结尾并写 escaped");
    }
    IEnumerator Below()
    {
        var stage = hud.GachaStage;
        Check(boot.Store.State.dollStash.Count == 1, "种子仓库 1 只");
        hud.OpenGacha(1);
        yield return RevealToResults(stage, "below-results");
        long money = new GameStore().State.money;
        Check(money < CollectibleDatabase.GoalMoney && !hud.IsEndingActive && !new GameStore().State.escaped, "未达标（money=" + money + "）不触发结尾");
        stage.btnClaimClose.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.55f);
        Check(!stage.IsOpen && !hud.IsEndingActive && !new GameStore().State.escaped && !hud.IsFreeMode, "未达标点收钱离场：正常关闭舞台，不进结尾、仍普通模式");
        Check(hud.IsGoalPanelVisible && boot.Store.State.money == money, "未达标收钱后：目标栏显示、金额保持 " + boot.Store.State.money);
        yield return Shot("below-after-claim");
    }
}
