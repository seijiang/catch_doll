// HUD/抽卡 UI 逻辑检查（隔离 HUD，不改正式存档）。前置：setup-100.csx。
// 覆盖：奶油草莓改版 —— 100连开卡顺序/描述隐藏但数据完整/形态/无统计条/无NEW/文字溢出/滚到底；
// 单开居中+完整描述；详情浮层只留右上角关闭（无空白关闭/无提示）；顶栏精简（无副题/旧按钮）；
// 右下角双入口 BoxEntry/ShopEntry 标签/徽标/互不重叠且不挡摇杆下爪；两入口各开共享双Tab并定位对应Tab；
// 商店精简（名称/等级/效果/价格；道具无Tag无长描述）；开盒Tab十连进全屏舞台；入仓 token/徽标/脉冲；
// 暂停菜单：音效 0–100 滑条置顶（默认80/标签/0静音/无PauseSound）+ 图鉴/操作说明一行；操作说明开/关/ESC 回暂停；
// 暂停菜单图鉴（无重新开始按钮）、图鉴详情只留关闭、关闭回暂停（timeScale 保持 0）、重开确认框最上层、继续恢复。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var lines = new System.Collections.Generic.List<string>();
System.Func<UnityEngine.Transform, string, UnityEngine.Transform> findDeep = null;
findDeep = (root, name) =>
{
    for (int i = 0; i < root.childCount; i++)
    {
        var c = root.GetChild(i);
        if (c.name == name) return c;
        var d = findDeep(c, name);
        if (d != null) return d;
    }
    return null;
};
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> findText = null;
findText = (root, name) =>
{
    var t = findDeep(root, name);
    return t != null ? t.GetComponent<TMPro.TMP_Text>() : null;
};
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> btnLabel = null;
btnLabel = (root, name) =>
{
    var b = findDeep(root, name);
    return b != null ? b.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
};
System.Func<TMPro.TMP_Text, bool> isBoldNum = t => t != null && (t.fontStyle & TMPro.FontStyles.Bold) != 0 && t.font != CatchDoll.UI.ArcadeFonts.Display;
System.Func<TMPro.TMP_Text, bool> isKuaiLe = t => t != null && t.font == CatchDoll.UI.ArcadeFonts.Display;
UnityEngine.Canvas.ForceUpdateCanvases();

// 1) 100 连：开卡顺序、描述数据、形态、精简后卡面、无统计条/NEW、诊断、文字溢出、滚到底
bool orderOk = g.Cards.Count == g.Batch.Count && g.Cards.Count > 0;
for (int i = 0; i < g.Cards.Count && orderOk; i++)
    if (!object.ReferenceEquals(g.Cards[i].Result, g.Batch[i])) orderOk = false;
lines.Add((orderOk ? "PASS" : "FAIL") + " 100连卡片顺序==ExecuteGachaPull开卡顺序（非价值排序）");
bool descOk = true, formOk = true, compactOk = true; string compactBad = "";
for (int i = 0; i < g.Cards.Count; i++)
{
    var c = g.Cards[i];
    if (c.Result.item == null || string.IsNullOrEmpty(c.Result.item.desc) || c.descText == null || c.descText.text != c.Result.item.desc) descOk = false;
    if (c.formText == null || string.IsNullOrEmpty(c.formText.text)) formOk = false;
    bool ok = c.descText != null && !c.descText.gameObject.activeSelf
        && c.conditionText != null && !c.conditionText.gameObject.activeSelf
        && c.newTagRoot == null
        && c.nameText != null && c.nameText.gameObject.activeSelf && !string.IsNullOrEmpty(c.nameText.text) && c.nameText.text == c.Result.item.name
        && c.priceText != null && c.priceText.gameObject.activeSelf && !string.IsNullOrEmpty(c.priceText.text)
        && c.rarityText != null && c.rarityText.gameObject.activeSelf && c.rarityText.text.Contains("★") && c.rarityText.text.Length <= 8
        && c.formText != null && c.formText.gameObject.activeSelf && !string.IsNullOrEmpty(c.formText.text);
    if (!ok) { compactOk = false; if (compactBad.Length < 60) compactBad += " [#" + i + " " + (c.nameText != null ? c.nameText.text : "?") + "]"; }
}
lines.Add((descOk ? "PASS" : "FAIL") + " 100张卡片描述数据与 item.desc 一致（隐藏但可进详情）");
lines.Add((formOk ? "PASS" : "FAIL") + " 100张卡片均有形态标签");
lines.Add((compactOk ? "PASS" : "FAIL") + " 十连/百连卡面只留 星级/形态/名称/价格（描述与品相隐藏、无NEW标签）" + compactBad);
float minPillR = 999f, minPillF = 999f, minCardName = 999f;
foreach (var c in g.Cards) { minPillR = UnityEngine.Mathf.Min(minPillR, c.rarityText.fontSizeMax); minPillF = UnityEngine.Mathf.Min(minPillF, c.formText.fontSizeMax); minCardName = UnityEngine.Mathf.Min(minCardName, c.nameText.fontSizeMax); }
lines.Add((minPillR >= 16f && minPillF >= 15f && minCardName >= 25f ? "PASS" : "FAIL") + " 100连药丸/名称字号：星级≥16 形态≥15 名称≥25（实测 " + minPillR.ToString("F1") + "/" + minPillF.ToString("F1") + "/" + minCardName.ToString("F1") + "）");
bool gachaNumOk = true;
foreach (var c in g.Cards) if (!isBoldNum(c.priceText) || !isKuaiLe(c.nameText)) gachaNumOk = false;
if (!isBoldNum(g.totalMoneyText) || !isBoldNum(g.critBadgeText) || !isBoldNum(g.bannerTitleText) || !isBoldNum(g.burstBadgeText) || !isBoldNum(g.scrollProgressText) || !isBoldNum(g.btnOpenAgainCount) || string.IsNullOrEmpty(g.btnOpenAgainCount.text)) gachaNumOk = false;
lines.Add((gachaNumOk ? "PASS" : "FAIL") + " 抽卡金额/计数 Noto 粗体：卡片价/总额/整批加价/横幅/拆封数/可见范围/再拆数量（" + (g.btnOpenAgainCount != null ? g.btnOpenAgainCount.text : "?") + "）；卡片名称仍快乐体");
bool noCounts = g.summaryCountsText == null && findDeep(g.cardsPanel.transform, "Counts") == null;
lines.Add((noCounts ? "PASS" : "FAIL") + " 抽卡顶部无稀有度统计条（无 summaryCountsText / Counts 节点）");
bool displayFont = CatchDoll.UI.ArcadeFonts.Display != null;
lines.Add((displayFont ? "PASS" : "FAIL") + " 展示字体站酷快乐体已加载" + (displayFont && g.Cards.Count > 0 && g.Cards[0].nameText.font == CatchDoll.UI.ArcadeFonts.Display ? "（卡片名称用 KuaiLe）" : "（卡片名称字体未对齐）"));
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

