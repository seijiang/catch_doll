// 开始页 / 设置菜单 / 操作说明（从设置打开）/ 嵌套音效设置 / 共用引擎 / 开始游戏 / 开盒按钮（单抽·十连·全开）检查（隔离 HUD，不改正式存档）。
// 前置：setup-100.csx（建议在 check-run.csx 之后运行）；本脚本自带起始复位，结束时停在抓取区（开盒测试会清空隔离仓库；下一步 check-collect-run 会 ResetSave → check-shop-run 再 ResetSave → check-roam-run 开头固定补足 2 只）。
// 运行方式：可读源；execute_code 运行同目录 check-menu-run.csx（由 make-check-run.py 生成，紧凑版，task-23 约 24.0K 字符）。
// 覆盖：开始页无操作提示/品牌+tagline/三按钮；设置菜单=操作说明/音效设置/关闭（无内联滑条）；设置→操作说明→关闭/ESC 回设置；
//       ESC 链 Audio→Help→Settings→开始；设置→音效设置（标题/仅3文本/滑条样式/35/0/恢复/重开读值/关闭返回/ESC 回设置）；
//       与暂停入口共用引擎；开始游戏进入并恢复 timeScale；
//       开盒按钮：OpenOne/OpenTen/OpenHundred=单抽/十连/全开；空仓全禁用+变暗(CanvasGroup α≈0.74)；pending=1/9 十连暗、单抽/全开亮；pending=10 十连恢复；
//       暂停/大门序列全禁用+变暗→恢复；单抽开 1；全开一次开完 9/2/140 张（_mode=实际全部数、再拆/收钱正确、140>100 滚动/诊断/末张可见）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.SuppressEndingAutoStartForTests = true; // 旧钥匙/大门流程回归保留；新结尾由 PresentationTour 专项验证
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var engine = CatchDoll.Audio.ProceduralAudioEngine.Instance;
int origVol = engine != null ? UnityEngine.Mathf.Clamp(engine.MasterVolume, 0, 100) : 80;
System.Func<UnityEngine.Transform, string, UnityEngine.Transform> findDeep = null;
findDeep = (root, name) =>
{
    if (root == null) return null;
    if (root.name == name) return root;
    for (int i = 0; i < root.childCount; i++) { var hit = findDeep(root.GetChild(i), name); if (hit != null) return hit; }
    return null;
};
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> findText = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<TMPro.TMP_Text>() : null; };
System.Func<TMPro.TMP_Text, bool> isBoldNum = t => t != null && (t.fontStyle & TMPro.FontStyles.Bold) != 0 && t.font != CatchDoll.UI.ArcadeFonts.Display;
// 圆角九宫格自适应检查（同 check.csx）：圆角 Sprite 必须 Sliced + fillCenter + 带 RoundedSliceFitter，有效 border ≤ min边/2。
System.Func<UnityEngine.UI.Image, bool> isRoundedSprite = img =>
{
    if (img == null || img.sprite == null) return false;
    string sn = img.sprite.name;
    return sn == "圆角面板" || sn == "胶囊圆角" || sn == "键帽" || sn == "圆角描边" || sn == "柔和投影" || sn == "奶油卡面" || sn == "草莓卡背";
};
System.Func<UnityEngine.UI.Image, float> maxSpriteBorder = img =>
{
    var b = img.sprite.border; return UnityEngine.Mathf.Max(UnityEngine.Mathf.Max(b.x, b.y), UnityEngine.Mathf.Max(b.z, b.w));
};
System.Func<UnityEngine.Transform, string, string> scanRounded = (root, tag) =>
{
    int checkedCount = 0, badType = 0, badBorder = 0, badFitter = 0; string badNames = "";
    if (root != null)
        foreach (var img in root.GetComponentsInChildren<UnityEngine.UI.Image>(false))
        {
            if (!isRoundedSprite(img)) continue;
            checkedCount++;
            float w = img.rectTransform.rect.width, h = img.rectTransform.rect.height;
            float minEdge = UnityEngine.Mathf.Min(w, h);
            float eff = maxSpriteBorder(img) / UnityEngine.Mathf.Max(0.0001f, img.pixelsPerUnitMultiplier);
            bool typeOk = img.type == UnityEngine.UI.Image.Type.Sliced && img.fillCenter;
            bool borderOk = minEdge > 0.5f && eff <= minEdge * 0.5f + 0.5f;
            bool fitterOk = img.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null;
            if (!typeOk) { badType++; if (badNames.Length < 100) badNames += img.sprite.name + ":" + img.name + " "; }
            if (!borderOk) { badBorder++; if (badNames.Length < 100) badNames += img.sprite.name + ":" + img.name + " "; }
            if (!fitterOk) badFitter++;
        }
    return (checkedCount > 0 && badType == 0 && badBorder == 0 && badFitter == 0 ? "PASS" : "FAIL") + " 圆角9-slice[" + tag + "]：圆角Image=" + checkedCount + " 全Sliced/fillCenter、有效border≤min边/2、带适配（非Sliced=" + badType + " 超界=" + badBorder + " 缺适配=" + badFitter + (badNames.Length > 0 ? " 例:" + badNames : "") + "）";
};
if (hud.IsPaused) hud.ResumeGame();
if (g != null && g.IsOpen) { g.SkipPresentation(); g.Close(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
hud.ShowStartScreen();
UnityEngine.Canvas.ForceUpdateCanvases();
var lines = new System.Collections.Generic.List<string>();
var startMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/StartMenu");
var settingsTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/SettingsModal");
var helpTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/HelpModal");
var audioTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/AudioSettingsModal");
float startScale = UnityEngine.Time.timeScale;

// A) 开始页：品牌+tagline、无 ControlsBar/WASD 提示、三按钮布局/字号
bool startShown = startMenuTf != null && startMenuTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused;
bool noControlsNodes = findDeep(go.transform, "ControlsBar") == null && findDeep(go.transform, "Controls") == null;
string startAll = ""; int startTexts = 0; bool startOverflow = false;
if (startMenuTf != null) foreach (var tx in startMenuTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!tx.gameObject.activeInHierarchy) continue;
    tx.ForceMeshUpdate(); if (tx.isTextOverflowing) startOverflow = true;
    startTexts++; startAll += tx.text + "\n";
}
var titleArt = findDeep(startMenuTf,"亿万娃娃屋")?.GetComponent<UnityEngine.UI.Image>();
bool startBrandOk = titleArt != null && titleArt.gameObject.activeInHierarchy && titleArt.sprite != null && titleArt.sprite.name == "Marquee" && startAll.Contains("抓空娃娃山，凑齐一亿就逃跑");
bool startHintsGone = !startAll.Contains("WASD") && !startAll.Contains("鼠标") && !startAll.Contains("接管") && !startAll.Contains("环视") && !startAll.Contains("保底");
lines.Add((startShown && noControlsNodes && startBrandOk && startHintsGone && !startOverflow ? "PASS" : "FAIL") + " 开始页：品牌+tagline保留、无 ControlsBar/Controls/WASD/鼠标/接管/保底提示、无溢出、非暂停（在开始页=" + hud.IsStartScreenVisible + " paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + " 文本=" + startTexts + "）");
var startCardTf = startMenuTf != null ? findDeep(startMenuTf, "StartCard") : null;
var startGameTf = startMenuTf != null ? findDeep(startMenuTf, "StartGame") : null;
var startSettingsTf = startMenuTf != null ? findDeep(startMenuTf, "StartSettings") : null;
var startQuitTf = startMenuTf != null ? findDeep(startMenuTf, "StartQuit") : null;
var startGameBtn = startGameTf != null ? startGameTf.GetComponent<UnityEngine.UI.Button>() : null;
var startSettingsBtn = startSettingsTf != null ? startSettingsTf.GetComponent<UnityEngine.UI.Button>() : null;
var startQuitBtn = startQuitTf != null ? startQuitTf.GetComponent<UnityEngine.UI.Button>() : null;
var startGameLabel = startGameTf != null ? startGameTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var startSettingsLabel = startSettingsTf != null ? startSettingsTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var startQuitLabel = startQuitTf != null ? startQuitTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
foreach (var lb in new[] { startGameLabel, startSettingsLabel, startQuitLabel }) { if (lb != null) lb.ForceMeshUpdate(); }
bool startLabelsOk = startGameLabel != null && startGameLabel.text == "开始游戏" && startSettingsLabel != null && startSettingsLabel.text == "设置" && startQuitLabel != null && startQuitLabel.text == "退出游戏"
    && startGameLabel.fontSizeMax >= 26f && startSettingsLabel.fontSizeMax >= 26f && startQuitLabel.fontSizeMax >= 26f
    && !startGameLabel.isTextOverflowing && !startSettingsLabel.isTextOverflowing && !startQuitLabel.isTextOverflowing;
bool startBtnsInside = false, startBtnsSeparate = false;
if (startCardTf != null && startGameTf != null && startSettingsTf != null && startQuitTf != null)
{
    var cardRt = (UnityEngine.RectTransform)startCardTf;
    System.Func<UnityEngine.Transform, UnityEngine.Bounds> sb = t => UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(cardRt, t);
    var gB = sb(startGameTf); var stB = sb(startSettingsTf); var qB = sb(startQuitTf);
    var cr = cardRt.rect;
    startBtnsInside = gB.min.x >= cr.xMin - 1f && gB.max.x <= cr.xMax + 1f && gB.min.y >= cr.yMin - 1f && gB.max.y <= cr.yMax + 1f
        && stB.min.x >= cr.xMin - 1f && stB.max.x <= cr.xMax + 1f && stB.min.y >= cr.yMin - 1f && stB.max.y <= cr.yMax + 1f
        && qB.min.x >= cr.xMin - 1f && qB.max.x <= cr.xMax + 1f && qB.min.y >= cr.yMin - 1f && qB.max.y <= cr.yMax + 1f;
    startBtnsSeparate = !gB.Intersects(stB) && !gB.Intersects(qB) && !stB.Intersects(qB) && gB.min.y >= UnityEngine.Mathf.Min(stB.max.y, qB.max.y) - 0.5f && qB.min.x >= stB.max.x - 0.5f;
}
bool startButtonsOk = startGameBtn != null && startSettingsBtn != null && startQuitBtn != null && startGameBtn.interactable && startSettingsBtn.interactable && startQuitBtn.interactable
    && startLabelsOk && startBtnsInside && startBtnsSeparate;
lines.Add((startButtonsOk ? "PASS" : "FAIL") + " 开始页三按钮：StartGame/StartSettings/StartQuit=开始游戏/设置/退出游戏（字号 " + (startGameLabel != null ? startGameLabel.fontSizeMax.ToString("F0") : "?") + "/" + (startSettingsLabel != null ? startSettingsLabel.fontSizeMax.ToString("F0") : "?") + "/" + (startQuitLabel != null ? startQuitLabel.fontSizeMax.ToString("F0") : "?") + " ≥26、无溢出、在卡片内=" + startBtnsInside + "、不重叠=" + startBtnsSeparate + "）");
lines.Add(scanRounded(go.transform, "开始页"));

// B) 开始页→设置菜单：音效设置/操作说明/语言/全屏/关闭；动效开关已移除；层级 开始页 < 设置 < 操作说明 < 音效设置
System.Func<bool> startDisabled = () => startGameBtn != null && !startGameBtn.interactable && startSettingsBtn != null && !startSettingsBtn.interactable && startQuitBtn != null && !startQuitBtn.interactable;
if (startSettingsBtn != null) startSettingsBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool settingsOpen = settingsTf != null && settingsTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
bool settingsLayer = settingsTf != null && startMenuTf != null && settingsTf.parent == startMenuTf.parent && settingsTf.GetSiblingIndex() > startMenuTf.GetSiblingIndex()
    && helpTf != null && helpTf.GetSiblingIndex() > settingsTf.GetSiblingIndex() && audioTf != null && audioTf.GetSiblingIndex() > helpTf.GetSiblingIndex();
var settingsTitleT = settingsTf != null ? findText(settingsTf, "Title") : null;
var settingsHelpTf = settingsTf != null ? findDeep(settingsTf, "SettingsHelp") : null;
var settingsAudioTf = settingsTf != null ? findDeep(settingsTf, "SettingsAudio") : null;
var settingsFullTf = settingsTf != null ? findDeep(settingsTf, "SettingsFullscreen") : null;
var settingsLangTf = settingsTf != null ? findDeep(settingsTf, "SettingsLanguage") : null;
var settingsCloseTf = settingsTf != null ? findDeep(settingsTf, "SettingsClose") : null;
var settingsHelpBtn = settingsHelpTf != null ? settingsHelpTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsAudioBtn = settingsAudioTf != null ? settingsAudioTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsCloseBtn = settingsCloseTf != null ? settingsCloseTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsHelpLabel = settingsHelpTf != null ? settingsHelpTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsAudioLabel = settingsAudioTf != null ? settingsAudioTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsCloseLabel = settingsCloseTf != null ? settingsCloseTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsFullLabel = settingsFullTf != null ? settingsFullTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsLangLabel = settingsLangTf != null ? settingsLangTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
foreach (var lb2 in new[] { settingsHelpLabel, settingsAudioLabel, settingsCloseLabel, settingsFullLabel, settingsLangLabel }) { if (lb2 != null) lb2.ForceMeshUpdate(); }
int settingsTexts = 0; string settingsAll = ""; bool settingsOverflow = false;
if (settingsTf != null) foreach (var tx in settingsTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!tx.gameObject.activeInHierarchy) continue;
    tx.ForceMeshUpdate(); if (tx.isTextOverflowing) settingsOverflow = true;
    settingsTexts++; settingsAll += tx.text + "\n";
}
bool settingsInlineGone = settingsTf != null && findDeep(settingsTf, "SettingsVolume") == null && findDeep(settingsTf, "SettingsVolumeLabel") == null && findDeep(settingsTf, "Close") == null;
bool settingsContentOk = settingsTitleT != null && settingsTitleT.text == "设置" && settingsHelpBtn != null && settingsAudioBtn != null && settingsCloseBtn != null
    && settingsHelpLabel != null && settingsHelpLabel.text == "操作说明" && settingsAudioLabel != null && settingsAudioLabel.text == "音效设置" && settingsCloseLabel != null && settingsCloseLabel.text == "关闭"
    && settingsHelpLabel.fontSizeMax >= 26f && settingsAudioLabel.fontSizeMax >= 26f && settingsCloseLabel.fontSizeMax >= 26f
    && !settingsHelpLabel.isTextOverflowing && !settingsAudioLabel.isTextOverflowing && !settingsCloseLabel.isTextOverflowing
    && settingsTexts == 6 && settingsAll.Contains("操作说明") && settingsAll.Contains("音效设置") && settingsAll.Contains("关闭") && settingsAll.Contains("全屏") && settingsAll.Contains("语言")
    && settingsLangTf != null && settingsFullLabel != null && settingsLangLabel != null && settingsFullLabel.fontSizeMax >= 26f && settingsLangLabel.fontSizeMax >= 26f
    && !settingsFullLabel.isTextOverflowing && !settingsLangLabel.isTextOverflowing && findDeep(settingsTf, "SettingsMotion") == null && !settingsAll.Contains("动效")
    && settingsFullLabel.text == "全屏：" + (CatchDoll.UI.GameSettings.IsFullscreen ? "开" : "关")
    && !settingsAll.Contains("WASD") && !settingsAll.Contains("鼠标") && !settingsAll.Contains("接管") && !settingsAll.Contains("保底")
    && settingsInlineGone && !settingsOverflow;
bool settingsOrderOk = settingsAudioBtn != null && settingsHelpBtn != null && settingsCloseBtn != null && settingsFullTf != null && settingsLangTf != null
    && settingsAudioBtn.transform.position.y > settingsHelpBtn.transform.position.y
    && settingsHelpBtn.transform.position.y > settingsLangTf.position.y
    && settingsLangTf.position.y > settingsFullTf.position.y
    && settingsFullTf.position.y > settingsCloseBtn.transform.position.y;
lines.Add((settingsOpen && settingsLayer && startDisabled() && settingsContentOk && settingsOrderOk ? "PASS" : "FAIL") + " 设置菜单打开：盖在开始页上、开始三按钮禁点、非暂停/timeScale不变(" + UnityEngine.Time.timeScale + ")、音效设置/操作说明/语言/全屏/关闭 五按钮(≥26、无内联滑条、无动效开关)（文本=" + settingsTexts + " 禁点=" + startDisabled() + " 层级=" + settingsLayer + " 顺序=" + settingsOrderOk + "）");
lines.Add(scanRounded(go.transform, "设置菜单"));
// B2) 开始页语言切换：中文→English 即时刷新所有打开中的设置项，再切回中文。
var settingsLangBtn = settingsLangTf != null ? settingsLangTf.GetComponent<UnityEngine.UI.Button>() : null;
if (settingsLangBtn != null) settingsLangBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool langEn = settingsTitleT != null && settingsTitleT.text == "Settings"
    && settingsLangLabel != null && settingsLangLabel.text == "Language: English"
    && settingsFullLabel != null && settingsFullLabel.text.StartsWith("Fullscreen:")
    && settingsAudioLabel != null && settingsAudioLabel.text == "Audio Settings"
    && settingsHelpLabel != null && settingsHelpLabel.text == "Controls"
    && settingsCloseLabel != null && settingsCloseLabel.text == "Close"
    && UnityEngine.PlayerPrefs.GetInt(CatchDoll.UI.GameLocalization.LanguagePrefKey, -1) == 1;
if (settingsLangBtn != null) settingsLangBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool langZh = settingsTitleT != null && settingsTitleT.text == "设置"
    && settingsLangLabel != null && settingsLangLabel.text == "语言：中文"
    && settingsFullLabel != null && settingsFullLabel.text.StartsWith("全屏：")
    && CatchDoll.UI.GameLocalization.Current == CatchDoll.UI.GameLanguage.Chinese
    && UnityEngine.PlayerPrefs.GetInt(CatchDoll.UI.GameLocalization.LanguagePrefKey, -1) == 0;
lines.Add((langEn && langZh ? "PASS" : "FAIL") + " 语言切换：开始页设置为 English（标题/操作说明/音效设置/语言/全屏/关闭即时更新）→ 再切回中文；当前=" + CatchDoll.UI.GameLocalization.Current);
bool steamLangMap = CatchDoll.UI.GameLocalization.LanguageFromSteamCode("english") == CatchDoll.UI.GameLanguage.English
    && CatchDoll.UI.GameLocalization.LanguageFromSteamCode("japanese") == CatchDoll.UI.GameLanguage.English
    && CatchDoll.UI.GameLocalization.LanguageFromSteamCode("schinese") == CatchDoll.UI.GameLanguage.Chinese
    && CatchDoll.UI.GameLocalization.LanguageFromSteamCode("tchinese") == CatchDoll.UI.GameLanguage.Chinese
    && CatchDoll.UI.GameLocalization.LanguageFromSteamCode("") == CatchDoll.UI.GameLanguage.Chinese;
var detectedSteam = CatchDoll.UI.GameLocalization.DetectSteamDefault();
lines.Add((steamLangMap && detectedSteam == CatchDoll.UI.GameLanguage.Chinese ? "PASS" : "FAIL") + " Steam 默认语言规则：english/japanese→English、schinese/tchinese/空→中文；本机实际探测=" + detectedSteam + "（未登录或读不到时中文）");

// C) 设置→操作说明：HelpModal 盖在设置上；关闭/ESC 回设置（设置仍在、开始按钮仍禁点）
if (settingsHelpBtn != null) settingsHelpBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var helpCloseBtn = helpTf != null ? findDeep(helpTf, "Close") : null;
var helpCloseButton = helpCloseBtn != null ? helpCloseBtn.GetComponent<UnityEngine.UI.Button>() : null;
int helpCells = 0; string helpCellNames = "";
if (helpTf != null) foreach (var t in helpTf.GetComponentsInChildren<UnityEngine.Transform>(true)) if (t.name.StartsWith("HelpCell_")) { helpCells++; helpCellNames += t.name + ","; }
var helpTabLegend2 = helpTf != null && findDeep(helpTf, "KeyTab") != null ? findDeep(helpTf, "KeyTab").GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var helpTabDesc2 = helpTf != null ? findText(helpTf, "Desc_7") : null;
bool helpFromSettings = helpTf != null && helpTf.gameObject.activeInHierarchy && helpTf.GetSiblingIndex() > settingsTf.GetSiblingIndex() && settingsTf.gameObject.activeInHierarchy
    && startDisabled() && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen
    && helpCells == 8 && findDeep(helpTf, "KeyW") != null && findDeep(helpTf, "KeyMouse") != null && findDeep(helpTf, "KeyEsc") != null && findDeep(helpTf, "KeyTab") != null
    && helpTabLegend2 != null && helpTabLegend2.text == "Tab" && helpTabDesc2 != null && helpTabDesc2.text == "打开/关闭商店" && helpCloseButton != null;
lines.Add((helpFromSettings ? "PASS" : "FAIL") + " 设置→操作说明：HelpModal 盖在设置之上（键位表 8 格/键帽图标齐全，含 KeyTab「" + (helpTabLegend2 != null ? helpTabLegend2.text : "?") + "」→「" + (helpTabDesc2 != null ? helpTabDesc2.text : "?") + "」）、设置仍在、开始按钮仍禁点、非暂停/timeScale=0（cells=" + helpCells + "）");
// 操作说明 8 格布局（2 列×4 行，Tab 为第 8 格在右下）：全在面板内、互不重叠；每格 Desc/Keys 与文字（键帽/标签/描述）都在格内，1920/1024 按比例同一逻辑。
var helpSheetTf = helpTf != null ? findDeep(helpTf, "SheetBody") : null;
bool helpLayoutOk = false; string helpLayoutDetail = "";
if (helpSheetTf != null)
{
    var hs = ((UnityEngine.RectTransform)helpSheetTf).rect;
    // 用世界四角换算到 root 矩形 [0,w]×[0,h]，避免 CalculateRelativeRectTransformBounds 枢轴/居中口径差异。
    System.Func<UnityEngine.RectTransform, UnityEngine.RectTransform, UnityEngine.Bounds> rel01 = (root, child) =>
    {
        var cs = new UnityEngine.Vector3[4]; child.GetWorldCorners(cs);
        var r = root.rect;
        var b = new UnityEngine.Bounds();
        for (int k = 0; k < 4; k++)
        {
            var p = root.InverseTransformPoint(cs[k]);
            p.x -= r.xMin; p.y -= r.yMin;
            if (k == 0) b = new UnityEngine.Bounds(p, UnityEngine.Vector3.zero); else b.Encapsulate(p);
        }
        return b;
    };
    var cellBounds = new System.Collections.Generic.List<UnityEngine.Bounds>();
    bool allIn = true, descIn = true, keyIn = true, textIn = true; string cellBad = "";
    for (int ci = 0; ci < 8; ci++)
    {
        var cTf = findDeep(helpTf, "HelpCell_" + ci);
        if (cTf == null) { allIn = false; if (cellBad.Length < 40) cellBad += " 缺" + ci; continue; }
        var cB = rel01(helpSheetTf as UnityEngine.RectTransform, cTf as UnityEngine.RectTransform);
        cellBounds.Add(cB);
        if (cB.min.x < -1f || cB.max.x > hs.width + 1f || cB.min.y < -1f || cB.max.y > hs.height + 1f) { allIn = false; if (cellBad.Length < 40) cellBad += " 出界" + ci; }
        var cRect = ((UnityEngine.RectTransform)cTf).rect;
        var dTf = findDeep(cTf, "Desc_" + ci);
        if (dTf != null) { var dB = rel01(cTf as UnityEngine.RectTransform, dTf as UnityEngine.RectTransform); if (dB.min.x < -1f || dB.max.x > cRect.width + 1f || dB.min.y < -1f || dB.max.y > cRect.height + 1f) descIn = false; } else descIn = false;
        var kTf = cTf.Find("Keys");
        if (kTf != null) { var kB = rel01(cTf as UnityEngine.RectTransform, kTf as UnityEngine.RectTransform); if (kB.min.x < -1f || kB.max.x > cRect.width + 1f || kB.min.y < -1f || kB.max.y > cRect.height + 1f) keyIn = false; } else keyIn = false;
        foreach (var tt in cTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            if (!tt.gameObject.activeInHierarchy) continue;
            var tb = rel01(cTf as UnityEngine.RectTransform, tt.rectTransform);
            if (tb.min.x < -1f || tb.max.x > cRect.width + 1f || tb.min.y < -1f || tb.max.y > cRect.height + 1f) { textIn = false; if (cellBad.Length < 40) cellBad += " 字出" + ci + ":" + tt.name; }
        }
    }
    bool noOverlap = true;
    for (int a = 0; a < cellBounds.Count; a++) for (int b = a + 1; b < cellBounds.Count; b++) if (cellBounds[a].Intersects(cellBounds[b])) noOverlap = false;
    var rowCenters = new System.Collections.Generic.List<float>();
    foreach (var cB in cellBounds) { bool found = false; foreach (var rc in rowCenters) if (UnityEngine.Mathf.Abs(rc - cB.center.y) < 2f) { found = true; break; } if (!found) rowCenters.Add(cB.center.y); }
    helpLayoutOk = allIn && noOverlap && descIn && keyIn && textIn && rowCenters.Count == 4 && cellBounds.Count == 8;
    helpLayoutDetail = "cells=" + cellBounds.Count + " 行=" + rowCenters.Count + " 全在面板内=" + allIn + " 不重叠=" + noOverlap + " Desc在格内=" + descIn + " Keys在格内=" + keyIn + " 字在格内=" + textIn + cellBad;
}
lines.Add((helpLayoutOk ? "PASS" : "FAIL") + " 操作说明 8 格布局：2列×4行（Tab 第 8 格在右下）、全在面板内/互不重叠、Desc/键帽区/文字都在格内（" + helpLayoutDetail + "）");
if (helpCloseButton != null) helpCloseButton.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool helpBackToSettings = helpTf != null && !helpTf.gameObject.activeInHierarchy && settingsTf != null && settingsTf.gameObject.activeInHierarchy && startDisabled()
    && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
lines.Add((helpBackToSettings ? "PASS" : "FAIL") + " 操作说明「关闭」→ 回设置面板（设置仍在、开始按钮仍禁点、非暂停/timeScale=0）");
if (settingsHelpBtn != null) settingsHelpBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool helpReopened = helpTf != null && helpTf.gameObject.activeInHierarchy;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool escHelpToSettings = helpReopened && helpTf != null && !helpTf.gameObject.activeInHierarchy && settingsTf != null && settingsTf.gameObject.activeInHierarchy && startDisabled()
    && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
lines.Add((escHelpToSettings ? "PASS" : "FAIL") + " ESC 关操作说明 → 回设置面板（不直接回开始页、开始按钮仍禁点、timeScale=0）");

// D) 设置→音效设置：AudioSettingsModal（标题「音效设置」+音效标签+滑条+返回，仅3文本；无内联设置滑条）
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var audioTitleT = audioTf != null ? findText(audioTf, "Title") : null;
var audioLabelT = audioTf != null ? findText(audioTf, "AudioVolumeLabel") : null;
var audioSliderTf = audioTf != null ? findDeep(audioTf, "AudioVolume") : null;
var audioSlider = audioSliderTf != null ? audioSliderTf.GetComponent<UnityEngine.UI.Slider>() : null;
var audioCloseTf = audioTf != null ? findDeep(audioTf, "AudioClose") : null;
var audioCloseBtn = audioCloseTf != null ? audioCloseTf.GetComponent<UnityEngine.UI.Button>() : null;
var audioCloseLabel = audioCloseTf != null ? audioCloseTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
int audioTexts = 0; string audioAll = "";
if (audioTf != null) foreach (var tx in audioTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!tx.gameObject.activeInHierarchy) continue;
    tx.ForceMeshUpdate(); audioTexts++; audioAll += tx.text + "\n";
}
bool audioOpen = audioTf != null && audioTf.gameObject.activeInHierarchy && audioTf.GetSiblingIndex() > helpTf.GetSiblingIndex() && settingsTf.gameObject.activeInHierarchy
    && audioTitleT != null && audioTitleT.text == "音效设置" && audioLabelT != null && audioLabelT.text.StartsWith("音效 ") && audioSlider != null
    && audioCloseBtn != null && audioCloseLabel != null && audioCloseLabel.text == "返回" && audioTexts == 3
    && !audioAll.Contains("WASD") && !audioAll.Contains("鼠标") && !audioAll.Contains("接管") && !audioAll.Contains("保底")
    && startDisabled() && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
