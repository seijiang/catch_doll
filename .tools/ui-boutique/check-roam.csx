// 自由区 HUD / 开盒商店入口 / 1亿钥匙槽与大门序列检查（隔离 HUD，不改正式存档）。
// 前置：setup-100.csx；建议顺序 check-run → check-menu → check-collect → check-shop → check-roam（check-shop 会把 money 留在 500 万、仓库清空；本脚本开头固定补足 2 只）；本脚本独立可重复运行，自带状态复位与节点查找。
// 运行方式：可读源；execute_code 运行同目录 check-roam-run.csx（由 make-check-run.py 生成，紧凑版，task-24 约 19K 字符）。
// 覆盖：自由区保留顶栏/单入口礼盒+标签「按Tab打开商店」/钥匙槽（隐藏摇杆/下爪）、SetRoamPrompt 文本切换、自由区开盒/全开（十连不足禁用变暗、全开一次开完仓库全部）、Tab 开关（关→打开娃娃、再按→关闭、礼盒→打开娃娃、能力强化→Tab 关闭、ESC 仍关；自由区/抓取区/通关后可用；暂停/帮助/图鉴/重开确认/gacha/开始页/大门/结算忽略）、
//       KeyBadge 默认隐藏/达标飞入/KeyIcon/布局、money<goal 隐藏与再达标、自由区暂停/恢复（暂停/帮助/图鉴/重开确认时 Tab 忽略）、抓取区切换（Tab 开关）、开始页隐藏（Tab 忽略）、
//       BeginGateOpenSequence 阻塞/忽略 ESC·Tab/不暂停不改 timeScale、ShowEscapeVictory 结算/escaped/继续收集（Tab 忽略）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.SuppressEndingAutoStartForTests = true; // 旧钥匙/大门流程回归保留；新结尾由 PresentationTour 专项验证
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var lines = new System.Collections.Generic.List<string>();
System.Func<UnityEngine.Transform, string, UnityEngine.Transform> findDeep = null;
findDeep = (root, name) =>
{
    if (root == null) return null;
    if (root.name == name) return root;
    for (int i = 0; i < root.childCount; i++) { var hit = findDeep(root.GetChild(i), name); if (hit != null) return hit; }
    return null;
};
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> findText = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<TMPro.TMP_Text>() : null; };
// 复位：若上一轮已通关/达标，先清空隔离存档；把待开启娃娃固定为 2 只（<2 补 2，>2 截到 2），保证自由区「十连不足禁用变暗 / 全开一次开完 2 只」可重复验证。
if (store.State.escaped || store.State.money >= CatchDoll.Data.CollectibleDatabase.GoalMoney) store.ResetSave();
if (store.State.dollStash.Count > 2) store.State.dollStash.RemoveRange(2, store.State.dollStash.Count - 2);
if (store.State.dollStash.Count < 2)
{
    var dolls = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
    while (store.State.dollStash.Count + dolls.Count < 2)
    {
        int idx = store.State.dollStash.Count + dolls.Count;
        dolls.Add(new CatchDoll.Data.StashedDoll { tier = idx % 2, name = idx == 0 ? "自由区验收一" : "自由区验收二" });
    }
    store.AddCaughtDolls(dolls);
}
hud.RefreshHUD();
if (hud.IsPaused) hud.ResumeGame();
if (g != null && g.IsOpen) { g.SkipPresentation(); g.Close(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (hud.IsStartScreenVisible) hud.BeginGame();
UnityEngine.Canvas.ForceUpdateCanvases();
// 公共节点/按钮查找
var canvasRt = go.transform.Find("GalleryHUDCanvas") as UnityEngine.RectTransform;
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
var top = safe != null ? safe.Find("TopHUD") : null;
var joyRt = safe != null ? safe.Find("MovementDock") as UnityEngine.RectTransform : null;
var dropRt = safe != null ? safe.Find("DropDock") as UnityEngine.RectTransform : null;
var pauseMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/PauseMenu");
var boxEntry = findDeep(go.transform, "BoxEntry")?.GetComponent<UnityEngine.UI.Button>();
var tabOpenBtn = findDeep(go.transform, "TabOpen")?.GetComponent<UnityEngine.UI.Button>();
var tabShopBtn = findDeep(go.transform, "TabShop")?.GetComponent<UnityEngine.UI.Button>();
var openTabTf = go.transform.Find("GalleryHUDCanvas/SafeArea/BoxShopModal/Sheet/SheetBody/OpenTabContent");
var shopTabTf = go.transform.Find("GalleryHUDCanvas/SafeArea/BoxShopModal/Sheet/SheetBody/ShopTabContent");
var openTen = findDeep(go.transform, "OpenTen")?.GetComponent<UnityEngine.UI.Button>();
var openOne = findDeep(go.transform, "OpenOne")?.GetComponent<UnityEngine.UI.Button>();
var openHundred = findDeep(go.transform, "OpenHundred")?.GetComponent<UnityEngine.UI.Button>();
var boxClose = findDeep(go.transform, "BoxShopClose")?.GetComponent<UnityEngine.UI.Button>();

// 10) 自由区 HUD（顶栏/入口/钥匙槽保留，隐藏摇杆/下爪）+ 自由区入口/开盒/商店/抽卡 + 1 亿钥匙飞入/KeyBadge + 大门序列/结算
hud.EnterFreeRoam();
UnityEngine.Canvas.ForceUpdateCanvases();
var roamRootTf = go.transform.Find("GalleryHUDCanvas/RoamRoot");
var entryDockTf = safe != null ? safe.Find("EntryDock") : null;
var flyTf = safe != null ? safe.Find("FlyTokens") : null;
var keyBadgeTf = safe != null ? findDeep(safe, "KeyBadge") : null;
var reticleTf = roamRootTf != null ? roamRootTf.Find("Reticle") : null;
var consolePromptTf = roamRootTf != null ? roamRootTf.Find("ConsolePrompt") : null;
bool roamChromeOk = safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && flyTf != null && flyTf.gameObject.activeInHierarchy && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy && reticleTf != null && reticleTf.gameObject.activeInHierarchy
    && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy
    && consolePromptTf != null && !consolePromptTf.gameObject.activeInHierarchy
    && !hud.IsClawMode && !hud.IsPaused && !hud.IsStartScreenVisible;
lines.Add((roamChromeOk ? "PASS" : "FAIL") + " 自由区HUD：SafeArea/TopHUD/EntryDock/FlyTokens/RoamRoot准星显示；MovementDock/DropDock隐藏、提示初始隐藏；非暂停（claw=" + hud.IsClawMode + "）");
var consolePromptTextT = consolePromptTf != null ? findText(consolePromptTf, "Text") : null;
hud.SetRoamPrompt(true); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptDefault = consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy && consolePromptTextT != null && consolePromptTextT.text == "F  接管操控台";
hud.SetRoamPrompt(true, "F  用钥匙打开大门"); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptGate = consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy && consolePromptTextT != null && consolePromptTextT.text == "F  用钥匙打开大门";
hud.SetRoamPrompt(true, null); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptBack = consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy && consolePromptTextT != null && consolePromptTextT.text == "F  接管操控台";
hud.SetRoamPrompt(false); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptHidden = consolePromptTf != null && !consolePromptTf.gameObject.activeInHierarchy;
lines.Add((promptDefault && promptGate && promptBack && promptHidden ? "PASS" : "FAIL") + " 自由区提示 SetRoamPrompt：默认/「F  用钥匙打开大门」/null回默认/隐藏（默认=" + promptDefault + " gate=" + promptGate + " 回默认=" + promptBack + " 隐藏=" + promptHidden + "）");
// 自由区点开盒（BoxEntry → 开盒 Tab）
if (boxEntry != null) boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool roamBoxOpen = boxEntry != null && hud.IsBoxShopOpen && hud.BoxShopTab == 0 && hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && !hud.IsClawMode;
if (boxClose != null) boxClose.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool roamBoxClosed = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && !hud.IsClawMode && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy;
lines.Add((roamBoxOpen && roamBoxClosed ? "PASS" : "FAIL") + " 自由区点开盒：BoxEntry 打开面板开盒 Tab、关闭后回自由区且顶栏/入口仍在、摇杆/下爪仍隐藏（打开=" + roamBoxOpen + " 关闭回自由=" + roamBoxClosed + "）");
// Tab 快捷键（自由区，开关）：关→打开「打开娃娃」Tab；再按 Tab→关闭回自由区；点礼盒→打开娃娃；切「能力强化」→Tab 关闭；ESC 仍关回自由区
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamTabOpen = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && shopTabTf != null && !shopTabTf.gameObject.activeInHierarchy
    && hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && !hud.IsClawMode;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamTabClosed = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && !hud.IsClawMode && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy;
if (boxEntry != null) boxEntry.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamBoxDolls = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy;
if (tabShopBtn != null) tabShopBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamTabWasShop = hud.BoxShopTab == 1 && shopTabTf != null && shopTabTf.gameObject.activeInHierarchy;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamTabClosedFromShop = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen;
if (boxEntry != null) boxEntry.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamTabEscClosed = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && !hud.IsClawMode && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy;
lines.Add((roamTabOpen && roamTabClosed && roamBoxDolls && roamTabWasShop && roamTabClosedFromShop && roamTabEscClosed ? "PASS" : "FAIL") + " 自由区 Tab 开关：关→打开「打开娃娃」Tab；再按→关闭回自由区；礼盒→打开娃娃、切「能力强化」→Tab 关闭；ESC 仍关回自由区（开娃娃=" + roamTabOpen + " 再按关=" + roamTabClosed + " 礼盒=" + roamBoxDolls + " 能力强化关=" + roamTabClosedFromShop + " ESC关=" + roamTabEscClosed + "）");
// 自由区开盒抽卡：仓库固定 2 只 → 十连禁用变暗、单抽/全开可用；「全开」在自由区一次开完仓库全部 2 只 → GachaStage 打开/关闭；关闭后回自由区
int stashBeforeRoamAll = store.State.dollStash.Count;
if (boxEntry != null) boxEntry.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var roamOneCg = openOne != null ? openOne.GetComponent<UnityEngine.CanvasGroup>() : null;
var roamTenCg = openTen != null ? openTen.GetComponent<UnityEngine.CanvasGroup>() : null;
var roamAllCg = openHundred != null ? openHundred.GetComponent<UnityEngine.CanvasGroup>() : null;
bool roamStateOk = openOne != null && openTen != null && openHundred != null && openOne.interactable && openHundred.interactable && !openTen.interactable
    && roamOneCg != null && roamOneCg.alpha > 0.98f && roamAllCg != null && roamAllCg.alpha > 0.98f && roamTenCg != null && roamTenCg.alpha >= 0.66f && roamTenCg.alpha <= 0.82f
    && stashBeforeRoamAll < 10;
lines.Add((roamStateOk ? "PASS" : "FAIL") + " 自由区开盒按钮：待开启=" + stashBeforeRoamAll + " → 十连禁用变暗(α=" + (roamTenCg != null ? roamTenCg.alpha.ToString("F2") : "?") + ")、单抽/全开可用（抓取区/自由区一致）");
if (openHundred != null && openHundred.interactable) openHundred.onClick.Invoke();
bool roamGachaOpened = g.IsOpen;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabIgnoredGacha = !hud.IsBoxShopOpen;
int roamCards = 0;
if (roamGachaOpened) { g.TriggerDollBurst(); roamCards = g.Cards.Count; g.SkipPresentation(); g.Close(); }
UnityEngine.Canvas.ForceUpdateCanvases();
bool roamGachaClosed = roamGachaOpened && !g.IsOpen && !hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy && !hud.IsClawMode && !hud.IsPaused;
lines.Add((roamGachaOpened && roamCards == stashBeforeRoamAll && stashBeforeRoamAll == 2 && roamGachaClosed && tabIgnoredGacha ? "PASS" : "FAIL") + " 自由区开盒抽卡：开盒Tab「全开」一次开完仓库全部（卡片=" + roamCards + "/" + stashBeforeRoamAll + "）并关闭回自由区、顶栏/入口/准星仍在；gacha 打开时 Tab 被忽略=" + tabIgnoredGacha);
// 单入口（自由区）：无 ShopEntry/ShopEntryLabel/ShopEntryLabelBg/ShopIcon；礼盒标签「按Tab打开商店」深底浅字 172×32、不溢出、不挡摇杆/下爪/KeyBadge/图标且在画布内
int roamOldShop = 0; foreach (var t in go.GetComponentsInChildren<UnityEngine.Transform>(true)) if (t.name == "ShopEntry" || t.name == "ShopEntryLabel" || t.name == "ShopEntryLabelBg" || t.name == "ShopIcon") roamOldShop++;
var rBoxLabel = safe != null ? safe.Find("EntryDock/BoxEntryLabel") : null; var rBoxLabelT = rBoxLabel != null ? rBoxLabel.GetComponent<TMPro.TMP_Text>() : null;
var rBoxBg = safe != null ? safe.Find("EntryDock/BoxEntryLabelBg") : null; var rBoxBgImg = rBoxBg != null ? rBoxBg.GetComponent<UnityEngine.UI.Image>() : null;
if (rBoxLabelT != null) rBoxLabelT.ForceMeshUpdate();
bool roamEntryOk = roamOldShop == 0 && rBoxLabelT != null && rBoxLabelT.text == "按Tab打开商店" && !rBoxLabelT.isTextOverflowing
    && rBoxBgImg != null && rBoxBgImg.rectTransform.rect.width >= 168f && rBoxBgImg.rectTransform.rect.width <= 176f && rBoxBgImg.rectTransform.rect.height >= 30f && rBoxBgImg.rectTransform.rect.height <= 34f
    && rBoxBgImg.color.r < 0.35f && rBoxBgImg.color.g < 0.30f && rBoxBgImg.color.b < 0.30f && rBoxLabelT.color.r > 0.9f && rBoxLabelT.color.g > 0.9f && rBoxLabelT.color.b > 0.85f;
bool roamEntryLayoutOk = false; string roamEntryDetail = "";
if (roamEntryOk && canvasRt != null && rBoxBg != null)
{
    var rLabelB = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, rBoxBg);
    var cb3 = canvasRt.rect;
    bool inC = cb3.xMin <= rLabelB.min.x + 0.5f && cb3.xMax >= rLabelB.max.x - 0.5f && cb3.yMin <= rLabelB.min.y + 0.5f && cb3.yMax >= rLabelB.max.y - 0.5f;
    // 命中区按入口/操控区/KeyBadge 自身 Rect 计算（不含柔光/外圈等装饰子物体）；标签宽 172 在视觉上位于礼盒下方，不与图标命中区相交。
    System.Func<UnityEngine.RectTransform, UnityEngine.Bounds> rb3 = rt =>
    {
        var cs = new UnityEngine.Vector3[4]; rt.GetWorldCorners(cs);
        for (int k = 0; k < 4; k++) cs[k] = canvasRt.InverseTransformPoint(cs[k]);
        var bnd = new UnityEngine.Bounds(cs[0], UnityEngine.Vector3.zero);
        for (int k = 1; k < 4; k++) bnd.Encapsulate(cs[k]);
        return bnd;
    };
    var jb3 = joyRt != null ? rb3(joyRt) : new UnityEngine.Bounds();
    var db3 = dropRt != null ? rb3(dropRt) : new UnityEngine.Bounds();
    var kb3 = keyBadgeTf is UnityEngine.RectTransform kbr3 ? rb3(kbr3) : new UnityEngine.Bounds();
    var eb3 = boxEntry != null && boxEntry.transform is UnityEngine.RectTransform ebr3 ? rb3(ebr3) : new UnityEngine.Bounds();
    bool clear = !rLabelB.Intersects(jb3) && !rLabelB.Intersects(db3) && !rLabelB.Intersects(kb3) && !rLabelB.Intersects(eb3);
    roamEntryLayoutOk = inC && clear;
    roamEntryDetail = " 画布内=" + inC + " 不挡摇杆/下爪/KeyBadge/图标=" + clear;
}
lines.Add((roamEntryOk && roamEntryLayoutOk ? "PASS" : "FAIL") + " 自由区单入口/标签：无 ShopEntry/购物车入口；礼盒标签「" + (rBoxLabelT != null ? rBoxLabelT.text : "?") + "」深底浅字 172×32 不溢出、在画布内且不挡图标/摇杆/下爪/KeyBadge（残留=" + roamOldShop + roamEntryDetail + "）");
// 钥匙槽结构 & 默认隐藏（当前 money 远低于 1 亿）
var keyIconTf = safe != null ? findDeep(safe, "KeyIcon") : null;
var keyIconImg = keyIconTf != null ? keyIconTf.GetComponent<UnityEngine.UI.Image>() : null;
var keyLabelT = safe != null ? findText(safe, "KeyBadgeLabel") : null;
var keyFlightLayerTf = safe != null ? findDeep(safe, "KeyFlightLayer") : null;
bool noEscapeBtn2 = findDeep(go.transform, "Escape") == null && top != null && top.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 0;
var goalIcon = findDeep(top,"GoalKey")?.GetComponent<UnityEngine.UI.Image>();
bool keyStructOk = keyBadgeTf != null && keyIconImg != null && keyIconImg.sprite == CatchDoll.UI.GachaVisualStyle.KeyIcon && goalIcon != null && goalIcon.sprite == keyIconImg.sprite && goalIcon.preserveAspect && goalIcon.sprite.name == "GateKey"
    && keyLabelT != null && keyLabelT.text == "大门钥匙" && keyFlightLayerTf != null && noEscapeBtn2 && keyBadgeTf != null && !keyBadgeTf.gameObject.activeInHierarchy && !hud.IsKeyBadgeVisible;
lines.Add((keyStructOk ? "PASS" : "FAIL") + " 钥匙槽结构：KeyBadge/KeyIcon(钥匙图标)/「大门钥匙」/KeyFlightLayer 存在；顶栏无按钮（Escape已删）；未达标默认隐藏");
// 达标飞入：money=GoalMoney → Update 启动 KeyFlightToken（含 KeyFlightKey=KeyIcon）→ SkipKeyFlightImmediate 立即显示 KeyBadge
store.State.money = CatchDoll.Data.CollectibleDatabase.GoalMoney; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
bool keyHiddenBeforeFlight = !hud.IsKeyBadgeVisible && keyBadgeTf != null && !keyBadgeTf.gameObject.activeInHierarchy;
var updMethod = typeof(CatchDoll.UI.GameHUDController).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (updMethod != null) updMethod.Invoke(hud, null);
UnityEngine.Canvas.ForceUpdateCanvases();
var keyFlightTokenTf = safe != null ? findDeep(safe, "KeyFlightToken") : null;
var keyFlightKeyTf = keyFlightTokenTf != null ? findDeep(keyFlightTokenTf, "KeyFlightKey") : null;
var keyFlightKeyImg = keyFlightKeyTf != null ? keyFlightKeyTf.GetComponent<UnityEngine.UI.Image>() : null;
bool flightStarted = keyFlightTokenTf != null && keyFlightKeyImg != null && keyFlightKeyImg.sprite == CatchDoll.UI.GachaVisualStyle.KeyIcon && !hud.IsKeyBadgeVisible && keyBadgeTf != null && !keyBadgeTf.gameObject.activeInHierarchy;
hud.SkipKeyFlightImmediate(); UnityEngine.Canvas.ForceUpdateCanvases();
bool keyShownOk = hud.IsKeyBadgeVisible && keyBadgeTf != null && keyBadgeTf.gameObject.activeInHierarchy && keyIconTf != null && keyIconTf.gameObject.activeInHierarchy && keyLabelT != null && keyLabelT.text == "大门钥匙"
    && safe != null && findDeep(safe, "KeyFlightToken") == null;
lines.Add((keyHiddenBeforeFlight && flightStarted && keyShownOk ? "PASS" : "FAIL") + " 1亿钥匙飞入：money=goal 后 Update 启动 KeyFlightToken(含 KeyFlightKey=KeyIcon)、飞行中 KeyBadge 隐藏 → SkipKeyFlightImmediate 显示 KeyBadge；未达标隐藏（前=" + keyHiddenBeforeFlight + " 飞入=" + flightStarted + " 显示=" + keyShownOk + "）");
// KeyBadge 位置：画布内、不挡摇杆/下爪/入口
if (canvasRt != null && keyBadgeTf != null && keyBadgeTf.gameObject.activeInHierarchy)
{
    var kb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, keyBadgeTf);
    var cb2 = canvasRt.rect;
    bool kbInside = cb2.xMin <= kb.min.x + 0.5f && cb2.xMax >= kb.max.x - 0.5f && cb2.yMin <= kb.min.y + 0.5f && cb2.yMax >= kb.max.y - 0.5f;
    var eb = entryDockTf != null ? UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, entryDockTf) : new UnityEngine.Bounds();
    var jb2 = joyRt != null ? UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, joyRt) : new UnityEngine.Bounds();
    var db2 = dropRt != null ? UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, dropRt) : new UnityEngine.Bounds();
    bool kbClear = entryDockTf != null && joyRt != null && dropRt != null && !kb.Intersects(eb) && !kb.Intersects(jb2) && !kb.Intersects(db2);
    lines.Add((kbInside && kbClear ? "PASS" : "FAIL") + " KeyBadge 位置：在画布内、不挡摇杆/下爪/入口（kb=" + kb.min + ".." + kb.max + " inside=" + kbInside + " clear=" + kbClear + "）");
}
else lines.Add("FAIL KeyBadge 未显示无法校验位置");
// money<goal 隐藏；再次达标可重新飞入（_keyShown 复位语义）
store.State.money = CatchDoll.Data.CollectibleDatabase.GoalMoney - 1; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
bool keyHiddenBelow = !hud.IsKeyBadgeVisible && keyBadgeTf != null && !keyBadgeTf.gameObject.activeInHierarchy;
store.State.money = CatchDoll.Data.CollectibleDatabase.GoalMoney; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
if (updMethod != null) updMethod.Invoke(hud, null);
bool flightAgain = safe != null && findDeep(safe, "KeyFlightToken") != null;
hud.SkipKeyFlightImmediate(); UnityEngine.Canvas.ForceUpdateCanvases();
bool keyShownAgain = hud.IsKeyBadgeVisible;
lines.Add((keyHiddenBelow && flightAgain && keyShownAgain ? "PASS" : "FAIL") + " 钱<1亿隐藏并可重新达标：KeyBadge 隐藏=" + keyHiddenBelow + " 再次达标飞入=" + flightAgain + " Skip后可见=" + keyShownAgain);
// 自由区暂停/恢复：ESC → 暂停隐藏 SafeArea/RoamRoot；暂停/操作说明/图鉴打开时 Tab 快捷键被忽略；恢复后 SafeArea/RoamRoot/顶栏/入口/KeyBadge 可见、摇杆/下爪仍隐藏
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamPaused = hud.IsPaused && UnityEngine.Time.timeScale == 0f && safe != null && !safe.gameObject.activeInHierarchy && roamRootTf != null && !roamRootTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && !hud.IsKeyBadgeVisible;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabPausedIgnored = !hud.IsBoxShopOpen && hud.IsPaused;
var pauseSettingsBtn = pauseMenuTf != null ? findDeep(pauseMenuTf, "PauseSettings")?.GetComponent<UnityEngine.UI.Button>() : null;
var pauseColBtn = pauseMenuTf != null ? findDeep(pauseMenuTf, "PauseCollection")?.GetComponent<UnityEngine.UI.Button>() : null;
if (pauseSettingsBtn != null) pauseSettingsBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var pauseSettingsTfR = findDeep(go.transform, "SettingsModal");
var pauseSettingsHelpBtn = pauseSettingsTfR != null ? findDeep(pauseSettingsTfR, "SettingsHelp")?.GetComponent<UnityEngine.UI.Button>() : null;
if (pauseSettingsHelpBtn != null) pauseSettingsHelpBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var helpModalTfR = findDeep(go.transform, "HelpModal");
bool pauseHelpOpen = helpModalTfR != null && helpModalTfR.gameObject.activeInHierarchy && hud.IsPaused;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabHelpIgnored = !hud.IsBoxShopOpen;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
if (pauseColBtn != null) pauseColBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var colModalTfR = findDeep(go.transform, "CollectionModal");
bool pauseColOpen = colModalTfR != null && colModalTfR.gameObject.activeInHierarchy && hud.IsPaused;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabColIgnored = !hud.IsBoxShopOpen;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool stillPausedAfterModals = hud.IsPaused && UnityEngine.Time.timeScale == 0f;
// 重开确认框（暂停菜单「重新开始」→ 先恢复游戏再弹 ResetConfirmation）：确认框打开时 Tab 被忽略；取消后回到自由区
var pauseRestartBtnR = pauseMenuTf != null ? findDeep(pauseMenuTf, "Restart")?.GetComponent<UnityEngine.UI.Button>() : null;
if (pauseRestartBtnR != null) pauseRestartBtnR.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var confirmTfR = findDeep(go.transform, "ResetConfirmation");
bool pauseConfirmOpen = confirmTfR != null && confirmTfR.gameObject.activeInHierarchy && !hud.IsPaused && UnityEngine.Time.timeScale > 0f;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabConfirmIgnored = !hud.IsBoxShopOpen && confirmTfR != null && confirmTfR.gameObject.activeInHierarchy;
var cancelBtnR = confirmTfR != null ? findDeep(confirmTfR, "Cancel")?.GetComponent<UnityEngine.UI.Button>() : null;
if (cancelBtnR != null) cancelBtnR.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool confirmCancelled = confirmTfR != null && !confirmTfR.gameObject.activeInHierarchy && !hud.IsPaused && UnityEngine.Time.timeScale > 0f;
bool roamResumed = !hud.IsPaused && UnityEngine.Time.timeScale > 0f && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy
    && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy
    && hud.IsKeyBadgeVisible && !hud.IsClawMode;
