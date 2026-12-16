// HUD/抽卡 UI 逻辑检查（隔离 HUD，不改正式存档）。前置：setup-100.csx。
// 运行方式：本文件为可读源；execute_code 请运行同目录 check-run.csx（由 make-check-run.py 生成的紧凑版，约 46.5K 字符 / 50.9KB，
// 只做去注释/空白 + 局部变量短名化 + 高频前缀换短调用（FC/TS/MN/MX/AB/RI/AP/IN/IX），字符串与断言逻辑逐字不变，可直接跑、再压缩也仍是 46.5K 字符）。
// 拆分：本脚本覆盖基线断言（含开始页/设置、开盒/抽卡、暂停/图鉴/圆角/进度条）；task-17 的自由区 HUD/入口/1亿钥匙/大门序列断言在 check-roam.csx
//       → 生成 check-roam-run.csx（约 13.8K 字符）。建议一次 Play 内依次运行：check-run.csx（约 102 PASS）→ check-roam-run.csx（16 PASS）。
// 其它脚本（single-detail.csx 等）不需要一起跑；生成器：python .tools/ui-boutique/make-check-run.py（一次生成两份 run）。
// 覆盖：奶油草莓改版 —— 100连开卡顺序/描述隐藏但数据完整/无形态品相/无统计条/无NEW/文字溢出/滚到底；
// 操作说明=键帽+鼠标/拖拽/滚轮图标+短描述键位表（2列×4行，无开盒/商店项）；圆角九宫格自适应（Sliced+fillCenter、有效border≤min边/2、Track/Fill/按钮/面板改尺寸自动更新）；
// 目标进度条=Sliced胶囊+锚点（非Filled，0/1/50/100%圆角自然）；
// 单开居中+完整描述；详情浮层只留右上角关闭（无空白关闭/无提示）；顶栏精简（无副题/旧按钮）；
// 右下角双入口 BoxEntry/ShopEntry 标签/徽标/互不重叠且不挡摇杆下爪；两入口各开共享双Tab并定位对应Tab；
// 商店精简（名称/等级/效果/价格；道具无Tag无长描述）；开盒Tab十连进全屏舞台；入仓 token/徽标/脉冲；
// 暂停菜单：音效 0–100 滑条置顶（默认80/标签/0静音/无PauseSound）+ 图鉴/操作说明一行；操作说明开/关/ESC 回暂停；
// 暂停菜单图鉴（无重新开始按钮）、图鉴详情只留关闭、关闭回暂停（timeScale 保持 0）、重开确认框最上层、继续恢复；
// 开始页改版：无 ControlsBar/WASD 操作提示、品牌+tagline、开始游戏/设置/退出游戏三按钮、设置面板（音效滑条+关闭、ESC 优先关、不暂停/不改 timeScale）；
// 开盒票面去保底提示（无 Pity/TicketRule/「保底」）、保底计数仍推进（仅数值）。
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
// 圆角九宫格自适应检查：圆角 Sprite（带 border 的 Sliced 形状）必须 Sliced + fillCenter + 带 RoundedSliceFitter，
// 且有效 border（sprite.border / pixelsPerUnitMultiplier）每边 ≤ min(rect)/2；Circle/Star/Heart/图标等 Simple 图不算圆角。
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
            if (!typeOk) { badType++; if (badNames.Length < 100) badNames += img.sprite.name + ":" + img.name + "(type=" + img.type + ",fill=" + img.fillCenter + ") "; }
            if (!borderOk) { badBorder++; if (badNames.Length < 100) badNames += img.sprite.name + ":" + img.name + "(eff=" + eff.ToString("F1") + ">half=" + (minEdge * 0.5f).ToString("F1") + ") "; }
            if (!fitterOk) badFitter++;
        }
    return (checkedCount > 0 && badType == 0 && badBorder == 0 && badFitter == 0 ? "PASS" : "FAIL") + " 圆角9-slice[" + tag + "]：圆角Image=" + checkedCount + " 全Sliced/fillCenter、有效border≤min边/2、带适配（非Sliced=" + badType + " 超界=" + badBorder + " 缺适配=" + badFitter + (badNames.Length > 0 ? " 例:" + badNames : "") + "）";
};
UnityEngine.Canvas.ForceUpdateCanvases();

// 1) 100 连：开卡顺序、描述数据、无形态/品相、精简后卡面、无统计条/NEW、横幅/提示只按星级、诊断、文字溢出、滚到底
bool orderOk = g.Cards.Count == g.Batch.Count && g.Cards.Count > 0;
for (int i = 0; i < g.Cards.Count && orderOk; i++)
    if (!object.ReferenceEquals(g.Cards[i].Result, g.Batch[i])) orderOk = false;