// 3) 单开居中 + 完整描述 + 详情只留右上角关闭（无空白关闭/无提示）
g.OpenBatch(1); g.TriggerDollBurst(); g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
var single = g.Cards[0];
var srt = single.transform as UnityEngine.RectTransform;
var center = g.cardsScrollRect.viewport.InverseTransformPoint(srt.TransformPoint(srt.rect.center));
lines.Add((UnityEngine.Mathf.Abs(center.y) < 1f ? "PASS" : "FAIL") + " 单开卡在视口垂直居中 偏移=" + center.y.ToString("F2"));
bool singleFull = single.descText != null && single.descText.gameObject.activeSelf && single.descText.text == single.Result.item.desc
    && single.conditionText != null && single.conditionText.gameObject.activeSelf;
lines.Add((singleFull ? "PASS" : "FAIL") + " 单开卡保留完整描述与品相=" + single.descText.text.Length + "字");
var lateMethod = typeof(CatchDoll.UI.HoloCardItem).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (lateMethod != null) lateMethod.Invoke(single, null);
float sR = single.rarityText.fontSizeMax, sF = single.formText.fontSizeMax, sN = single.nameText.fontSizeMax, sP = single.priceText.fontSizeMax;
bool singleFontOk = sR >= 20f && sF >= 18f && sN >= 36f && sP >= 42f && single.descText.fontSizeMax >= 18f && single.descText.fontSizeMin >= 14f && single.conditionText.fontSizeMax >= 16f;
lines.Add((singleFontOk ? "PASS" : "FAIL") + " 单开字号：星级/形态/名/价/描述 " + sR.ToString("F1") + "/" + sF.ToString("F1") + "/" + sN.ToString("F1") + "/" + sP.ToString("F1") + "/" + single.descText.fontSizeMax.ToString("F1") + "（min " + single.descText.fontSizeMin.ToString("F1") + "）");
if (single.onDetailsRequested != null) single.onDetailsRequested(single);
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
lines.Add((detail != null ? "PASS" : "FAIL") + " 点击已翻开卡片打开详情浮层");
if (detail != null)
{
    var dbtns = detail.GetComponentsInChildren<UnityEngine.UI.Button>(true);
    string btnNames = ""; UnityEngine.UI.Button close = null;
    foreach (var b in dbtns) { btnNames += b.name + ","; if (b.name == "Close") close = b; }
    bool onlyClose = dbtns.Length == 1 && close != null;
    var dimmerTf = findDeep(detail.transform, "Dimmer"); var sheetTf = findDeep(detail.transform, "Sheet");
    bool noBlankClose = (dimmerTf == null || dimmerTf.GetComponent<UnityEngine.UI.Button>() == null) && (sheetTf == null || sheetTf.GetComponent<UnityEngine.UI.Button>() == null);
    bool noHint = findDeep(detail.transform, "Hint") == null;
    lines.Add((onlyClose && noBlankClose && noHint ? "PASS" : "FAIL") + " 详情只保留关闭按钮（buttons=" + btnNames + " 空白无按钮=" + noBlankClose + " 无提示=" + noHint + "）");
    bool topRight = false;
    if (close != null)
    {
        var crt = close.transform as UnityEngine.RectTransform;
        topRight = crt != null && crt.anchorMin.x >= 0.7f && crt.anchorMin.y >= 0.85f;
    }
    lines.Add((topRight ? "PASS" : "FAIL") + " 详情关闭按钮位于面板右上角");
    var dCloseLabel = close != null ? close.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
    var dDesc = findText(detail.transform, "Description"); var dPrice = findText(detail.transform, "Price");
    var dRarity = findText(detail.transform, "Rarity"); var dForm = findText(detail.transform, "FormLabel"); var dMeta = findText(detail.transform, "Meta");
    bool detailFontOk = dCloseLabel != null && dCloseLabel.fontSizeMax >= 18f && isKuaiLe(dCloseLabel) && dDesc != null && dDesc.fontSizeMax >= 20f && dDesc.fontSizeMin >= 15f
        && dPrice != null && dPrice.fontSizeMax >= 30f && isBoldNum(dPrice) && dRarity != null && dRarity.fontSizeMax >= 18f && dForm != null && dForm.fontSizeMax >= 17f && dMeta != null && dMeta.fontSizeMax >= 17f;
    lines.Add((detailFontOk ? "PASS" : "FAIL") + " 详情字号/字体：关闭快乐体、成交价 Noto 粗体；关闭/描述/价格/星级/形态/品相 ≥18/20/30/18/17/17（实测 " + (dCloseLabel != null ? dCloseLabel.fontSizeMax.ToString("F0") : "?") + "/" + (dDesc != null ? dDesc.fontSizeMax.ToString("F0") + "(min" + dDesc.fontSizeMin.ToString("F0") + ")" : "?") + "/" + (dPrice != null ? dPrice.fontSizeMax.ToString("F0") : "?") + "/" + (dRarity != null ? dRarity.fontSizeMax.ToString("F0") : "?") + "/" + (dForm != null ? dForm.fontSizeMax.ToString("F0") : "?") + "/" + (dMeta != null ? dMeta.fontSizeMax.ToString("F0") : "?") + "）");
    if (close != null) close.onClick.Invoke();
    lines.Add((UnityEngine.GameObject.Find("CardDetailOverlay") == null ? "PASS" : "FAIL") + " 详情关闭后收起");
}
g.Close();
UnityEngine.Canvas.ForceUpdateCanvases();