lines.Add((roamPaused && roamResumed && tabPausedIgnored && tabHelpIgnored && tabColIgnored && pauseHelpOpen && pauseColOpen && stillPausedAfterModals && pauseConfirmOpen && tabConfirmIgnored && confirmCancelled ? "PASS" : "FAIL") + " 自由区暂停/恢复：ESC 暂停隐藏 SafeArea/RoamRoot（钥匙不可见）；暂停/操作说明/图鉴/重开确认框打开时 Tab 被忽略（暂停=" + tabPausedIgnored + " 帮助=" + tabHelpIgnored + " 图鉴=" + tabColIgnored + " 确认=" + tabConfirmIgnored + "）；取消重开后恢复 SafeArea/RoamRoot/顶栏/入口/KeyBadge 可见、摇杆/下爪仍隐藏、非暂停 timeScale=" + UnityEngine.Time.timeScale);
// 切换抓取区/自由区：EnterClawMode 显示摇杆/下爪并隐藏 RoamRoot；EnterFreeRoam 反向且顶栏/入口/KeyBadge 保持；抓取区 Tab 开关（默认打开娃娃、再按关闭）
hud.EnterClawMode(); UnityEngine.Canvas.ForceUpdateCanvases();
bool clawRestored = hud.IsClawMode && safe != null && safe.gameObject.activeInHierarchy && joyRt != null && joyRt.gameObject.activeInHierarchy && dropRt != null && dropRt.gameObject.activeInHierarchy && roamRootTf != null && !roamRootTf.gameObject.activeInHierarchy && hud.IsKeyBadgeVisible && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && !hud.IsPaused;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool clawTabOpen = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && hud.IsClawMode && safe != null && safe.gameObject.activeInHierarchy && hud.IsBlockingOverlayOpen;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool clawTabClosed = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen && hud.IsClawMode && joyRt != null && joyRt.gameObject.activeInHierarchy;
hud.EnterFreeRoam(); UnityEngine.Canvas.ForceUpdateCanvases();
bool roamAgain = !hud.IsClawMode && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy && hud.IsKeyBadgeVisible;
lines.Add((clawRestored && roamAgain && clawTabOpen && clawTabClosed ? "PASS" : "FAIL") + " 切换抓取区/自由区：EnterClawMode 显示摇杆/下爪并隐藏 RoamRoot；EnterFreeRoam 反向且顶栏/入口/KeyBadge 保持；抓取区 Tab 开（「打开娃娃」）/再按关（claw=" + clawRestored + " roam=" + roamAgain + " clawTab=" + clawTabOpen + "/" + clawTabClosed + "）");
// 开始页隐藏：ShowStartScreen 隐藏 SafeArea/入口/KeyBadge/RoamRoot；BeginGame 恢复抓取区与钥匙
hud.ShowStartScreen(); UnityEngine.Canvas.ForceUpdateCanvases();
bool startHidesKey = hud.IsStartScreenVisible && safe != null && !safe.gameObject.activeInHierarchy && !hud.IsKeyBadgeVisible && entryDockTf != null && !entryDockTf.gameObject.activeInHierarchy && roamRootTf != null && !roamRootTf.gameObject.activeInHierarchy && !hud.IsPaused;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabStartIgnored = !hud.IsBoxShopOpen && hud.IsStartScreenVisible;
hud.BeginGame(); UnityEngine.Canvas.ForceUpdateCanvases();
bool beginShowsKey = !hud.IsStartScreenVisible && hud.IsClawMode && safe != null && safe.gameObject.activeInHierarchy && joyRt != null && joyRt.gameObject.activeInHierarchy && dropRt != null && dropRt.gameObject.activeInHierarchy && hud.IsKeyBadgeVisible && UnityEngine.Time.timeScale > 0f && !hud.IsPaused;
hud.EnterFreeRoam(); UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((startHidesKey && beginShowsKey && tabStartIgnored ? "PASS" : "FAIL") + " 开始页隐藏：ShowStartScreen 隐藏 SafeArea/入口/KeyBadge/RoamRoot、Tab 被忽略；BeginGame 恢复抓取区与钥匙（timeScale=" + UnityEngine.Time.timeScale + " tabStartIgnored=" + tabStartIgnored + "）");
// 大门开启序列：隐藏 RoamPrompt/EntryDock/KeyBadge、阻塞、忽略 ESC、不暂停不改 timeScale；拒绝暂停/提示/开盒/抽卡
hud.SetRoamPrompt(true, "F  用钥匙打开大门"); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptBeforeGate = consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy && consolePromptTextT != null && consolePromptTextT.text == "F  用钥匙打开大门";
float gateScale = UnityEngine.Time.timeScale;
hud.BeginGateOpenSequence(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateBlocking = hud.IsBlockingOverlayOpen && !hud.IsPaused && UnityEngine.Time.timeScale == gateScale && safe != null && safe.gameObject.activeInHierarchy && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy;
bool gateHidden = (entryDockTf == null || !entryDockTf.gameObject.activeInHierarchy) && !hud.IsKeyBadgeVisible && (consolePromptTf == null || !consolePromptTf.gameObject.activeInHierarchy);
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateTabIgnored = !hud.IsBoxShopOpen && hud.IsBlockingOverlayOpen && UnityEngine.Time.timeScale == gateScale;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateEscIgnored = hud.IsBlockingOverlayOpen && !hud.IsPaused && UnityEngine.Time.timeScale == gateScale;
hud.PauseGame(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gatePauseIgnored = !hud.IsPaused && UnityEngine.Time.timeScale == gateScale && !(pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy);
hud.SetRoamPrompt(true, "F  用钥匙打开大门"); UnityEngine.Canvas.ForceUpdateCanvases();
bool gatePromptBlocked = consolePromptTf == null || !consolePromptTf.gameObject.activeInHierarchy;
if (boxEntry != null) boxEntry.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateShopBlocked = !hud.IsBoxShopOpen;
hud.OpenGacha(1); UnityEngine.Canvas.ForceUpdateCanvases();
bool gateGachaBlocked = !g.IsOpen;
bool gateOk = promptBeforeGate && gateBlocking && gateHidden && gateEscIgnored && gatePauseIgnored && gatePromptBlocked && gateShopBlocked && gateGachaBlocked && gateTabIgnored;
lines.Add((gateOk ? "PASS" : "FAIL") + " BeginGateOpenSequence：隐藏 RoamPrompt/EntryDock/KeyBadge、阻塞、忽略 ESC/Tab、不暂停不改 timeScale；拒绝 PauseGame/SetRoamPrompt/开盒/抽卡（blocking=" + gateBlocking + " hidden=" + gateHidden + " esc=" + gateEscIgnored + " tab=" + gateTabIgnored + " pause=" + gatePauseIgnored + " prompt=" + gatePromptBlocked + " shop=" + gateShopBlocked + " gacha=" + gateGachaBlocked + "）");
// ShowEscapeVictory：结算显示、escaped、KeyBadge 隐藏、非暂停/timeScale 不变；ESC 可关；继续收集按钮可关
hud.ShowEscapeVictory(); UnityEngine.Canvas.ForceUpdateCanvases();
var victoryTf = go.transform.Find("GalleryHUDCanvas/SafeArea/VictoryModal");
var victoryTitleT = victoryTf != null ? findText(victoryTf, "Title") : null;
var victoryContinueTf = victoryTf != null ? findDeep(victoryTf, "Continue") : null;
var victoryContinueBtn = victoryContinueTf != null ? victoryContinueTf.GetComponent<UnityEngine.UI.Button>() : null;
var victoryContinueLabel = victoryContinueTf != null ? victoryContinueTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
bool victoryOpen = store.State.escaped && victoryTf != null && victoryTf.gameObject.activeInHierarchy && victoryTitleT != null && victoryTitleT.text == "成功逃离娃娃屋！" && victoryContinueBtn != null && victoryContinueLabel != null && victoryContinueLabel.text == "继续收集"
    && !hud.IsPaused && UnityEngine.Time.timeScale == gateScale && hud.IsBlockingOverlayOpen && !hud.IsKeyBadgeVisible && !(consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy);
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool victoryTabIgnored = !hud.IsBoxShopOpen && victoryTf != null && victoryTf.gameObject.activeInHierarchy;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool victoryEscClosed = victoryTf != null && !victoryTf.gameObject.activeInHierarchy && !hud.IsBlockingOverlayOpen && !hud.IsPaused && UnityEngine.Time.timeScale == gateScale && store.State.escaped && !hud.IsKeyBadgeVisible && safe != null && safe.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy;
if (victoryTf != null) victoryTf.gameObject.SetActive(true);
UnityEngine.Canvas.ForceUpdateCanvases();
if (victoryContinueBtn != null) victoryContinueBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool victoryContinueClosed = victoryTf != null && !victoryTf.gameObject.activeInHierarchy && !hud.IsBlockingOverlayOpen && !hud.IsPaused && UnityEngine.Time.timeScale == gateScale;
lines.Add((victoryOpen && victoryEscClosed && victoryContinueClosed && victoryTabIgnored ? "PASS" : "FAIL") + " ShowEscapeVictory：escaped、结算「成功逃离娃娃屋！」+「继续收集」、非暂停/timeScale不变、KeyBadge 隐藏、入口恢复；结算打开时 Tab 被忽略；ESC 可关、继续收集按钮可关（open=" + victoryOpen + " esc=" + victoryEscClosed + " continue=" + victoryContinueClosed + " tabIgnored=" + victoryTabIgnored + "）");
// 通关后自由区：escaped 后 KeyBadge 隐藏、顶栏/入口/准星仍在、摇杆/下爪仍隐藏、console 提示可再显示
bool escapedRoamOk = store.State.escaped && !hud.IsKeyBadgeVisible && safe != null && safe.gameObject.activeInHierarchy && top != null && top.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && roamRootTf != null && roamRootTf.gameObject.activeInHierarchy && joyRt != null && !joyRt.gameObject.activeInHierarchy && dropRt != null && !dropRt.gameObject.activeInHierarchy && !hud.IsClawMode && !hud.IsPaused;
hud.SetRoamPrompt(true); UnityEngine.Canvas.ForceUpdateCanvases();
bool promptAfterEscaped = consolePromptTf != null && consolePromptTf.gameObject.activeInHierarchy && consolePromptTextT != null && consolePromptTextT.text == "F  接管操控台";
hud.SetRoamPrompt(false); UnityEngine.Canvas.ForceUpdateCanvases();
// 通关后（escaped）自由区仍可用 Tab 开关（打开「打开娃娃」→再按关闭）
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabEscapedOpen = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && store.State.escaped && !hud.IsClawMode;
hud.HandleTabShortcut(); UnityEngine.Canvas.ForceUpdateCanvases();
bool tabEscapedClosed = !hud.IsBoxShopOpen && !hud.IsBlockingOverlayOpen && safe != null && safe.gameObject.activeInHierarchy && entryDockTf != null && entryDockTf.gameObject.activeInHierarchy && !hud.IsClawMode;
lines.Add((escapedRoamOk && promptAfterEscaped && tabEscapedOpen && tabEscapedClosed ? "PASS" : "FAIL") + " 通关后自由区：escaped 后 KeyBadge 隐藏、顶栏/入口/准星仍在、摇杆/下爪仍隐藏、提示可再显示；Tab 仍可开关（打开娃娃→再按关闭）（roam=" + escapedRoamOk + " prompt=" + promptAfterEscaped + " tab=" + tabEscapedOpen + "/" + tabEscapedClosed + "）");

return string.Join("\n", lines);