int audioInit = engine != null ? UnityEngine.Mathf.Clamp(engine.MasterVolume, 0, 100) : 80;
bool audioSliderOk = audioSlider != null && UnityEngine.Mathf.Approximately(audioSlider.minValue, 0f) && UnityEngine.Mathf.Approximately(audioSlider.maxValue, 100f) && audioSlider.wholeNumbers
    && UnityEngine.Mathf.RoundToInt(audioSlider.value) == audioInit && audioLabelT != null && audioLabelT.text == "音效 " + audioInit && isBoldNum(audioLabelT);
var audioHitImg = audioSliderTf != null ? audioSliderTf.GetComponent<UnityEngine.UI.Image>() : null;
var audioTrackTf = audioSliderTf != null ? findDeep(audioSliderTf, "Track") : null;
var audioFillTf = audioSliderTf != null ? findDeep(audioSliderTf, "Fill") : null;
var audioHandleTf = audioSliderTf != null ? findDeep(audioSliderTf, "Handle") : null;
bool audioStyleOk = audioHitImg != null && audioHitImg.sprite == CatchDoll.UI.GachaVisualStyle.Pill && audioHitImg.type == UnityEngine.UI.Image.Type.Sliced && audioHitImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null
    && audioTrackTf != null && audioTrackTf.GetComponent<UnityEngine.UI.Image>() != null && audioTrackTf.GetComponent<UnityEngine.UI.Image>().type == UnityEngine.UI.Image.Type.Sliced
    && audioFillTf != null && audioFillTf.GetComponent<UnityEngine.UI.Image>() != null && audioFillTf.GetComponent<UnityEngine.UI.Image>().type == UnityEngine.UI.Image.Type.Sliced
    && audioHandleTf != null && audioHandleTf.GetComponent<UnityEngine.UI.Image>() != null && audioHandleTf.GetComponent<UnityEngine.UI.Image>().sprite == CatchDoll.UI.GachaVisualStyle.Circle;