// 4) 新 HUD：顶栏精简 + 无旧品牌小字 + 双入口标签/徽标/边界
var canvasRt = go.transform.Find("GalleryHUDCanvas") as UnityEngine.RectTransform;
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
var top = go.transform.Find("GalleryHUDCanvas/SafeArea/TopHUD");
var badTop = new System.Collections.Generic.List<string>();
int topBtnCount = 0;
if (top != null)
    foreach (var b in top.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    {
        topBtnCount++;
        if (b.name != "Escape") badTop.Add(b.name);
    }
bool noTagline = top != null && top.Find("TopTagline") == null;
lines.Add((top != null && badTop.Count == 0 && noTagline && topBtnCount <= 1 ? "PASS" : "FAIL") + " 顶栏仅品牌/资金/目标（无副题与全景/商店/图鉴/音效按钮）" + (badTop.Count > 0 ? " 残留:" + string.Join(",", badTop) : ""));
int oldBrand = 0; string oldBrandWhere = "";
foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(true))
    if ((t.text ?? "").Contains("午夜玻璃珍品店")) { oldBrand++; if (oldBrandWhere.Length < 40) oldBrandWhere += " " + t.name; }
lines.Add((oldBrand == 0 ? "PASS" : "FAIL") + " 全 HUD 无「午夜玻璃珍品店」小字/副题" + oldBrandWhere);
var boxRt = safe != null ? safe.Find("EntryDock/BoxEntry") as UnityEngine.RectTransform : null;
var shopRt = safe != null ? safe.Find("EntryDock/ShopEntry") as UnityEngine.RectTransform : null;
var dropRt = safe != null ? safe.Find("DropDock") as UnityEngine.RectTransform : null;
var joyRt = safe != null ? safe.Find("MovementDock") as UnityEngine.RectTransform : null;
if (canvasRt != null && boxRt != null && shopRt != null && dropRt != null && joyRt != null)
{
    var bb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, boxRt);
    var sb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, shopRt);
    var db = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, dropRt);
    var jb = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRt, joyRt);
    bool overlap = bb.Intersects(sb) || bb.Intersects(db) || bb.Intersects(jb) || sb.Intersects(db) || sb.Intersects(jb);
    var cb = canvasRt.rect;
    bool inside = cb.xMin <= bb.min.x + 0.5f && cb.xMax >= bb.max.x - 0.5f && cb.yMin <= bb.min.y + 0.5f && cb.yMax >= bb.max.y - 0.5f
        && cb.xMin <= sb.min.x + 0.5f && cb.xMax >= sb.max.x - 0.5f && cb.yMin <= sb.min.y + 0.5f && cb.yMax >= sb.max.y - 0.5f;
    lines.Add((!overlap && inside ? "PASS" : "FAIL") + " 双入口互不重叠、不挡摇杆/下爪且在画布内 box=" + bb.min + ".." + bb.max + " shop=" + sb.min + ".." + sb.max);
}
else lines.Add("FAIL 未找到 EntryDock/BoxEntry/ShopEntry/DropDock/MovementDock");
UnityEngine.UI.Button boxEntry = null, shopEntry = null, tabOpen = null, tabShop = null, openTen = null, boxClose = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "BoxEntry") boxEntry = b;
    if (b.name == "ShopEntry") shopEntry = b;
    if (b.name == "TabOpen") tabOpen = b;
    if (b.name == "TabShop") tabShop = b;
    if (b.name == "OpenTen") openTen = b;
    if (b.name == "BoxShopClose") boxClose = b;
}
var boxLabel = safe != null ? safe.Find("EntryDock/BoxEntryLabel") : null; var boxLabelText = boxLabel != null ? boxLabel.GetComponent<TMPro.TMP_Text>() : null;
var shopLabel = safe != null ? safe.Find("EntryDock/ShopEntryLabel") : null; var shopLabelText = shopLabel != null ? shopLabel.GetComponent<TMPro.TMP_Text>() : null;
var badgeTf = safe != null ? safe.Find("EntryDock/BoxEntry/BoxBadge/BoxBadgeText") : null;
var badgeText = badgeTf != null ? badgeTf.GetComponent<TMPro.TMP_Text>() : null;
int pendingNow = store.State.dollStash.Count;
bool entryOk = boxEntry != null && shopEntry != null && boxLabelText != null && shopLabelText != null && boxLabelText.text == "开盒" && shopLabelText.text == "商店" && badgeText != null && badgeText.text == pendingNow.ToString();
lines.Add((entryOk ? "PASS" : "FAIL") + " 双入口 BoxEntry(开盒)/ShopEntry(商店) 徽标==待开启数(" + pendingNow + ") 徽标=" + (badgeText != null ? badgeText.text : "<null>") + " 标签=" + (boxLabelText != null ? boxLabelText.text : "?") + "/" + (shopLabelText != null ? shopLabelText.text : "?"));
var openTabTf0 = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/OpenTabContent") : null;
var stashCountTf = openTabTf0 != null ? findDeep(openTabTf0, "StashCount") : null;
var stashEmptyTf = openTabTf0 != null ? findDeep(openTabTf0, "StashEmpty") : null;
var emptyTextTf = openTabTf0 != null ? findText(openTabTf0, "EmptyText") : null;
var kickerTf = openTabTf0 != null ? findText(openTabTf0, "StashKicker") : null;
var pityTf = openTabTf0 != null ? findText(openTabTf0, "Pity") : null;
var badgeGo = safe != null ? safe.Find("EntryDock/BoxEntry/BoxBadge") : null;
bool hasDolls = pendingNow > 0;
bool openStateOk = stashCountTf != null && stashEmptyTf != null && badgeGo != null && emptyTextTf != null && kickerTf != null && pityTf != null
    && stashCountTf.gameObject.activeSelf == hasDolls && stashEmptyTf.gameObject.activeSelf == !hasDolls && badgeGo.gameObject.activeSelf == hasDolls
    && findText(openTabTf0, "OpenHint") == null;
