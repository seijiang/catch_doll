// HUD/抽卡 UI 逻辑检查（隔离 HUD，不改正式存档）。前置：setup-100.csx。
// 覆盖：100连开卡顺序/描述/形态/诊断/文字溢出/滚到底、单开居中与完整描述、详情浮层、重复开卡与关闭不重付；
// 顶栏精简、右下角开盒/商店入口/徽标/不与摇杆下爪重叠、双Tab面板、开盒按钮进全屏舞台、入仓飞行token、
// 暂停菜单图鉴/音效/重置确认层级/关闭回暂停（timeScale 保持 0）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var lines = new System.Collections.Generic.List<string>();
UnityEngine.Canvas.ForceUpdateCanvases();

// 1) 100 连：开卡顺序、描述、形态、诊断、文字溢出
bool orderOk = g.Cards.Count == g.Batch.Count && g.Cards.Count > 0;
for (int i = 0; i < g.Cards.Count && orderOk; i++)
    if (!object.ReferenceEquals(g.Cards[i].Result, g.Batch[i])) orderOk = false;
lines.Add((orderOk ? "PASS" : "FAIL") + " 100连卡片顺序==ExecuteGachaPull开卡顺序（非价值排序）");
bool descOk = true, formOk = true;
for (int i = 0; i < g.Cards.Count; i++)
{
    var c = g.Cards[i];
    if (c.Result.item == null || string.IsNullOrEmpty(c.Result.item.desc) || c.descText == null || c.descText.text != c.Result.item.desc) descOk = false;
    if (c.formText == null || string.IsNullOrEmpty(c.formText.text)) formOk = false;
}
lines.Add((descOk ? "PASS" : "FAIL") + " 100张卡片描述与 item.desc 一致");
lines.Add((formOk ? "PASS" : "FAIL") + " 100张卡片均有形态标签");
lines.Add(g.Diagnostic());
int overflow = 0; string overflowSample = "";
foreach (var text in g.cardsPanel.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!text.gameObject.activeInHierarchy) continue;
    text.ForceMeshUpdate();
    if (text.isTextOverflowing)
    {
        overflow++;
        if (overflow <= 6) overflowSample += " [" + text.name + ":" + text.text.Substring(0, UnityEngine.Mathf.Min(12, text.text.Length)) + "]";
    }
}
lines.Add((overflow == 0 ? "PASS" : "WARN") + " 100连可见文字溢出=" + overflow + overflowSample);
if (g.cardsScrollRect != null && g.Cards.Count > 0)
{
    g.DiagnosticScrollToEnd();
    UnityEngine.Canvas.ForceUpdateCanvases();
    var last = g.Cards[g.Cards.Count - 1].transform as UnityEngine.RectTransform;
    var corners = new UnityEngine.Vector3[4]; last.GetWorldCorners(corners);
    float lastBottom = g.cardsScrollRect.viewport.InverseTransformPoint(corners[0]).y;
    float lastTop = g.cardsScrollRect.viewport.InverseTransformPoint(corners[2]).y;
    var view = g.cardsScrollRect.viewport.rect;
    bool visible = lastBottom >= view.yMin - 2 && lastTop <= view.yMax + 2;
    lines.Add((visible ? "PASS" : "FAIL") + " 百连滚到底最后一张完整可见 bottom=" + lastBottom.ToString("F1") + " top=" + lastTop.ToString("F1") + " view=" + view);
    g.cardsScrollRect.StopMovement(); g.cardsScrollRect.verticalNormalizedPosition = 1;
}

// 2) 单开：一次结算、重复打开被拒、关闭两次不重付
g.Close();
int beforeOpened = store.State.totalOpened;
bool o1 = g.OpenBatch(1);
long moneyAfterOpen = store.State.money;
bool doubleOpen = g.OpenBatch(1);
g.TriggerDollBurst();
g.SkipPresentation();
g.Close(); g.Close();
bool once = o1 && !doubleOpen && store.State.money == moneyAfterOpen && store.State.totalOpened == beforeOpened + 1;
lines.Add((once ? "PASS" : "FAIL") + " 单开一次结算/重复OpenBatch被拒/关闭两次不重付 spentOpened=" + (store.State.totalOpened - beforeOpened));
lines.Add((g.Cards.Count == 0 ? "PASS" : "FAIL") + " 关闭后旧卡片已清理");