lines.Add((audioOpen ? "PASS" : "FAIL") + " 设置→音效设置：AudioSettingsModal 盖在设置/操作说明之上（标题「音效设置」+音效标签+滑条+返回，仅 3 文本）、设置仍在、开始按钮禁点、非暂停/timeScale=0（文本=" + audioTexts + "）");
lines.Add((audioSliderOk && audioStyleOk ? "PASS" : "FAIL") + " 音效设置滑条：min=0/max=100/整数/当前值=" + (audioSlider != null ? audioSlider.value.ToString("F0") : "?") + "（引擎/默认=" + audioInit + "）/标签「" + (audioLabelT != null ? audioLabelT.text : "?") + "」Noto粗体/同款样式（奶油Pill底+适配/薄荷轨/草莓填充/圆钮=" + audioStyleOk + "）");
bool audioVolOk = true; string audioVolDetail = "";
if (audioSlider != null)
{
    audioSlider.value = 35f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool s35 = UnityEngine.Mathf.RoundToInt(audioSlider.value) == 35 && audioLabelT != null && audioLabelT.text == "音效 35" && (engine == null || (engine.MasterVolume == 35 && !engine.IsMuted));
    audioSlider.value = 0f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool s0 = UnityEngine.Mathf.RoundToInt(audioSlider.value) == 0 && audioLabelT != null && audioLabelT.text == "音效 0" && (engine == null || (engine.MasterVolume == 0 && engine.IsMuted));
    audioSlider.value = origVol; UnityEngine.Canvas.ForceUpdateCanvases();
    bool sRestored = UnityEngine.Mathf.RoundToInt(audioSlider.value) == origVol && audioLabelT != null && audioLabelT.text == "音效 " + origVol && (engine == null || engine.MasterVolume == origVol);
    audioVolOk = s35 && s0 && sRestored;
    audioVolDetail = "35→" + s35 + " 0→" + s0 + " 恢复=" + sRestored;
}
lines.Add((audioVolOk ? "PASS" : "FAIL") + " 设置音效联动：35 更新标签并写引擎、0=静音、恢复原值（原值=" + origVol + "）" + audioVolDetail);
lines.Add(scanRounded(go.transform, "音效设置面板"));
// 音效设置「返回」→ 设置；重开读引擎当前值（35）；ESC → 设置
if (audioCloseBtn != null) audioCloseBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool audioClosedToSettings = audioTf != null && !audioTf.gameObject.activeInHierarchy && settingsTf.gameObject.activeInHierarchy && startDisabled() && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
if (engine != null) engine.SetMasterVolume(35);
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
int reopenVal = audioSlider != null ? UnityEngine.Mathf.RoundToInt(audioSlider.value) : -1;
int expectReopen = engine != null ? 35 : 80;
bool reopenOk = audioTf != null && audioTf.gameObject.activeInHierarchy && reopenVal == expectReopen && audioLabelT != null && audioLabelT.text == "音效 " + expectReopen && startDisabled();
if (audioSlider != null) audioSlider.value = origVol;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool escAudioToSettings = audioTf != null && !audioTf.gameObject.activeInHierarchy && settingsTf.gameObject.activeInHierarchy && startDisabled() && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale;
lines.Add((audioClosedToSettings && reopenOk && escAudioToSettings ? "PASS" : "FAIL") + " 音效设置「返回」/ESC/重开读值：返回→设置面板、引擎=35 重开读 35（实测 " + reopenVal + "）、ESC→设置面板（开始按钮仍禁点、timeScale=0）");