lines.Add((orderOk ? "PASS" : "FAIL") + " 100连卡片顺序==ExecuteGachaPull开卡顺序（非价值排序）");
bool descOk = true, noFormOk = true, compactOk = true; string compactBad = "", formBad = "";
bool gachaTextNoForm = true;
foreach (var c in g.Cards)
{
    if (c.Result.item == null || string.IsNullOrEmpty(c.Result.item.desc) || c.descText == null || c.descText.text != c.Result.item.desc) descOk = false;
    // 形态/品相展示已移除：卡面不得有 FormPill/FormLabel/FormAura；类别节点只显示 item.category（不读 condition）。
    if (c.transform.Find("CardVisual/FrontEdge/FormPill") != null || c.transform.Find("CardVisual/FrontEdge/FormLabel") != null || c.transform.Find("CardVisual/FormAura") != null)
    { noFormOk = false; if (formBad.Length < 60) formBad += " [形态节点" + c.nameText?.text + "]"; }
    if (c.conditionText == null || c.conditionText.text != c.Result.item.category)
    { noFormOk = false; if (formBad.Length < 60) formBad += " [类别=" + (c.conditionText != null ? c.conditionText.text : "?") + "]"; }
    bool ok = c.descText != null && !c.descText.gameObject.activeSelf
        && c.conditionText != null && !c.conditionText.gameObject.activeSelf
        && c.newTagRoot == null
        && c.nameText != null && c.nameText.gameObject.activeSelf && !string.IsNullOrEmpty(c.nameText.text) && c.nameText.text == c.Result.item.name
        && c.priceText != null && c.priceText.gameObject.activeSelf && !string.IsNullOrEmpty(c.priceText.text)
        && c.rarityText != null && c.rarityText.gameObject.activeSelf && c.rarityText.text.Contains("★") && c.rarityText.text.Length <= 8
        && c.rarityBadgeBg != null && c.rarityBadgeBg.rectTransform.anchorMax.x - c.rarityBadgeBg.rectTransform.anchorMin.x > 0.8f;
    if (!ok) { compactOk = false; if (compactBad.Length < 60) compactBad += " [" + (c.nameText != null ? c.nameText.text : "?") + "]"; }
}
foreach (var tx in g.cardsPanel.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    string s = tx.text ?? "";
    if (s.Contains("形态") || s.Contains("品相") || s.Contains("成色") || s.Contains("全新品")) { gachaTextNoForm = false; if (formBad.Length < 80) formBad += " [" + tx.name + ":" + s.Substring(0, UnityEngine.Mathf.Min(10, s.Length)) + "]"; }
}
lines.Add((descOk ? "PASS" : "FAIL") + " 100张卡片描述数据与 item.desc 一致（隐藏但可进详情）");
lines.Add((noFormOk && gachaTextNoForm ? "PASS" : "FAIL") + " 100张卡片无形态/品相：无 FormPill/FormLabel/FormAura、无形态/品相/成色/全新品文案，类别=item.category" + formBad);
lines.Add((compactOk ? "PASS" : "FAIL") + " 十连/百连卡面只留 星级/名称/价格（类别与描述隐藏、无NEW标签、星级药丸加宽占满顶部）" + compactBad);
float minPillR = 999f, minCardName = 999f;
foreach (var c in g.Cards) { minPillR = UnityEngine.Mathf.Min(minPillR, c.rarityText.fontSizeMax); minCardName = UnityEngine.Mathf.Min(minCardName, c.nameText.fontSizeMax); }
lines.Add((minPillR >= 16f && minCardName >= 25f ? "PASS" : "FAIL") + " 100连药丸/名称字号：星级≥16 名称≥25（实测 " + minPillR.ToString("F1") + "/" + minCardName.ToString("F1") + "）");
bool gachaNumOk = true;
foreach (var c in g.Cards) if (!isBoldNum(c.priceText) || !isKuaiLe(c.nameText)) gachaNumOk = false;
if (!isBoldNum(g.totalMoneyText) || !isBoldNum(g.critBadgeText) || !isBoldNum(g.bannerTitleText) || !isBoldNum(g.burstBadgeText) || !isBoldNum(g.scrollProgressText) || !isBoldNum(g.btnOpenAgainCount) || string.IsNullOrEmpty(g.btnOpenAgainCount.text)) gachaNumOk = false;
lines.Add((gachaNumOk ? "PASS" : "FAIL") + " 抽卡金额/计数 Noto 粗体：卡片价/总额/整批加价/横幅/拆封数/可见范围/再拆数量（" + (g.btnOpenAgainCount != null ? g.btnOpenAgainCount.text : "?") + "）；卡片名称仍快乐体");
bool noCounts = g.summaryCountsText == null && findDeep(g.cardsPanel.transform, "Counts") == null;
lines.Add((noCounts ? "PASS" : "FAIL") + " 抽卡顶部无稀有度统计条（无 summaryCountsText / Counts 节点）");
// 出货横幅/爪机提示：只按星级（如「6★ 神话出货！」），不拼形态；不含形态/品相文案。
string bannerNow = g.bannerTitleText != null ? g.bannerTitleText.text : "";
bool bannerHasRare = bannerNow.Contains("出货！");
bool bannerRarityHead = false;
if (bannerHasRare) foreach (var rc in CatchDoll.Data.CollectibleDatabase.Rarities.Values) if (bannerNow.Contains(rc.displayName + "出货！")) bannerRarityHead = true;
bool bannerNoForm = !bannerNow.Contains("形态") && !bannerNow.Contains("品相") && (!bannerHasRare || bannerRarityHead);
string burstHintNow = g.burstHintText != null ? g.burstHintText.text : "";
bool burstNoForm = !burstHintNow.Contains("形态") && !burstHintNow.Contains("品相") && !string.IsNullOrEmpty(burstHintNow);
lines.Add((bannerNoForm && burstNoForm ? "PASS" : "FAIL") + " 出货横幅/爪机提示只按星级无形态：横幅=" + bannerNow.Replace("\n", " / ").Substring(0, UnityEngine.Mathf.Min(46, bannerNow.Replace("\n", " / ").Length)) + "… 含星级头=" + bannerRarityHead + " 提示无形态=" + burstNoForm);
// 翻牌时长只按星级：3★ 0.30 / 4★ 0.44 / 5★ 0.62 / 6★ 0.82（同星级不同形态/娃娃应一致）。
bool flipDurationOk = true; string flipBad = "";
foreach (var c in g.Cards)
{
    float want = c.Result.rarity == CatchDoll.Data.RarityTier.Epic4 ? 0.44f : c.Result.rarity == CatchDoll.Data.RarityTier.Legend5 ? 0.62f : c.Result.rarity == CatchDoll.Data.RarityTier.Mythic6 ? 0.82f : 0.30f;
    if (UnityEngine.Mathf.Abs(c.FlipDuration() - want) > 0.001f) { flipDurationOk = false; if (flipBad.Length < 40) flipBad += " [★" + (int)c.Result.rarity + "=" + c.FlipDuration().ToString("F2") + "]"; }
}
lines.Add((flipDurationOk ? "PASS" : "FAIL") + " 翻牌时长只按星级 0.30/0.44/0.62/0.82（无形态加成）" + flipBad);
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

lines.Add(scanRounded(go.transform, "抽卡/100连"));

// 2) 单开：一次结算、重复打开被拒、关闭两次不重付；同时只读校验保底计数仍在推进（10抽5★/45抽6★，界面不显示）
g.Close();
int beforeOpened = store.State.totalOpened;
int pity5Before = store.State.pity5Counter, pity6Before = store.State.pity6Counter;
bool o1 = g.OpenBatch(1);
long moneyAfterOpen = store.State.money;
bool doubleOpen = g.OpenBatch(1);
g.TriggerDollBurst();
g.SkipPresentation();
var pityResult = g.Batch != null && g.Batch.Count > 0 ? g.Batch[0] : null;
int pity5After = store.State.pity5Counter, pity6After = store.State.pity6Counter;
bool pityAdvanceOk = o1 && pityResult != null
    && pity5After == (pityResult.rarity >= CatchDoll.Data.RarityTier.Legend5 ? 0 : pity5Before + 1)
    && pity6After == (pityResult.rarity >= CatchDoll.Data.RarityTier.Mythic6 ? 0 : pity6Before + 1)
    && pity5After >= 0 && pity5After <= 9 && pity6After >= 0 && pity6After <= 44;
g.Close(); g.Close();
bool once = o1 && !doubleOpen && store.State.money == moneyAfterOpen && store.State.totalOpened == beforeOpened + 1;
lines.Add((once ? "PASS" : "FAIL") + " 单开一次结算/重复OpenBatch被拒/关闭两次不重付 spentOpened=" + (store.State.totalOpened - beforeOpened));
lines.Add((pityAdvanceOk ? "PASS" : "FAIL") + " 保底计数仍推进（不显示，仅数值）：5★/6★ 计数 " + pity5Before + "/" + pity6Before + "→" + pity5After + "/" + pity6After + "（本次★" + (pityResult != null ? ((int)pityResult.rarity).ToString() : "?") + "，10抽5★/45抽6★规则保留）");
lines.Add((g.Cards.Count == 0 ? "PASS" : "FAIL") + " 关闭后旧卡片已清理");