// 3) 单开居中 + 完整描述 + 点击详情
g.OpenBatch(1); g.TriggerDollBurst(); g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
var single = g.Cards[0];
var srt = single.transform as UnityEngine.RectTransform;
var center = g.cardsScrollRect.viewport.InverseTransformPoint(srt.TransformPoint(srt.rect.center));
lines.Add((UnityEngine.Mathf.Abs(center.y) < 1f ? "PASS" : "FAIL") + " 单开卡在视口垂直居中 偏移=" + center.y.ToString("F2"));
lines.Add((single.descText != null && single.descText.text == single.Result.item.desc ? "PASS" : "FAIL") + " 单开卡描述完整=" + single.descText.text.Length + "字");
if (single.onDetailsRequested != null) single.onDetailsRequested(single);
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
lines.Add((detail != null ? "PASS" : "FAIL") + " 点击已翻开卡片打开详情浮层");
if (detail != null)
{
    var close = detail.GetComponentInChildren<UnityEngine.UI.Button>();
    lines.Add((close != null ? "PASS" : "FAIL") + " 详情有关闭按钮");
    if (close != null) close.onClick.Invoke();
    lines.Add((UnityEngine.GameObject.Find("CardDetailOverlay") == null ? "PASS" : "FAIL") + " 详情关闭后收起");
}
g.Close();
UnityEngine.Canvas.ForceUpdateCanvases();

// 4) 新 HUD：顶栏精简 + 右下角入口徽标 + 不与摇杆/下爪重叠
var canvasRt = go.transform.Find("GalleryHUDCanvas") as UnityEngine.RectTransform;
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
var top = go.transform.Find("GalleryHUDCanvas/SafeArea/TopHUD");
var badTop = new System.Collections.Generic.List<string>();
if (top != null)
    foreach (var b in top.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        if (b.name == "Camera" || b.name == "Shop" || b.name == "Collection" || b.name == "Sound") badTop.Add(b.name);
lines.Add((top != null && badTop.Count == 0 ? "PASS" : "FAIL") + " 顶栏已移除全景/商店/图鉴/音效按钮" + (badTop.Count > 0 ? " 残留:" + string.Join(",", badTop) : ""));
var dockRt = safe != null ? safe.Find("BoxShopDock") as UnityEngine.RectTransform : null;
var dropRt = safe != null ? safe.Find("DropDock") as UnityEngine.RectTransform : null;
var joyRt = safe != null ? safe.Find("MovementDock") as UnityEngine.RectTransform : null;
if (canvasRt != null && dockRt != null && dropRt != null && joyRt != null)
{
    var db = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, dockRt);
    var sb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, dropRt);
    var jb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, joyRt);
    bool overlap = db.Intersects(sb) || db.Intersects(jb);
    var cb = canvasRt.rect;
    bool inside = cb.xMin <= db.min.x + 0.5f && cb.xMax >= db.max.x - 0.5f && cb.yMin <= db.min.y + 0.5f && cb.yMax >= db.max.y - 0.5f;
    lines.Add((!overlap && inside ? "PASS" : "FAIL") + " 右下角入口不挡摇杆/下爪且在画布内 dock=" + db.min + ".." + db.max + " canvas=" + cb);
}
else lines.Add("FAIL 未找到 BoxShopDock/DropDock/MovementDock");
UnityEngine.UI.Button entry = null, tabOpen = null, tabShop = null, openTen = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "BoxShopEntry") entry = b;
    if (b.name == "TabOpen") tabOpen = b;
    if (b.name == "TabShop") tabShop = b;
    if (b.name == "OpenTen") openTen = b;
}
var badgeTf = safe != null ? safe.Find("BoxShopDock/BoxShopEntry/EntryBadge/EntryBadgeText") : null;
var badgeText = badgeTf != null ? badgeTf.GetComponent<TMPro.TMP_Text>() : null;
int pendingNow = store.State.dollStash.Count;
lines.Add((entry != null && badgeText != null && badgeText.text == pendingNow.ToString() ? "PASS" : "FAIL") + " 入口徽标==待开启数(" + pendingNow + ") 徽标=" + (badgeText != null ? badgeText.text : "<null>"));