lines.Add((openStateOk ? "PASS" : "FAIL") + " 开盒非空态：大号数量显示/空态隐藏/徽标显示/无重复提示（待开启=" + pendingNow + "）");
bool openFontOk = kickerTf != null && kickerTf.fontSizeMax >= 16f && pityTf != null && pityTf.fontSizeMax >= 16f && emptyTextTf != null && emptyTextTf.fontSizeMax >= 18f
    && findDeep(openTabTf0, "OpenOne") != null && findDeep(openTabTf0, "OpenOne").GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 20f;
lines.Add((openFontOk ? "PASS" : "FAIL") + " 开盒字号：待开启娃娃≥16 保底≥16 空态≥18 开盒按钮≥20（实测 " + (kickerTf != null ? kickerTf.fontSizeMax.ToString("F0") : "?") + "/" + (pityTf != null ? pityTf.fontSizeMax.ToString("F0") : "?") + "/" + (emptyTextTf != null ? emptyTextTf.fontSizeMax.ToString("F0") : "?") + "）");
var controlsText = findText(go.transform, "Controls");
lines.Add((controlsText != null && controlsText.fontSizeMax >= 20f ? "PASS" : "FAIL") + " 开始页底部操作提示字号≥20（实测 " + (controlsText != null ? controlsText.fontSizeMax.ToString("F0") : "?") + "）");
var moneyT = top != null ? findText(top, "Money") : null; var goalT = top != null ? findText(top, "Goal") : null; var brandT = top != null ? findText(top, "Brand") : null;
var stashCountTextT = stashCountTf != null ? stashCountTf.GetComponent<TMPro.TMP_Text>() : null;
bool topNumOk = isBoldNum(moneyT) && isBoldNum(goalT) && isKuaiLe(brandT) && isBoldNum(badgeText) && isBoldNum(stashCountTextT) && isKuaiLe(kickerTf) && isKuaiLe(emptyTextTf);
lines.Add((topNumOk ? "PASS" : "FAIL") + " 顶栏/开盒数字：资金/目标/徽标/大号数量 Noto 粗体；品牌/待开启娃娃/空态文案仍快乐体");