// 3) 单开居中 + 完整描述 + 详情只留右上角关闭（无空白关闭/无提示）
g.OpenBatch(1); g.TriggerDollBurst(); g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
var single = g.Cards[0];
var srt = single.transform as UnityEngine.RectTransform;
var center = g.cardsScrollRect.viewport.InverseTransformPoint(srt.TransformPoint(srt.rect.center));
lines.Add((UnityEngine.Mathf.Abs(center.y) < 1f ? "PASS" : "FAIL") + " 单开卡在视口垂直居中 偏移=" + center.y.ToString("F2"));
bool singleNoForm = single.transform.Find("CardVisual/FrontEdge/FormPill") == null && single.transform.Find("CardVisual/FrontEdge/FormLabel") == null && single.transform.Find("CardVisual/FormAura") == null;
bool singleFull = single.descText != null && single.descText.gameObject.activeSelf && single.descText.text == single.Result.item.desc
    && single.conditionText != null && single.conditionText.gameObject.activeSelf && single.conditionText.text == single.Result.item.category && singleNoForm;
lines.Add((singleFull ? "PASS" : "FAIL") + " 单开卡保留完整描述与类别（=item.category，无形态/品相）=" + single.descText.text.Length + "字/" + (single.conditionText != null ? single.conditionText.text : "?"));
var lateMethod = typeof(CatchDoll.UI.HoloCardItem).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (lateMethod != null) lateMethod.Invoke(single, null);
float sR = single.rarityText.fontSizeMax, sN = single.nameText.fontSizeMax, sP = single.priceText.fontSizeMax;
bool singleFontOk = sR >= 20f && sN >= 36f && sP >= 42f && single.descText.fontSizeMax >= 18f && single.descText.fontSizeMin >= 14f && single.conditionText.fontSizeMax >= 16f;
lines.Add((singleFontOk ? "PASS" : "FAIL") + " 单开字号：星级/名/价/描述/类别 " + sR.ToString("F1") + "/" + sN.ToString("F1") + "/" + sP.ToString("F1") + "/" + single.descText.fontSizeMax.ToString("F1") + "（min " + single.descText.fontSizeMin.ToString("F1") + "）/" + single.conditionText.fontSizeMax.ToString("F1"));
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
    var dRarity = findText(detail.transform, "Rarity"); var dMeta = findText(detail.transform, "Meta");
    // 详情去形态/品相：无 FormPill/FormLabel，无形态/品相文案；Meta 仅 item.category；星级药丸加宽。
    bool detailClean = findDeep(detail.transform, "FormPill") == null && findDeep(detail.transform, "FormLabel") == null;
    foreach (var tx in detail.transform.GetComponentsInChildren<TMPro.TMP_Text>(true))
    {
        string s = tx.text ?? "";
        if (s.Contains("形态") || s.Contains("品相") || s.Contains("成色") || s.Contains("全新品")) detailClean = false;
    }
    bool detailMetaOk = dMeta != null && dMeta.text == single.Result.item.category;
    var rarityPillTf = findDeep(detail.transform, "RarityPill") as UnityEngine.RectTransform;
    bool rarityPillWide = rarityPillTf != null && sheetTf != null && rarityPillTf.rect.width > 0.5f * ((UnityEngine.RectTransform)sheetTf).rect.width;
    bool detailFontOk = dCloseLabel != null && dCloseLabel.fontSizeMax >= 18f && isKuaiLe(dCloseLabel) && dDesc != null && dDesc.fontSizeMax >= 20f && dDesc.fontSizeMin >= 15f
        && dPrice != null && dPrice.fontSizeMax >= 30f && isBoldNum(dPrice) && dRarity != null && dRarity.fontSizeMax >= 18f && dMeta != null && dMeta.fontSizeMax >= 17f;
    lines.Add((detailFontOk && detailClean && detailMetaOk && rarityPillWide ? "PASS" : "FAIL") + " 详情无形态/品相、Meta=item.category、星级药丸加宽；字号/字体：关闭快乐体、成交价 Noto 粗体；关闭/描述/价格/星级/Meta ≥18/20/30/18/17（实测 " + (dCloseLabel != null ? dCloseLabel.fontSizeMax.ToString("F0") : "?") + "/" + (dDesc != null ? dDesc.fontSizeMax.ToString("F0") + "(min" + dDesc.fontSizeMin.ToString("F0") + ")" : "?") + "/" + (dPrice != null ? dPrice.fontSizeMax.ToString("F0") : "?") + "/" + (dRarity != null ? dRarity.fontSizeMax.ToString("F0") : "?") + "/" + (dMeta != null ? dMeta.fontSizeMax.ToString("F0") : "?") + " 无形态=" + detailClean + " Meta=" + (dMeta != null ? dMeta.text : "?") + " 药丸加宽=" + rarityPillWide + "）");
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
        badTop.Add(b.name);
    }
bool noTagline = top != null && top.Find("TopTagline") == null;
bool noEscapeBtn = findDeep(go.transform, "Escape") == null;
lines.Add((top != null && badTop.Count == 0 && noTagline && topBtnCount == 0 && noEscapeBtn ? "PASS" : "FAIL") + " 顶栏仅品牌/资金/目标（无按钮、Escape 已删/无副题与全景/商店/图鉴/音效按钮）" + (badTop.Count > 0 ? " 残留:" + string.Join(",", badTop) : ""));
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
bool openPityTextGone = true;
if (openTabTf0 != null) foreach (var tx in openTabTf0.GetComponentsInChildren<TMPro.TMP_Text>(true)) { if ((tx.text ?? "").Contains("保底")) openPityTextGone = false; }
var badgeGo = safe != null ? safe.Find("EntryDock/BoxEntry/BoxBadge") : null;
bool hasDolls = pendingNow > 0;
bool openStateOk = stashCountTf != null && stashEmptyTf != null && badgeGo != null && emptyTextTf != null && kickerTf != null
    && stashCountTf.gameObject.activeSelf == hasDolls && stashEmptyTf.gameObject.activeSelf == !hasDolls && badgeGo.gameObject.activeSelf == hasDolls
    && findText(openTabTf0, "OpenHint") == null;
lines.Add((openStateOk ? "PASS" : "FAIL") + " 开盒非空态：大号数量显示/空态隐藏/徽标显示/无重复提示（待开启=" + pendingNow + "）");
// 保底提示整条移除：无 Pity 节点、TMP 无「保底」；票面去掉保底行/分隔线后重排（无 TicketRule 空线）。
bool openPityGone = pityTf == null && openPityTextGone && findDeep(openTabTf0, "TicketRule") == null;
lines.Add((openPityGone ? "PASS" : "FAIL") + " 开盒票面无保底提示：无 Pity/TicketRule 节点、TMP 无「保底」（Pity=" + (pityTf != null) + " 文案无保底=" + openPityTextGone + "）");
var stashCountFontT = stashCountTf != null ? stashCountTf.GetComponent<TMPro.TMP_Text>() : null;
bool openFontOk = kickerTf != null && kickerTf.fontSizeMax >= 16f && emptyTextTf != null && emptyTextTf.fontSizeMax >= 18f && stashCountFontT != null && stashCountFontT.fontSizeMax >= 80f
    && findDeep(openTabTf0, "OpenOne") != null && findDeep(openTabTf0, "OpenOne").GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 20f;