// E) 开始页 ESC 链：AudioSettings → 设置 → 开始页（逐层关闭、按钮恢复可点、非暂停/timeScale=0）
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool chainAudioOpen = audioTf != null && audioTf.gameObject.activeInHierarchy;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool chainAudioClosed = audioTf != null && !audioTf.gameObject.activeInHierarchy && settingsTf != null && settingsTf.gameObject.activeInHierarchy && startDisabled();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool chainSettingsClosed = settingsTf != null && !settingsTf.gameObject.activeInHierarchy && startMenuTf != null && startMenuTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale
    && !hud.IsBlockingOverlayOpen && startGameBtn != null && startGameBtn.interactable && startSettingsBtn != null && startSettingsBtn.interactable && startQuitBtn != null && startQuitBtn.interactable;
lines.Add((chainAudioOpen && chainAudioClosed && chainSettingsClosed ? "PASS" : "FAIL") + " 开始页 ESC 顺序：AudioSettings → 设置 → 开始页（逐层关闭、开始按钮恢复可点、非暂停/timeScale=0；audio=" + chainAudioOpen + " 关audio=" + chainAudioClosed + " 关设置=" + chainSettingsClosed + "）");

// F) 开始游戏 + 与暂停设置入口共用引擎：开始页音效设置设 35 → 关设置 → StartGame → 暂停→设置→音效设置读 35 → 恢复原值并继续
if (startSettingsBtn != null) startSettingsBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
if (audioSlider != null) audioSlider.value = 35f; UnityEngine.Canvas.ForceUpdateCanvases();
bool startSet35 = audioLabelT != null && audioLabelT.text == "音效 35" && (engine == null || (engine.MasterVolume == 35 && !engine.IsMuted));
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
if (startGameBtn != null) startGameBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool startedOk = !hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale > 0f && startMenuTf != null && !startMenuTf.gameObject.activeInHierarchy && settingsTf != null && !settingsTf.gameObject.activeInHierarchy && !hud.IsBlockingOverlayOpen;
lines.Add((startedOk ? "PASS" : "FAIL") + " 开始游戏：StartGame 点击进入游戏、菜单收起、非暂停、timeScale 恢复=" + UnityEngine.Time.timeScale);
hud.PauseGame(); UnityEngine.Canvas.ForceUpdateCanvases();
var pauseMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/PauseMenu");
var pauseSettingsF = pauseMenuTf != null ? findDeep(pauseMenuTf, "PauseSettings") : null;
var pauseSettingsBtnF = pauseSettingsF != null ? pauseSettingsF.GetComponent<UnityEngine.UI.Button>() : null;
if (pauseSettingsBtnF != null) pauseSettingsBtnF.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool pauseSettingsOpenedF = settingsTf != null && settingsTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
int sharedVal = audioSlider != null ? UnityEngine.Mathf.RoundToInt(audioSlider.value) : -1;
int sharedExpect = engine != null ? 35 : 80;
bool sharedOk = startSet35 && pauseSettingsOpenedF && hud.IsPaused && UnityEngine.Time.timeScale == 0f && audioTf != null && audioTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy
    && audioTf.GetSiblingIndex() > settingsTf.GetSiblingIndex() && settingsTf.GetSiblingIndex() > pauseMenuTf.GetSiblingIndex() && sharedVal == sharedExpect && audioLabelT != null && audioLabelT.text == "音效 " + sharedExpect;
