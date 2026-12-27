// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）：验证首次按 F 进入操控台的三步娃娃教学。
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

public sealed class TutorialProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Instance;
    string dir; bool english;
    GameBootstrap boot; GameHUDController hud; int failures;
    readonly List<string> lines = new List<string>();
    ConsoleTutorialUI tut;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-tutorialQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("操控台教学验收").AddComponent<TutorialProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.dir = a[i + 1]; p.english = a.Contains("-enTrial");
        Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1); // 跳过开场，直接自由区
        var d = new SaveData { money = 12345678L, escaped = false, clawTutorialSeen = false, freeModeInitialized = false };
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Update() { if (Time.realtimeSinceStartup > 100f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    Button Btn(string name) => tut == null ? null : tut.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name && b.gameObject.activeInHierarchy);
    TMP_Text Txt(string name) => tut == null ? null : tut.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == name && t.gameObject.activeInHierarchy);
    string BtnLabel(string name) { var b = Btn(name); return b == null ? "?" : b.GetComponentInChildren<TMP_Text>().text; }
    void CheckNoOverflow(string label)
    {
        if (tut == null) { Check(false, label + " 无溢出（缺组件）"); return; }
        var bad = tut.GetComponentsInChildren<TMP_Text>(true).Where(t => t != null && t.gameObject.activeInHierarchy && t.enabled && !string.IsNullOrEmpty(t.text) && (t.isTextOverflowing || t.isTextTruncated)).Select(t => t.name + "=" + t.text).ToArray();
        Check(bad.Length == 0, label + " 教学文字无溢出/省略 " + string.Join(" | ", bad));
    }
    float DistanceToTarget()
    {
        if (tut == null || tut.DollRect == null || tut.CurrentTarget == null) return -1f;
        var overlay = (RectTransform)tut.transform;
        Vector2 d = overlay.InverseTransformPoint(tut.DollRect.position);
        Vector2 t = overlay.InverseTransformPoint(tut.CurrentTarget.position);
        return Vector2.Distance(d, t);
    }
    IEnumerator WaitStep(int expect, string label)
    {
        yield return new WaitForSecondsRealtime(.55f);
        tut = FindObjectOfType<ConsoleTutorialUI>(true);
        Check(tut != null && tut.IsPlaying && tut.CurrentStep == expect, label + " 到第 " + (expect + 1) + " 步 current=" + (tut != null ? tut.CurrentStep.ToString() : "null"));
        if (tut == null) yield break;
        string expectText = GameLocalization.T(ConsoleTutorialUI.StepTexts[expect]);
        var body = Txt("TutorialText");
        Check(body != null && body.text == expectText, label + " 文案正确: " + (body != null ? body.text : "null"));
        Check(Txt("TutorialStepText") != null && Txt("TutorialStepText").text == (expect + 1) + " / 3", label + " 步骤计数 " + (Txt("TutorialStepText") != null ? Txt("TutorialStepText").text : "null"));
        string targetName = tut.CurrentTarget != null ? tut.CurrentTarget.name : "null";
        string expectTarget = expect == 0 ? "MovementDock" : (expect == 1 ? "Drop" : "BoxEntry");
        Check(targetName == expectTarget, label + " 高亮目标=" + targetName + "（期望 " + expectTarget + "）");
        float dist = DistanceToTarget();
        Check(dist >= 0f && dist < 430f, label + " 娃娃贴近目标按钮 distLocal=" + dist.ToString("F1"));
        Check(tut.HighlightRing != null && tut.HighlightRing.gameObject.activeInHierarchy, label + " 高亮圈显示");
        bool last = expect == 2;
        Check((Btn(ConsoleTutorialUI.NextButtonName) != null) == !last && (Btn(ConsoleTutorialUI.DoneButtonName) != null) == last && (Btn(ConsoleTutorialUI.ReplayButtonName) != null) == last, label + " 按钮组合正确（前两步下一步；末步知道了+再看一遍）");
        if (!last) Check(BtnLabel(ConsoleTutorialUI.NextButtonName) == GameLocalization.T("下一步"), label + " 下一步按钮文案=" + BtnLabel(ConsoleTutorialUI.NextButtonName));
        else Check(BtnLabel(ConsoleTutorialUI.DoneButtonName) == GameLocalization.T("知道了") && BtnLabel(ConsoleTutorialUI.ReplayButtonName) == GameLocalization.T("再看一遍"), label + " 末步按钮文案=" + BtnLabel(ConsoleTutorialUI.DoneButtonName) + " / " + BtnLabel(ConsoleTutorialUI.ReplayButtonName));
        CheckNoOverflow(label);
        yield return Shot(label);
    }
    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(english ? GameLanguage.English : GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.5f);
        var start = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "StartGame");
        start.onClick.Invoke(); yield return new WaitForSecondsRealtime(.9f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.FreeRoam && !hud.IsClawTutorialActive, "进入自由区：未弹教学（需按 F 进操控台才触发）");
        Check(!boot.Store.State.clawTutorialSeen, "新档 clawTutorialSeen=false");

        // 旧 QA / ForceStartClawForTests 入口不应弹教学（保持既有验收/流程兼容）
        boot.Flow.ForceStartClawForTests(); yield return new WaitForSecondsRealtime(.4f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.Claw && !hud.IsClawTutorialActive && FindObjectOfType<ConsoleTutorialUI>(true) == null, "ForceStartClawForTests（非 F 路径）不弹教学");
        boot.Flow.ExitClawMode(); yield return new WaitForSecondsRealtime(.45f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.FreeRoam, "退出操控台回到自由区");

        // 首次 F（EnterClawMode 即 GameFlow F 分支调用的入口）→ 教学第 1 步
        bool entered = boot.Flow.EnterClawMode(); yield return new WaitForSecondsRealtime(.6f);
        tut = FindObjectOfType<ConsoleTutorialUI>(true);
        Check(entered && boot.Flow.CurrentMode == GameFlowController.FlowMode.Claw && tut != null && tut.IsPlaying && hud.IsClawTutorialActive, "首次 F 进入操控台弹出教学");
        yield return WaitStep(0, "step1");

        // 教学期间：输入/按键/下爪/暂停/开盒全部锁定，只能点教学按钮
        Check(hud.IsBlockingOverlayOpen, "教学期间 IsBlockingOverlayOpen=true");
        hud.PauseGame(); yield return new WaitForSecondsRealtime(.12f);
        Check(!hud.IsPaused && tut.IsPlaying, "教学中 PauseGame 无效");
        hud.HandleEscape(); yield return new WaitForSecondsRealtime(.12f);
        Check(!hud.IsPaused && tut.IsPlaying, "教学中 Esc 不关闭也不暂停");
        hud.OpenGacha(1); yield return new WaitForSecondsRealtime(.12f);
        Check(!hud.GachaStage.IsOpen, "教学中 OpenGacha 被拒绝");
        bool drop = boot.craneController.TryStartDrop();
        Check(!drop && boot.craneController.CurrentState == CraneState.Idle, "教学中 TryStartDrop() 被输入锁拒绝（空格/下爪不可用）");
        bool lockedCrane = (bool)typeof(CraneController).GetField("_inputLocked", BF).GetValue(boot.craneController);
        Check(lockedCrane, "教学中 CraneController._inputLocked=true");

        // 下一步 → 第 2 步（下爪按钮）
        Btn(ConsoleTutorialUI.NextButtonName).onClick.Invoke();
        yield return WaitStep(1, "step2");
        // 下一步 → 第 3 步（右下礼盒入口）
        Btn(ConsoleTutorialUI.NextButtonName).onClick.Invoke();
        yield return WaitStep(2, "step3");

        // 再看一遍 → 回到第 1 步，未写已看
        Check(new GameStore().State.clawTutorialSeen == false, "走完三步但未点知道了：尚未写已看");
        Btn(ConsoleTutorialUI.ReplayButtonName).onClick.Invoke();
        yield return WaitStep(0, "replay-step1");
        Check(new GameStore().State.clawTutorialSeen == false, "再看一遍后仍未写已看");

        // 再走到第 3 步，点知道了 → 关闭 + 写已看 + 解锁
        Btn(ConsoleTutorialUI.NextButtonName).onClick.Invoke(); yield return new WaitForSecondsRealtime(.45f);
        Btn(ConsoleTutorialUI.NextButtonName).onClick.Invoke(); yield return new WaitForSecondsRealtime(.45f);
        Check(tut != null && tut.CurrentStep == 2, "重看后再次到第 3 步");
        Btn(ConsoleTutorialUI.DoneButtonName).onClick.Invoke();
        yield return new WaitForSecondsRealtime(.5f);
        Check(!hud.IsClawTutorialActive && FindObjectOfType<ConsoleTutorialUI>(true) == null, "点知道了：教学层关闭并销毁");
        Check(boot.Store.State.clawTutorialSeen && new GameStore().State.clawTutorialSeen, "点知道了：已看标记写入存档");
        Check(!hud.IsBlockingOverlayOpen && boot.Flow.CurrentMode == GameFlowController.FlowMode.Claw, "教学结束后回到操控台，可继续操作");
        bool unlockedCrane = !(bool)typeof(CraneController).GetField("_inputLocked", BF).GetValue(boot.craneController);
        var dropBtn = (Button)typeof(GameHUDController).GetField("_dropButton", BF).GetValue(hud);
        Check(unlockedCrane && dropBtn != null && dropBtn.interactable, "教学结束后 Crane 输入锁解除、下爪按钮恢复可用");

        // 退出再按 F：不再弹
        boot.Flow.ExitClawMode(); yield return new WaitForSecondsRealtime(.4f);
        bool again = boot.Flow.EnterClawMode(); yield return new WaitForSecondsRealtime(.55f);
        Check(again && boot.Flow.CurrentMode == GameFlowController.FlowMode.Claw && !hud.IsClawTutorialActive && FindObjectOfType<ConsoleTutorialUI>(true) == null, "第二次按 F 进入操控台：不再弹出教学");
        yield return Shot("second-entry-no-tutorial");

        // 重新开始保留教学已看标记（不清回未看）
        boot.Store.RestartProgress(false);
        Check(boot.Store.State.clawTutorialSeen && new GameStore().State.clawTutorialSeen, "重新开始后教学已看标记保留");
        boot.Flow.ExitClawMode(); yield return new WaitForSecondsRealtime(.35f);
        boot.Flow.EnterClawMode(); yield return new WaitForSecondsRealtime(.45f);
        Check(!hud.IsClawTutorialActive, "重新开始后再进操控台：教学不重复弹出");
        Application.Quit(failures == 0 ? 0 : 3);
    }
}