lines.Add((openFontOk ? "PASS" : "FAIL") + " 开盒字号：待开启娃娃≥16 空态≥18 大数字≥80 开盒按钮≥20（实测 " + (kickerTf != null ? kickerTf.fontSizeMax.ToString("F0") : "?") + "/" + (emptyTextTf != null ? emptyTextTf.fontSizeMax.ToString("F0") : "?") + "/" + (stashCountFontT != null ? stashCountFontT.fontSizeMax.ToString("F0") : "?") + "）");
var moneyT = top != null ? findText(top, "Money") : null; var goalT = top != null ? findText(top, "Goal") : null; var brandT = top != null ? findText(top, "Brand") : null;
var stashCountTextT = stashCountTf != null ? stashCountTf.GetComponent<TMPro.TMP_Text>() : null;
bool topNumOk = isBoldNum(moneyT) && isBoldNum(goalT) && isKuaiLe(brandT) && isBoldNum(badgeText) && isBoldNum(stashCountTextT) && isKuaiLe(kickerTf) && isKuaiLe(emptyTextTf);
lines.Add((topNumOk ? "PASS" : "FAIL") + " 顶栏/开盒数字：资金/目标/徽标/大号数量 Noto 粗体；品牌/待开启娃娃/空态文案仍快乐体");
lines.Add(scanRounded(go.transform, "HUD(抓取)"));
// 4b) 目标进度条 _escapeFill：Sliced 胶囊 + 锚点宽度（不是 Filled）；0% 隐藏；1%/50%/100% 两端圆角=min边/2 不被压扁。
var goalTrackTf = safe != null ? findDeep(safe, "GoalTrack") : null;
var progressTf = goalTrackTf != null ? findDeep(goalTrackTf, "Progress") : null;
var progressImg = progressTf != null ? progressTf.GetComponent<UnityEngine.UI.Image>() : null;
if (progressImg != null)
{
    long origMoney = store.State.money;
    bool progressOk = progressImg.type == UnityEngine.UI.Image.Type.Sliced && progressImg.sprite != null && progressImg.sprite.name == "胶囊圆角"
        && progressImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null;
    var pNotes = new System.Collections.Generic.List<string>();
    float[] ps = { 0f, 0.01f, 0.5f, 1f };
    foreach (var p in ps)
    {
        store.State.money = (long)(CatchDoll.Data.CollectibleDatabase.GoalMoney * (double)p);
        hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
        var frt = progressImg.rectTransform; float w = frt.rect.width, h = frt.rect.height, minE = UnityEngine.Mathf.Min(w, h);
        if (p <= 0f)
        {
            bool hidden = !progressImg.gameObject.activeSelf;
            progressOk &= hidden; pNotes.Add("0%隐藏=" + hidden);
        }
        else
        {
            float eff = maxSpriteBorder(progressImg) / UnityEngine.Mathf.Max(0.0001f, progressImg.pixelsPerUnitMultiplier);
            float half = minE * 0.5f;
            bool okp = progressImg.gameObject.activeSelf && progressImg.type == UnityEngine.UI.Image.Type.Sliced && minE > 1f && eff <= half + 0.6f && eff >= half - 0.8f;
            progressOk &= okp;
            pNotes.Add(UnityEngine.Mathf.RoundToInt(p * 100f) + "% w=" + w.ToString("F1") + " h=" + h.ToString("F1") + " 圆角=" + eff.ToString("F1") + "/" + half.ToString("F1") + "=" + okp);
        }
    }
    store.State.money = origMoney; hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
    lines.Add((progressOk ? "PASS" : "FAIL") + " 目标进度条(Sliced 胶囊+锚点，非 Filled)：0/1/50/100% 两端圆角自然=min边/2（" + string.Join("；", pNotes) + "）");
}
else lines.Add("FAIL 未找到 GoalTrack/Progress 进度条");

// 5) 双入口定位共享双 Tab 面板 + 商店精简断言
var openTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/OpenTabContent") : null;
var shopTabTf = safe != null ? safe.Find("BoxShopModal/Sheet/SheetBody/ShopTabContent") : null;
if (boxEntry != null) boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool openedBox = hud.IsBoxShopOpen && hud.BoxShopTab == 0 && openTabTf != null && openTabTf.gameObject.activeInHierarchy && shopTabTf != null && !shopTabTf.gameObject.activeInHierarchy;
lines.Add((openedBox ? "PASS" : "FAIL") + " BoxEntry 打开共享面板并定位「开盒」Tab（打开=" + hud.IsBoxShopOpen + " tab=" + hud.BoxShopTab + "）");
lines.Add(scanRounded(go.transform, "开盒面板"));
if (hud.IsBoxShopOpen && tabShop != null) tabShop.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((hud.BoxShopTab == 1 && shopTabTf != null && shopTabTf.gameObject.activeInHierarchy ? "PASS" : "FAIL") + " 面板内 Tab 可切换到「商店」");
lines.Add(scanRounded(go.transform, "商店面板"));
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

// 6) 开盒 Tab 的「十连」按钮：面板收起 → 打开全屏抽卡舞台（10 张）；仓库还有娃娃 → 显示「再拆 N 件」+ 收钱离场在右侧
if (boxEntry != null) boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool reopened = hud.IsBoxShopOpen && hud.BoxShopTab == 0;
int stashBeforeTen = store.State.dollStash.Count;
if (reopened && openTen != null && openTen.interactable) openTen.onClick.Invoke();
bool stageOpened = g.IsOpen;
int cardsAfterTen = 0;
bool tenOpenAgainShown = false, tenClaimRight = false, tenClaimUsable = false;
if (stageOpened)
{
    g.TriggerDollBurst(); cardsAfterTen = g.Cards.Count; g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    int remainTen = store.State.dollStash.Count;
    tenOpenAgainShown = g.btnOpenAgain != null && g.btnOpenAgain.gameObject.activeSelf && g.btnOpenAgain.interactable
        && g.btnOpenAgainCount != null && g.btnOpenAgainCount.gameObject.activeSelf && g.btnOpenAgainCount.text == UnityEngine.Mathf.Min(10, remainTen) + " 件";
    var c10 = g.btnClaimClose != null ? (UnityEngine.RectTransform)g.btnClaimClose.transform : null;
    tenClaimUsable = g.btnClaimClose != null && g.btnClaimClose.gameObject.activeSelf && g.btnClaimClose.interactable;
    tenClaimRight = c10 != null && UnityEngine.Mathf.Abs(c10.anchorMin.x - 0.78f) < 0.01f && UnityEngine.Mathf.Abs(c10.anchorMax.x - 0.975f) < 0.01f;
    g.Close();
}
lines.Add((reopened && stageOpened && !hud.IsBoxShopOpen && cardsAfterTen == UnityEngine.Mathf.Min(10, stashBeforeTen) ? "PASS" : "FAIL") + " 开盒Tab十连：面板收起并打开全屏抽卡舞台 卡片=" + cardsAfterTen + " 面板=" + hud.IsBoxShopOpen);
lines.Add((tenOpenAgainShown && tenClaimRight && tenClaimUsable ? "PASS" : "FAIL") + " 仓库有娃娃：再拆显示「" + (g.btnOpenAgainCount != null ? g.btnOpenAgainCount.text : "?") + "」且可用、收钱离场在右侧(.78–.975)可用（再拆=" + tenOpenAgainShown + " 收钱=" + tenClaimRight + "/" + tenClaimUsable + "）");
UnityEngine.Canvas.ForceUpdateCanvases();