// 5) 双入口定位共享双 Tab 面板 + 商店精简断言
var openTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/OpenTabContent") : null;
var shopTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/ShopTabContent") : null;
if (boxEntry != null) boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool openedBox = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && shopTabTf != null && !shopTabTf.gameObject.activeInHierarchy;
lines.Add((openedBox ? "PASS" : "FAIL") + " BoxEntry 打开共享面板并定位「开盒」Tab（打开=" + hud.IsBoxShopOpen + " tab=" + hud.BoxShopTab + "）");
if (hud.IsBoxShopOpen && tabShop != null) tabShop.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((hud.BoxShopTab == 1 && shopTabTf != null && shopTabTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " 面板内 Tab 可切换到「商店」");
bool noBrand = findDeep(safe != null ? safe.Find("BoxShopModal") : null, "BoxShopBrand") == null;
var shopContent = (UnityEngine.RectTransform)typeof(CatchDoll.UI.GameHUDController).GetField("_shopContent", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
int shopBad = 0, shopDesc = 0, itemTag = 0, upNoTag = 0, shopCells = 0, effectArrow = 0;
if (shopContent != null)
{
    foreach (UnityEngine.Transform cell in shopContent)
    {
        shopCells++;
        var title = findText(cell, "Title"); var effect = findText(cell, "Effect");
        bool purchase = findDeep(cell, "Purchase") != null; bool tag = findText(cell, "Tag") != null;
        if (title == null || effect == null || !purchase) shopBad++;
        if (findDeep(cell, "Description") != null) shopDesc++;
        if (cell.name.StartsWith("Consumable_") && tag) itemTag++;
        if (cell.name.StartsWith("Upgrade_") && !tag) upNoTag++;
        if (effect != null && effect.text.Contains("→")) effectArrow++;
    }
}
int expectedCells = CatchDoll.Data.GameStore.UpgradeDefs.Length + CatchDoll.Data.GameStore.ConsumableDefs.Length;
lines.Add((noBrand ? "PASS" : "FAIL") + " 面板顶部无「午夜玻璃珍品店」品牌小字");
lines.Add((shopCells == expectedCells && shopBad == 0 && shopDesc == 0 && itemTag == 0 && upNoTag == 0 && effectArrow > 0 ? "PASS" : "FAIL") + " 商店精简：每项仅名称/等级或道具/效果/价格（格子=" + shopCells + "/" + expectedCells + " 缺项=" + shopBad + " 长描述=" + shopDesc + " 道具Tag=" + itemTag + " 升级缺Tag=" + upNoTag + " 当前→下一级=" + effectArrow + "）");
float minShopTag = 999f, minShopEff = 999f, minShopTitle = 999f, minShopBuy = 999f;
bool allTagBold = true, allPriceBold = true, allActionKuai = true;
if (shopContent != null)
{
    foreach (UnityEngine.Transform cell in shopContent)
    {
        var tagT = findText(cell, "Tag"); var effT = findText(cell, "Effect"); var titleT = findText(cell, "Title"); var buyT = findText(cell, "Label"); var priceT = findText(cell, "Price");
        if (tagT != null) { minShopTag = UnityEngine.Mathf.Min(minShopTag, tagT.fontSizeMax); if (!isBoldNum(tagT)) allTagBold = false; }
        if (effT != null) minShopEff = UnityEngine.Mathf.Min(minShopEff, effT.fontSizeMax);
        if (titleT != null) minShopTitle = UnityEngine.Mathf.Min(minShopTitle, titleT.fontSizeMax);
        if (buyT != null) { minShopBuy = UnityEngine.Mathf.Min(minShopBuy, buyT.fontSizeMax); if (!isKuaiLe(buyT)) allActionKuai = false; }
        if (priceT == null || !isBoldNum(priceT)) allPriceBold = false;
    }
}
var shopBalTagT = findText(shopTabTf, "BalanceTag"); var shopBalT = findText(shopTabTf, "Balance");
bool shopFontOk = minShopTag >= 16f && minShopEff >= 19f && minShopTitle >= 26f && minShopBuy >= 20f
    && shopBalTagT != null && shopBalTagT.fontSizeMax >= 16f && shopBalT != null && shopBalT.fontSizeMax >= 24f;
lines.Add((shopFontOk ? "PASS" : "FAIL") + " 商店字号：等级/效果/名称/按钮/余额标签/余额 ≥16/19/26/20/16/24（实测 " + minShopTag.ToString("F0") + "/" + minShopEff.ToString("F0") + "/" + minShopTitle.ToString("F0") + "/" + minShopBuy.ToString("F0") + "/" + (shopBalTagT != null ? shopBalTagT.fontSizeMax.ToString("F0") : "?") + "/" + (shopBalT != null ? shopBalT.fontSizeMax.ToString("F0") : "?") + "）");
bool shopNumOk = isBoldNum(shopBalT) && isKuaiLe(shopBalTagT) && allTagBold && allPriceBold && allActionKuai;
lines.Add((shopNumOk ? "PASS" : "FAIL") + " 商店数字：余额/等级/价格 Noto 粗体；可用余额与升级/使用动作仍快乐体（等级粗体=" + allTagBold + " 价格粗体=" + allPriceBold + " 动作快乐体=" + allActionKuai + "）");
lines.Add(hud.Diagnostic());
if (boxClose != null) boxClose.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((!hud.IsBoxShopOpen ? "PASS" : "FAIL") + " 关闭按钮收起面板");
if (shopEntry != null) shopEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((hud.IsBoxShopOpen && hud.BoxShopTab == 1 && shopTabTf != null && shopTabTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " ShopEntry 直接打开共享面板并定位「商店」Tab（打开=" + hud.IsBoxShopOpen + " tab=" + hud.BoxShopTab + "）");
if (hud.IsBoxShopOpen && boxClose != null) boxClose.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();

// 6) 开盒 Tab 的「十连」按钮：面板收起 → 打开全屏抽卡舞台（10 张）
if (boxEntry != null) boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool reopened = hud.IsBoxShopOpen && hud.BoxShopTab == 0;
int stashBeforeTen = store.State.dollStash.Count;
if (reopened && openTen != null && openTen.interactable) openTen.onClick.Invoke();
bool stageOpened = g.IsOpen;
int cardsAfterTen = 0;
if (stageOpened) { g.TriggerDollBurst(); cardsAfterTen = g.Cards.Count; g.SkipPresentation(); g.Close(); }
lines.Add((reopened && stageOpened && !hud.IsBoxShopOpen && cardsAfterTen == UnityEngine.Mathf.Min(10, stashBeforeTen) ? "PASS" : "FAIL") + " 开盒Tab十连：面板收起并打开全屏抽卡舞台 卡片=" + cardsAfterTen + " 面板=" + hud.IsBoxShopOpen);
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
var flyLayer = safe != null ? safe.Find("FlyTokens") : null;
int flyTokens = flyLayer != null ? flyLayer.childCount : 0;
lines.Add((collect != null && stashAfterTokens == stashBeforeTokens + 2 && hud.PendingTokenCount > 0 && flyTokens > 0 && pulse > 0f && badgeText != null && badgeText.text == stashAfterTokens.ToString() ? "PASS" : "FAIL") + " 入仓触发：token在飞=" + hud.PendingTokenCount + " 层内=" + flyTokens + " 徽标=" + (badgeText != null ? badgeText.text : "<null>") + " 脉冲=" + pulse.ToString("F2"));

// 8) 暂停菜单：音效 0–100 滑条置顶（默认80/显示数值/0静音、无PauseSound）；图鉴+操作说明一行；
//    操作说明打开/关闭/ESC 回暂停 timeScale=0；图鉴保持层级；重开确认最上层；继续恢复。
hud.PauseGame();
bool pausedOk = hud.IsPaused && UnityEngine.Time.timeScale == 0f;
var pauseMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/PauseMenu");
UnityEngine.UI.Button pauseCollection = null, pauseHelp = null, pauseResume = null, pauseRestart = null;
if (pauseMenuTf != null)
    foreach (var b in pauseMenuTf.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    {
        if (b.name == "PauseCollection") pauseCollection = b;
        if (b.name == "PauseHelp") pauseHelp = b;
        if (b.name == "Resume") pauseResume = b;
        if (b.name == "Restart") pauseRestart = b;
    }
bool noPauseSound = pauseMenuTf != null && findDeep(pauseMenuTf, "PauseSound") == null;
bool noPauseKicker = pauseMenuTf != null && findDeep(pauseMenuTf, "PauseKicker") == null;
lines.Add((pausedOk && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && pauseCollection != null && pauseHelp != null && pauseResume != null && pauseRestart != null && noPauseSound && noPauseKicker ? "PASS" : "FAIL") + " 暂停菜单：图鉴/操作说明/继续/重新开始/退出，无 PauseSound 开关、无品牌小字（timeScale=" + UnityEngine.Time.timeScale + "）");
// ---------- 音效 0–100 滑条（置顶、默认80、标签同步、0静音） ----------
var engine = CatchDoll.Audio.ProceduralAudioEngine.Instance;
int origVol = engine != null ? UnityEngine.Mathf.Clamp(engine.MasterVolume, 0, 100) : 80;
var pauseSheetTf = pauseMenuTf != null ? findDeep(pauseMenuTf, "PauseSheet") : null;
var volumeLabelT = findText(pauseMenuTf, "PauseVolumeLabel");
var sliderTf = findDeep(pauseMenuTf, "PauseVolume");
var volumeSlider = sliderTf != null ? sliderTf.GetComponent<UnityEngine.UI.Slider>() : null;
bool sliderOk = volumeSlider != null && UnityEngine.Mathf.Approximately(volumeSlider.minValue, 0f) && UnityEngine.Mathf.Approximately(volumeSlider.maxValue, 100f) && volumeSlider.wholeNumbers && UnityEngine.Mathf.RoundToInt(volumeSlider.value) == origVol;
bool labelOk = volumeLabelT != null && volumeLabelT.text == $"音效 {origVol}" && isBoldNum(volumeLabelT);
bool defaultOk = CatchDoll.Audio.ProceduralAudioEngine.DefaultMasterVolume == 80;
lines.Add((sliderOk && labelOk && defaultOk ? "PASS" : "FAIL") + " 音效滑条：min=0/max=100/整数/当前值=" + (volumeSlider != null ? volumeSlider.value.ToString("F0") : "?") + "（引擎值=" + origVol + "，默认常量=" + CatchDoll.Audio.ProceduralAudioEngine.DefaultMasterVolume + "）/标签「" + (volumeLabelT != null ? volumeLabelT.text : "?") + "」Noto粗体" + (engine == null ? "（引擎缺失仅校验UI）" : ""));
// 面板排布：标题→音效标签→滑条→继续→[图鉴][操作说明]→重新开始→退出；全在面板内、相邻不重叠、无文字溢出。
if (pauseSheetTf != null && volumeLabelT != null && sliderTf != null && pauseCollection != null && pauseHelp != null)
{
    System.Func<UnityEngine.Transform, UnityEngine.Bounds> bnd = t => UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(pauseSheetTf, t);
    var titleTf = findDeep(pauseMenuTf, "Title"); var resumeTf = findDeep(pauseMenuTf, "Resume");
    var restartTf = findDeep(pauseMenuTf, "Restart"); var quitTf = findDeep(pauseMenuTf, "Quit");
    var srect = ((UnityEngine.RectTransform)pauseSheetTf).rect;
    var titleB = bnd(titleTf); var labelB = bnd(volumeLabelT.transform); var sliderB = bnd(sliderTf); var resumeB = bnd(resumeTf);
    var pcB = bnd(pauseCollection.transform); var phB = bnd(pauseHelp.transform); var restartB = bnd(restartTf); var quitB = bnd(quitTf);
    UnityEngine.Bounds[] allB = { titleB, labelB, sliderB, resumeB, pcB, phB, restartB, quitB };
    bool insideAll = true;
    foreach (var b in allB) if (b.min.x < srect.xMin - 1f || b.max.x > srect.xMax + 1f || b.min.y < srect.yMin - 1f || b.max.y > srect.yMax + 1f) insideAll = false;
    bool overlap = titleB.Intersects(labelB) || labelB.Intersects(sliderB) || sliderB.Intersects(resumeB) || resumeB.Intersects(pcB) || resumeB.Intersects(phB) || pcB.Intersects(phB)
        || pcB.Intersects(restartB) || phB.Intersects(restartB) || restartB.Intersects(quitB);
    bool pauseOrderOk = titleB.min.y >= labelB.max.y - 0.5f && labelB.min.y >= sliderB.max.y - 0.5f && sliderB.min.y >= resumeB.max.y - 0.5f
        && resumeB.min.y >= UnityEngine.Mathf.Min(pcB.min.y, phB.min.y) - 0.5f && UnityEngine.Mathf.Min(pcB.min.y, phB.min.y) >= restartB.max.y - 0.5f && restartB.min.y >= quitB.max.y - 0.5f;
    int pauseOverflow = 0;
    foreach (var tx in pauseMenuTf.GetComponentsInChildren<TMPro.TMP_Text>(true)) { if (!tx.gameObject.activeInHierarchy) continue; tx.ForceMeshUpdate(); if (tx.isTextOverflowing) pauseOverflow++; }
    lines.Add((insideAll && !overlap && pauseOrderOk && pauseOverflow == 0 ? "PASS" : "FAIL") + " 暂停面板排布：标题→音效标签→滑条→继续→[图鉴][操作说明]→重新开始→退出，全在面板内/不重叠/无文字溢出（inside=" + insideAll + " overlap=" + overlap + " order=" + pauseOrderOk + " overflow=" + pauseOverflow + "）");
}
// 音量滑条联动引擎：滑到 35 → 35；滑到 0 → 静音；直接 SetMasterVolume(35) 生效；恢复原值。
bool volInteraction = true; string volDetail = "";
if (volumeSlider != null)
{
    volumeSlider.value = 35f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool at35 = UnityEngine.Mathf.RoundToInt(volumeSlider.value) == 35 && volumeLabelT != null && volumeLabelT.text == "音效 35" && (engine == null || (engine.MasterVolume == 35 && !engine.IsMuted));
    volumeSlider.value = 0f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool at0 = UnityEngine.Mathf.RoundToInt(volumeSlider.value) == 0 && volumeLabelT != null && volumeLabelT.text == "音效 0" && (engine == null || (engine.MasterVolume == 0 && engine.IsMuted));
    bool directOk = true;
    if (engine != null) { engine.SetMasterVolume(35); directOk = engine.MasterVolume == 35; engine.SetMasterVolume(origVol); }
    if (UnityEngine.Mathf.Abs(volumeSlider.value - origVol) < 0.01f) volumeSlider.value = origVol > 0 ? origVol - 1f : 1f;
    volumeSlider.value = origVol; UnityEngine.Canvas.ForceUpdateCanvases();
    bool restored = UnityEngine.Mathf.RoundToInt(volumeSlider.value) == origVol && volumeLabelT != null && volumeLabelT.text == $"音效 {origVol}" && (engine == null || engine.MasterVolume == origVol);
    volInteraction = at35 && at0 && directOk && restored;
    volDetail = "35→" + at35 + " 0→" + at0 + " 直接SetMasterVolume(35)=" + directOk + " 恢复=" + restored + "（原值=" + origVol + "）";
}
lines.Add((volInteraction ? "PASS" : "FAIL") + " 音量滑条联动：35 更新标签并写引擎、0=静音、SetMasterVolume(35)生效、恢复原值 " + volDetail);
// 操作说明：打开盖在暂停上、timeScale=0、文案含全部操作且字号≥18 → ESC/HandleEscape 先关帮助回暂停 → 关闭按钮回暂停 → 层级。
var helpModalTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/HelpModal");
if (pauseHelp != null) pauseHelp.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool helpOpen = helpModalTf != null && helpModalTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
lines.Add((helpOpen ? "PASS" : "FAIL") + " 操作说明打开：盖在暂停菜单上、暂停保持 timeScale=" + UnityEngine.Time.timeScale);
string helpAll = ""; float minHelpFont = 999f; int helpTexts = 0; bool helpOverflow = false;
UnityEngine.UI.Button helpClose = null;
if (helpModalTf != null)
{
    foreach (var tx in helpModalTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
    {
        if (!tx.gameObject.activeInHierarchy) continue;
        helpTexts++; helpAll += tx.text + "\n"; minHelpFont = UnityEngine.Mathf.Min(minHelpFont, tx.fontSizeMax);
        tx.ForceMeshUpdate(); if (tx.isTextOverflowing) helpOverflow = true;
    }
    foreach (var b in helpModalTf.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Close") helpClose = b;
}
string[] helpKw = { "WASD", "鼠标", "F", "接管", "退出", "摇杆", "空格", "下爪", "停止", "C", "视角", "拖拽", "滚轮", "ESC", "暂停", "开盒", "商店", "图鉴", "待开启" };
string helpMissing = "";
foreach (var kw in helpKw) if (!helpAll.Contains(kw)) helpMissing += " " + kw;
bool helpContentOk = helpOpen && helpMissing.Length == 0 && minHelpFont >= 18f && !helpOverflow && helpClose != null;
lines.Add((helpContentOk ? "PASS" : "FAIL") + " 操作说明内容/字号：文本=" + helpTexts + " 最小字号=" + (helpTexts > 0 ? minHelpFont.ToString("F0") : "?") + " 溢出=" + helpOverflow + " 缺关键词=" + (helpMissing.Length > 0 ? helpMissing : "无"));
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool escHelpClosed = helpModalTf != null && !helpModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
lines.Add((escHelpClosed ? "PASS" : "FAIL") + " ESC/HandleEscape 先关操作说明回暂停（paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + "）");
if (pauseHelp != null) pauseHelp.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool helpReopened = helpModalTf != null && helpModalTf.gameObject.activeInHierarchy;
if (helpClose != null) helpClose.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool helpClosedByButton = helpModalTf != null && !helpModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
lines.Add((helpReopened && helpClose != null && helpClosedByButton ? "PASS" : "FAIL") + " 操作说明「关闭」按钮收起并回到暂停（timeScale 保持 0）");
bool helpLayerOk = helpModalTf != null && helpModalTf.parent != null && helpModalTf.parent.name == "MenuRoot" && pauseMenuTf != null && helpModalTf.GetSiblingIndex() > pauseMenuTf.GetSiblingIndex();
lines.Add((helpLayerOk ? "PASS" : "FAIL") + " 操作说明层级：MenuRoot 下、暂停菜单之上（关闭/ESC 回暂停）");
var prLabel = btnLabel(pauseMenuTf, "Resume"); var pcLabel = btnLabel(pauseMenuTf, "PauseCollection"); var phLabel = btnLabel(pauseMenuTf, "PauseHelp"); var prsLabel = btnLabel(pauseMenuTf, "Restart"); var pqLabel = btnLabel(pauseMenuTf, "Quit");
bool pauseFontOk = prLabel != null && prLabel.fontSizeMax >= 26f && pcLabel != null && pcLabel.fontSizeMax >= 22f && phLabel != null && phLabel.fontSizeMax >= 22f
    && prsLabel != null && prsLabel.fontSizeMax >= 24f && pqLabel != null && pqLabel.fontSizeMax >= 24f;
lines.Add((pauseFontOk ? "PASS" : "FAIL") + " 暂停菜单字号：继续/图鉴/操作说明/重开/退出 ≥26/22/22/24/24（实测 " + (prLabel != null ? prLabel.fontSizeMax.ToString("F0") : "?") + "/" + (pcLabel != null ? pcLabel.fontSizeMax.ToString("F0") : "?") + "/" + (phLabel != null ? phLabel.fontSizeMax.ToString("F0") : "?") + "/" + (prsLabel != null ? prsLabel.fontSizeMax.ToString("F0") : "?") + "/" + (pqLabel != null ? pqLabel.fontSizeMax.ToString("F0") : "?") + "）");
var pcCountT = pauseCollection != null ? findText(pauseCollection.transform, "Count") : null;
bool pauseNumOk = isBoldNum(pcCountT) && pcCountT != null && pcCountT.text.Contains("/") && isKuaiLe(pcLabel);
lines.Add((pauseNumOk ? "PASS" : "FAIL") + " 暂停「图鉴」：中文快乐体 + 数量(" + (pcCountT != null ? pcCountT.text : "?") + ") Noto 粗体");
var colModalTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/CollectionModal");
if (pauseCollection != null) pauseCollection.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool colOpenPaused = hud.IsPaused && UnityEngine.Time.timeScale == 0f && colModalTf != null && colModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
bool noResetInCollection = colModalTf != null && findDeep(colModalTf, "Reset") == null;
lines.Add((colOpenPaused ? "PASS" : "FAIL") + " 暂停中打开图鉴：图鉴盖在暂停菜单上且 timeScale 仍为 0");
lines.Add((noResetInCollection ? "PASS" : "FAIL") + " 图鉴内无「重新开始…」按钮");
if (colModalTf != null)
{
    var colStatsT = findText(colModalTf, "CollectionStats");
    TMPro.TMP_Text colRecT = null, colPillT = null, colTitleT = null, colIndexT = null;
    foreach (var t in colModalTf.GetComponentsInChildren<UnityEngine.Transform>(true))
    {
        if (!t.name.StartsWith("Collection_") || !t.gameObject.activeInHierarchy) continue;
        colRecT = findText(t, "Record"); colPillT = findText(t, "Rarity"); colTitleT = findText(t, "Title"); colIndexT = findText(t, "Index"); break;
    }
    bool colFontOk = colStatsT != null && colStatsT.fontSizeMax >= 16f && colRecT != null && colRecT.fontSizeMax >= 16f && colPillT != null && colPillT.fontSizeMax >= 15f
        && colTitleT != null && colTitleT.fontSizeMax >= 20f && colIndexT != null && colIndexT.fontSizeMax >= 14f;
    lines.Add((colFontOk ? "PASS" : "FAIL") + " 图鉴字号：已收集/记录/星级药丸/名称/序号 ≥16/16/15/20/14（实测 " + (colStatsT != null ? colStatsT.fontSizeMax.ToString("F0") : "?") + "/" + (colRecT != null ? colRecT.fontSizeMax.ToString("F0") : "?") + "/" + (colPillT != null ? colPillT.fontSizeMax.ToString("F0") : "?") + "/" + (colTitleT != null ? colTitleT.fontSizeMax.ToString("F0") : "?") + "/" + (colIndexT != null ? colIndexT.fontSizeMax.ToString("F0") : "?") + "）");
    bool colRecBold = false, colTitleKuai = false, colPillKuai = false; string colRecSample = "";
    foreach (var t in colModalTf.GetComponentsInChildren<UnityEngine.Transform>(true))
    {
        if (!t.name.StartsWith("Collection_") || !t.gameObject.activeInHierarchy) continue;
        var recT = findText(t, "Record");
        if (recT == null || !recT.text.StartsWith("最高")) continue;
        colRecBold = isBoldNum(recT); colRecSample = recT.text; colTitleKuai = isKuaiLe(findText(t, "Title")); colPillKuai = isKuaiLe(findText(t, "Rarity")); break;
    }
    bool colNumOk = isBoldNum(colStatsT) && isBoldNum(colIndexT) && colRecBold && colTitleKuai && colPillKuai;
    lines.Add((colNumOk ? "PASS" : "FAIL") + " 图鉴数字：已收集/序号/记录 Noto 粗体，名称/星级药丸仍快乐体（记录示例=" + colRecSample + "）");
}
UnityEngine.UI.Button colClose = null;
if (colModalTf != null) foreach (var b in colModalTf.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Close") colClose = b;
// 图鉴内点第一张已解锁藏品 → 详情只留关闭按钮 → 关闭后回图鉴
bool colCardClicked = false;
if (colModalTf != null)
{
    foreach (var t in colModalTf.GetComponentsInChildren<UnityEngine.Transform>(true))
    {
        if (!t.name.StartsWith("Collection_") || !t.gameObject.activeInHierarchy) continue;
        var btn = t.GetComponent<UnityEngine.UI.Button>();
        var rec = findText(t, "Record");
        if (btn == null || rec == null || !rec.text.Contains("最高")) continue;
        btn.onClick.Invoke(); colCardClicked = true; break;
    }
}
var colDetail = UnityEngine.GameObject.Find("CardDetailOverlay");
if (colDetail != null)
{
    var dbtns = colDetail.GetComponentsInChildren<UnityEngine.UI.Button>(true);
    UnityEngine.UI.Button dc = null; string names = "";
    foreach (var b in dbtns) { names += b.name + ","; if (b.name == "Close") dc = b; }
    bool colDetailOnlyClose = dbtns.Length == 1 && dc != null;
    if (dc != null) dc.onClick.Invoke();
    bool colDetailClosed = UnityEngine.GameObject.Find("CardDetailOverlay") == null;
    lines.Add((colCardClicked && colDetailOnlyClose && colDetailClosed && colModalTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f ? "PASS" : "FAIL") + " 图鉴详情只保留关闭按钮（buttons=" + names + "），关闭后回图鉴、暂停保持");
}
else lines.Add((colCardClicked ? "FAIL" : "WARN") + " 图鉴内未找到可点开的已解锁藏品（colCardClicked=" + colCardClicked + "）");
if (colClose != null) colClose.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool closedToPause = colModalTf != null && !colModalTf.gameObject.activeInHierarchy && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f;
lines.Add((closedToPause ? "PASS" : "FAIL") + " 关闭图鉴后回到暂停菜单（timeScale 仍为 0）");
// 原「暂停菜单音效按钮可切换静音」已由上方 0–100 滑条联动断言取代（PauseSound 已移除）。
// 暂停菜单「重新开始」：RestartFromMenu 先恢复游戏再弹最上层确认框；取消后游戏继续
if (pauseRestart != null) pauseRestart.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var confirmTf = go.transform.Find("GalleryHUDCanvas/TopOverlay/ResetConfirmation");
bool confirmShown = confirmTf != null && confirmTf.gameObject.activeInHierarchy && !hud.IsPaused && UnityEngine.Time.timeScale > 0f && pauseMenuTf != null && !pauseMenuTf.gameObject.activeInHierarchy;
UnityEngine.UI.Button cancelBtn = null;
if (confirmTf != null) foreach (var b in confirmTf.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Cancel") cancelBtn = b;
if (cancelBtn != null) cancelBtn.onClick.Invoke();
bool cancelKept = confirmTf != null && !confirmTf.gameObject.activeInHierarchy && !hud.IsPaused && UnityEngine.Time.timeScale > 0f;
lines.Add((confirmShown && cancelKept && cancelBtn != null ? "PASS" : "FAIL") + " 暂停菜单重开确认框显示在最上层、取消后恢复游戏（paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + "）");
// 再次暂停 → 继续游戏
hud.PauseGame();
if (pauseResume != null) pauseResume.onClick.Invoke();
lines.Add((!hud.IsPaused && UnityEngine.Time.timeScale > 0f && pauseMenuTf != null && !pauseMenuTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " 继续游戏恢复：paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale);
return string.Join("\n", lines);
