// 商店原地刷新（升级/购买不重建、其他按钮不闪）+ 提示卡（Toast 深边框/实底/投影高对比）检查（隔离 HUD，不改正式存档）。
// 前置：setup-100.csx；建议顺序：setup-100 → check-run → check-menu → check-collect → check-shop → check-roam（同一 Play）。
// 本脚本开头 store.ResetSave()（隔离档清空升级/仓库/收集）+ money=10,000,000，可重复运行；结尾恢复 money=5,000,000（<1亿）、关闭面板并清空提示，供 check-roam 继续。
// 覆盖：商店行只建一次（首次构建/缓存/节点齐备）；钱不足→升级→满钱 的原地刷新（行/按钮/价格/Label/子物体数/层级实例不变、无重建）；
//       升级等级/效果/价格/余额/按钮文字/interactable、连续升级多项、升满（已满级禁用+Price 隐藏+再点无效）、买道具（余额/幸运加成/gold_bless 无目标禁用）、
//       钱不足全禁用且点击不生效、滚动位置保持与切 Tab 不重建；提示卡结构/几何/配色/不接射线/Message 在 Body 内不溢出/在商店之上可见/最多 2 条。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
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
System.Func<TMPro.TMP_Text, bool> isBoldNum = t => t != null && (t.fontStyle & TMPro.FontStyles.Bold) != 0 && t.font != CatchDoll.UI.ArcadeFonts.Display;
System.Func<float, float> lin = v => v <= 0.03928f ? v / 12.92f : UnityEngine.Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
System.Func<UnityEngine.Color, float> lum = c => 0.2126f * lin(c.r) + 0.7152f * lin(c.g) + 0.0722f * lin(c.b);
System.Func<string, CatchDoll.Data.UpgradeDef> upDef = id => { foreach (var d in CatchDoll.Data.GameStore.UpgradeDefs) if (d.id == id) return d; return null; };
System.Func<string, CatchDoll.Data.ConsumableDef> itemDef = id => { foreach (var d in CatchDoll.Data.GameStore.ConsumableDefs) if (d.id == id) return d; return null; };
if (hud.IsPaused) hud.ResumeGame();
if (g != null && g.IsOpen) { g.SkipPresentation(); g.Close(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (hud.IsStartScreenVisible) hud.BeginGame();
store.ResetSave();
hud.EnterClawMode();
store.State.money = 10_000_000;
hud.RefreshHUD();
UnityEngine.Canvas.ForceUpdateCanvases();
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
var noticesTf = go.transform.Find("GalleryHUDCanvas/TopOverlay/Notices");
var topOverlayTf = go.transform.Find("GalleryHUDCanvas/TopOverlay");
if (noticesTf != null) { while (noticesTf.childCount > 0) { var c = noticesTf.GetChild(0); c.gameObject.SetActive(false); c.SetParent(null, false); UnityEngine.Object.Destroy(c.gameObject); } }
UnityEngine.UI.Button boxEntryBtn = null, tabShopBtn = null, tabOpenBtn = null, boxCloseBtn = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "BoxEntry") boxEntryBtn = b;
    if (b.name == "TabShop") tabShopBtn = b;
    if (b.name == "TabOpen") tabOpenBtn = b;
    if (b.name == "BoxShopClose") boxCloseBtn = b;
}
if (boxEntryBtn != null) boxEntryBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
if (tabShopBtn != null) tabShopBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var shopContent = (UnityEngine.RectTransform)typeof(CatchDoll.UI.GameHUDController).GetField("_shopContent", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var shopRows = typeof(CatchDoll.UI.GameHUDController).GetField("_shopRows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud) as System.Collections.IList;
var shopScroll = (UnityEngine.UI.ScrollRect)typeof(CatchDoll.UI.GameHUDController).GetField("_shopScroll", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var balanceT = safe != null ? findText(safe, "Balance") : null;
System.Func<string, UnityEngine.UI.Button> buyOf = id => { var cellTf = findDeep(shopContent, id); var buyTf = cellTf != null ? findDeep(cellTf, "Purchase") : null; return buyTf != null ? buyTf.GetComponent<UnityEngine.UI.Button>() : null; };
System.Func<string, TMPro.TMP_Text> labelOf = id => { var b = buyOf(id); return b != null ? b.GetComponentInChildren<TMPro.TMP_Text>(true) : null; };
System.Func<string, TMPro.TMP_Text> priceOf = id => { var b = buyOf(id); return b != null ? findText(b.transform, "Price") : null; };
System.Func<string, TMPro.TMP_Text> tagOf = id => { var c = findDeep(shopContent, id); return c != null ? findText(c, "Tag") : null; };
System.Func<string, TMPro.TMP_Text> effectOf = id => { var c = findDeep(shopContent, id); return c != null ? findText(c, "Effect") : null; };
// 教学高亮后的效果文案：当前值 + 深草莓红(<color=#Strawberry>)的「→ 下一级」；满级无箭头（与 HUD.RefreshShopContentInPlace 同构）。
System.Func<CatchDoll.Data.UpgradeDef, int, string> effHtml = (d, lv) => d.effectText(lv) + " <color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(CatchDoll.UI.GalleryUI.Strawberry) + ">→ " + d.nextEffectText(lv) + "</color>";
System.Func<string, bool> enabledOf = id => { var b = buyOf(id); return b != null && b.interactable; };
System.Func<System.Collections.Generic.Dictionary<string, int>> snap = () =>
{
    var m = new System.Collections.Generic.Dictionary<string, int>();
    m["content|id"] = shopContent.gameObject.GetInstanceID(); m["content|count"] = shopContent.childCount;
    foreach (UnityEngine.Transform cellTf in shopContent)
    {
        string n = cellTf.name;
        m[n + "|cell"] = cellTf.gameObject.GetInstanceID(); m[n + "|sib"] = cellTf.GetSiblingIndex(); m[n + "|cnt"] = cellTf.childCount;
        var buyTf = findDeep(cellTf, "Purchase");
        m[n + "|buy"] = buyTf != null ? buyTf.gameObject.GetInstanceID() : -1;
        m[n + "|buyCnt"] = buyTf != null ? buyTf.childCount : -1;
        var lblTf = buyTf != null ? findDeep(buyTf, "Label") : null;
        var prTf = buyTf != null ? findDeep(buyTf, "Price") : null;
        m[n + "|lbl"] = lblTf != null ? lblTf.gameObject.GetInstanceID() : -1;
        m[n + "|price"] = prTf != null ? prTf.gameObject.GetInstanceID() : -1;
        var tagTf = findDeep(cellTf, "Tag");
        m[n + "|tag"] = tagTf != null ? tagTf.gameObject.GetInstanceID() : -1;
    }
    return m;
};
System.Func<System.Collections.Generic.Dictionary<string, int>, System.Collections.Generic.Dictionary<string, int>, bool> sameSnap = (a, b) =>
{
    if (a == null || b == null || a.Count != b.Count) return false;
    foreach (var kv in a) { int v; if (!b.TryGetValue(kv.Key, out v) || v != kv.Value) return false; }
    return true;
};
System.Func<System.Collections.Generic.Dictionary<string, int>, System.Collections.Generic.Dictionary<string, int>, string> snapDiff = (a, b) =>
{
    string d = "";
    foreach (var kv in a) { int v; if (!b.TryGetValue(kv.Key, out v) || v != kv.Value) { if (d.Length < 140) d += " " + kv.Key + ":" + kv.Value + "→" + (b.ContainsKey(kv.Key) ? b[kv.Key].ToString() : "?"); } }
    return d;
};
// CalculateRelativeRectTransformBounds 返回的是以 root 枢轴为原点的局部坐标（root 宽高居中于 0）；这里统一偏移到 [0,w]×[0,h] 方便与旧断言公式对齐。
System.Func<UnityEngine.RectTransform, UnityEngine.Transform, UnityEngine.Bounds> rel = (root, child) =>
{
    var b = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(root, child);
    var r = root.rect;
    b.center += new UnityEngine.Vector3(-r.xMin, -r.yMin, 0f);
    return b;
};
var cellNames = new System.Collections.Generic.List<string>();
foreach (var definition in CatchDoll.Data.GameStore.UpgradeDefs) cellNames.Add("Upgrade_" + definition.id);
foreach (var definition in CatchDoll.Data.GameStore.ConsumableDefs) cellNames.Add("Consumable_" + definition.id);

// 1) 首次打开商店 Tab：行只构建一次（升级 6 + 道具 2），每行节点齐备、引用/缓存数一致
bool cellsOk = true; string cellBad = "";
foreach (var n in cellNames)
{
    var c = findDeep(shopContent, n);
    bool ok = c != null && findDeep(c, "Purchase") != null && findText(c, "Label") != null && findText(c, "Price") != null && findText(c, "Effect") != null && findText(c, "Title") != null;
    if (n.StartsWith("Upgrade_")) ok &= findText(c, "Tag") != null; else ok &= findText(c, "Tag") == null;
    if (!ok) { cellsOk = false; if (cellBad.Length < 60) cellBad += " " + n; }
}
int expectedCells = cellNames.Count;
bool shopTabOpen = hud.IsBoxShopOpen && hud.BoxShopTab == 1 && shopContent != null && shopContent.gameObject.activeInHierarchy;
lines.Add((shopTabOpen && shopContent != null && shopContent.childCount == expectedCells && shopRows != null && shopRows.Count == expectedCells && cellsOk
    ? "PASS" : "FAIL") + " 商店首次构建：Tab 打开、行=" + (shopContent != null ? shopContent.childCount : -1) + "/" + expectedCells + "（缓存=" + (shopRows != null ? shopRows.Count : -1) + "）；每行 Purchase/Label/Price/Effect/Title 齐备（升级含 Tag、道具无 Tag）" + cellBad);
var snap0 = snap();

// 2) 钱不足（5000）原地刷新：实例/子物体数/层级不变；可买/不可买/无点金目标的禁用态正确
store.State.money = 5000; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
var snap1 = snap();
bool same1 = sameSnap(snap0, snap1);
bool state5k = enabledOf("Upgrade_clawSize") && enabledOf("Upgrade_valueMult") && enabledOf("Upgrade_clawGrip") && enabledOf("Upgrade_luck") && enabledOf("Upgrade_clawSpeed")
    && !enabledOf("Upgrade_critSell") && !enabledOf("Consumable_fever_charm") && !enabledOf("Consumable_gold_bless")
    && balanceT != null && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(5000)
    && tagOf("Upgrade_clawSize") != null && tagOf("Upgrade_clawSize").text == "等级 00 / 12"
    && labelOf("Upgrade_clawSize") != null && labelOf("Upgrade_clawSize").text == "升级"
    && priceOf("Upgrade_clawSize") != null && priceOf("Upgrade_clawSize").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(upDef("clawSize").GetCost(0), true);
lines.Add((same1 && state5k ? "PASS" : "FAIL") + " 商店原地刷新（钱=5000）：行/按钮/价格/Label/子物体数/层级实例全不变；可买5项亮、critSell(6000)/fever(8000)/gold_bless(无点金目标) 禁用；余额「" + (balanceT != null ? balanceT.text : "?") + "」" + snapDiff(snap0, snap1));

// 3) 点升级 clawSize（4000）：Notify→RefreshHUD 走原地刷新，全部实例不变（无重建/无闪烁）；等级/效果/价格/余额/可用性更新；其他行文本不变
var snap2a = snap();
var buyClaw = buyOf("Upgrade_clawSize");
if (buyClaw != null) buyClaw.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var snap2b = snap();
bool same2 = sameSnap(snap2a, snap2b);
var clawDef = upDef("clawSize");
bool oneUpOk = store.GetUpgradeLevel("clawSize") == 1 && store.State.money == 1000
    && tagOf("Upgrade_clawSize").text == "等级 01 / 12"
    && effectOf("Upgrade_clawSize").text == effHtml(clawDef, 1)
    && priceOf("Upgrade_clawSize").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(clawDef.GetCost(1), true)
    && labelOf("Upgrade_clawSize").text == "升级" && !enabledOf("Upgrade_clawSize")
    && balanceT != null && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(1000)
    && tagOf("Upgrade_valueMult").text == "等级 00 / 15" && effectOf("Upgrade_valueMult").text == effHtml(upDef("valueMult"), 0)
    && priceOf("Upgrade_valueMult").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(upDef("valueMult").GetCost(0), true)
    && !enabledOf("Upgrade_valueMult") && !enabledOf("Upgrade_critSell") && !enabledOf("Consumable_fever_charm") && !enabledOf("Consumable_gold_bless");
lines.Add((same2 && oneUpOk ? "PASS" : "FAIL") + " 商店升级原地更新（clawSize 4000）：所有行/按钮/价格/Label/Tag 实例与子物体数/层级不变（无重建=不闪）；clawSize→等级01/12、效果 lv1→lv2、价格「" + (priceOf("Upgrade_clawSize") != null ? priceOf("Upgrade_clawSize").text : "?") + "」、余额「" + (balanceT != null ? balanceT.text : "?") + "」、同实例变禁用；其他行文本/价格不变、原禁用同实例禁用" + snapDiff(snap2a, snap2b));

// 4) 提示卡结构/几何：Notice→Shadow(外扩8/下移5,最底)→Frame(深可可Pill)→Body(奶油Pill, inset≈2.5)→Accent+Message；全不接射线、圆角适配
if (noticesTf != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((UnityEngine.RectTransform)noticesTf);
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.Transform notice = null;
if (noticesTf != null)
    for (int i = 0; i < noticesTf.childCount; i++) { var cc = noticesTf.GetChild(i); if (cc.name == "Notice" && cc.gameObject.activeInHierarchy) notice = cc; }
var noticeRt = notice as UnityEngine.RectTransform;
UnityEngine.Transform nShadow = notice != null ? notice.Find("NoticeShadow") : null;
UnityEngine.Transform nFrame = notice != null ? notice.Find("NoticeFrame") : null;
UnityEngine.Transform nBody = nFrame != null ? nFrame.Find("NoticeBody") : null;
UnityEngine.Transform nAccent = nBody != null ? nBody.Find("Accent") : null;
UnityEngine.Transform nMsg = nBody != null ? nBody.Find("Message") : null;
var nLayout = notice != null ? notice.GetComponent<UnityEngine.UI.LayoutElement>() : null;
var nShadowImg = nShadow != null ? nShadow.GetComponent<UnityEngine.UI.Image>() : null;
var nFrameImg = nFrame != null ? nFrame.GetComponent<UnityEngine.UI.Image>() : null;
var nBodyImg = nBody != null ? nBody.GetComponent<UnityEngine.UI.Image>() : null;
var nAccentImg = nAccent != null ? nAccent.GetComponent<UnityEngine.UI.Image>() : null;
var nMsgT = nMsg != null ? nMsg.GetComponent<TMPro.TMP_Text>() : null;
bool nAllRayOff = true;
if (notice != null) foreach (var graph in notice.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) if (graph.raycastTarget) nAllRayOff = false;
bool nPills = nFrameImg != null && nFrameImg.sprite == CatchDoll.UI.GachaVisualStyle.Pill && nFrameImg.type == UnityEngine.UI.Image.Type.Sliced && nFrameImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null && !nFrameImg.raycastTarget
    && nBodyImg != null && nBodyImg.sprite == CatchDoll.UI.GachaVisualStyle.Pill && nBodyImg.type == UnityEngine.UI.Image.Type.Sliced && nBodyImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null && !nBodyImg.raycastTarget
    && nAccentImg != null && nAccentImg.sprite == CatchDoll.UI.GachaVisualStyle.Pill && nAccentImg.type == UnityEngine.UI.Image.Type.Sliced && nAccentImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null && !nAccentImg.raycastTarget
    && nShadowImg != null && nShadowImg.sprite == CatchDoll.UI.GachaVisualStyle.Shadow && nShadowImg.type == UnityEngine.UI.Image.Type.Sliced && !nShadowImg.raycastTarget;
bool nColors = nFrameImg != null && nFrameImg.color.r < 0.35f && nFrameImg.color.g < 0.32f && nFrameImg.color.b < 0.32f && nFrameImg.color.a > 0.9f
    && nBodyImg != null && nBodyImg.color.r > 0.9f && nBodyImg.color.g > 0.9f && nBodyImg.color.b > 0.85f && nBodyImg.color.a > 0.9f
    && nShadowImg != null && nShadowImg.color.r < 0.35f && nShadowImg.color.g < 0.32f && nShadowImg.color.b < 0.32f && nShadowImg.color.a >= 0.24f && nShadowImg.color.a <= 0.32f
    && nAccentImg != null && nAccentImg.color.r > 0.7f && nAccentImg.color.g < 0.35f && nAccentImg.color.b < 0.40f && nAccentImg.color == CatchDoll.UI.GalleryUI.Strawberry;
bool nGeo = false; string nGeoDetail = "";
if (noticeRt != null && nShadow != null && nFrame != null && nBody != null && nAccent != null && nMsg != null)
{
    float nW = noticeRt.rect.width, nH = noticeRt.rect.height;
    var sb = rel(noticeRt, nShadow);
    float leftE = -sb.min.x, rightE = sb.max.x - nW, botE = -sb.min.y, topE = sb.max.y - nH, shiftY = sb.center.y - nH * 0.5f;
    bool shadowOk = leftE >= 7f && leftE <= 9f && rightE >= 7f && rightE <= 9f && botE >= 10f && botE <= 15f && topE >= 1.5f && topE <= 6f && shiftY <= -4f && shiftY >= -6f
        && nShadow.GetSiblingIndex() == 0 && nFrame.GetSiblingIndex() > nShadow.GetSiblingIndex();
    var fb = rel(noticeRt, nFrame);
    bool frameOk = fb.min.x >= -1.5f && fb.max.x <= nW + 1.5f && fb.min.y >= -1.5f && fb.max.y <= nH + 1.5f;
    var bb = rel((UnityEngine.RectTransform)nFrame, nBody);
    float fw = ((UnityEngine.RectTransform)nFrame).rect.width, fh = ((UnityEngine.RectTransform)nFrame).rect.height;
    bool bodyOk = bb.min.x >= 2.2f && bb.min.x <= 3.2f && bb.min.y >= 2.2f && bb.min.y <= 3.2f
        && (fw - bb.max.x) >= 2.2f && (fw - bb.max.x) <= 3.2f && (fh - bb.max.y) >= 2.2f && (fh - bb.max.y) <= 3.2f
        && nBody.parent == nFrame;
    var ab = rel((UnityEngine.RectTransform)nBody, nAccent);
    float bw = ((UnityEngine.RectTransform)nBody).rect.width, bh = ((UnityEngine.RectTransform)nBody).rect.height;
    bool accentOk = ab.min.x >= 0f && ab.max.x <= bw * 0.10f && ab.center.y > bh * 0.35f && ab.center.y < bh * 0.65f && ab.max.y <= bh + 1f && ab.min.y >= -1f;
    nGeo = shadowOk && frameOk && bodyOk && accentOk;
    nGeoDetail = "高=" + (noticeRt.rect.height.ToString("F1")) + " 投影外扩(左/右/下/上)=" + leftE.ToString("F1") + "/" + rightE.ToString("F1") + "/" + botE.ToString("F1") + "/" + topE.ToString("F1") + " 下移=" + shiftY.ToString("F1")
        + " 边框=深 " + (nFrameImg != null ? nFrameImg.color.a.ToString("F2") : "?") + " 底亮=" + (nBodyImg != null && nBodyImg.color.r > 0.9f) + " 投影α=" + (nShadowImg != null ? nShadowImg.color.a.ToString("F2") : "?")
        + " Body inset=" + bb.min.x.ToString("F1") + " 色条=" + accentOk + " 层序=" + shadowOk + " 全不接射线=" + nAllRayOff;
}
bool nStructOk = notice != null && noticeRt != null && nLayout != null && nLayout.preferredHeight >= 56f && nLayout.preferredHeight <= 60f && noticeRt.rect.height >= 56f && noticeRt.rect.height <= 60f
    && nShadow != null && nFrame != null && nBody != null && nAccent != null && nMsg != null && nAllRayOff && nPills && nColors && nGeo;
lines.Add((nStructOk ? "PASS" : "FAIL") + " 提示卡结构/几何：Notice(高58)→NoticeShadow(柔投影,外扩8/下移5,最底)→NoticeFrame(深可可Pill)→NoticeBody(奶油Pill, inset≈2.5)→Accent+Message；全不接射线、圆角适配（" + nGeoDetail + "）");

// 5) 提示卡文字/可见：Message=「已强化 · 巨型钛金爪」Noto 粗体 19 可可字、在 Body 内、不溢出、无缺字；提示卡在商店面板之上可见
bool nMsgOk = false; string nMsgDetail = "";
if (nMsgT != null && nMsg != null && nBody != null && notice != null)
{
    nMsgT.ForceMeshUpdate();
    var mb = rel((UnityEngine.RectTransform)nBody, nMsg);
    float mw = ((UnityEngine.RectTransform)nBody).rect.width, mh = ((UnityEngine.RectTransform)nBody).rect.height;
    string parsed = nMsgT.GetParsedText();
    bool glyphs = nMsgT.font != null;
    if (glyphs) for (int i = 0; i < parsed.Length; i++) { char ch = parsed[i]; if (!char.IsWhiteSpace(ch) && ch != '\u200B' && !nMsgT.font.HasCharacter(ch, true, false)) glyphs = false; }
    bool inside = mb.min.x >= -1f && mb.max.x <= mw + 1f && mb.min.y >= -1f && mb.max.y <= mh + 1f;
    float contrast = nBodyImg != null ? (lum(nBodyImg.color) + 0.05f) / (lum(nMsgT.color) + 0.05f) : 0f;
    bool aboveShop = noticesTf != null && noticesTf.gameObject.activeInHierarchy && notice.gameObject.activeInHierarchy && topOverlayTf != null && safe != null
        && topOverlayTf.GetSiblingIndex() > safe.GetSiblingIndex() && hud.IsBoxShopOpen;
    nMsgOk = nMsgT.text == "已强化 · 巨型钛金爪" && isBoldNum(nMsgT) && nMsgT.fontSizeMax >= 19f && nMsgT.fontSizeMax <= 20.5f
        && nMsgT.color.r < 0.4f && nMsgT.color.g < 0.35f && nMsgT.color.b < 0.35f && !nMsgT.raycastTarget
        && inside && !nMsgT.isTextOverflowing && glyphs && aboveShop && contrast >= 4.5f;
    nMsgDetail = "字「" + nMsgT.text + "」 " + (isBoldNum(nMsgT) ? "Noto粗体" : "非Noto粗体") + " 字号=" + nMsgT.fontSizeMax.ToString("F1") + " 在Body内=" + inside + " 溢出=" + nMsgT.isTextOverflowing
        + " 缺字=" + !glyphs + " 对比=" + contrast.ToString("F1") + " 在商店之上可见=" + aboveShop;
}
lines.Add((nMsgOk ? "PASS" : "FAIL") + " 提示卡文字/可见：Message「已强化 · 巨型钛金爪」Noto 粗体 19 可可字、在 Body 内不溢出无缺字、对比明显；提示卡在商店面板之上可见（" + nMsgDetail + "）");

// 6) 满钱（10,000,000）原地刷新：实例不变；升级全可买、fever 可买、gold_bless 无点金目标仍禁用（同实例）；余额更新
store.State.money = 10_000_000; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
var snap3 = snap();
bool same3 = sameSnap(snap2b, snap3);
bool state10M = enabledOf("Upgrade_clawSize") && enabledOf("Upgrade_valueMult") && enabledOf("Upgrade_clawGrip") && enabledOf("Upgrade_luck") && enabledOf("Upgrade_clawSpeed") && enabledOf("Upgrade_critSell")
    && enabledOf("Consumable_fever_charm") && !enabledOf("Consumable_gold_bless")
    && balanceT != null && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(10_000_000);
lines.Add((same3 && state10M ? "PASS" : "FAIL") + " 商店原地刷新（钱=10,000,000）：实例不变；7 个升级/fever 全可买、gold_bless（无点金目标，房间为空）同实例仍禁用；余额「" + (balanceT != null ? balanceT.text : "?") + "」" + snapDiff(snap2b, snap3));

// 7) 连续升级多项（clawSize 1→2、valueMult 0→1、luck 0→1）：原地更新、实例不变、等级/效果/价格/余额累计正确、其他行不变
var snap4a = snap();
if (buyOf("Upgrade_clawSize") != null) buyOf("Upgrade_clawSize").onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
if (buyOf("Upgrade_valueMult") != null) buyOf("Upgrade_valueMult").onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
if (buyOf("Upgrade_luck") != null) buyOf("Upgrade_luck").onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
var snap4b = snap();
bool same4 = sameSnap(snap4a, snap4b);
var vDef = upDef("valueMult"); var lDef = upDef("luck");
long expectMoney7 = 10_000_000L - clawDef.GetCost(1) - vDef.GetCost(0) - lDef.GetCost(0);
bool multiOk = store.GetUpgradeLevel("clawSize") == 2 && store.GetUpgradeLevel("valueMult") == 1 && store.GetUpgradeLevel("luck") == 1 && store.State.money == expectMoney7
    && tagOf("Upgrade_clawSize").text == "等级 02 / 12" && effectOf("Upgrade_clawSize").text == effHtml(clawDef, 2) && priceOf("Upgrade_clawSize").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(clawDef.GetCost(2), true)
    && tagOf("Upgrade_valueMult").text == "等级 01 / 15" && effectOf("Upgrade_valueMult").text == effHtml(vDef, 1) && priceOf("Upgrade_valueMult").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(vDef.GetCost(1), true)
    && tagOf("Upgrade_luck").text == "等级 01 / 12" && effectOf("Upgrade_luck").text == effHtml(lDef, 1) && priceOf("Upgrade_luck").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(lDef.GetCost(1), true)
    && tagOf("Upgrade_clawGrip").text == "等级 00 / 12" && priceOf("Upgrade_clawGrip").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(upDef("clawGrip").GetCost(0), true)
    && labelOf("Upgrade_clawSize").text == "升级" && labelOf("Upgrade_valueMult").text == "升级" && labelOf("Upgrade_luck").text == "升级"
    && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(expectMoney7) && enabledOf("Upgrade_clawGrip") && enabledOf("Upgrade_critSell");
lines.Add((same4 && multiOk ? "PASS" : "FAIL") + " 连续升级多项（clawSize→02、valueMult→01、luck→01）：实例/子物体/层级不变；等级/效果/价格/余额累计「" + (balanceT != null ? balanceT.text : "?") + "」正确；其他行（clawGrip 00/12）不变" + snapDiff(snap4a, snap4b));

// 8) 升满 clawSpeed（8 次点击）：同实例→「已满级」禁用、Price 隐藏、等级 08/08、Effect 无「→」、扣款正确；其他行/按钮实例不变；再点已满级不扣款不弹提示
var speedDef = upDef("clawSpeed");
long sumSpeed = 0; for (int lv = 0; lv < speedDef.maxLevel; lv++) sumSpeed += speedDef.GetCost(lv);
long moneyBeforeMax = store.State.money;
var snap5a = snap();
var buySpeed = buyOf("Upgrade_clawSpeed");
bool perClickOk = buySpeed != null; string perClickBad = "";
for (int click = 0; click < speedDef.maxLevel; click++)
{
    buySpeed.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    if (!sameSnap(snap5a, snap())) { perClickOk = false; if (perClickBad.Length < 60) perClickBad += " 第" + (click + 1) + "次"; }
    if (click < speedDef.maxLevel - 1 && (labelOf("Upgrade_clawSpeed").text != "升级" || !enabledOf("Upgrade_clawSpeed"))) perClickOk = false;
}
var snap5b = snap();
bool same5 = sameSnap(snap5a, snap5b);
var priceSpeedGo = priceOf("Upgrade_clawSpeed") != null ? priceOf("Upgrade_clawSpeed").gameObject : null;
bool maxOk = store.GetUpgradeLevel("clawSpeed") == speedDef.maxLevel && store.State.money == moneyBeforeMax - sumSpeed
    && tagOf("Upgrade_clawSpeed").text == "等级 08 / 08" && effectOf("Upgrade_clawSpeed").text == speedDef.effectText(speedDef.maxLevel) && !effectOf("Upgrade_clawSpeed").text.Contains("→")
    && labelOf("Upgrade_clawSpeed").text == "已满级" && !enabledOf("Upgrade_clawSpeed") && priceSpeedGo != null && !priceSpeedGo.activeSelf
    && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(moneyBeforeMax - sumSpeed)
    && tagOf("Upgrade_clawSize").text == "等级 02 / 12" && tagOf("Upgrade_valueMult").text == "等级 01 / 15" && tagOf("Upgrade_luck").text == "等级 01 / 12" && tagOf("Upgrade_clawGrip").text == "等级 00 / 12"
    && enabledOf("Upgrade_clawSize") && enabledOf("Upgrade_valueMult") && enabledOf("Upgrade_luck") && enabledOf("Upgrade_clawGrip") && enabledOf("Upgrade_critSell") && !enabledOf("Consumable_gold_bless");
long moneyAfterMax = store.State.money;
int noticesBeforeMaxClick = noticesTf != null ? noticesTf.childCount : -1;
buySpeed.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
bool maxClickIgnored = store.State.money == moneyAfterMax && store.GetUpgradeLevel("clawSpeed") == speedDef.maxLevel && sameSnap(snap5b, snap())
    && (noticesTf != null && noticesTf.childCount == noticesBeforeMaxClick);
lines.Add((perClickOk && same5 && maxOk && maxClickIgnored ? "PASS" : "FAIL") + " 升满 clawSpeed（8 次点击）：每次点击实例/子物体不变" + perClickBad + "；按钮同实例→「已满级」禁用、Price 隐藏、等级 08/08、Effect 无「→」、扣款=" + sumSpeed + "、余额「" + (balanceT != null ? balanceT.text : "?") + "」；其他行实例/文本不变；再点已满级不扣款/不弹提示=" + maxClickIgnored);

// 9) 买道具 fever_charm：同实例、余额-8000、feverCharges=15、fever 仍可买、gold_bless 同实例仍禁用、价格/其他行不变、提示「幸运加成已激活！」出现
var feverDef = itemDef("fever_charm"); var goldDef = itemDef("gold_bless");
long feverCost = feverDef.GetCost(store.State.totalEarned); long goldCost = goldDef.GetCost(store.State.totalEarned);
long moneyBeforeFever = store.State.money; int feverBefore = store.State.feverCharges;
var snap6a = snap();
if (buyOf("Consumable_fever_charm") != null) buyOf("Consumable_fever_charm").onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var snap6b = snap();
bool same6 = sameSnap(snap6a, snap6b);
var feverT = safe != null ? findText(safe, "Fever") : null;
var feverBadgeTf = safe != null ? findDeep(safe, "FeverBadge") : null;
string lastNoticeMsg6 = "";
if (noticesTf != null && noticesTf.childCount > 0)
{
    var lastN = noticesTf.GetChild(noticesTf.childCount - 1);
    var lm = findText(lastN, "Message");
    lastNoticeMsg6 = lm != null ? lm.text : "";
}
bool itemOk = store.State.money == moneyBeforeFever - feverCost && store.State.feverCharges == feverBefore + 15
    && labelOf("Consumable_fever_charm").text == "使用" && priceOf("Consumable_fever_charm").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(feverCost, true)
    && enabledOf("Consumable_fever_charm") && labelOf("Consumable_gold_bless").text == "使用"
    && priceOf("Consumable_gold_bless").text == CatchDoll.Data.CollectibleDatabase.FormatMoney(goldCost, true) && !enabledOf("Consumable_gold_bless")
    && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(store.State.money)
    && tagOf("Upgrade_clawSize").text == "等级 02 / 12" && tagOf("Upgrade_clawSpeed").text == "等级 08 / 08" && labelOf("Upgrade_clawSpeed").text == "已满级"
    && feverT != null && feverT.text.Contains("15") && feverBadgeTf != null && feverBadgeTf.gameObject.activeInHierarchy
    && lastNoticeMsg6 == "幸运加成已激活！" && noticesTf.childCount <= 2;
lines.Add((same6 && itemOk ? "PASS" : "FAIL") + " 买道具 fever_charm：实例/子物体/层级不变；余额「" + (balanceT != null ? balanceT.text : "?") + "」=前-" + feverCost + "、幸运加成=15（标识「" + (feverT != null ? feverT.text : "?") + "」）、fever 仍可买、gold_bless 同实例仍禁用；其他行不变；最新提示「" + lastNoticeMsg6 + "」" + snapDiff(snap6a, snap6b));

// 10) 滚动保持 & 切 Tab 不重建：滚动到中段→升级 clawGrip→切 开盒→商店：滚动值保持、行/按钮实例不变
bool scrollTested = false; string scrollDetail = "";
if (shopScroll != null && shopContent != null)
{
    shopScroll.StopMovement(); shopScroll.verticalNormalizedPosition = 0.5f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool scrollable = shopScroll.content.rect.height > shopScroll.viewport.rect.height + 1f;
    float scrollBefore = shopScroll.verticalNormalizedPosition;
    var snap7a = snap();
    if (buyOf("Upgrade_clawGrip") != null) buyOf("Upgrade_clawGrip").onClick.Invoke();
    UnityEngine.Canvas.ForceUpdateCanvases();
    float scrollAfterUpg = shopScroll.verticalNormalizedPosition;
    bool same7a = sameSnap(snap7a, snap());
    if (tabOpenBtn != null) tabOpenBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    bool openTabActive = hud.BoxShopTab == 0 && shopContent.gameObject.activeInHierarchy == false;
    if (tabShopBtn != null) tabShopBtn.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    float scrollAfterTab = shopScroll.verticalNormalizedPosition;
    bool same7b = sameSnap(snap7a, snap());
    bool tabBack = hud.BoxShopTab == 1 && shopContent.gameObject.activeInHierarchy;
    scrollTested = scrollable && same7a && same7b && tabBack && openTabActive
        && UnityEngine.Mathf.Abs(scrollAfterUpg - scrollBefore) <= 0.01f && UnityEngine.Mathf.Abs(scrollAfterTab - scrollBefore) <= 0.01f
        && scrollBefore < 0.95f && store.GetUpgradeLevel("clawGrip") == 1 && labelOf("Upgrade_clawGrip").text == "升级";
    scrollDetail = "可滚=" + scrollable + " 升级前=" + scrollBefore.ToString("F2") + " 升级后=" + scrollAfterUpg.ToString("F2") + " 切Tab回商店后=" + scrollAfterTab.ToString("F2") + " 升级clawGrip→01 实例不变=" + (same7a && same7b) + " 商店Tab恢复=" + tabBack;
}
lines.Add((scrollTested ? "PASS" : "FAIL") + " 滚动保持/切Tab不重建：滚动到中段后升级 clawGrip 与 开盒→商店 切换，滚动值保持不跳顶、全部行/按钮实例与子物体数不变（" + scrollDetail + "）");

// 11) 提示最多 2 条：连续 ShowToast 后 Notices 仍 2 条、最旧被替换、最新 Message 正确且可见
int noticesBeforePush = noticesTf != null ? noticesTf.childCount : -1;
hud.ShowToast("测试提示 A", CatchDoll.UI.GalleryUI.Mint);
hud.ShowToast("测试提示 B", CatchDoll.UI.GalleryUI.Strawberry);
UnityEngine.Canvas.ForceUpdateCanvases();
if (noticesTf != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((UnityEngine.RectTransform)noticesTf);
UnityEngine.Canvas.ForceUpdateCanvases();
string newestMsg = ""; bool newestVisible = false, allHeights = true; int noticesNow = noticesTf != null ? noticesTf.childCount : -1;
if (noticesTf != null)
{
    var newest = noticesTf.GetChild(noticesTf.childCount - 1);
    var nm = findText(newest, "Message"); newestMsg = nm != null ? nm.text : "";
    newestVisible = newest.name == "Notice" && newest.gameObject.activeInHierarchy;
    for (int i = 0; i < noticesTf.childCount; i++)
    {
        var nn = noticesTf.GetChild(i); var le = nn.GetComponent<UnityEngine.UI.LayoutElement>();
        if (nn.name != "Notice" || le == null || le.preferredHeight < 56f || le.preferredHeight > 60f) allHeights = false;
    }
}
bool max2Ok = noticesTf != null && noticesNow == 2 && newestMsg == "测试提示 B" && newestVisible && allHeights && noticesBeforePush <= 2;
lines.Add((max2Ok ? "PASS" : "FAIL") + " 提示最多 2 条：连续 ShowToast 后 Notices 子物体=" + noticesNow + "（推入前=" + noticesBeforePush + "）、最旧被替换、最新「" + newestMsg + "」可见、每条 Notice 高 56–60；2.6s 自动销毁（协程）");

// 12) 钱不足（100）：全部按钮同实例禁用（含已满级 clawSpeed）；点道具按钮不生效（余额/幸运次数/提示不变）；实例不变
store.State.money = 100; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
var snap8a = snap(); bool same8 = sameSnap(snap5b, snap8a);
bool allDisabled = true; string stillOn = "";
foreach (var n in cellNames) { if (enabledOf(n)) { allDisabled = false; if (stillOn.Length < 80) stillOn += " " + n; } }
long moneyBeforeClick100 = store.State.money; int feverBeforeClick100 = store.State.feverCharges; int noticesBeforeClick100 = noticesTf != null ? noticesTf.childCount : -1;
if (buyOf("Consumable_fever_charm") != null) buyOf("Consumable_fever_charm").onClick.Invoke();
if (buyOf("Upgrade_clawSize") != null) buyOf("Upgrade_clawSize").onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool clickIgnored = store.State.money == moneyBeforeClick100 && store.State.feverCharges == feverBeforeClick100 && sameSnap(snap8a, snap())
    && (noticesTf != null && noticesTf.childCount == noticesBeforeClick100) && balanceT != null && balanceT.text == CatchDoll.Data.CollectibleDatabase.FormatMoney(100);
lines.Add((allDisabled && clickIgnored && same8 ? "PASS" : "FAIL") + " 钱不足（100）：全部按钮同实例禁用（含已满级 clawSpeed" + stillOn + "）、点道具/升级按钮不生效（余额/幸运次数/提示不变）、实例与子物体数不变、余额「" + (balanceT != null ? balanceT.text : "?") + "」" + snapDiff(snap5b, snap8a));

// 收尾：钱留在 5,000,000（<1亿）、关面板、清空提示 → 交给 check-roam
store.State.money = 5_000_000; hud.RefreshHUD();
if (boxCloseBtn != null) boxCloseBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
if (noticesTf != null) { while (noticesTf.childCount > 0) { var c = noticesTf.GetChild(0); c.gameObject.SetActive(false); c.SetParent(null, false); UnityEngine.Object.Destroy(c.gameObject); } }
return string.Join("\n", lines);