// 5) 双 Tab 面板：入口→开盒 Tab→商店 Tab→开盒 Tab
if (entry != null) entry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var openTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/OpenTabContent") : null;
var shopTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/ShopTabContent") : null;
bool opened = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && shopTabTf != null && !shopTabTf.gameObject.activeInHierarchy;
lines.Add((opened ? "PASS" : "FAIL") + " 入口点开双Tab面板默认「开盒」Tab（打开=" + hud.IsBoxShopOpen + " tab=" + hud.BoxShopTab + "）");
if (hud.IsBoxShopOpen && tabShop != null) tabShop.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((hud.IsBoxShopOpen && hud.BoxShopTab == 1 && shopTabTf != null && shopTabTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " 切到「商店」Tab（复用强化商店）");
lines.Add(hud.Diagnostic());
if (hud.IsBoxShopOpen && tabOpen != null) tabOpen.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();

// 6) 开盒 Tab 的「十连」按钮：面板收起 → 打开全屏抽卡舞台
int stashBeforeTen = store.State.dollStash.Count;
if (openTen != null && openTen.interactable) openTen.onClick.Invoke();
bool stageOpened = g.IsOpen;
int cardsAfterTen = 0;
if (stageOpened) { g.TriggerDollBurst(); cardsAfterTen = g.Cards.Count; g.SkipPresentation(); g.Close(); }
lines.Add((stageOpened && !hud.IsBoxShopOpen && cardsAfterTen == UnityEngine.Mathf.Min(10, stashBeforeTen) ? "PASS" : "FAIL") + " 开盒Tab十连：面板收起并打开全屏抽卡舞台 卡片=" + cardsAfterTen + " 面板=" + hud.IsBoxShopOpen);
UnityEngine.Canvas.ForceUpdateCanvases();

// 7) 入仓：反射触发 OnDollsCollected → token 生成 + 徽标更新 + 脉冲
int stashBeforeTokens = store.State.dollStash.Count;
var collect = typeof(CatchDoll.UI.GameHUDController).GetMethod("OnDollsCollected", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (collect != null)
{
    var dolls = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
    dolls.Add(new CatchDoll.Data.StashedDoll { tier = 0, name = "飞入验收一" });
    dolls.Add(new CatchDoll.Data.StashedDoll { tier = 1, name = "飞入验收二" });
    collect.Invoke(hud, new object[] { dolls });
}
int stashAfterTokens = store.State.dollStash.Count;
float pulse = (float)typeof(CatchDoll.UI.GameHUDController).GetField("_entryPulse", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
lines.Add((collect != null && stashAfterTokens == stashBeforeTokens + 2 && hud.PendingTokenCount > 0 && pulse > 0f && badgeText != null && badgeText.text == stashAfterTokens.ToString() ? "PASS" : "FAIL") + " 入仓触发：token在飞=" + hud.PendingTokenCount + " 徽标=" + (badgeText != null ? badgeText.text : "<null>") + " 脉冲=" + pulse.ToString("F2"));

// 8) 暂停菜单：图鉴/音效；图鉴从暂停打开并关闭回暂停，timeScale 保持 0；重置确认在最上层
hud.PauseGame();
bool pausedOk = hud.IsPaused && UnityEngine.Time.timeScale == 0f;
var pauseMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/PauseMenu");
UnityEngine.UI.Button pauseCollection = null, pauseSound = null, pauseResume = null;
if (pauseMenuTf != null)
    foreach (var b in pauseMenuTf.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    {
        if (b.name == "PauseCollection") pauseCollection = b;
        if (b.name == "PauseSound") pauseSound = b;
        if (b.name == "Resume") pauseResume = b;
    }
lines.Add((pausedOk && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && pauseCollection != null && pauseSound != null ? "PASS" : "FAIL") + " 暂停菜单含图鉴/音效（timeScale=" + UnityEngine.Time.timeScale + "）");
var colModalTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/CollectionModal");
if (pauseCollection != null) pauseCollection.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool colOpenPaused = hud.IsPaused && UnityEngine.Time.timeScale == 0f && colModalTf != null && colModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
lines.Add((colOpenPaused ? "PASS" : "FAIL") + " 暂停中打开图鉴：图鉴盖在暂停菜单上且 timeScale 仍为 0");
UnityEngine.UI.Button colReset = null, colClose = null;
if (colModalTf != null)
    foreach (var b in colModalTf.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    {
        if (b.name == "Reset") colReset = b;
        if (b.name == "Close") colClose = b;
    }
if (colReset != null) colReset.onClick.Invoke();
var confirmTf = go.transform.Find("GalleryHUDCanvas/TopOverlay/ResetConfirmation");
bool confirmShown = confirmTf != null && confirmTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
UnityEngine.UI.Button cancelBtn = null;
if (confirmTf != null) foreach (var b in confirmTf.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Cancel") cancelBtn = b;
if (cancelBtn != null) cancelBtn.onClick.Invoke();
bool cancelKept = confirmTf != null && !confirmTf.gameObject.activeInHierarchy && colModalTf != null && colModalTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
lines.Add((confirmShown && cancelKept && colReset != null && cancelBtn != null ? "PASS" : "FAIL") + " 图鉴内重置确认在最上层可见、取消后回图鉴且暂停保持");
if (colClose != null) colClose.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool closedToPause = colModalTf != null && !colModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
lines.Add((closedToPause ? "PASS" : "FAIL") + " 关闭图鉴后回到暂停菜单（timeScale 仍为 0）");
bool mutedBefore = CatchDoll.Audio.ProceduralAudioEngine.Instance != null && CatchDoll.Audio.ProceduralAudioEngine.Instance.IsMuted;
if (pauseSound != null) pauseSound.onClick.Invoke();
bool mutedAfter = CatchDoll.Audio.ProceduralAudioEngine.Instance != null && CatchDoll.Audio.ProceduralAudioEngine.Instance.IsMuted;
if (pauseSound != null) pauseSound.onClick.Invoke();
lines.Add((CatchDoll.Audio.ProceduralAudioEngine.Instance == null || mutedAfter != mutedBefore ? "PASS" : "FAIL") + " 暂停菜单音效按钮可切换静音");
if (pauseResume != null) pauseResume.onClick.Invoke();
lines.Add((!hud.IsPaused && UnityEngine.Time.timeScale > 0f && pauseMenuTf != null && !pauseMenuTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " 继续游戏恢复：paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale);
return string.Join("\n", lines);