if (audioSlider != null) audioSlider.value = origVol;
UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool sharedPauseBack = audioTf != null && !audioTf.gameObject.activeInHierarchy && settingsTf != null && !settingsTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
hud.ResumeGame(); UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((sharedOk && sharedPauseBack && !hud.IsPaused && UnityEngine.Time.timeScale > 0f ? "PASS" : "FAIL") + " 两入口共用引擎：开始页设 35 → 暂停→设置→音效设置读 35（实测 " + sharedVal + "、ESC 逐层回暂停 timeScale=0）→ 恢复原值并继续游戏（paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + "）");

// G) 开盒按钮：单抽/十连/全开（节点名 OpenOne/OpenTen/OpenHundred）；十连 pending<10 禁用+变暗(CanvasGroup α≈0.74)；
//    单抽/全开 pending≥1 可用；空仓全禁用+变暗；暂停/大门序列同样禁用+变暗、恢复后按 pending 恢复；全开一次开完当前仓库全部（含 140>100 滚动/诊断/结束）。
UnityEngine.Canvas.ForceUpdateCanvases();
var boxEntryBtn = findDeep(go.transform, "BoxEntry")?.GetComponent<UnityEngine.UI.Button>();
var boxCloseBtn = findDeep(go.transform, "BoxShopClose")?.GetComponent<UnityEngine.UI.Button>();
var openTabRoot = go.transform.Find("GalleryHUDCanvas/SafeArea/BoxShopModal/Sheet/SheetBody/OpenTabContent");
var oneTf = findDeep(openTabRoot, "OpenOne"); var tenTf = findDeep(openTabRoot, "OpenTen"); var allTf = findDeep(openTabRoot, "OpenHundred");
var oneBtn = oneTf != null ? oneTf.GetComponent<UnityEngine.UI.Button>() : null;
var tenBtn = tenTf != null ? tenTf.GetComponent<UnityEngine.UI.Button>() : null;
var allBtn = allTf != null ? allTf.GetComponent<UnityEngine.UI.Button>() : null;
var oneCg = oneTf != null ? oneTf.GetComponent<UnityEngine.CanvasGroup>() : null;
var tenCg = tenTf != null ? tenTf.GetComponent<UnityEngine.CanvasGroup>() : null;
var allCg = allTf != null ? allTf.GetComponent<UnityEngine.CanvasGroup>() : null;
System.Func<UnityEngine.Transform, string> btnTxt = n => { var t = n != null ? n.GetComponentInChildren<TMPro.TMP_Text>(true) : null; return t != null ? t.text : ""; };
string oneText = btnTxt(oneTf), tenText = btnTxt(tenTf), allText = btnTxt(allTf);
var modeField = typeof(CatchDoll.UI.GachaStageUI).GetField("_mode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
System.Func<UnityEngine.UI.Button, UnityEngine.CanvasGroup, bool> dimOk = (b, cg) => b != null && cg != null && !b.interactable && cg.alpha >= 0.66f && cg.alpha <= 0.82f;
System.Func<UnityEngine.UI.Button, UnityEngine.CanvasGroup, bool> litOk = (b, cg) => b != null && cg != null && b.interactable && cg.alpha > 0.98f;
System.Action<int, string> addDolls = (n, tag) => { var list = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>(); for (int i = 0; i < n; i++) list.Add(new CatchDoll.Data.StashedDoll { tier = i % 3, name = tag + i }); store.AddCaughtDolls(list); hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases(); };
System.Action openBoxPanel = () => { if (boxEntryBtn != null) boxEntryBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases(); };
System.Action closeBoxPanel = () => { if (boxCloseBtn != null) boxCloseBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases(); };
bool labelsOk = oneText == "单抽" && tenText == "十连" && allText == "全开" && oneBtn != null && tenBtn != null && allBtn != null && oneCg != null && tenCg != null && allCg != null;

// G1) 空仓：三按钮全禁用+变暗(α≈0.74)；直接触发十连/全开都不开卡
store.State.dollStash.Clear(); hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
openBoxPanel();
bool emptyPanel = hud.IsBoxShopOpen && hud.BoxShopTab == 0;
bool emptyDim = labelsOk && dimOk(oneBtn, oneCg) && dimOk(tenBtn, tenCg) && dimOk(allBtn, allCg);
bool emptyTips = false;
var oneTipC = oneTf != null ? oneTf.GetComponent<CatchDoll.UI.TenHoverTip>() : null; var tenTipC = tenTf != null ? tenTf.GetComponent<CatchDoll.UI.TenHoverTip>() : null; var allTipC = allTf != null ? allTf.GetComponent<CatchDoll.UI.TenHoverTip>() : null;
if (oneTipC != null && tenTipC != null && allTipC != null && oneTipC.tip != null && tenTipC.tip != null && allTipC.tip != null)
{
    oneTipC.OnPointerEnter(null); tenTipC.OnPointerEnter(null); allTipC.OnPointerEnter(null);
    bool tipDelayHidden = !oneTipC.tip.activeSelf && !tenTipC.tip.activeSelf && !allTipC.tip.activeSelf;
    oneTipC.ForceShowNow(new UnityEngine.Vector2(960f, 540f)); tenTipC.ForceShowNow(new UnityEngine.Vector2(960f, 540f)); allTipC.ForceShowNow(new UnityEngine.Vector2(960f, 540f));
    var oneTipLb = findText(oneTipC.tip.transform, "SingleTipText"); var tenTipLb = findText(tenTipC.tip.transform, "TenReason"); var allTipLb = findText(allTipC.tip.transform, "AllTipText");
    emptyTips = tipDelayHidden && oneTipC.tip.activeSelf && tenTipC.tip.activeSelf && allTipC.tip.activeSelf && oneTipLb != null && oneTipLb.text == "仓库暂无娃娃" && tenTipLb != null && tenTipLb.text == "仓库需 10 只" && allTipLb != null && allTipLb.text == "仓库暂无娃娃";
    oneTipC.OnPointerExit(null); tenTipC.OnPointerExit(null); allTipC.OnPointerExit(null);
    emptyTips = emptyTips && !oneTipC.tip.activeSelf && !tenTipC.tip.activeSelf && !allTipC.tip.activeSelf;
}
if (tenBtn != null) tenBtn.onClick.Invoke();
if (allBtn != null) allBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool emptyNoOpen = !g.IsOpen && store.State.dollStash.Count == 0;
lines.Add((emptyPanel && emptyDim && emptyNoOpen && emptyTips ? "PASS" : "FAIL") + " 开盒空仓/hover：三键全禁用置暗(α≈0.74)无边框；单抽「仓库暂无娃娃」、十连「仓库需 10 只」、全开「仓库暂无娃娃」气泡显示/移出隐藏=" + emptyTips + "；触发十连/全开不开卡（文本=" + oneText + "/" + tenText + "/" + allText + " α=" + (oneCg != null ? oneCg.alpha.ToString("F2") : "?") + "/" + (tenCg != null ? tenCg.alpha.ToString("F2") : "?") + "/" + (allCg != null ? allCg.alpha.ToString("F2") : "?") + " 打开=" + g.IsOpen + "）");
closeBoxPanel();

// G2) 待开启=1：单抽/全开亮可用、十连暗禁用；直接触发十连不放行；单抽开 1 张（完整描述）
addDolls(1, "单抽验收");
openBoxPanel();
bool oneState = litOk(oneBtn, oneCg) && litOk(allBtn, allCg) && dimOk(tenBtn, tenCg);
if (tenBtn != null) tenBtn.onClick.Invoke();
bool tenBlocked1 = !g.IsOpen && store.State.dollStash.Count == 1;
if (oneBtn != null) oneBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool oneOpened = g.IsOpen;
int oneCards = 0; int oneMode = -1; bool oneDiag = false;
if (oneOpened) { g.TriggerDollBurst(); oneCards = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases(); oneMode = modeField != null ? (int)modeField.GetValue(g) : -1; oneDiag = g.Diagnostic().StartsWith("PASS"); g.Close(); }
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((oneState && tenBlocked1 && oneOpened && oneCards == 1 && oneMode == 1 && oneDiag && store.State.dollStash.Count == 0 ? "PASS" : "FAIL") + " 待开启=1：单抽/全开亮可用、十连禁用变暗(α=" + (tenCg != null ? tenCg.alpha.ToString("F2") : "?") + ")；直接触发十连不开；单抽开 1 张（卡片=" + oneCards + " 批次模式=" + oneMode + " 诊断=" + oneDiag + "）");

// G3) 待开启=9：十连仍暗禁用；全开一次开完 9 张（剩余 0 → 再拆隐藏、收钱离场加宽）
addDolls(9, "全开九验收");
openBoxPanel();
bool nineState = litOk(oneBtn, oneCg) && litOk(allBtn, allCg) && dimOk(tenBtn, tenCg);
if (tenBtn != null) tenBtn.onClick.Invoke();
bool tenBlocked9 = !g.IsOpen && store.State.dollStash.Count == 9;
if (allBtn != null) allBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool nineOpened = g.IsOpen;
int nineCards = 0, nineMode = -1; bool nineDiag = false, nineAgainHidden = false, nineClaimWide = false, nineClaimUsable = false;
if (nineOpened)
{
    g.TriggerDollBurst(); nineCards = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    nineMode = modeField != null ? (int)modeField.GetValue(g) : -1;
    nineDiag = g.Diagnostic().StartsWith("PASS");
    nineAgainHidden = g.btnOpenAgain != null && !g.btnOpenAgain.gameObject.activeSelf;
    var c9 = g.btnClaimClose != null ? (UnityEngine.RectTransform)g.btnClaimClose.transform : null;
    nineClaimUsable = g.btnClaimClose != null && g.btnClaimClose.gameObject.activeSelf && g.btnClaimClose.interactable;
    nineClaimWide = c9 != null && UnityEngine.Mathf.Abs(c9.anchorMin.x - 0.57f) < 0.01f && UnityEngine.Mathf.Abs(c9.anchorMax.x - 0.975f) < 0.01f;
    g.Close();
}
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((nineState && tenBlocked9 && nineOpened && nineCards == 9 && nineMode == 9 && nineDiag && nineAgainHidden && nineClaimWide && nineClaimUsable && store.State.dollStash.Count == 0 ? "PASS" : "FAIL") + " 待开启=9：全开一次开完 9 张（卡片=" + nineCards + " 模式=" + nineMode + " 诊断=" + nineDiag + " 再拆隐藏=" + nineAgainHidden + " 收钱加宽=" + nineClaimWide + "）、十连保持禁用变暗");

// G4) 待开启=10：十连恢复亮/可点；暂停/大门序列时三按钮禁用变暗，恢复后回到可用；十连开 10 张（剩余 0 → 再拆隐藏）
addDolls(10, "十连验收");
openBoxPanel();
var oneImgG = oneTf != null ? oneTf.GetComponent<UnityEngine.UI.Image>() : null; var tenImgG = tenTf != null ? tenTf.GetComponent<UnityEngine.UI.Image>() : null; var allImgG = allTf != null ? allTf.GetComponent<UnityEngine.UI.Image>() : null;
var tenLbG = tenTf != null ? tenTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null; var allLbG = allTf != null ? allTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
bool redBoth = oneImgG != null && tenImgG != null && allImgG != null && oneImgG.color == CatchDoll.UI.GalleryUI.A(CatchDoll.UI.GalleryUI.Cream, 0.92f) && tenImgG.color == CatchDoll.UI.GalleryUI.Strawberry && allImgG.color == CatchDoll.UI.GalleryUI.Strawberry && tenLbG != null && tenLbG.color == CatchDoll.UI.GalleryUI.CreamWhite && allLbG != null && allLbG.color == CatchDoll.UI.GalleryUI.CreamWhite;
bool tenRestored = labelsOk && litOk(oneBtn, oneCg) && litOk(tenBtn, tenCg) && litOk(allBtn, allCg) && redBoth;
closeBoxPanel();
hud.PauseGame(); UnityEngine.Canvas.ForceUpdateCanvases();
bool pauseDim = dimOk(oneBtn, oneCg) && dimOk(tenBtn, tenCg) && dimOk(allBtn, allCg);
hud.ResumeGame(); UnityEngine.Canvas.ForceUpdateCanvases();
bool resumeLit = litOk(oneBtn, oneCg) && litOk(tenBtn, tenCg) && litOk(allBtn, allCg);
hud.BeginGateOpenSequence(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateDim = dimOk(oneBtn, oneCg) && dimOk(tenBtn, tenCg) && dimOk(allBtn, allCg);
hud.EnterClawMode(); UnityEngine.Canvas.ForceUpdateCanvases(); // EnterClawMode 复位 gate 序列并刷新（不涉及钱/结算）
bool afterState = labelsOk && litOk(oneBtn, oneCg) && litOk(tenBtn, tenCg) && litOk(allBtn, allCg) && !hud.IsBlockingOverlayOpen && !hud.IsPaused;
openBoxPanel();
bool tenClickable = hud.IsBoxShopOpen && tenBtn != null && tenBtn.interactable;
if (tenBtn != null) tenBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool tenOpened = g.IsOpen; int tenCards = 0, tenMode = -1; bool tenDiag = false, tenAgainHidden = false;
if (tenOpened)
{
    g.TriggerDollBurst(); tenCards = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    tenMode = modeField != null ? (int)modeField.GetValue(g) : -1;
    tenDiag = g.Diagnostic().StartsWith("PASS");
    tenAgainHidden = g.btnOpenAgain != null && !g.btnOpenAgain.gameObject.activeSelf;
    g.Close();
}
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((tenRestored && pauseDim && resumeLit && gateDim && afterState && tenClickable && tenOpened && tenCards == 10 && tenMode == 10 && tenDiag && tenAgainHidden ? "PASS" : "FAIL") + " 待开启=10：十连恢复亮可点+十连/全开双红主；暂停/大门序列全禁用变暗→恢复可用；十连开 10 张（卡片=" + tenCards + " 模式=" + tenMode + " 诊断=" + tenDiag + " 再拆隐藏=" + tenAgainHidden + " pause暗=" + pauseDim + " gate暗=" + gateDim + "）");

// G5) 待开启=12：十连开 10 → 再拆显示「2 件」且可用、收钱离场在右(.78–.975)；再全开 2 张（实际全部数，模式=2、再拆隐藏/收钱加宽）
addDolls(12, "余二验收");
openBoxPanel();
if (tenBtn != null) tenBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool twelveOpened = g.IsOpen; int twelveCards = 0; bool twelveAgain = false, twelveClaimRight = false;
if (twelveOpened)
{
    g.TriggerDollBurst(); twelveCards = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    int remain12 = store.State.dollStash.Count;
    twelveAgain = g.btnOpenAgain != null && g.btnOpenAgain.gameObject.activeSelf && g.btnOpenAgain.interactable && g.btnOpenAgainCount != null && g.btnOpenAgainCount.gameObject.activeSelf
        && g.btnOpenAgainCount.text == UnityEngine.Mathf.Min(10, remain12) + " 件" && remain12 == 2;
    var c12 = g.btnClaimClose != null ? (UnityEngine.RectTransform)g.btnClaimClose.transform : null;
    twelveClaimRight = c12 != null && UnityEngine.Mathf.Abs(c12.anchorMin.x - 0.78f) < 0.01f && UnityEngine.Mathf.Abs(c12.anchorMax.x - 0.975f) < 0.01f;
    g.Close();
}
UnityEngine.Canvas.ForceUpdateCanvases();
openBoxPanel();
if (allBtn != null) allBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool twoOpened = g.IsOpen; int twoCards = 0, twoMode = -1; bool twoDiag = false, twoAgainHidden = false, twoClaimWide = false;
if (twoOpened)
{
    g.TriggerDollBurst(); twoCards = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    twoMode = modeField != null ? (int)modeField.GetValue(g) : -1;
    twoDiag = g.Diagnostic().StartsWith("PASS");
    twoAgainHidden = g.btnOpenAgain != null && !g.btnOpenAgain.gameObject.activeSelf;
    var c2 = g.btnClaimClose != null ? (UnityEngine.RectTransform)g.btnClaimClose.transform : null;
    twoClaimWide = c2 != null && UnityEngine.Mathf.Abs(c2.anchorMin.x - 0.57f) < 0.01f && UnityEngine.Mathf.Abs(c2.anchorMax.x - 0.975f) < 0.01f;
    g.Close();
}
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((twelveOpened && twelveCards == 10 && twelveAgain && twelveClaimRight && twoOpened && twoCards == 2 && twoMode == 2 && twoDiag && twoAgainHidden && twoClaimWide && store.State.dollStash.Count == 0 ? "PASS" : "FAIL") + " 待开启=12：十连开 10 → 再拆「2 件」可用、收钱在右；全开开完余下 2 张（卡片=" + twoCards + " 模式=" + twoMode + " 再拆隐藏=" + twoAgainHidden + " 收钱加宽=" + twoClaimWide + "）");

// G6) 待开启=140：全开一次开完 140 张（>100：卡片滚动/进度诊断正常、再拆隐藏），滚到底最后一张完整可见
addDolls(140, "全开百四验收");
openBoxPanel();
bool before140 = litOk(oneBtn, oneCg) && litOk(tenBtn, tenCg) && litOk(allBtn, allCg);
if (allBtn != null) allBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool hundred40Opened = g.IsOpen; int cards140 = 0, mode140 = -1; bool diag140 = false, againHidden140 = false, lastVisible = false;
if (hundred40Opened)
{
    g.TriggerDollBurst(); cards140 = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    mode140 = modeField != null ? (int)modeField.GetValue(g) : -1;
    diag140 = g.Diagnostic().StartsWith("PASS");
    againHidden140 = g.btnOpenAgain != null && !g.btnOpenAgain.gameObject.activeSelf;
    if (g.cardsScrollRect != null && g.Cards.Count > 0)
    {
        g.DiagnosticScrollToEnd(); UnityEngine.Canvas.ForceUpdateCanvases();
        var last = g.Cards[g.Cards.Count - 1].transform as UnityEngine.RectTransform;
        var corners = new UnityEngine.Vector3[4]; last.GetWorldCorners(corners);
        float lastBottom = g.cardsScrollRect.viewport.InverseTransformPoint(corners[0]).y;
        float lastTop = g.cardsScrollRect.viewport.InverseTransformPoint(corners[2]).y;
        var view = g.cardsScrollRect.viewport.rect;
        lastVisible = lastBottom >= view.yMin - 2 && lastTop <= view.yMax + 2;
        g.cardsScrollRect.StopMovement(); g.cardsScrollRect.verticalNormalizedPosition = 1;
    }
    g.Close();
}
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((before140 && hundred40Opened && cards140 == 140 && mode140 == 140 && diag140 && againHidden140 && lastVisible && store.State.dollStash.Count == 0 ? "PASS" : "FAIL") + " 待开启=140：全开一次开完 140 张（卡片=" + cards140 + " 模式=" + mode140 + " 诊断=" + diag140 + " 再拆隐藏=" + againHidden140 + "）、滚到底末张完整可见=" + lastVisible + "（>100 滚动正常）");

// H) 局内设置：暂停→PauseSettings→共用 SettingsModal（语言/全屏/音效/操作说明），保持暂停；ESC 逐层回暂停，再继续。
hud.PauseGame(); UnityEngine.Canvas.ForceUpdateCanvases();
var pauseMenuTf2 = go.transform.Find("GalleryHUDCanvas/MenuRoot/PauseMenu");
var pauseSettingsTf = pauseMenuTf2 != null ? findDeep(pauseMenuTf2, "PauseSettings") : null;
var pauseSettingsBtn = pauseSettingsTf != null ? pauseSettingsTf.GetComponent<UnityEngine.UI.Button>() : null;
var pauseSettingsLabel = pauseSettingsTf != null ? pauseSettingsTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
if (pauseSettingsLabel != null) pauseSettingsLabel.ForceMeshUpdate();
var pauseSettingsRt = pauseSettingsTf as UnityEngine.RectTransform;
bool pauseSettingsAtAudioSlot = pauseSettingsRt != null && UnityEngine.Mathf.Abs(pauseSettingsRt.anchorMin.x - 0.13f) < 0.01f && UnityEngine.Mathf.Abs(pauseSettingsRt.anchorMin.y - 0.515f) < 0.01f
    && UnityEngine.Mathf.Abs(pauseSettingsRt.anchorMax.x - 0.87f) < 0.01f && UnityEngine.Mathf.Abs(pauseSettingsRt.anchorMax.y - 0.615f) < 0.01f;
bool pauseGearOk = pauseSettingsBtn != null && pauseSettingsBtn.interactable && pauseSettingsLabel != null && pauseSettingsLabel.text == "设置" && pauseSettingsLabel.fontSizeMax >= 26f && !pauseSettingsLabel.isTextOverflowing
    && pauseSettingsAtAudioSlot && findDeep(pauseMenuTf2, "PauseAudio") == null && findDeep(pauseMenuTf2, "PauseHelp") == null;
if (pauseSettingsBtn != null) pauseSettingsBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool pauseSettingsOpen = settingsTf != null && settingsTf.gameObject.activeInHierarchy && settingsTf.GetSiblingIndex() > pauseMenuTf2.GetSiblingIndex()
    && hud.IsPaused && UnityEngine.Time.timeScale == 0f && hud.IsBlockingOverlayOpen
    && findDeep(settingsTf, "SettingsLanguage") != null && findDeep(settingsTf, "SettingsFullscreen") != null;
bool pauseSettingsTextsEn = settingsLangLabel != null && settingsLangLabel.text == "语言：中文" && settingsTitleT != null && settingsTitleT.text == "设置";
// 从暂停设置打开操作说明与音效设置，ESC 依次返回设置→暂停；全程保持暂停。
if (settingsHelpBtn != null) settingsHelpBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool helpOverPausedSettings = helpTf != null && helpTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool helpBackToPauseSettings = helpTf != null && !helpTf.gameObject.activeInHierarchy && settingsTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
if (settingsAudioBtn != null) settingsAudioBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool audioOverPausedSettings = audioTf != null && audioTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool audioBackToPauseSettings = audioTf != null && !audioTf.gameObject.activeInHierarchy && settingsTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool settingsBackToPause = settingsTf != null && !settingsTf.gameObject.activeInHierarchy && pauseMenuTf2 != null && pauseMenuTf2.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
hud.ResumeGame(); UnityEngine.Canvas.ForceUpdateCanvases();
bool resumedAfterPauseSettings = !hud.IsPaused && UnityEngine.Time.timeScale > 0f && (pauseMenuTf2 == null || !pauseMenuTf2.gameObject.activeInHierarchy);
lines.Add((pauseGearOk && pauseSettingsOpen && pauseSettingsTextsEn && helpOverPausedSettings && helpBackToPauseSettings && audioOverPausedSettings && audioBackToPauseSettings && settingsBackToPause && resumedAfterPauseSettings ? "PASS" : "FAIL") + " 局内设置：暂停→设置（语言/全屏/音效/操作说明，保持 paused/timeScale=0）→ ESC 逐层关闭→暂停→继续（gear=" + pauseGearOk + " open=" + pauseSettingsOpen + " help=" + (helpOverPausedSettings && helpBackToPauseSettings) + " audio=" + (audioOverPausedSettings && audioBackToPauseSettings) + " backPause=" + settingsBackToPause + " resume=" + resumedAfterPauseSettings + "）");
return string.Join("\n", lines);
