// 入仓品质区分检查（隔离 HUD，不改正式存档）：普通/优质/稀有/混合的文案、Toast accent、token 颜色/尺寸/形状/数量、入口光晕/光环/外圈/脉冲时长与放大、脉冲结束回常驻、仓库/徽标。预计 11 PASS；run 约 17.8K 字符。
// 前置：setup-100.csx；建议顺序 setup-100 → check-run → check-menu → check-collect → check-shop → check-roam（本脚本开头 ResetSave 清空库存/仓库；结尾清空在飞 token/提示并保留已入仓娃娃，check-shop 会再 ResetSave）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var lines = new System.Collections.Generic.List<string>();
System.Func<UnityEngine.Transform, string, UnityEngine.Transform> findDeep = null;
findDeep = (root, name) => { if (root == null) return null; if (root.name == name) return root; for (int i = 0; i < root.childCount; i++) { var hit = findDeep(root.GetChild(i), name); if (hit != null) return hit; } return null; };
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> findText = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<TMPro.TMP_Text>() : null; };
System.Func<UnityEngine.Color, UnityEngine.Color, bool> near = (a, b) => UnityEngine.Mathf.Abs(a.r - b.r) <= 0.02f && UnityEngine.Mathf.Abs(a.g - b.g) <= 0.02f && UnityEngine.Mathf.Abs(a.b - b.b) <= 0.02f;
System.Func<UnityEngine.Color, string> hex = c => "#" + UnityEngine.ColorUtility.ToHtmlStringRGB(c);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var clearTokensM = typeof(CatchDoll.UI.GameHUDController).GetMethod("ClearFlyTokens", flags);
var updateEntryM = typeof(CatchDoll.UI.GameHUDController).GetMethod("UpdateEntryAnimation", flags);
var pulseField = typeof(CatchDoll.UI.GameHUDController).GetField("_entryPulse", flags);
var pulseTierField = typeof(CatchDoll.UI.GameHUDController).GetField("_pulseTier", flags);
var flyField = typeof(CatchDoll.UI.GameHUDController).GetField("_flyTokens", flags);
if (hud.IsPaused) hud.ResumeGame();
if (g != null && g.IsOpen) { g.SkipPresentation(); g.Close(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (hud.IsStartScreenVisible) hud.BeginGame();
store.ResetSave();
hud.EnterClawMode();
hud.RefreshHUD();
UnityEngine.Canvas.ForceUpdateCanvases();
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
var noticesTf = go.transform.Find("GalleryHUDCanvas/TopOverlay/Notices");
var boxEntryRt = safe != null ? safe.Find("EntryDock/BoxEntry") as UnityEngine.RectTransform : null;
var flyLayer = safe != null ? safe.Find("FlyTokens") : null;
var boxGlowImg = boxEntryRt != null ? findDeep(boxEntryRt, "BoxGlow")?.GetComponent<UnityEngine.UI.Image>() : null;
var boxRingImg = boxEntryRt != null ? findDeep(boxEntryRt, "BoxRing")?.GetComponent<UnityEngine.UI.Image>() : null;
var boxRingOuterImg = boxEntryRt != null ? findDeep(boxEntryRt, "BoxRingOuter")?.GetComponent<UnityEngine.UI.Image>() : null;
var badgeText = safe != null ? findText(safe, "BoxBadgeText") : null;
System.Action clearNotices = () => { if (noticesTf != null) while (noticesTf.childCount > 0) { var c = noticesTf.GetChild(0); c.gameObject.SetActive(false); c.SetParent(null, false); UnityEngine.Object.Destroy(c.gameObject); } };
System.Action resetVisual = () => { if (clearTokensM != null) clearTokensM.Invoke(hud, null); clearNotices(); pulseField.SetValue(hud, 0f); pulseTierField.SetValue(hud, 0); if (updateEntryM != null) updateEntryM.Invoke(hud, null); UnityEngine.Canvas.ForceUpdateCanvases(); };
System.Func<System.Collections.Generic.List<object>> tokenItems = () => { var list = new System.Collections.Generic.List<object>(); var raw = flyField.GetValue(hud) as System.Collections.IList; if (raw != null) foreach (var it in raw) list.Add(it); return list; };
System.Func<object, UnityEngine.RectTransform> tokRt = it => (UnityEngine.RectTransform)it.GetType().GetField("rt").GetValue(it);
System.Func<object, UnityEngine.Vector2> tokP3 = it => (UnityEngine.Vector2)it.GetType().GetField("p3").GetValue(it);
System.Func<object, UnityEngine.Vector2> tokP0 = it => (UnityEngine.Vector2)it.GetType().GetField("p0").GetValue(it);
System.Func<UnityEngine.RectTransform, string, UnityEngine.UI.Image> tImg = (tok, name) => { var tf = tok.Find(name); return tf != null ? tf.GetComponent<UnityEngine.UI.Image>() : null; };
System.Func<UnityEngine.RectTransform, string, TMPro.TMP_Text> tTxt = (tok, name) => { var tf = tok.Find(name); return tf != null ? tf.GetComponent<TMPro.TMP_Text>() : null; };
System.Func<UnityEngine.Vector2, UnityEngine.Vector2, bool> vNear = (a, b) => UnityEngine.Mathf.Abs(a.x - b.x) <= 0.5f && UnityEngine.Mathf.Abs(a.y - b.y) <= 0.5f;
System.Func<UnityEngine.Transform> newestNotice = () => { if (noticesTf == null) return null; for (int i = noticesTf.childCount - 1; i >= 0; i--) { var n = noticesTf.GetChild(i); if (n.name == "Notice" && n.gameObject.activeInHierarchy) return n; } return null; };
System.Func<string> newestMsg = () => { var n = newestNotice(); var m = n != null ? findText(n, "Message") : null; return m != null ? m.text : ""; };
System.Func<UnityEngine.Color, bool> newestAccentIs = c => { var n = newestNotice(); var a = n != null ? findDeep(n, "Accent") : null; var ai = a != null ? a.GetComponent<UnityEngine.UI.Image>() : null; return ai != null && near(ai.color, c) && ai.color.a > 0.95f; };
System.Func<int, CatchDoll.Data.StashedDoll> mk = tier => new CatchDoll.Data.StashedDoll { tier = tier, name = "品质验收" + tier };
System.Action<int[]> collectTiers = tiers => { var list = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>(); foreach (var t in tiers) list.Add(mk(t)); hud.NotifyDollsCollectedForTests(list); UnityEngine.Canvas.ForceUpdateCanvases(); };
clearNotices(); resetVisual();
float scale0 = 0f, scale1 = 0f, scale2 = 0f, size0 = 0f, size1 = 0f, size2 = 0f;
int cnt0 = 0, cnt1 = 0, cnt2 = 0;

// 1) 普通（1 只 tier0）：文案无后缀；Toast accent=Mint；仓库/徽标更新；提示卡深边奶油底保持
resetVisual();
int stash0 = store.State.dollStash.Count;
collectTiers(new[] { 0 });
int stash1 = store.State.dollStash.Count;
var n1 = newestNotice(); var n1Frame = n1 != null ? n1.Find("NoticeFrame") : null; var n1Body = n1Frame != null ? n1Frame.Find("NoticeBody") : null;
bool n1Style = n1Frame != null && n1Frame.GetComponent<UnityEngine.UI.Image>() != null && n1Frame.GetComponent<UnityEngine.UI.Image>().color.r < 0.35f
    && n1Body != null && n1Body.GetComponent<UnityEngine.UI.Image>() != null && n1Body.GetComponent<UnityEngine.UI.Image>().color.r > 0.9f && n1Body.GetComponent<UnityEngine.UI.Image>().color.b > 0.85f;
bool c1 = hud.LastCollectTier == 0 && hud.LastCollectTitle == "入仓 +1 只" && near(hud.LastCollectAccent, CatchDoll.UI.GalleryUI.Mint)
    && stash1 == stash0 + 1 && badgeText != null && badgeText.text == stash1.ToString()
    && newestMsg() == "入仓 +1 只" && newestAccentIs(CatchDoll.UI.GalleryUI.Mint)
    && noticesTf != null && noticesTf.childCount >= 1 && noticesTf.childCount <= 2;
lines.Add((c1 && n1Style ? "PASS" : "FAIL") + " 普通入仓（1 只 tier0）：文案「" + hud.LastCollectTitle + "」（无后缀）、accent=" + hex(hud.LastCollectAccent) + "=Mint、仓库=" + stash1 + "、徽标=" + (badgeText != null ? badgeText.text : "?") + "、提示卡 accent=Mint 且深边奶油底保持=" + n1Style + "、Notices=" + (noticesTf != null ? noticesTf.childCount : -1));

// 2) 普通 token/入口（沿用现有奶油金币/脉冲）：1 枚 44px 根、光晕 Butter76(α0.70)、圆金币 Butter34、内圆 CreamWhite25、★ StrawberryDeep16、无星光；入口光晕 Peach/光环 StrawberryLight(α0.82)/无外圈、放大 1.12、脉冲 0.55s=1.00；token p3=BoxEntry
var items1 = tokenItems();
float pulse0 = (float)pulseField.GetValue(hud);
scale0 = boxEntryRt != null ? boxEntryRt.localScale.x : 0f;
bool c2 = items1.Count == 1 && hud.PendingTokenCount == 1 && hud.LastCollectTokenCount == 1 && UnityEngine.Mathf.Abs(hud.LastCollectPulseDuration - 0.55f) <= 0.001f && UnityEngine.Mathf.Abs(pulse0 - 1f) <= 0.01f;
string d2 = "";
if (items1.Count == 1)
{
    var tok = tokRt(items1[0]);
    var glow = tImg(tok, "TokenGlow"); var coin = tImg(tok, "TokenCoin"); var inner = tImg(tok, "TokenInner"); var star = tTxt(tok, "TokenStar");
    UnityEngine.Vector2 target = flyLayer != null && boxEntryRt != null ? (UnityEngine.Vector2)flyLayer.InverseTransformPoint(boxEntryRt.position) : UnityEngine.Vector2.zero;
    bool tokOk = tok != null && UnityEngine.Mathf.Abs(tok.sizeDelta.x - 44f) <= 0.5f
        && glow != null && glow.sprite == CatchDoll.UI.GachaVisualStyle.Disc && near(glow.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(glow.color.a - 0.70f) <= 0.02f && UnityEngine.Mathf.Abs(glow.rectTransform.rect.width - 76f) <= 1.5f
        && coin != null && coin.sprite == CatchDoll.UI.GachaVisualStyle.Circle && near(coin.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(coin.rectTransform.rect.width - 34f) <= 1.5f
        && inner != null && inner.sprite == CatchDoll.UI.GachaVisualStyle.Circle && near(inner.color, CatchDoll.UI.GalleryUI.CreamWhite) && UnityEngine.Mathf.Abs(inner.rectTransform.rect.width - 25f) <= 1.5f
        && star != null && star.text == "★" && near(star.color, CatchDoll.UI.GalleryUI.StrawberryDeep) && star.fontSizeMax >= 15.5f && star.fontSizeMax <= 16.5f
        && tok.Find("TokenSparkle") == null && vNear(tokP3(items1[0]), target);
    size0 = coin != null ? coin.rectTransform.rect.width : 0f; cnt0 = items1.Count;
    bool entryOk = boxGlowImg != null && near(boxGlowImg.color, CatchDoll.UI.GalleryUI.Peach) && boxGlowImg.color.a >= 0.80f && boxGlowImg.color.a <= 0.95f
        && boxRingImg != null && near(boxRingImg.color, CatchDoll.UI.GalleryUI.StrawberryLight) && UnityEngine.Mathf.Abs(boxRingImg.color.a - 0.82f) <= 0.03f
        && boxRingOuterImg != null && boxRingOuterImg.color.a <= 0.01f && UnityEngine.Mathf.Abs(scale0 - 1.12f) <= 0.01f;
    c2 = c2 && tokOk && entryOk;
    d2 = " token=1/44px 光晕=" + (glow != null ? hex(glow.color) : "?") + "/" + (glow != null ? glow.rectTransform.rect.width.ToString("F0") : "?") + " 金币=圆/" + (coin != null ? coin.rectTransform.rect.width.ToString("F0") : "?") + " 内圆=圆/" + (inner != null ? inner.rectTransform.rect.width.ToString("F0") : "?") + " 星字=" + (star != null ? hex(star.color) + "/" + star.fontSizeMax.ToString("F0") + "「" + star.text + "」" : "?")
        + " 无星光=" + (tok.Find("TokenSparkle") == null) + " 入口光晕=" + (boxGlowImg != null ? hex(boxGlowImg.color) : "?") + "(α" + (boxGlowImg != null ? boxGlowImg.color.a.ToString("F2") : "?") + ") 光环=" + (boxRingImg != null ? hex(boxRingImg.color) + "(α" + boxRingImg.color.a.ToString("F2") + ")" : "?") + " 外圈α=" + (boxRingOuterImg != null ? boxRingOuterImg.color.a.ToString("F2") : "?") + " 放大=" + scale0.ToString("F2") + " 脉冲=" + pulse0.ToString("F2") + "/0.55s 飞行目标=" + tokP3(items1[0]).ToString() + "=BoxEntry " + target.ToString();
}
lines.Add((c2 ? "PASS" : "FAIL") + " 普通入仓动效：1 枚 44px 奶油金币（圆 34/光晕 Butter76/内圆 CreamWhite25/★ StrawberryDeep16/无星光）、入口光晕 Peach+光环 StrawberryLight(α0.82)+无外圈、放大 1.12、脉冲 0.55s=1.00、token 目标=BoxEntry（" + d2 + "）");

// 3) 优质（1 只 tier1）：文案「（含优质娃娃）」；Toast accent=Sky；仓库/徽标更新
resetVisual();
int stash1b = store.State.dollStash.Count;
collectTiers(new[] { 1 });
int stash2 = store.State.dollStash.Count;
bool c3 = hud.LastCollectTier == 1 && hud.LastCollectTitle == "入仓 +1 只（含优质娃娃）" && near(hud.LastCollectAccent, CatchDoll.UI.GalleryUI.Sky)
    && stash2 == stash1b + 1 && badgeText != null && badgeText.text == stash2.ToString()
    && newestMsg() == "入仓 +1 只（含优质娃娃）" && newestAccentIs(CatchDoll.UI.GalleryUI.Sky) && noticesTf != null && noticesTf.childCount <= 2;
lines.Add((c3 ? "PASS" : "FAIL") + " 优质入仓（1 只 tier1）：文案「" + hud.LastCollectTitle + "」（含优质娃娃）、accent=" + hex(hud.LastCollectAccent) + "=Sky、仓库=" + stash2 + "、徽标=" + (badgeText != null ? badgeText.text : "?") + "、提示卡 accent=Sky、Notices=" + (noticesTf != null ? noticesTf.childCount : -1));

// 4) 优质 token/入口：2 枚（略多）48px 根、光晕 Sky86(α0.74)、圆金 Butter38、内圆 CreamWhite27、★ Sky17、无星光；入口光晕 Sky/光环 Sky(α0.82)/无外圈、放大 1.16、脉冲 0.72s=1.00
var items2 = tokenItems();
float pulse1 = (float)pulseField.GetValue(hud);
scale1 = boxEntryRt != null ? boxEntryRt.localScale.x : 0f;
bool c4 = items2.Count == 2 && hud.PendingTokenCount == 2 && hud.LastCollectTokenCount == 2 && UnityEngine.Mathf.Abs(hud.LastCollectPulseDuration - 0.72f) <= 0.001f && UnityEngine.Mathf.Abs(pulse1 - 1f) <= 0.01f;
string d4 = "";
if (items2.Count == 2)
{
    bool allTok = true;
    for (int ti = 0; ti < items2.Count; ti++)
    {
        var tok = tokRt(items2[ti]);
        var glow = tImg(tok, "TokenGlow"); var coin = tImg(tok, "TokenCoin"); var inner = tImg(tok, "TokenInner"); var star = tTxt(tok, "TokenStar");
        UnityEngine.Vector2 target = flyLayer != null && boxEntryRt != null ? (UnityEngine.Vector2)flyLayer.InverseTransformPoint(boxEntryRt.position) : UnityEngine.Vector2.zero;
        bool ok = tok != null && UnityEngine.Mathf.Abs(tok.sizeDelta.x - 48f) <= 0.5f
            && glow != null && glow.sprite == CatchDoll.UI.GachaVisualStyle.Disc && near(glow.color, CatchDoll.UI.GalleryUI.Sky) && UnityEngine.Mathf.Abs(glow.color.a - 0.74f) <= 0.02f && UnityEngine.Mathf.Abs(glow.rectTransform.rect.width - 86f) <= 1.5f
            && coin != null && coin.sprite == CatchDoll.UI.GachaVisualStyle.Circle && near(coin.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(coin.rectTransform.rect.width - 38f) <= 1.5f
            && inner != null && inner.sprite == CatchDoll.UI.GachaVisualStyle.Circle && near(inner.color, CatchDoll.UI.GalleryUI.CreamWhite) && UnityEngine.Mathf.Abs(inner.rectTransform.rect.width - 27f) <= 1.5f
            && star != null && star.text == "★" && near(star.color, CatchDoll.UI.GalleryUI.Sky) && star.fontSizeMax >= 16.5f && star.fontSizeMax <= 17.5f
            && tok.Find("TokenSparkle") == null && vNear(tokP3(items2[ti]), target);
        if (!ok) { allTok = false; if (d4.Length < 80) d4 += " 第" + ti + "枚不符"; }
        if (ti == 0) { size1 = coin != null ? coin.rectTransform.rect.width : 0f; }
    }
    cnt1 = items2.Count;
    bool entryOk = boxGlowImg != null && near(boxGlowImg.color, CatchDoll.UI.GalleryUI.Sky) && boxGlowImg.color.a >= 0.87f && boxGlowImg.color.a <= 1.0f
        && boxRingImg != null && near(boxRingImg.color, CatchDoll.UI.GalleryUI.Sky) && UnityEngine.Mathf.Abs(boxRingImg.color.a - 0.82f) <= 0.03f
        && boxRingOuterImg != null && boxRingOuterImg.color.a <= 0.01f && UnityEngine.Mathf.Abs(scale1 - 1.16f) <= 0.01f;
    c4 = c4 && allTok && entryOk;
    d4 += " token=2 枚/48px 光晕Sky/86(α0.74) 金币=圆/38 内圆=圆/27 星字=Sky/17 无星光=" + (tokRt(items2[0]).Find("TokenSparkle") == null)
        + " 入口光晕=" + (boxGlowImg != null ? hex(boxGlowImg.color) : "?") + "(α" + (boxGlowImg != null ? boxGlowImg.color.a.ToString("F2") : "?") + ") 光环=" + (boxRingImg != null ? hex(boxRingImg.color) + "(α" + boxRingImg.color.a.ToString("F2") + ")" : "?") + " 外圈α=" + (boxRingOuterImg != null ? boxRingOuterImg.color.a.ToString("F2") : "?") + " 放大=" + scale1.ToString("F2") + " 脉冲=" + pulse1.ToString("F2") + "/0.72s";
}
lines.Add((c4 ? "PASS" : "FAIL") + " 优质入仓动效：2 枚（略多）48px 暖金圆币（38/光晕 Sky86/内圆 27/★ Sky17/无星光）、入口光晕 Sky+光环 Sky(α0.82)+无外圈、放大 1.16、脉冲 0.72s=1.00（" + d4 + "）");

// 5) 稀有（1 只 tier2）：文案「（含稀有娃娃）」；Toast accent=Strawberry；仓库/徽标更新
resetVisual();
int stash2b = store.State.dollStash.Count;
collectTiers(new[] { 2 });
int stash3 = store.State.dollStash.Count;
bool c5 = hud.LastCollectTier == 2 && hud.LastCollectTitle == "入仓 +1 只（含稀有娃娃）" && near(hud.LastCollectAccent, CatchDoll.UI.GalleryUI.Strawberry)
    && stash3 == stash2b + 1 && badgeText != null && badgeText.text == stash3.ToString()
    && newestMsg() == "入仓 +1 只（含稀有娃娃）" && newestAccentIs(CatchDoll.UI.GalleryUI.Strawberry) && noticesTf != null && noticesTf.childCount <= 2;
lines.Add((c5 ? "PASS" : "FAIL") + " 稀有入仓（1 只 tier2）：文案「" + hud.LastCollectTitle + "」（含稀有娃娃）、accent=" + hex(hud.LastCollectAccent) + "=Strawberry、仓库=" + stash3 + "、徽标=" + (badgeText != null ? badgeText.text : "?") + "、提示卡 accent=Strawberry、Notices=" + (noticesTf != null ? noticesTf.childCount : -1));

// 6) 稀有 token/入口：5 枚（更多）52px 根、光晕 StrawberryLight100(α0.78)、金星星形 Butter46、内星 Strawberry32、★ CreamWhite20 + TokenSparkle/TokenSparkle2 星光；入口光晕 Strawberry/光环 Butter(α0.92)+外圈 StrawberryLight(α0.55)扩散、放大 1.20、脉冲 0.90s=1.00
var items3 = tokenItems();
float pulse2 = (float)pulseField.GetValue(hud);
scale2 = boxEntryRt != null ? boxEntryRt.localScale.x : 0f;
bool c6 = items3.Count == 5 && hud.PendingTokenCount == 5 && hud.LastCollectTokenCount == 5 && UnityEngine.Mathf.Abs(hud.LastCollectPulseDuration - 0.90f) <= 0.001f && UnityEngine.Mathf.Abs(pulse2 - 1f) <= 0.01f;
string d6 = "";
if (items3.Count == 5)
{
    bool allTok = true;
    for (int ti = 0; ti < items3.Count; ti++)
    {
        var tok = tokRt(items3[ti]);
        var glow = tImg(tok, "TokenGlow"); var coin = tImg(tok, "TokenCoin"); var inner = tImg(tok, "TokenInner"); var star = tTxt(tok, "TokenStar");
        var sp = tImg(tok, "TokenSparkle"); var sp2 = tImg(tok, "TokenSparkle2");
        UnityEngine.Vector2 target = flyLayer != null && boxEntryRt != null ? (UnityEngine.Vector2)flyLayer.InverseTransformPoint(boxEntryRt.position) : UnityEngine.Vector2.zero;
        bool ok = tok != null && UnityEngine.Mathf.Abs(tok.sizeDelta.x - 52f) <= 0.5f
            && glow != null && glow.sprite == CatchDoll.UI.GachaVisualStyle.Disc && near(glow.color, CatchDoll.UI.GalleryUI.StrawberryLight) && UnityEngine.Mathf.Abs(glow.color.a - 0.78f) <= 0.02f && UnityEngine.Mathf.Abs(glow.rectTransform.rect.width - 100f) <= 1.5f
            && coin != null && coin.sprite == CatchDoll.UI.GachaVisualStyle.Star && near(coin.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(coin.rectTransform.rect.width - 46f) <= 1.5f
            && inner != null && inner.sprite == CatchDoll.UI.GachaVisualStyle.Star && near(inner.color, CatchDoll.UI.GalleryUI.Strawberry) && UnityEngine.Mathf.Abs(inner.rectTransform.rect.width - 32f) <= 1.5f
            && star != null && star.text == "★" && near(star.color, CatchDoll.UI.GalleryUI.CreamWhite) && star.fontSizeMax >= 19.5f && star.fontSizeMax <= 20.5f
            && sp != null && sp.sprite == CatchDoll.UI.GachaVisualStyle.Star && near(sp.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(sp.rectTransform.rect.width - 22f) <= 1.5f
            && sp2 != null && sp2.sprite == CatchDoll.UI.GachaVisualStyle.Star && near(sp2.color, CatchDoll.UI.GalleryUI.CreamWhite) && UnityEngine.Mathf.Abs(sp2.rectTransform.rect.width - 14f) <= 1.5f
            && vNear(tokP3(items3[ti]), target);
        if (!ok) { allTok = false; if (d6.Length < 80) d6 += " 第" + ti + "枚不符"; }
        if (ti == 0) { size2 = coin != null ? coin.rectTransform.rect.width : 0f; }
    }
    cnt2 = items3.Count;
    bool entryOk = boxGlowImg != null && near(boxGlowImg.color, CatchDoll.UI.GalleryUI.Strawberry) && boxGlowImg.color.a >= 0.95f && boxGlowImg.color.a <= 1.0f
        && boxRingImg != null && near(boxRingImg.color, CatchDoll.UI.GalleryUI.Butter) && UnityEngine.Mathf.Abs(boxRingImg.color.a - 0.92f) <= 0.03f
        && boxRingOuterImg != null && near(boxRingOuterImg.color, CatchDoll.UI.GalleryUI.StrawberryLight) && UnityEngine.Mathf.Abs(boxRingOuterImg.color.a - 0.55f) <= 0.03f
        && boxRingOuterImg.rectTransform.rect.width > (boxRingImg != null ? boxRingImg.rectTransform.rect.width : 999f) && UnityEngine.Mathf.Abs(scale2 - 1.20f) <= 0.01f;
    c6 = c6 && allTok && entryOk;
    d6 += " token=5 枚/52px 光晕StrawberryLight/100(α0.78) 金币=星/46 内星=星/32 星字=CreamWhite/20 星光=星/22+星/14"
        + " 入口光晕=" + (boxGlowImg != null ? hex(boxGlowImg.color) : "?") + "(α" + (boxGlowImg != null ? boxGlowImg.color.a.ToString("F2") : "?") + ") 光环=" + (boxRingImg != null ? hex(boxRingImg.color) + "(α" + boxRingImg.color.a.ToString("F2") + ")" : "?") + " 外圈=" + (boxRingOuterImg != null ? hex(boxRingOuterImg.color) + "(α" + boxRingOuterImg.color.a.ToString("F2") + ")" : "?") + " 放大=" + scale2.ToString("F2") + " 脉冲=" + pulse2.ToString("F2") + "/0.90s";
}
lines.Add((c6 ? "PASS" : "FAIL") + " 稀有入仓动效：5 枚（更多）52px 金色星形（星 46/草莓内星 32/光晕 StrawberryLight100/★ CreamWhite20/两枚星光）、入口光晕 Strawberry+光环 Butter(α0.92)+外圈 StrawberryLight(α0.55) 扩散、放大 1.20、脉冲 0.90s=1.00（" + d6 + "）");

// 7) 分档汇总：脉冲更久 0.55<0.72<0.90；放大更强 1.12<1.16<1.20；token 更多 1<2<5 且更大 44<48<52（金币 34<38<46）
bool c7 = hud.LastCollectPulseDuration >= 0.90f && 0.55f < 0.72f && 0.72f < 0.90f && scale0 < scale1 && scale1 < scale2 && cnt0 < cnt1 && cnt1 < cnt2 && size0 > 0f && size0 < size1 && size1 < size2;
lines.Add((c7 ? "PASS" : "FAIL") + " 入仓品质分档：脉冲时长 0.55/0.72/0.90s（更久）、放大 1.12/1.16/1.20（更强）、token 1/2/5 枚（更多）、金币 34/38/46px（更大）、根 44/48/52px（实测 " + scale0.ToString("F2") + "/" + scale1.ToString("F2") + "/" + scale2.ToString("F2") + " 枚=" + cnt0 + "/" + cnt1 + "/" + cnt2 + " 币=" + size0.ToString("F0") + "/" + size1.ToString("F0") + "/" + size2.ToString("F0") + "）");

// 8) 脉冲结束回常驻：清零脉冲并刷新 → 光晕回 Peach（待机高亮呼吸 α0.34–0.46）、光环回 StrawberryLight(α0)、外圈 α0、入口缩放回 1（不再保留稀有草莓/金）
pulseField.SetValue(hud, 0f);
pulseTierField.SetValue(hud, 0);
if (updateEntryM != null) updateEntryM.Invoke(hud, null);
UnityEngine.Canvas.ForceUpdateCanvases();
bool c8 = boxGlowImg != null && near(boxGlowImg.color, CatchDoll.UI.GalleryUI.Peach) && boxGlowImg.color.a >= 0.33f && boxGlowImg.color.a <= 0.47f
    && boxRingImg != null && near(boxRingImg.color, CatchDoll.UI.GalleryUI.StrawberryLight) && boxRingImg.color.a <= 0.01f
    && boxRingOuterImg != null && boxRingOuterImg.color.a <= 0.01f
    && boxEntryRt != null && UnityEngine.Mathf.Abs(boxEntryRt.localScale.x - 1f) <= 0.01f && hud.LastCollectTier == 2;
lines.Add((c8 ? "PASS" : "FAIL") + " 脉冲结束回常驻：稀有脉冲结束后光晕回 Peach(α" + (boxGlowImg != null ? boxGlowImg.color.a.ToString("F2") : "?") + " 待机呼吸)、光环回 StrawberryLight(α" + (boxRingImg != null ? boxRingImg.color.a.ToString("F2") : "?") + ")、外圈 α=" + (boxRingOuterImg != null ? boxRingOuterImg.color.a.ToString("F2") : "?") + "、入口缩放=" + (boxEntryRt != null ? boxEntryRt.localScale.x.ToString("F2") : "?") + "（LastCollectTier 保留=" + hud.LastCollectTier + "）");

// 9) 混合（普通+优质+稀有）：文案「（含优质、稀有娃娃）」、N=实际 3；动效按最高品质=稀有（星形+星光/外圈/6 枚/脉冲 0.90/放大 1.20）；accent Strawberry；仓库/徽标；Notices≤2 且最新提示正确
resetVisual();
int stash3b = store.State.dollStash.Count;
collectTiers(new[] { 0, 1, 2 });
int stash4 = store.State.dollStash.Count;
var items4 = tokenItems();
float scaleMix = boxEntryRt != null ? boxEntryRt.localScale.x : 0f;
bool mixTok = items4.Count == 6 && hud.LastCollectTokenCount == 6 && hud.PendingTokenCount == 6;
for (int ti = 0; ti < items4.Count; ti++)
{
    var tok = tokRt(items4[ti]);
    var coin = tImg(tok, "TokenCoin"); var sp = tImg(tok, "TokenSparkle");
    UnityEngine.Vector2 target = flyLayer != null && boxEntryRt != null ? (UnityEngine.Vector2)flyLayer.InverseTransformPoint(boxEntryRt.position) : UnityEngine.Vector2.zero;
    if (tok == null || UnityEngine.Mathf.Abs(tok.sizeDelta.x - 52f) > 0.5f || coin == null || coin.sprite != CatchDoll.UI.GachaVisualStyle.Star || sp == null || !vNear(tokP3(items4[ti]), target)) mixTok = false;
}
bool c9 = hud.LastCollectTier == 2 && hud.LastCollectTitle == "入仓 +3 只（含优质、稀有娃娃）" && near(hud.LastCollectAccent, CatchDoll.UI.GalleryUI.Strawberry)
    && stash4 == stash3b + 3 && badgeText != null && badgeText.text == stash4.ToString()
    && newestMsg() == "入仓 +3 只（含优质、稀有娃娃）" && newestAccentIs(CatchDoll.UI.GalleryUI.Strawberry) && noticesTf != null && noticesTf.childCount >= 1 && noticesTf.childCount <= 2
    && mixTok && UnityEngine.Mathf.Abs(hud.LastCollectPulseDuration - 0.90f) <= 0.001f && UnityEngine.Mathf.Abs(scaleMix - 1.20f) <= 0.01f
    && boxGlowImg != null && near(boxGlowImg.color, CatchDoll.UI.GalleryUI.Strawberry) && boxRingImg != null && near(boxRingImg.color, CatchDoll.UI.GalleryUI.Butter)
    && boxRingOuterImg != null && boxRingOuterImg.color.a >= 0.50f && boxRingOuterImg.color.a <= 0.60f;
lines.Add((c9 ? "PASS" : "FAIL") + " 混合入仓（普通+优质+稀有）：文案「" + hud.LastCollectTitle + "」、最高品质=稀有（token " + items4.Count + " 枚星形+星光/52px、外圈α=" + (boxRingOuterImg != null ? boxRingOuterImg.color.a.ToString("F2") : "?") + "、放大=" + scaleMix.ToString("F2") + "、脉冲=" + hud.LastCollectPulseDuration.ToString("F2") + "s）、accent=Strawberry、仓库=" + stash4 + "、徽标=" + (badgeText != null ? badgeText.text : "?") + "、最新提示一致、Notices=" + (noticesTf != null ? noticesTf.childCount : -1));

// 10) 含稀有但无优质（普通+稀有）：文案「（含稀有娃娃）」（不得出现优质）；N=2；稀有动效；token 5 枚（clamp(2+3,5,6)=5）
resetVisual();
int stash4b = store.State.dollStash.Count;
collectTiers(new[] { 0, 2 });
int stash5 = store.State.dollStash.Count;
var items5 = tokenItems();
bool rare5Ok = items5.Count == 5 && hud.LastCollectTokenCount == 5 && hud.PendingTokenCount == 5;
for (int ti = 0; ti < items5.Count; ti++)
{
    var tok = tokRt(items5[ti]);
    var coin = tImg(tok, "TokenCoin"); var sp = tImg(tok, "TokenSparkle");
    if (tok == null || UnityEngine.Mathf.Abs(tok.sizeDelta.x - 52f) > 0.5f || coin == null || coin.sprite != CatchDoll.UI.GachaVisualStyle.Star || sp == null) rare5Ok = false;
}
bool c10 = hud.LastCollectTier == 2 && hud.LastCollectTitle == "入仓 +2 只（含稀有娃娃）" && !hud.LastCollectTitle.Contains("优质") && near(hud.LastCollectAccent, CatchDoll.UI.GalleryUI.Strawberry)
    && stash5 == stash4b + 2 && badgeText != null && badgeText.text == stash5.ToString()
    && newestMsg() == "入仓 +2 只（含稀有娃娃）" && newestAccentIs(CatchDoll.UI.GalleryUI.Strawberry) && noticesTf != null && noticesTf.childCount <= 2 && rare5Ok
    && boxRingOuterImg != null && boxRingOuterImg.color.a >= 0.50f && boxRingOuterImg.color.a <= 0.60f;
lines.Add((c10 ? "PASS" : "FAIL") + " 稀有+普通（无优质）：文案「" + hud.LastCollectTitle + "」（含稀有、不列优质）、N=2、token=" + items5.Count + " 枚（clamp(2+3,5,6)）/52px 星形+星光、外圈 α=" + (boxRingOuterImg != null ? boxRingOuterImg.color.a.ToString("F2") : "?") + "、accent=Strawberry、仓库=" + stash5 + "、徽标=" + (badgeText != null ? badgeText.text : "?"));

// 11) 入仓 token 飞行/计数：全部 token 父节点=FlyTokens 且目标=BoxEntry（从传送门飞向礼盒入口）；PendingTokenCount 与最近飞入数一致；连续入仓提示仍≤2 条且最旧被替换
var items6 = tokenItems();
UnityEngine.Vector2 target6 = flyLayer != null && boxEntryRt != null ? (UnityEngine.Vector2)flyLayer.InverseTransformPoint(boxEntryRt.position) : UnityEngine.Vector2.zero;
bool allParent = true, allTarget = true; bool distinctP0 = false;
if (items6.Count >= 2)
{
    UnityEngine.Vector2 p0a = tokP0(items6[0]), p0b = tokP0(items6[1]);
    distinctP0 = UnityEngine.Mathf.Abs(p0a.x - p0b.x) + UnityEngine.Mathf.Abs(p0a.y - p0b.y) > 1f;
}
for (int ti = 0; ti < items6.Count; ti++)
{
    var rt6 = tokRt(items6[ti]);
    if (rt6 == null || rt6.parent != flyLayer) allParent = false;
    if (!vNear(tokP3(items6[ti]), target6)) allTarget = false;
}
bool c11 = items6.Count == 5 && allParent && allTarget && distinctP0 && hud.PendingTokenCount == items6.Count && hud.LastCollectTokenCount == items6.Count
    && hud.LastCollectTitle == "入仓 +2 只（含稀有娃娃）" && noticesTf != null && noticesTf.childCount >= 1 && noticesTf.childCount <= 2 && newestMsg() == "入仓 +2 只（含稀有娃娃）";
lines.Add((c11 ? "PASS" : "FAIL") + " 入仓 token 飞行/计数：在飞=" + hud.PendingTokenCount + "（飞入数=" + hud.LastCollectTokenCount + "）、父节点=FlyTokens=" + allParent + "、目标=BoxEntry=" + allTarget + "（" + target6.ToString() + "）、起点错开=" + distinctP0 + "、提示≤2 且最新=「" + newestMsg() + "」");

// 收尾：清空在飞 token/提示、脉冲归零（保留已入仓娃娃与 5 万隔离资金 → check-shop 会 ResetSave / check-roam 开头固定补足 2 只）
if (clearTokensM != null) clearTokensM.Invoke(hud, null);
clearNotices();
pulseField.SetValue(hud, 0f);
pulseTierField.SetValue(hud, 0);
if (updateEntryM != null) updateEntryM.Invoke(hud, null);
hud.RefreshHUD();
UnityEngine.Canvas.ForceUpdateCanvases();
return string.Join("\n", lines);
