// 仅用于隔离 QA 构建（产品名 TrialCutQA_1227）：验证结尾入口双开门已从“左右平移”改为“绕外侧门轴朝门外推开”的推拉门。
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

public sealed class DoorProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    string dir; bool english;
    GameBootstrap boot; GameHUDController hud; EntranceDoorController door;
    int failures;
    readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-doorQA");
        if (i < 0 || Application.productName != Product) return;
        var p = new GameObject("推拉门验收").AddComponent<DoorProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.dir = a[i + 1]; p.english = a.Contains("-enTrial");
        Directory.CreateDirectory(p.dir);
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1); // 跳过开场，直接自由区
        var d = new SaveData { money = CollectibleDatabase.GoalMoney - 1, escaped = false, freeModeInitialized = false, clawTutorialSeen = true };
        PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Update() { if (Time.realtimeSinceStartup > 70f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 错误数=" + failures); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    float Yaw(Transform t) => Mathf.DeltaAngle(0f, t.localEulerAngles.y);
    Vector3 FreeEdge(Transform leaf, bool left) => leaf.TransformPoint(new Vector3(left ? 0.57f : -0.57f, 0f, 0f));
    Vector3 HingeNow(Transform leaf, bool left) => leaf.TransformPoint(new Vector3(left ? -0.57f : 0.57f, 0f, 0f));
    float Dist(Vector3 a, Vector3 b) => Vector3.Distance(a, b);

    struct Snap
    {
        public float elapsed, progress, ly, ry, cLz, cRz, hl, hr, flz, frz;
    }
    Snap Take(float elapsed)
    {
        return new Snap
        {
            elapsed = elapsed, progress = door.OpenProgress,
            ly = Yaw(door.leftLeaf), ry = Yaw(door.rightLeaf),
            cLz = door.leftLeaf.position.z - _closedL.z, cRz = door.rightLeaf.position.z - _closedR.z,
            hl = Dist(HingeNow(door.leftLeaf, true), _hingeL), hr = Dist(HingeNow(door.rightLeaf, false), _hingeR),
            flz = FreeEdge(door.leftLeaf, true).z - _freeL.z, frz = FreeEdge(door.rightLeaf, false).z - _freeR.z
        };
    }
    Vector3 _closedL, _closedR, _hingeL, _hingeR, _restL, _restR, _freeL, _freeR;
    Quaternion _rotL, _rotR;

    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(english ? GameLanguage.English : GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.5f);
        Note(Application.version + " " + Screen.width + "x" + Screen.height);
        var start = hud.GetComponentsInChildren<Button>(true).First(b => b.name == "StartGame");
        start.onClick.Invoke(); yield return new WaitForSecondsRealtime(.95f);
        Check(boot.Flow.CurrentMode == GameFlowController.FlowMode.FreeRoam && !hud.IsEndingActive, "开始后进入自由区（未触发结尾）");
        door = FindObjectOfType<EntranceDoorController>();
        Check(door != null && door.leftLeaf != null && door.rightLeaf != null, "找到 EntranceDoorController 与左右门扇根");
        if (door == null) { Application.Quit(3); yield break; }
        _restL = door.leftLeaf.localPosition; _restR = door.rightLeaf.localPosition;
        _rotL = door.leftLeaf.localRotation; _rotR = door.rightLeaf.localRotation;
        _closedL = door.leftLeaf.position; _closedR = door.rightLeaf.position;
        _hingeL = door.transform.TransformPoint(_restL + new Vector3(-0.57f, 0f, 0f));
        _hingeR = door.transform.TransformPoint(_restR + new Vector3(0.57f, 0f, 0f));
        _freeL = FreeEdge(door.leftLeaf, true); _freeR = FreeEdge(door.rightLeaf, false);
        Note("DIAG restL=" + _restL + " restR=" + _restR + " rotL=" + _rotL.eulerAngles + " rotR=" + _rotR.eulerAngles + " hingeL=" + _hingeL + " hingeR=" + _hingeR + " closedLz=" + _closedL.z + " restNow=" + door.leftLeaf.localPosition + "," + door.rightLeaf.localPosition);
        Check(Mathf.Abs(door.EffectiveHingeInset - 0.57f) < 0.001f && Mathf.Abs(door.EffectiveOpenAngle - 102f) < 0.01f && Mathf.Abs(door.openDuration - 0.9f) < 0.001f, "门参数：hingeInset=0.57 / openAngle=102° / openDuration=0.9s 实际 " + door.EffectiveHingeInset + "/" + door.EffectiveOpenAngle + "/" + door.openDuration);
        Check(!door.IsOpen && door.OpenProgress == 0f && Mathf.Abs(Yaw(door.leftLeaf)) < 0.01f && Mathf.Abs(Yaw(door.rightLeaf)) < 0.01f, "初始关闭：进度 0、两扇转角 0、未打开");
        Check(Mathf.Abs(_restL.x + 0.6f) < 0.01f && Mathf.Abs(_restR.x - 0.6f) < 0.01f, "门扇根静止位在 ±0.60（门扇中心），门轴在 ±1.17（外侧边）");
        yield return Shot("door-0-closed");

        // 直接设打开/关闭（读档恢复、重开用）：确认立即绕轴到 102°，再复位回关闭。
        // 注意：自由区未通关时 GameFlow 会把“打开但未 escaped”的门自动关回；这里临时置 escaped 仅用于测试 SetOpenImmediate，
        // 测完立刻复位为 false，不写盘、不影响后续真实结尾触发。
        boot.Store.State.escaped = true;
        door.SetOpenImmediate(true); yield return new WaitForSecondsRealtime(.12f);
        var imm = Take(0f);
        Check(door.IsOpen && door.OpenProgress >= 0.999f && Mathf.Abs(imm.ly - 102f) < 0.3f && Mathf.Abs(imm.ry + 102f) < 0.3f, "SetOpenImmediate(true)：左 +102° / 右 -102°，IsOpen");
        Check(imm.hl < 0.002f && imm.hr < 0.002f, "SetOpenImmediate(true)：两扇铰链点保持固定（误差 " + imm.hl.ToString("F4") + "/" + imm.hr.ToString("F4") + "m）");
        Check(imm.cLz < -0.5f && imm.cRz < -0.5f && imm.flz < -1.0f && imm.frz < -1.0f, "向门外（-Z）推开：中心位移 " + imm.cLz.ToString("F2") + "/" + imm.cRz.ToString("F2") + "m，自由边 " + imm.flz.ToString("F2") + "/" + imm.frz.ToString("F2") + "m");
        yield return Shot("door-immediate-open");
        door.SetOpenImmediate(false); yield return new WaitForSecondsRealtime(.12f);
        boot.Store.State.escaped = false;
        Check(!door.IsOpen && Mathf.Abs(Yaw(door.leftLeaf)) < 0.01f && Mathf.Abs(Yaw(door.rightLeaf)) < 0.01f && Dist(door.leftLeaf.position, _closedL) < 0.002f && Dist(door.rightLeaf.position, _closedR) < 0.002f, "SetOpenImmediate(false)：门扇复位关闭、转角 0");

        // 走到阈值，触发真实结尾自动播放（与 v0.2.20 的 EndingSequence 同一入口）
        boot.Store.State.money = CollectibleDatabase.GoalMoney - 1; hud.RefreshHUD(); yield return new WaitForSecondsRealtime(.3f);
        Check(!hud.IsEndingActive, "未达阈值不触发结尾");
        boot.Store.State.money++; hud.RefreshHUD();
        float wait = 0f; while (!hud.IsEndingActive && wait < 2.5f) { wait += Time.unscaledDeltaTime; yield return null; }
        var seq = FindObjectOfType<EndingSequenceUI>();
        Check(hud.IsEndingActive && seq != null && seq.IsPlaying, "达到 1 亿触发结尾并自动播放");
        if (seq == null) { Application.Quit(4); yield break; }
        // 等 DoorAt=4.9s 前的闭合态
        while (seq.Elapsed < 4.82f) yield return null;
        var before = Take(seq.Elapsed);
        Check(before.progress <= 0.001f && Mathf.Abs(before.ly) < 0.01f && before.hl < 0.002f, "结尾 4.82s（开门前）：进度 " + before.progress.ToString("F3") + "，仍关闭");
        yield return Shot("door-ending-before");

        float[] targets = { 5.02f, 5.16f, 5.30f, 5.44f, 5.58f, 5.72f, 5.88f, 6.18f, 6.42f };
        string[] names = { "door-ending-swing-early", "door-ending-swing-25", "door-ending-swing-50", "door-ending-swing-75", "door-ending-swing-late", "door-ending-swing-95", "door-ending-open", "door-ending-white", "door-ending-after" };
        var snaps = new List<Snap>();
        for (int k = 0; k < targets.Length; k++)
        {
            while (seq.Elapsed < targets[k] && hud.IsEndingActive) yield return null;
            if (!hud.IsEndingActive && k < 6) break;
            var s = Take(seq.Elapsed); snaps.Add(s);
            Note("SNAP " + names[k] + " t=" + s.elapsed.ToString("F2") + " progress=" + s.progress.ToString("F3") + " yawL=" + s.ly.ToString("F1") + " yawR=" + s.ry.ToString("F1") + " dzL=" + s.cLz.ToString("F2") + " dzR=" + s.cRz.ToString("F2") + " hingeErr=" + s.hl.ToString("F4") + "/" + s.hr.ToString("F4") + " freeEdgeDz=" + s.flz.ToString("F2") + "/" + s.frz.ToString("F2"));
            yield return Shot(names[k]);
            if (k == 5 || k == 6) break; // 已取得 95% 与完全打开截图
        }
        // 再次抓取门全开的确定态（白场前后都可读）
        while (seq.Elapsed < 6.42f && hud.IsEndingActive) yield return null;
        var fin = Take(seq.Elapsed);
        Note("SNAP final t=" + fin.elapsed.ToString("F2") + " progress=" + fin.progress.ToString("F3") + " yawL=" + fin.ly.ToString("F1") + " yawR=" + fin.ry.ToString("F1") + " dzL=" + fin.cLz.ToString("F2") + " dzR=" + fin.cRz.ToString("F2") + " hingeErr=" + fin.hl.ToString("F4") + "/" + fin.hr.ToString("F4") + " freeEdgeDz=" + fin.flz.ToString("F2") + "/" + fin.frz.ToString("F2"));

        // 中间态：两扇都在转、绕轴、朝 -Z；左右镜像相反
        var mid = snaps.Where(x => x.progress > 0.05f && x.progress < 0.99f).ToList();
        Check(mid.Count >= 3, "结尾开门动画采样到多个中间态： " + mid.Count);
        Check(mid.All(x => x.ly > 1f && x.ry < -1f && Mathf.Abs(x.ly + x.ry) < 0.5f), "中间态左右镜像旋转（左正角 / 右负角）");
        Check(mid.All(x => x.cLz < -0.02f && x.cRz < -0.02f), "中间态两扇中心均向门外（-Z）移动");
        Check(mid.All(x => x.hl < 0.003f && x.hr < 0.003f), "中间态铰链点固定（最大误差 " + mid.Max(x => Mathf.Max(x.hl, x.hr)).ToString("F4") + "m），不是左右滑动");
        Check(mid.All(x => x.flz < -0.05f && x.frz < -0.05f) && mid.Any(x => x.flz < -1.0f && x.frz < -1.0f), "中间态自由边朝门外扫过（-Z，最远 " + mid.Min(x => x.flz).ToString("F2") + "m）");
        Check(snaps.Count > 0 && snaps.Max(x => x.ly) > 10f && snaps.Max(x => x.ly) < 100f, "采样到 10°–100° 之间的摆动过程");
        Check(door.IsOpen && fin.progress >= 0.999f && Mathf.Abs(fin.ly - 102f) < 0.3f && Mathf.Abs(fin.ry + 102f) < 0.3f, "开门完成：进度 1，左 +102° / 右 -102°");
        Check(fin.hl < 0.003f && fin.hr < 0.003f, "全开时铰链仍在原门框外沿（误差 " + fin.hl.ToString("F4") + "/" + fin.hr.ToString("F4") + "m）");
        Check(fin.cLz < -0.45f && fin.cRz < -0.45f && fin.flz < -1.0f && fin.frz < -1.0f, "全开朝门外：中心 dz " + fin.cLz.ToString("F2") + "/" + fin.cRz.ToString("F2") + "m，自由边 dz " + fin.flz.ToString("F2") + "/" + fin.frz.ToString("F2") + "m");
        float cxL = door.leftLeaf.position.x - _closedL.x, cxR = door.rightLeaf.position.x - _closedR.x;
        Note("DIAG final center dx=" + cxL.ToString("F2") + "/" + cxR.ToString("F2") + " oldSlideWouldBe=-1.18/+1.18 & dz=0");
        Check(Mathf.Abs(cxL) < 0.95f && Mathf.Abs(cxR) < 0.95f && fin.cLz < -0.45f && fin.cRz < -0.45f, "非旧滑门平移：中心没有横移 1.18m，而是转出弧线（dx " + cxL.ToString("F2") + "/" + cxR.ToString("F2") + "m，dz " + fin.cLz.ToString("F2") + "/" + fin.cRz.ToString("F2") + "m）");
        var hL = door.leftLeaf.Find("门把手L"); var hR = door.rightLeaf.Find("门把手R");
        Check(hL != null && hR != null && (hL.position.z - (_closedL.z + 0.30f)) < -0.5f && (hR.position.z - (_closedR.z + 0.30f)) < -0.5f, "门把手随门扇一起朝门外转开");
        Check(seq.Phase == "door" || seq.Phase == "white" || seq.Phase == "room", "结尾推进正常，阶段=" + seq.Phase);
        Note("结尾播放到 " + seq.Elapsed.ToString("F2") + "s，门已全开；DoorProbe 提前退出，完整结尾另由 TrialProbe 验证");
        Application.Quit(failures == 0 ? 0 : 3);
    }
}
