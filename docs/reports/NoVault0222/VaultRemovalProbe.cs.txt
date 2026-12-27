// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）：验证“目标金库”已从场景整体移除、后墙全景正常且玩法未受影响。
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
using CatchDoll.World;
using TMPro;

public sealed class VaultRemovalProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    string dir; int failures;
    GameBootstrap boot; GameHUDController hud;
    readonly List<string> lines = new List<string>();
    int runtimeErrors;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-vaultQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("移除目标金库验收").AddComponent<VaultRemovalProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.dir = a[i + 1]; Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
        var d = new SaveData { money = 12345678L, escaped = false, freeModeInitialized = false, clawTutorialSeen = true };
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
        Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) p.runtimeErrors++; };
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Update() { if (Time.realtimeSinceStartup > 60f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures + " runtimeErrors=" + runtimeErrors); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    IEnumerable<Transform> SceneTransforms() => Resources.FindObjectsOfTypeAll<Transform>().Where(t => t != null && t.gameObject.scene.IsValid());

    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.55f);
        Note(Application.version + " " + Screen.width + "x" + Screen.height);

        // 场景检查（加载完成、进入游戏前也可查）
        string[] vaultOnly = { "目标金库", "左侧门扇", "右侧门扇", "金库内衬金光", "金库顶框", "金库左框", "金库右框", "金库暖边左", "金库暖边右", "金库暖边上", "金库锁轮", "锁轮轮毂", "锁轮草莓", "金库暖光", "招牌底板", "招牌主标题", "目标前缀", "目标金额" };
        var present = new List<string>();
        foreach (var t in SceneTransforms())
            if (vaultOnly.Contains(t.name)) present.Add(t.name);
        Check(present.Count == 0, "场景中目标金库整棵子树已删除（残留：" + string.Join(",", present.Distinct()) + "）");
        Check(GameObject.Find("目标金库") == null && !SceneTransforms().Any(t => t.name == "目标金库"), "GameObject.Find('目标金库')==null");
        var room = UnityEngine.Object.FindObjectOfType<GiantDollRoom>();
        Check(room != null, "GiantDollRoom 仍在场景");
        foreach (var f in new[] { "vaultDoorLeft", "vaultDoorRight", "vaultGlowLight" })
            Check(typeof(GiantDollRoom).GetField(f) == null, "GiantDollRoom 已无字段 " + f);
        foreach (var m in new[] { "OpenVaultDoor", "RestoreVaultState", "ApplyVaultPose" })
            Check(typeof(GiantDollRoom).GetMethod(m, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) == null, "GiantDollRoom 已无方法 " + m);
        // 门缝铜线：入口门仍保留 1 个（在 EntranceDoor 下），不再残留第二个（原左金库门扇上的那一个）。
        var doorSeams = SceneTransforms().Where(t => t.name == "门缝铜线").ToArray();
        Check(doorSeams.Length == 1 && doorSeams.All(t => t.GetComponentInParent<EntranceDoorController>() != null), "门缝铜线仅入口双开门保留 1 条（原金库门扇上的已删）");
        var roundSign = SceneTransforms().Where(t => t.name == "圆点灯牌字1").Select(t => t.GetComponent<TMP_Text>()).FirstOrDefault();
        Check(roundSign != null && roundSign.text == CollectibleDatabase.GoalRoundSign, "保留的圆形目标灯牌仍正常（圆点灯牌字1=" + (roundSign != null ? roundSign.text : "null") + "）");
        var names = new HashSet<string>(SceneTransforms().Select(t => t.name));
        Check(names.Contains("展厅后墙") && names.Contains("Console") && !names.Contains("目标金库"), "后墙/操控台等其它场景对象仍在");
        Check(SceneTransforms().Count(t => t.name == "门头品牌字") == 1, "门头品牌字仍保留（场景品牌同步不受影响）");
        Check(runtimeErrors == 0, "启动/移除后无运行时报错 runtimeErrors=" + runtimeErrors);

        // 进入游戏（自由区）截图：入口门厅；然后接管操控台俯瞰整间娃娃屋，确认没有金库门/招牌/目标文字/锁轮。
        var start = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "StartGame");
        start.onClick.Invoke(); yield return new WaitForSecondsRealtime(1.0f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.FreeRoam && !hud.IsEndingActive, "开始后进入自由区");
        yield return Shot("free-no-vault");
        boot.Flow.ForceStartClawForTests(); yield return new WaitForSecondsRealtime(.75f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.Claw, "可正常接管操控台");
        yield return Shot("claw-no-vault");
        var worldTexts = SceneTransforms().Where(t => !(t.GetComponentInParent<Canvas>() != null)).Select(t => t.GetComponent<TMP_Text>()).Where(t => t != null && !string.IsNullOrEmpty(t.text)).Select(t => t.name + "=" + t.text).ToArray();
        Check(!worldTexts.Any(x => x.StartsWith("目标金额=") || x.StartsWith("目标前缀=") || x.StartsWith("招牌主标题=")), "场景世界文字不再含目标金额/目标前缀/主招牌：" + string.Join(" | ", worldTexts.Take(6)));
        Check(!SceneTransforms().Any(t => t.GetComponent<Light>() != null && t.name == "金库暖光"), "金库暖光点光源已移除");
        // 抓取仍可正常工作：下爪 / 摇杆对象存在且下爪按钮可用；目标 HUD 不依赖金库
        Check(GameObject.Find("Drop") != null && GameObject.Find("MovementDock") != null, "抓取 HUD（轮盘/下爪）仍正常");
        Check(CollectibleDatabase.GoalMoney == 100000000L && roundSign != null && roundSign.gameObject.activeInHierarchy, "1 亿目标/圆形灯牌仍正常");
        Check(runtimeErrors == 0, "进入自由区/俯瞰后无运行时报错 runtimeErrors=" + runtimeErrors);
        // 自由区持钥匙按 F 的结算路径：ShowEscapeVictory 原先调用 _room?.OpenVaultDoor()，移除金库后必须仍无空引用。
        hud.SuppressEndingAutoStartForTests = true;
        boot.Store.State.money = CollectibleDatabase.GoalMoney; hud.RefreshHUD(); yield return new WaitForSecondsRealtime(.3f);
        hud.ShowEscapeVictory(); yield return new WaitForSecondsRealtime(.4f);
        Check(boot.Store.State.escaped && runtimeErrors == 0, "ShowEscapeVictory（原 OpenVaultDoor 调用点）在无金库时正常，无空引用 runtimeErrors=" + runtimeErrors);
        Check(GameObject.Find("目标金库") == null && !SceneTransforms().Any(t => t.name == "目标金库"), "结算后场景仍无目标金库残留");
        Note("世界文字：" + string.Join(" | ", worldTexts.Take(12)));
        Application.Quit(failures == 0 ? 0 : 3);
    }
}