// 6b) 仓库空：再拆按钮直接隐藏（不再显示「仓库空了」），收钱离场补位加宽（.57–.975）且可点关闭
int stashLeft = store.State.dollStash.Count;
bool openedEmpty = stashLeft > 0 && g.OpenBatch(stashLeft);
bool emptyOpenAgainHidden = false, emptyClaimWide = false, emptyClaimUsable = false, closedByClaim = false;
if (openedEmpty)
{
    g.TriggerDollBurst(); g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
    emptyOpenAgainHidden = g.btnOpenAgain != null && !g.btnOpenAgain.gameObject.activeSelf
        && (g.btnOpenAgainCount == null || !g.btnOpenAgainCount.gameObject.activeSelf);
    var cE = g.btnClaimClose != null ? (UnityEngine.RectTransform)g.btnClaimClose.transform : null;
    emptyClaimUsable = g.btnClaimClose != null && g.btnClaimClose.gameObject.activeSelf && g.btnClaimClose.interactable;
    emptyClaimWide = cE != null && UnityEngine.Mathf.Abs(cE.anchorMin.x - 0.57f) < 0.01f && UnityEngine.Mathf.Abs(cE.anchorMax.x - 0.975f) < 0.01f;
    if (emptyClaimUsable) { g.btnClaimClose.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases(); closedByClaim = !g.IsOpen; }
}
lines.Add((openedEmpty && emptyOpenAgainHidden && emptyClaimWide && emptyClaimUsable && closedByClaim ? "PASS" : "FAIL") + " 仓库空：再拆按钮隐藏（无「仓库空了」）、收钱离场补位加宽(.57–.975)且可点关闭（剩余=" + stashLeft + " 隐藏=" + emptyOpenAgainHidden + " 加宽=" + emptyClaimWide + " 可用=" + emptyClaimUsable + " 已关闭=" + closedByClaim + "）");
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
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add(scanRounded(go.transform, "暂停面板"));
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
// 8b) 圆角自适应尺寸变化：细条 Track/Fill（height≈20）与「操作说明」按钮在改 RectTransform 尺寸后 pixelsPerUnitMultiplier 自动更新，恢复后还原。
var volumeTrackTf = sliderTf != null ? findDeep(sliderTf, "Track") as UnityEngine.RectTransform : null;
var volumeFillTf = sliderTf != null ? findDeep(sliderTf, "Fill") as UnityEngine.RectTransform : null;
var trackImg = volumeTrackTf != null ? volumeTrackTf.GetComponent<UnityEngine.UI.Image>() : null;
var fillImg = volumeFillTf != null ? volumeFillTf.GetComponent<UnityEngine.UI.Image>() : null;
bool thinOk = true; string thinDetail = "";
if (trackImg != null && fillImg != null && pauseHelp != null)
{
    float tH = volumeTrackTf.rect.height, tW = volumeTrackTf.rect.width;
    float tEff = maxSpriteBorder(trackImg) / UnityEngine.Mathf.Max(0.0001f, trackImg.pixelsPerUnitMultiplier);
    float tHalf = UnityEngine.Mathf.Min(tW, tH) * 0.5f;
    float fEff = maxSpriteBorder(fillImg) / UnityEngine.Mathf.Max(0.0001f, fillImg.pixelsPerUnitMultiplier);
    float fHalf = UnityEngine.Mathf.Min(volumeFillTf.rect.width, volumeFillTf.rect.height) * 0.5f;
    thinOk = trackImg.type == UnityEngine.UI.Image.Type.Sliced && fillImg.type == UnityEngine.UI.Image.Type.Sliced && tH > 10f && tH < 30f
        && tEff <= tHalf + 0.6f && tEff >= tHalf - 0.8f
        && (volumeFillTf.rect.width <= 1f || (fEff <= fHalf + 0.6f && fEff >= fHalf - 0.8f));
    var ta = volumeTrackTf.anchorMin; var tb = volumeTrackTf.anchorMax; var to = volumeTrackTf.offsetMin; var tp = volumeTrackTf.offsetMax;
    float mBefore = trackImg.pixelsPerUnitMultiplier;
    volumeTrackTf.anchorMin = new UnityEngine.Vector2(ta.x, 0.5f); volumeTrackTf.anchorMax = new UnityEngine.Vector2(tb.x, 0.5f);
    volumeTrackTf.offsetMin = new UnityEngine.Vector2(0f, -4f); volumeTrackTf.offsetMax = new UnityEngine.Vector2(0f, 4f);
    UnityEngine.Canvas.ForceUpdateCanvases();
    float h8 = volumeTrackTf.rect.height, m8 = trackImg.pixelsPerUnitMultiplier;
    float eff8 = maxSpriteBorder(trackImg) / UnityEngine.Mathf.Max(0.0001f, m8);
    bool trackResized = UnityEngine.Mathf.Abs(h8 - 8f) < 0.6f && m8 > mBefore * 1.5f && eff8 <= 4.6f && eff8 >= 3.3f;
    volumeTrackTf.anchorMin = ta; volumeTrackTf.anchorMax = tb; volumeTrackTf.offsetMin = to; volumeTrackTf.offsetMax = tp;
    UnityEngine.Canvas.ForceUpdateCanvases();
    bool trackRestored = UnityEngine.Mathf.Abs(trackImg.pixelsPerUnitMultiplier - mBefore) < 0.03f;
    var btnRt = (UnityEngine.RectTransform)pauseHelp.transform;
    var ba = btnRt.anchorMin; var bb = btnRt.anchorMax; var bo = btnRt.offsetMin; var bp = btnRt.offsetMax;
    var helpBtnImg = pauseHelp.GetComponent<UnityEngine.UI.Image>();
    float bmBefore = helpBtnImg != null ? helpBtnImg.pixelsPerUnitMultiplier : 1f;
    btnRt.anchorMin = new UnityEngine.Vector2(ba.x, 0.5f); btnRt.anchorMax = new UnityEngine.Vector2(bb.x, 0.5f);
    btnRt.offsetMin = new UnityEngine.Vector2(0f, -14f); btnRt.offsetMax = new UnityEngine.Vector2(0f, 14f);
    UnityEngine.Canvas.ForceUpdateCanvases();
    float bh = btnRt.rect.height, bm = helpBtnImg != null ? helpBtnImg.pixelsPerUnitMultiplier : 1f;
    float beff = helpBtnImg != null ? maxSpriteBorder(helpBtnImg) / UnityEngine.Mathf.Max(0.0001f, bm) : 0f;
    bool btnResized = UnityEngine.Mathf.Abs(bh - 28f) < 0.6f && bm > bmBefore * 1.3f && beff <= 14.6f && beff >= 13.3f;
    btnRt.anchorMin = ba; btnRt.anchorMax = bb; btnRt.offsetMin = bo; btnRt.offsetMax = bp;
    UnityEngine.Canvas.ForceUpdateCanvases();
    bool btnRestored = helpBtnImg != null && UnityEngine.Mathf.Abs(helpBtnImg.pixelsPerUnitMultiplier - bmBefore) < 0.03f;
    thinOk &= trackResized && trackRestored && btnResized && btnRestored;
    thinDetail = "Track h=" + tH.ToString("F1") + " 圆角=" + tEff.ToString("F1") + "/" + tHalf.ToString("F1") + " Fill 圆角=" + fEff.ToString("F1") + "/" + fHalf.ToString("F1")
        + "；Track缩到8px→m " + mBefore.ToString("F2") + "→" + m8.ToString("F2") + " 圆角=" + eff8.ToString("F1") + " 恢复=" + trackRestored
        + "；按钮缩到28px→m " + bmBefore.ToString("F2") + "→" + bm.ToString("F2") + " 圆角=" + beff.ToString("F1") + " 恢复=" + btnRestored;
}
lines.Add((thinOk ? "PASS" : "FAIL") + " 细条/按钮圆角自适应：Track/Fill(height≈20) 圆角=高度一半；改尺寸后 multiplier 自动更新、恢复后还原（" + thinDetail + "）");
// 操作说明：键帽/图标 + 短描述（2列×4行）键位表；打开盖在暂停上、timeScale=0；ESC 先关回暂停；关闭按钮回暂停；层级不变。
var helpModalTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/HelpModal");
if (pauseHelp != null) pauseHelp.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool helpOpen = helpModalTf != null && helpModalTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f && pauseMenuTf != null && pauseMenuTf.gameObject.activeInHierarchy;
lines.Add((helpOpen ? "PASS" : "FAIL") + " 操作说明打开：盖在暂停菜单上、暂停保持 timeScale=" + UnityEngine.Time.timeScale);
string helpAll = ""; float minHelpFont = 999f, minDescFont = 999f, minLegendFont = 999f; int helpTexts = 0, descCount = 0, legendCount = 0, captionCount = 0, maxDescLen = 0; bool helpOverflow = false;
UnityEngine.UI.Button helpClose = null;
if (helpModalTf != null)
{
    foreach (var tx in helpModalTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
    {
        if (!tx.gameObject.activeInHierarchy) continue;
        helpTexts++; helpAll += tx.text + "\n"; minHelpFont = UnityEngine.Mathf.Min(minHelpFont, tx.fontSizeMax);
        if (tx.name == "Legend") { legendCount++; minLegendFont = UnityEngine.Mathf.Min(minLegendFont, tx.fontSizeMax); }
        if (tx.name.StartsWith("Caption")) { captionCount++; minLegendFont = UnityEngine.Mathf.Min(minLegendFont, tx.fontSizeMax); }
        if (tx.name.StartsWith("Desc_")) { descCount++; maxDescLen = UnityEngine.Mathf.Max(maxDescLen, tx.text.Length); minDescFont = UnityEngine.Mathf.Min(minDescFont, tx.fontSizeMax); }
        tx.ForceMeshUpdate(); if (tx.isTextOverflowing) helpOverflow = true;
    }
    foreach (var b in helpModalTf.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Close") helpClose = b;
}
string[] keyNames = { "KeyW", "KeyA", "KeyS", "KeyD", "KeyMouse", "KeyDrag", "KeyWheel", "KeyF", "KeySpace", "KeyC", "KeyEsc" };
string keyMissing = ""; int cellCount = 0;
if (helpModalTf != null)
{
    foreach (var kn in keyNames) if (findDeep(helpModalTf, kn) == null) keyMissing += " " + kn;
    foreach (var t in helpModalTf.GetComponentsInChildren<UnityEngine.Transform>(true)) if (t.name.StartsWith("HelpCell_")) cellCount++;
}
// 鼠标/拖拽/滚轮：必须是图形图标（MouseIcon/DragIcon/WheelIcon，Simple+preserveAspect、≥键帽 46px），且不再有开盒/商店图标。
var hmTf = helpModalTf != null ? findDeep(helpModalTf, "KeyMouse") : null;
var hdTf = helpModalTf != null ? findDeep(helpModalTf, "KeyDrag") : null;
var hwTf = helpModalTf != null ? findDeep(helpModalTf, "KeyWheel") : null;
var hmImg = hmTf != null ? hmTf.GetComponent<UnityEngine.UI.Image>() : null;
var hdImg = hdTf != null ? hdTf.GetComponent<UnityEngine.UI.Image>() : null;
var hwImg = hwTf != null ? hwTf.GetComponent<UnityEngine.UI.Image>() : null;
bool glyphOk = hmImg != null && hdImg != null && hwImg != null
    && hmImg.sprite == CatchDoll.UI.GachaVisualStyle.MouseIcon && hdImg.sprite == CatchDoll.UI.GachaVisualStyle.DragIcon && hwImg.sprite == CatchDoll.UI.GachaVisualStyle.WheelIcon
    && hmImg.type == UnityEngine.UI.Image.Type.Simple && hdImg.type == UnityEngine.UI.Image.Type.Simple && hwImg.type == UnityEngine.UI.Image.Type.Simple
    && hmImg.preserveAspect && hdImg.preserveAspect && hwImg.preserveAspect
    && hmImg.rectTransform.rect.height >= 46f && hdImg.rectTransform.rect.height >= 46f && hwImg.rectTransform.rect.height >= 46f;
bool noBoxShopInHelp = helpModalTf != null && findDeep(helpModalTf, "BoxIcon") == null && findDeep(helpModalTf, "ShopIcon") == null;
string[] helpKw = { "WASD", "鼠标", "拖拽", "滚轮", "移动", "环视", "转动视角", "缩放", "F", "空格", "C", "ESC", "接管", "退出操控台", "下爪", "停止", "暂停", "继续" };
string helpMissing = "";
foreach (var kw in helpKw) if (!helpAll.Contains(kw)) helpMissing += " " + kw;
string[] helpForbidden = { "开盒", "商店", "拆娃娃", "买强化", "形态", "品相" };
string helpBad = "";
foreach (var kw in helpForbidden) if (helpAll.Contains(kw)) helpBad += " " + kw;
bool helpContentOk = helpOpen && helpMissing.Length == 0 && helpBad.Length == 0 && !helpOverflow && helpClose != null && keyMissing.Length == 0 && noBoxShopInHelp && glyphOk
    && cellCount == 8 && descCount == 8 && legendCount == 8 && captionCount == 4 && maxDescLen <= 12 && minHelpFont >= 20f && minDescFont >= 20f && minLegendFont >= 20f;
lines.Add((helpContentOk ? "PASS" : "FAIL") + " 操作说明键位表：键帽 8(WASD/F/空格/C/ESC)+图标 3(鼠标/拖拽/滚轮) 格子=" + cellCount + "/8 短描述=" + descCount + " 最长=" + maxDescLen + " 字 标签=" + captionCount + " 最小字号=" + minLegendFont.ToString("F0") + "/" + minDescFont.ToString("F0") + " 无溢出=" + (!helpOverflow) + " 图标正确=" + glyphOk + " 无开盒/商店=" + (noBoxShopInHelp && helpBad.Length == 0) + " 缺关键词=" + (helpMissing.Length > 0 ? helpMissing : "无") + " 缺键帽=" + (keyMissing.Length > 0 ? keyMissing : "无"));
lines.Add(scanRounded(go.transform, "操作说明键位表"));
// 面板尺寸变化：把 HelpCell_0（圆角面板 RoundedPanel）临时缩到 24px 高 → multiplier 自动变大、圆角=12；恢复后还原。
var helpCellTf = helpModalTf != null ? findDeep(helpModalTf, "HelpCell_0") as UnityEngine.RectTransform : null;
bool helpCellResizeOk = false; string helpCellDetail = "";
if (helpCellTf != null)
{
    var cellImg = helpCellTf.GetComponent<UnityEngine.UI.Image>();
    var ca = helpCellTf.anchorMin; var cb = helpCellTf.anchorMax; var co = helpCellTf.offsetMin; var cp = helpCellTf.offsetMax;
    float cH = helpCellTf.rect.height; float cmBefore = cellImg != null ? cellImg.pixelsPerUnitMultiplier : 1f;
    helpCellTf.anchorMin = new UnityEngine.Vector2(ca.x, 0.5f); helpCellTf.anchorMax = new UnityEngine.Vector2(cb.x, 0.5f);
    helpCellTf.offsetMin = new UnityEngine.Vector2(0f, -12f); helpCellTf.offsetMax = new UnityEngine.Vector2(0f, 12f);
    UnityEngine.Canvas.ForceUpdateCanvases();
    float ch = helpCellTf.rect.height, cm = cellImg != null ? cellImg.pixelsPerUnitMultiplier : 1f;
    float ceff = cellImg != null ? maxSpriteBorder(cellImg) / UnityEngine.Mathf.Max(0.0001f, cm) : 0f;
    bool resized = UnityEngine.Mathf.Abs(ch - 24f) < 0.6f && cm > cmBefore * 1.2f && ceff <= 12.6f && ceff >= 11.3f;
    helpCellTf.anchorMin = ca; helpCellTf.anchorMax = cb; helpCellTf.offsetMin = co; helpCellTf.offsetMax = cp;
    UnityEngine.Canvas.ForceUpdateCanvases();
    bool restored = cellImg != null && UnityEngine.Mathf.Abs(cellImg.pixelsPerUnitMultiplier - cmBefore) < 0.03f;
    helpCellResizeOk = resized && restored;
    helpCellDetail = "HelpCell_0 h=" + cH.ToString("F1") + "→" + ch.ToString("F1") + " m " + cmBefore.ToString("F2") + "→" + cm.ToString("F2") + " 圆角=" + ceff.ToString("F1") + " 恢复=" + restored;
}
lines.Add((helpCellResizeOk ? "PASS" : "FAIL") + " 面板圆角自适应：改 HelpCell_0 高度后 multiplier 自动更新、恢复后还原（" + helpCellDetail + "）");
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
UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add(scanRounded(go.transform, "图鉴"));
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
    // 图鉴详情同样无形态/品相（无 FormPill/FormLabel，无形态/品相/成色/全新品文案）。
    bool colDetailClean = findDeep(colDetail.transform, "FormPill") == null && findDeep(colDetail.transform, "FormLabel") == null;
    foreach (var tx in colDetail.GetComponentsInChildren<TMPro.TMP_Text>(true))
    {
        string s = tx.text ?? "";
        if (s.Contains("形态") || s.Contains("品相") || s.Contains("成色") || s.Contains("全新品")) colDetailClean = false;
    }
    if (dc != null) dc.onClick.Invoke();
    bool colDetailClosed = UnityEngine.GameObject.Find("CardDetailOverlay") == null;
    lines.Add((colCardClicked && colDetailOnlyClose && colDetailClosed && colDetailClean && colModalTf.gameObject.activeInHierarchy && hud.IsPaused && UnityEngine.Time.timeScale == 0f ? "PASS" : "FAIL") + " 图鉴详情只保留关闭按钮且无形态/品相（buttons=" + names + " 无形态=" + colDetailClean + "），关闭后回图鉴、暂停保持");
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

// 9) 开始页改版 + 设置面板：无 ControlsBar/WASD 操作提示；品牌+tagline；开始游戏/设置/退出游戏三按钮；
//    设置=音效 0–100 滑条（默认/当前值/0静音/标签/写引擎）+ 关闭；ESC 优先关设置回开始页；不进入暂停、timeScale 不变。
hud.ShowStartScreen();
UnityEngine.Canvas.ForceUpdateCanvases();
var startMenuTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/StartMenu");
var settingsTf = go.transform.Find("GalleryHUDCanvas/MenuRoot/SettingsModal");
float startScale = UnityEngine.Time.timeScale;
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
// 打开设置：SettingsModal 盖在开始页上（MenuRoot 最上层）、开始页三按钮禁点、不暂停/timeScale 不变。
if (startSettingsBtn != null) startSettingsBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool settingsOpen = settingsTf != null && settingsTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && hud.IsBlockingOverlayOpen;
bool startBtnsDisabled = startGameBtn != null && !startGameBtn.interactable && startSettingsBtn != null && !startSettingsBtn.interactable && startQuitBtn != null && !startQuitBtn.interactable;
bool settingsLayer = settingsTf != null && startMenuTf != null && settingsTf.parent == startMenuTf.parent && settingsTf.GetSiblingIndex() > startMenuTf.GetSiblingIndex();
var settingsTitleT = settingsTf != null ? findText(settingsTf, "Title") : null;
var settingsCloseTf = settingsTf != null ? findDeep(settingsTf, "Close") : null;
var settingsCloseBtn = settingsCloseTf != null ? settingsCloseTf.GetComponent<UnityEngine.UI.Button>() : null;
var settingsCloseLabel = settingsCloseTf != null ? settingsCloseTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
var settingsLabelT = settingsTf != null ? findText(settingsTf, "SettingsVolumeLabel") : null;
var settingsSliderTf = settingsTf != null ? findDeep(settingsTf, "SettingsVolume") : null;
var settingsSlider = settingsSliderTf != null ? settingsSliderTf.GetComponent<UnityEngine.UI.Slider>() : null;
int settingsTexts = 0; string settingsAll = "";
if (settingsTf != null) foreach (var tx in settingsTf.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!tx.gameObject.activeInHierarchy) continue;
    tx.ForceMeshUpdate(); settingsTexts++; settingsAll += tx.text + "\n";
}
bool settingsContentOk = settingsTitleT != null && settingsTitleT.text == "设置" && settingsCloseBtn != null && settingsCloseLabel != null && settingsCloseLabel.text == "关闭"
    && settingsLabelT != null && settingsLabelT.text.StartsWith("音效 ") && settingsTexts == 3
    && !settingsAll.Contains("WASD") && !settingsAll.Contains("鼠标") && !settingsAll.Contains("接管") && !settingsAll.Contains("保底");
lines.Add((settingsOpen && startBtnsDisabled && settingsLayer && settingsContentOk ? "PASS" : "FAIL") + " 设置打开：SettingsModal 盖在开始页上、IsBlockingOverlayOpen、开始页三按钮禁点、非暂停/timeScale不变(" + UnityEngine.Time.timeScale + ")、仅「设置」+音效标签+「关闭」无操作提示/保底（文本=" + settingsTexts + " 禁点=" + startBtnsDisabled + " 层级=" + settingsLayer + "）");
int settingsInit = engine != null ? UnityEngine.Mathf.Clamp(engine.MasterVolume, 0, 100) : 80;
bool settingsSliderOk = settingsSlider != null && UnityEngine.Mathf.Approximately(settingsSlider.minValue, 0f) && UnityEngine.Mathf.Approximately(settingsSlider.maxValue, 100f) && settingsSlider.wholeNumbers
    && UnityEngine.Mathf.RoundToInt(settingsSlider.value) == settingsInit && settingsLabelT != null && settingsLabelT.text == "音效 " + settingsInit && isBoldNum(settingsLabelT);
var settingsHitImg = settingsSliderTf != null ? settingsSliderTf.GetComponent<UnityEngine.UI.Image>() : null;
var settingsTrackTf = settingsSliderTf != null ? findDeep(settingsSliderTf, "Track") : null;
var settingsFillTf = settingsSliderTf != null ? findDeep(settingsSliderTf, "Fill") : null;
var settingsHandleTf = settingsSliderTf != null ? findDeep(settingsSliderTf, "Handle") : null;
bool settingsStyleOk = settingsHitImg != null && settingsHitImg.sprite == CatchDoll.UI.GachaVisualStyle.Pill && settingsHitImg.type == UnityEngine.UI.Image.Type.Sliced && settingsHitImg.GetComponent<CatchDoll.UI.RoundedSliceFitter>() != null
    && settingsTrackTf != null && settingsTrackTf.GetComponent<UnityEngine.UI.Image>() != null && settingsTrackTf.GetComponent<UnityEngine.UI.Image>().type == UnityEngine.UI.Image.Type.Sliced
    && settingsFillTf != null && settingsFillTf.GetComponent<UnityEngine.UI.Image>() != null && settingsFillTf.GetComponent<UnityEngine.UI.Image>().type == UnityEngine.UI.Image.Type.Sliced
    && settingsHandleTf != null && settingsHandleTf.GetComponent<UnityEngine.UI.Image>() != null && settingsHandleTf.GetComponent<UnityEngine.UI.Image>().sprite == CatchDoll.UI.GachaVisualStyle.Circle;
lines.Add((settingsSliderOk && settingsStyleOk ? "PASS" : "FAIL") + " 设置滑条：min=0/max=100/整数/当前值=" + (settingsSlider != null ? settingsSlider.value.ToString("F0") : "?") + "（引擎/默认=" + settingsInit + "）/标签「" + (settingsLabelT != null ? settingsLabelT.text : "?") + "」Noto粗体/同暂停样式（奶油底Pill+适配/薄荷轨道/草莓填充/圆钮=" + settingsStyleOk + "）");
bool settingsVolOk = true; string settingsVolDetail = "";
if (settingsSlider != null)
{
    settingsSlider.value = 35f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool s35 = UnityEngine.Mathf.RoundToInt(settingsSlider.value) == 35 && settingsLabelT != null && settingsLabelT.text == "音效 35" && (engine == null || (engine.MasterVolume == 35 && !engine.IsMuted));
    settingsSlider.value = 0f; UnityEngine.Canvas.ForceUpdateCanvases();
    bool s0 = UnityEngine.Mathf.RoundToInt(settingsSlider.value) == 0 && settingsLabelT != null && settingsLabelT.text == "音效 0" && (engine == null || (engine.MasterVolume == 0 && engine.IsMuted));
    settingsSlider.value = origVol; UnityEngine.Canvas.ForceUpdateCanvases();
    bool sRestored = UnityEngine.Mathf.RoundToInt(settingsSlider.value) == origVol && settingsLabelT != null && settingsLabelT.text == "音效 " + origVol && (engine == null || engine.MasterVolume == origVol);
    settingsVolOk = s35 && s0 && sRestored;
    settingsVolDetail = "35→" + s35 + " 0→" + s0 + " 恢复=" + sRestored;
}
lines.Add((settingsVolOk ? "PASS" : "FAIL") + " 设置音量联动：35 更新标签并写引擎、0=静音、恢复原值（原值=" + origVol + "）" + settingsVolDetail);
lines.Add(scanRounded(go.transform, "设置面板"));
// 关闭按钮：回开始页、开始页三按钮恢复可点、非暂停/timeScale 不变、非阻塞。
if (settingsCloseBtn != null) settingsCloseBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool settingsClosed = settingsTf != null && !settingsTf.gameObject.activeInHierarchy && startMenuTf != null && startMenuTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && !hud.IsBlockingOverlayOpen
    && startGameBtn != null && startGameBtn.interactable && startSettingsBtn != null && startSettingsBtn.interactable && startQuitBtn != null && startQuitBtn.interactable;
lines.Add((settingsClosed ? "PASS" : "FAIL") + " 设置「关闭」：回开始页、开始页三按钮恢复可点、非暂停/timeScale不变(" + UnityEngine.Time.timeScale + ")、非阻塞");
// 重开读引擎当前值 + ESC 优先关设置回开始页（不进入暂停、不改 timeScale）。
if (engine != null) engine.SetMasterVolume(35);
if (startSettingsBtn != null) startSettingsBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
int settingsExpectReopen = engine != null ? 35 : 80;
int reopenedVal = settingsSlider != null ? UnityEngine.Mathf.RoundToInt(settingsSlider.value) : -1;
bool reopenOk = settingsTf != null && settingsTf.gameObject.activeInHierarchy && reopenedVal == settingsExpectReopen && settingsLabelT != null && settingsLabelT.text == "音效 " + settingsExpectReopen && startGameBtn != null && !startGameBtn.interactable;
if (settingsSlider != null) settingsSlider.value = origVol;
hud.HandleEscape(); UnityEngine.Canvas.ForceUpdateCanvases();
bool escClosedSettings = settingsTf != null && !settingsTf.gameObject.activeInHierarchy && startMenuTf != null && startMenuTf.gameObject.activeInHierarchy && hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale == startScale && !hud.IsBlockingOverlayOpen
    && startGameBtn != null && startGameBtn.interactable && startSettingsBtn != null && startSettingsBtn.interactable && startQuitBtn != null && startQuitBtn.interactable;
lines.Add((reopenOk && escClosedSettings ? "PASS" : "FAIL") + " 设置重开读当前值+ESC优先关设置：重开值=" + reopenedVal + "（期望" + settingsExpectReopen + "）读当前=" + reopenOk + " ESC关设置=" + escClosedSettings + " paused=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + " 按钮恢复=" + (startGameBtn != null && startGameBtn.interactable));
// 开始游戏：StartGame 进入游戏、菜单收起、timeScale 恢复、非暂停。
if (startGameBtn != null) startGameBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
bool startedOk = !hud.IsStartScreenVisible && !hud.IsPaused && UnityEngine.Time.timeScale > 0f && startMenuTf != null && !startMenuTf.gameObject.activeInHierarchy && settingsTf != null && !settingsTf.gameObject.activeInHierarchy && !hud.IsBlockingOverlayOpen;
lines.Add((startedOk ? "PASS" : "FAIL") + " 开始游戏：StartGame 点击进入游戏、菜单收起、非暂停、timeScale 恢复=" + UnityEngine.Time.timeScale);
return string.Join("\n", lines);
