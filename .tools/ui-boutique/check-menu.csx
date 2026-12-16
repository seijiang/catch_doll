// 开始页 / 设置菜单 / 操作说明（从设置打开）/ 嵌套音效设置 / 共用引擎 / 开始游戏 检查（隔离 HUD，不改正式存档）。
// 前置：setup-100.csx（建议在 check-run.csx 之后运行）；本脚本自带起始复位，结束时点击 StartGame 回到抓取区（供 check-roam-run 继续）。
// 运行方式：可读源；execute_code 运行同目录 check-menu-run.csx（由 make-check-run.py 生成，紧凑版）。
// 覆盖：开始页无操作提示/品牌+tagline/三按钮；设置菜单=操作说明/音效设置/关闭（无内联滑条）；设置→操作说明→关闭/ESC 回设置；
//       ESC 链 Audio→Help→Settings→开始；设置→音效设置（标题/仅3文本/滑条样式/35/0/恢复/重开读值/关闭返回/ESC 回设置）；
//       与暂停入口共用引擎；开始游戏进入并恢复 timeScale。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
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
bool startBrandOk = startAll.Contains("亿万娃娃屋") && startAll.Contains("抓空娃娃山，凑齐一亿就逃跑");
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

// B) 开始页→设置菜单：三按钮 操作说明/音效设置/关闭（无内联滑条）；层级 开始页 < 设置 < 操作说明 < 音效设置
System.Func<bool> startDisabled = () => startGameBtn != null && !startGameBtn.interactable && startSettingsBtn != null && !startSettingsBtn.interactable && startQuitBtn != null && !startQuitBtn.interactable;
if (startSettingsBtn != null) startSettingsBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool settingsOpen = settingsTf != null && settingsTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
bool settingsLayer = settingsTf != null && startMenuTf != null && settingsTf.parent == startMenuTf.parent && settingsTf.GetSiblingIndex() > startMenuTf.GetSiblingIndex()
    && helpTf != null && helpTf.GetSiblingIndex() > settingsTf.GetSiblingIndex() && audioTf != null && audioTf.GetSiblingIndex() > helpTf.GetSiblingIndex();
var settingsTitleT = settingsTf != null ? findText(settingsTf, "Title") : null;
var settingsHelpTf = settingsTf != null ? findDeep(settingsTf, "SettingsHelp") : null;
var settingsAudioTf = settingsTf != null ? findDeep(settingsTf, "SettingsAudio") : null;
var settingsCloseTf = settingsTf != null ? findDeep(settingsTf, "SettingsClose") : null;
var settingsHelpBtn = settingsHelpTf != null ? settingsHelpTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsAudioBtn = settingsAudioTf != null ? settingsAudioTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsCloseBtn = settingsCloseTf != null ? settingsCloseTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsHelpLabel = settingsHelpTf != null ? settingsHelpTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsAudioLabel = settingsAudioTf != null ? settingsAudioTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsCloseLabel = settingsCloseTf != null ? settingsCloseTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
foreach (var lb2 in new[] { settingsHelpLabel, settingsAudioLabel, settingsCloseLabel }) { if (lb2 != null) lb2.ForceMeshUpdate(); }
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
    && settingsTexts == 4 && settingsAll.Contains("操作说明") && settingsAll.Contains("音效设置") && settingsAll.Contains("关闭")
    && !settingsAll.Contains("WASD") && !settingsAll.Contains("鼠标") && !settingsAll.Contains("接管") && !settingsAll.Contains("保底")
    && settingsInlineGone && !settingsOverflow;
bool settingsOrderOk = settingsAudioBtn != null && settingsHelpBtn != null && settingsCloseBtn != null
    && settingsAudioBtn.transform.position.y > settingsHelpBtn.transform.position.y
    && settingsHelpBtn.transform.position.y > settingsCloseBtn.transform.position.y;
lines.Add((settingsOpen && settingsLayer && startDisabled() && settingsContentOk && settingsOrderOk ? "PASS" : "FAIL") + " 设置菜单打开：盖在开始页上、开始三按钮禁点、非暂停/timeScale不变(" + UnityEngine.Time.timeScale + ")、仅「设置」+音效设置/操作说明/关闭 三按钮(≥26、无内联滑条、音效设置置顶)（文本=" + settingsTexts + " 禁点=" + startDisabled() + " 层级=" + settingsLayer + " 顺序=" + settingsOrderOk + "）");
lines.Add(scanRounded(go.transform, "设置菜单"));

// C) 设置→操作说明：HelpModal 盖在设置上；关闭/ESC 回设置（设置仍在、开始按钮仍禁点）
if (settingsHelpBtn != null) settingsHelpBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var helpCloseBtn = helpTf != null ? findDeep(helpTf, "Close") : null;
var helpCloseButton = helpCloseBtn != null ? helpCloseBtn.GetComponent<UnityEngine.UI.Button>() : null;
int helpCells = 0; string helpCellNames = "";
if (helpTf != null) foreach (var t in helpTf.GetComponentsInChildren<UnityEngine.Transform>(true)) if (t.name.StartsWith("HelpCell_")) { helpCells++; helpCellNames += t.name + ","; }
bool helpFromSettings = helpTf != null && helpTf.gameObject.activeInHierarchy && helpTf.GetSiblingIndex() > settingsTf.GetSiblingIndex() && settingsTf.gameObject.activeInHierarchy
    && startDisabled() && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen
    && helpCells == 8 && findDeep(helpTf, "KeyW") != null && findDeep(helpTf, "KeyMouse") != null && findDeep(helpTf, "KeyEsc") != null && helpCloseButton != null;
lines.Add((helpFromSettings ? "PASS" : "FAIL") + " 设置→操作说明：HelpModal 盖在设置之上（键位表 8 格/键帽图标齐全）、设置仍在、开始按钮仍禁点、非暂停/timeScale=0（cells=" + helpCells + "）");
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

// F) 开始游戏 + 与暂停入口共用引擎：开始页音效设置设 35 → 关设置 → StartGame → 暂停→音效设置读 35 → 恢复原值并继续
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
var pauseAudioTf = pauseMenuTf != null ? findDeep(pauseMenuTf, "PauseAudio") : null;
var pauseAudioBtn = pauseAudioTf != null ? pauseAudioTf.GetComponent<UnityEngine.UI.Button>() : null;
if (pauseAudioBtn != null) pauseAudioBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
int sharedVal = audioSlider != null ? UnityEngine.Mathf.RoundToInt(audioSlider.value) : -1;
int sharedExpect = engine != null ? 35 : 80;
bool sharedOk = startSet35 && hud.IsPaused && UnityEngine.Time.timeScale == 0f && audioTf != null && audioTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy
    && audioTf.GetSiblingIndex() > pauseMenuTf.GetSiblingIndex() && sharedVal == sharedExpect && audioLabelT != null && audioLabelT.text == "音效 " + sharedExpect;
if (audioSlider != null) audioSlider.value = origVol;
UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool sharedPauseBack = audioTf != null && !audioTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
hud.ResumeGame(); UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((sharedOk && sharedPauseBack && !hud.IsPaused && UnityEngine.Time.timeScale > 0f ? "PASS" : "FAIL") + " 两入口共用引擎：开始页设 35 → 暂停→音效设置读 35（实测 " + sharedVal + "、回暂停 timeScale=0）→ 恢复原值并继续游戏（paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + "）");
return string.Join("\n", lines);
