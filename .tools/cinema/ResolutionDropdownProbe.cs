// 仅用于隔离 QA 构建（TrialCutQA_1227）：验证设置页“全屏开关”改为分辨率下拉（默认全屏 + 1920×1080 等窗口分辨率）。
// 两阶段：-resQA <目录> -resPhase 1（全新偏好、默认全屏、选各分辨率、语言/ESC）；-resPhase 2（无参重启验证保存的 1600×900 生效）。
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

public sealed class ResolutionDropdownProbe : MonoBehaviour
{
    const string Product = "TrialCutQA_1227";
    static readonly string[] ExpectedOptions = { "全屏", "1920×1080", "1600×900", "1366×768", "1280×720", "1024×768" };
    string dir; int phase = 1; int failures; int runtimeErrors;
    GameBootstrap boot; GameHUDController hud;
    readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-resQA");
        if (i < 0 || Application.productName != Product) return;
        int phase = 1; int pi = Array.IndexOf(a, "-resPhase"); if (pi >= 0 && pi + 1 < a.Length) int.TryParse(a[pi + 1], out phase);
        var p = new GameObject("分辨率下拉验收").AddComponent<ResolutionDropdownProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.dir = a[i + 1]; Directory.CreateDirectory(p.dir); p.phase = phase;
        if (phase == 1 || phase == 3 || phase == 4)
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.SetInt(OpeningSequenceUI.OpeningSeenPrefKey, 1);
            var d = new SaveData { money = 12345678L, escaped = false, freeModeInitialized = false, clawTutorialSeen = true };
            PlayerPrefs.SetString(GameStore.PrefKey, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }
        Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) p.runtimeErrors++; };
    }
    void Note(string s) { lines.Add(s); File.WriteAllLines(Path.Combine(dir, "results.txt"), lines); }
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok ? "PASS " : "FAIL ") + s); }
    void Info(string s) { Note("INFO " + s); }
    void Update() { if (Time.realtimeSinceStartup > 110f) { Note("TIMEOUT"); Application.Quit(19); } }
    void OnApplicationQuit() { Note("退出 phase=" + phase + " 错误数=" + failures + " runtimeErrors=" + runtimeErrors); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, key + ".png"), tex.EncodeToPNG()); Destroy(tex);
    }
    Button Btn(string name) => hud.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
    Transform T(string name) => hud.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
    string LabelOf(Button b) => b == null ? "<null>" : (b.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Label")?.text ?? "<no-label>");
    string FieldText() => LabelOf(Btn("SettingsResolution"));
    bool ListActive() { var t = T("SettingsResolutionList"); return t != null && t.gameObject.activeSelf; }
    bool SettingsActive() { var t = T("SettingsModal"); return t != null && t.gameObject.activeSelf; }
    string[] OptionTexts() => Enumerable.Range(0, ExpectedOptions.Length).Select(i => LabelOf(Btn("ResolutionOption" + i))).ToArray();
    bool ColorNear(Color a, Color b) => Mathf.Abs(a.r - b.r) < .02f && Mathf.Abs(a.g - b.g) < .02f && Mathf.Abs(a.b - b.b) < .02f;
    string ScreenText() => $"{Screen.width}x{Screen.height} fullScreen={Screen.fullScreen} mode={Screen.fullScreenMode}";
    IEnumerator OpenSettings() { var b = Btn("StartSettings"); if (b != null) b.onClick.Invoke(); yield return new WaitForSecondsRealtime(.5f); }
    IEnumerator WaitResolution(int w, int h, bool full)
    {
        float t = 0f;
        while (t < 6f && !(Screen.width == w && Screen.height == h && Screen.fullScreen == full)) { t += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(.55f);
        yield return new WaitForEndOfFrame();
    }
    IEnumerator OpenDropdown()
    {
        Btn("SettingsResolution").onClick.Invoke();
        yield return new WaitForSecondsRealtime(.3f);
    }
    IEnumerator Pick(int index) { Btn("ResolutionOption" + index).onClick.Invoke(); yield return null; }
    IEnumerator CloseSettingsByEsc() { hud.HandleEscape(); yield return new WaitForSecondsRealtime(.35f); }

    IEnumerator Start()
    {
        yield return null;
        boot = GameBootstrap.Instance; hud = boot.HUD;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        GameLocalization.SetLanguage(GameLanguage.Chinese, false);
        yield return new WaitForSecondsRealtime(.65f);
        Info($"phase={phase} version={Application.version} screen={ScreenText()} prefRes={PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "<none>")} prefFull={PlayerPrefs.GetInt(GameSettings.FullscreenPrefKey, -1)}");
        yield return phase == 1 ? Phase1() : (phase == 2 ? Phase2() : (phase == 3 ? Phase3() : Phase4()));
        Application.Quit(failures == 0 ? 0 : 3);
    }

    IEnumerator Phase1()
    {
        Info("Phase1 开始：" + ScreenText());
        Check(Application.version == "0.2.23", "版本=0.2.23 (" + Application.version + ")");
        Check(Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.FullScreenWindow, "首次启动默认全屏 FullScreenWindow：" + ScreenText());
        Check(Screen.width == 1920 && Screen.height == 1080, "默认全屏为当前显示器 1920×1080：" + ScreenText());
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "fullscreen", "默认分辨率偏好=fullscreen");
        Check(PlayerPrefs.GetInt(GameSettings.FullscreenPrefKey, -1) == 1, "兼容全屏键=1");

        yield return OpenSettings();
        Check(SettingsActive(), "开始页点设置打开 SettingsModal");
        Check(T("SettingsFullscreen") == null, "旧全屏开关节点 SettingsFullscreen 已删除");
        Check(Btn("SettingsResolution") != null, "新分辨率下拉字段 SettingsResolution 存在");
        Check(FieldText() == "分辨率：全屏", "默认字段显示「分辨率：全屏」：实际=" + FieldText());
        Check(!ListActive(), "下拉列表初始收起");
        var texts = OptionTexts();
        Check(texts.SequenceEqual(ExpectedOptions), "下拉选项=" + string.Join(" | ", texts));
        Check(GameSettings.ResolutionOptions.Length == 6, "ResolutionOptions 数量=6");
        Check(T("ResolutionArrow") != null, "下拉箭头存在");
        yield return Shot("settings-default-fullscreen");

        yield return OpenDropdown();
        Check(ListActive(), "点击字段后下拉展开");
        var list = T("SettingsResolutionList");
        Check(list != null && list.GetSiblingIndex() == list.parent.childCount - 1, "下拉列表置于设置面板最上层");
        Check(ColorNear(Btn("ResolutionOption0").GetComponent<Image>().color, GalleryUI.Mint), "默认高亮选中「全屏」");
        yield return Shot("dropdown-open-fullscreen");

        yield return Pick(1);
        yield return WaitResolution(1920, 1080, false);
        Info("选 1920×1080 后：" + ScreenText());
        Check(!Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.Windowed, "选择 1920×1080 → 窗口模式：" + ScreenText());
        Check(Screen.width == 1920 && Screen.height == 1080, "窗口实际 1920×1080：" + ScreenText());
        Check(FieldText() == "分辨率：1920×1080", "字段刷新为「分辨率：1920×1080」：实际=" + FieldText());
        Check(!ListActive(), "选完后下拉自动收起");
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "1920x1080", "写入分辨率偏好=1920x1080");
        Check(PlayerPrefs.GetInt(GameSettings.FullscreenPrefKey, -1) == 0, "兼容全屏键同步=0");
        yield return Shot("windowed-1920x1080-settings");

        yield return OpenDropdown();
        yield return Pick(2);
        yield return WaitResolution(1600, 900, false);
        Info("选 1600×900 后：" + ScreenText());
        Check(!Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width == 1600 && Screen.height == 900, "选择 1600×900 → 窗口 1600×900：" + ScreenText());
        Check(FieldText() == "分辨率：1600×900", "字段刷新为「分辨率：1600×900」：实际=" + FieldText());
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "1600x900", "写入分辨率偏好=1600x900");
        yield return Shot("windowed-1600x900-settings");

        yield return CloseSettingsByEsc();
        Check(!SettingsActive(), "ESC 关闭设置面板");
        yield return Shot("windowed-1600x900-start");

        yield return OpenSettings();
        yield return OpenDropdown();
        Check(ListActive(), "重新打开设置后下拉可展开");
        Check(ColorNear(Btn("ResolutionOption2").GetComponent<Image>().color, GalleryUI.Mint), "1600×900 选项当前高亮");
        yield return Pick(0);
        yield return WaitResolution(1920, 1080, true);
        Info("回选全屏后：" + ScreenText());
        Check(Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.FullScreenWindow, "选择「全屏」→ FullScreenWindow：" + ScreenText());
        Check(Screen.width == 1920 && Screen.height == 1080, "全屏恢复 1920×1080：" + ScreenText());
        Check(FieldText() == "分辨率：全屏", "字段刷新回「分辨率：全屏」：实际=" + FieldText());
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "fullscreen" && PlayerPrefs.GetInt(GameSettings.FullscreenPrefKey, -1) == 1, "偏好恢复 fullscreen / 全屏=1");
        yield return Shot("back-fullscreen-settings");

        // ESC 优先收下拉，再关设置
        yield return OpenDropdown();
        Check(ListActive(), "ESC 测试：下拉已展开");
        hud.HandleEscape(); yield return new WaitForSecondsRealtime(.3f);
        Check(!ListActive() && SettingsActive(), "ESC 先收起下拉，不关闭设置面板");
        hud.HandleEscape(); yield return new WaitForSecondsRealtime(.35f);
        Check(!SettingsActive(), "再按 ESC 关闭设置面板");

        // 英语
        yield return OpenSettings();
        Btn("SettingsLanguage").onClick.Invoke();
        yield return new WaitForSecondsRealtime(.45f);
        Check(GameLocalization.IsEnglish, "切到英文");
        Check(FieldText() == "Resolution: Fullscreen", "英文字段=Resolution: Fullscreen：实际=" + FieldText());
        yield return OpenDropdown();
        texts = OptionTexts();
        Check(texts[0] == "Fullscreen" && texts[1] == "1920×1080", "英文选项 Fullscreen / 1920×1080：" + string.Join(" | ", texts));
        yield return Shot("dropdown-open-english");
        hud.HandleEscape(); yield return new WaitForSecondsRealtime(.25f);
        Btn("SettingsLanguage").onClick.Invoke(); yield return new WaitForSecondsRealtime(.45f);
        Check(FieldText() == "分辨率：全屏", "切回中文字段=分辨率：全屏：实际=" + FieldText());

        // 最后留下 1600×900，供 phase2 无参重启验证
        yield return OpenDropdown();
        yield return Pick(2);
        yield return WaitResolution(1600, 900, false);
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "1600x900" && Screen.width == 1600 && Screen.height == 900, "phase1 结束时已保存 1600×900：" + ScreenText());
        yield return Shot("phase1-last-1600x900");
        Check(runtimeErrors == 0, "Phase1 无运行时错误 runtimeErrors=" + runtimeErrors);
    }

    IEnumerator Phase2()
    {
        Info("Phase2 开始（无 -screen-fullscreen 0，读保存的偏好）：" + ScreenText());
        Check(Screen.fullScreen == false && Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width == 1600 && Screen.height == 900, "无参重启后应用保存的 1600×900 窗口：" + ScreenText());
        Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == "1600x900", "重启后偏好仍=1600x900");
        Check(GameSettings.SavedResolutionIndex() == 2, "SavedResolutionIndex=2（1600×900）");
        yield return OpenSettings();
        Check(FieldText() == "分辨率：1600×900", "重启后字段=分辨率：1600×900：实际=" + FieldText());
        yield return OpenDropdown();
        Check(ColorNear(Btn("ResolutionOption2").GetComponent<Image>().color, GalleryUI.Mint), "重启后 1600×900 选项高亮");
        yield return Shot("restart-restored-1600x900-dropdown");
        yield return Pick(0);
        yield return WaitResolution(1920, 1080, true);
        Info("重启后选全屏：" + ScreenText());
        Check(Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == 1920 && Screen.height == 1080, "重启后从下拉选全屏恢复 FullScreenWindow 1920×1080：" + ScreenText());
        Check(FieldText() == "分辨率：全屏", "重启后选全屏字段=分辨率：全屏：实际=" + FieldText());
        yield return Shot("phase2-back-fullscreen");

        // 旧版 Boolean 偏好迁移：旧键=0 且没有新键 → 1600×900
        PlayerPrefs.DeleteKey(GameSettings.ResolutionPrefKey);
        PlayerPrefs.SetInt(GameSettings.FullscreenPrefKey, 0);
        PlayerPrefs.Save();
        Check(GameSettings.SavedResolutionIndex() == 2, "旧键 全屏=0 迁移为 1600×900（SavedResolutionIndex=2）");
        PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
        Check(runtimeErrors == 0, "Phase2 无运行时错误 runtimeErrors=" + runtimeErrors);
    }

    IEnumerator Phase3()
    {
        Info("Phase3 开始（1024×768 窗口，验证小尺寸下拉布局）：" + ScreenText());
        Check(!Screen.fullScreen && Screen.width == 1024 && Screen.height == 768, "以 1024×768 窗口启动：" + ScreenText());
        yield return OpenSettings();
        Check(SettingsActive(), "1024×768 设置面板打开");
        Check(FieldText() == "分辨率：1024×768", "1024×768 时字段显示对应选项：实际=" + FieldText());
        yield return Shot("settings-1024x768");
        yield return OpenDropdown();
        Check(ListActive(), "1024×768 下拉展开");
        Check(OptionTexts().SequenceEqual(ExpectedOptions), "1024×768 六个选项齐全：" + string.Join(" | ", OptionTexts()));
        Check(ColorNear(Btn("ResolutionOption5").GetComponent<Image>().color, GalleryUI.Mint), "1024×768 当前选项高亮");
        var listRt = (RectTransform)T("SettingsResolutionList");
        var sheetRt = listRt != null ? listRt.parent as RectTransform : null;
        if (listRt != null && sheetRt != null)
        {
            Vector3[] lc = new Vector3[4], sc = new Vector3[4]; listRt.GetWorldCorners(lc); sheetRt.GetWorldCorners(sc);
            bool inside = lc[0].x >= sc[0].x - 1f && lc[0].y >= sc[0].y - 1f && lc[2].x <= sc[2].x + 1f && lc[2].y <= sc[2].y + 1f;
            Check(inside, "1024×768 下拉列表完全在设置面板内（无越界）");
            Check(Btn("ResolutionOption5").gameObject.activeInHierarchy && Btn("ResolutionOption5").GetComponent<RectTransform>().rect.height > 10f, "1024×768 所有选项可见（1024×768 行高度正常）");
        }
        yield return Shot("dropdown-1024x768");
        hud.HandleEscape(); yield return new WaitForSecondsRealtime(.3f);
        Check(!ListActive() && SettingsActive(), "1024×768 ESC 只收下拉");
        PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
        Check(runtimeErrors == 0, "Phase3 无运行时错误 runtimeErrors=" + runtimeErrors);
    }

    // Phase4：从 1920×1080 全屏逐项点击下拉里的每个窗口分辨率（含 1366×768 / 1280×720 / 1024×768），再回全屏。
    IEnumerator Phase4()
    {
        Info("Phase4 开始（逐项切换全部窗口分辨率）：" + ScreenText());
        Check(Screen.fullScreen && Screen.width == 1920 && Screen.height == 1080, "Phase4 全屏启动：" + ScreenText());
        yield return OpenSettings();
        for (int i = 1; i < GameSettings.ResolutionOptions.Length; i++)
        {
            yield return OpenDropdown();
            yield return Pick(i);
            var opt = GameSettings.ResolutionOptions[i];
            yield return WaitResolution(opt.Width, opt.Height, false);
            Check(!Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width == opt.Width && Screen.height == opt.Height,
                $"下拉选 {opt.Label} → 窗口 {opt.Width}×{opt.Height}：" + ScreenText());
            Check(FieldText() == "分辨率：" + opt.Label, $"字段显示 分辨率：{opt.Label}：实际=" + FieldText());
            Check(PlayerPrefs.GetString(GameSettings.ResolutionPrefKey, "") == opt.Width + "x" + opt.Height && PlayerPrefs.GetInt(GameSettings.FullscreenPrefKey, -1) == 0,
                $"偏好 {opt.Width}x{opt.Height} / 旧键=0");
            Check(!ListActive(), $"{opt.Label} 选完自动收起");
            if (i == 4) yield return Shot("windowed-1280x720-settings");
        }
        yield return OpenDropdown();
        Check(ColorNear(Btn("ResolutionOption5").GetComponent<Image>().color, GalleryUI.Mint), "逐项切完停在 1024×768，该项高亮");
        yield return Shot("phase4-1024x768-settings");
        yield return Pick(0);
        yield return WaitResolution(1920, 1080, true);
        Check(Screen.fullScreen && Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == 1920 && Screen.height == 1080 && FieldText() == "分辨率：全屏",
            "逐项切完回全屏 1920×1080：" + ScreenText() + " / " + FieldText());
        PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
        Check(runtimeErrors == 0, "Phase4 无运行时错误 runtimeErrors=" + runtimeErrors);
    }
}
