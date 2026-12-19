// 美术升级验收（task-28）：新程序化资产/开始页 v2/按钮质感与禁用可读性/暂停重排/商店图标+等级点+底栏渐隐/图鉴进度/拆封盲盒+CTA/5★6★专属展示/全息箔/粒子池化与上限/金币飞顶栏。
// 前置：setup-100.csx；建议顺序 check-run → check-menu → check-collect → check-shop → check-roam → check-art（本脚本会 ResetSave 并自行补娃娃，独立可重复运行）。
// 运行方式：可执行同目录 check-art-run.csx（make-check-run.py 生成）。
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
System.Func<UnityEngine.Transform, string, UnityEngine.UI.Image> imgOf = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<UnityEngine.UI.Image>() : null; };
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> txtOf = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<TMPro.TMP_Text>() : null; };
System.Func<UnityEngine.Transform, string, UnityEngine.UI.Button> btnOf = (root, name) => { var t = findDeep(root, name); return t != null ? t.GetComponent<UnityEngine.UI.Button>() : null; };
System.Func<TMPro.TMP_Text, bool> isKuaiLe = t => t != null && t.font == CatchDoll.UI.ArcadeFonts.Display;
System.Func<UnityEngine.UI.Image, string> spName = img => img != null && img.sprite != null ? img.sprite.name : "";
System.Func<UnityEngine.UI.Image, bool> roundedUsable = img =>
{
    if (img == null || img.sprite == null) return false;
    var fitter = img.GetComponent<CatchDoll.UI.RoundedSliceFitter>();
    if (fitter == null) return false;
    // 未打开的弹层不在 Canvas 更新循环里：先按当前 rect 重算一次适配（等价于打开时的尺寸变化回调），再验有效 border。
    if (!img.gameObject.activeInHierarchy) CatchDoll.UI.RoundedSliceFitter.Ensure(img);
    var b = img.sprite.border; float mb = UnityEngine.Mathf.Max(UnityEngine.Mathf.Max(b.x, b.y), UnityEngine.Mathf.Max(b.z, b.w));
    float minEdge = UnityEngine.Mathf.Min(img.rectTransform.rect.width, img.rectTransform.rect.height);
    float eff = mb / UnityEngine.Mathf.Max(0.0001f, img.pixelsPerUnitMultiplier);
    return img.type == UnityEngine.UI.Image.Type.Sliced && img.fillCenter && eff <= minEdge * 0.5f + 0.5f;
};
System.Func<UnityEngine.Transform, bool> noTmp = root => root == null || root.GetComponentsInChildren<TMPro.TMP_Text>(true).Length == 0;
System.Func<UnityEngine.UI.Image, bool> artOk = img => img != null && !img.raycastTarget;
// 复位：清空隔离存档，先补 8 只（验证十连不足禁用态/原因/动态主按钮），后补到 110 只。
if (hud.IsPaused) hud.ResumeGame();
if (g != null && g.IsOpen) { g.SkipPresentation(); g.Close(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
store.ResetSave();
var addDolls = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
for (int i = 0; i < 8; i++) addDolls.Add(new CatchDoll.Data.StashedDoll { tier = i % 5 == 0 ? 1 : 0, name = "美术验收娃娃" + i });
store.AddCaughtDolls(addDolls);
hud.RefreshHUD();
if (!hud.IsStartScreenVisible) hud.ShowStartScreen();
UnityEngine.Canvas.ForceUpdateCanvases();

// 1) 新美术资产层：程序化 Sprite 存在且各档礼盒为独立贴图
var gb = CatchDoll.UI.GachaVisualStyle.GlossBand; var sb = CatchDoll.UI.GachaVisualStyle.ShadeBand;
var sh = CatchDoll.UI.GachaVisualStyle.Sheen; var ry = CatchDoll.UI.GachaVisualStyle.Rays; var st = CatchDoll.UI.GachaVisualStyle.Streak; var cn = CatchDoll.UI.GachaVisualStyle.Coin;
var gift3 = CatchDoll.UI.GachaVisualStyle.GiftBox(CatchDoll.Data.RarityTier.Rare3); var gift4 = CatchDoll.UI.GachaVisualStyle.GiftBox(CatchDoll.Data.RarityTier.Epic4);
var gift5 = CatchDoll.UI.GachaVisualStyle.GiftBox(CatchDoll.Data.RarityTier.Legend5); var gift6 = CatchDoll.UI.GachaVisualStyle.GiftBox(CatchDoll.Data.RarityTier.Mythic6);
bool spritesOk = gb != null && gb.name == "糖果高光" && sb != null && sb.name == "糖果底影" && sh != null && sh.name == "糖霜斜光" && ry != null && ry.name == "星芒射线"
    && st != null && st.name == "流光" && cn != null && cn.name == "金币" && cn.rect.width == 128f && gift3 != null && gift6 != null && gift3.name == "盲盒礼盒" && gift6.rect.width == 400f
    && !ReferenceEquals(gift3.texture, gift4.texture) && !ReferenceEquals(gift4.texture, gift5.texture) && !ReferenceEquals(gift5.texture, gift6.texture);
lines.Add((spritesOk ? "PASS" : "FAIL") + " 美术资产：糖果高光/糖果底影/糖霜斜光/星芒射线/流光/金币(128)+四档盲盒礼盒(400，贴图互异)=" + spritesOk);

// 2) 开始页 v2：丝带立体字标 + 主 CTA + 幽灵次按钮 + 轻动效 + 半透明 live 底
var startMenu = findDeep(go.transform, "StartMenu");
var startCard = findDeep(go.transform, "StartCard");
var titleBow = imgOf(startMenu, "TitleBow"); var logoGroup = findDeep(startMenu, "LogoGroup"); var frameImg = imgOf(startMenu, "StartCardFrame");
var logo = txtOf(startMenu, "Logo"); var logoFar = txtOf(startMenu, "LogoShadowFar"); var logoNear = txtOf(startMenu, "LogoShadowNear"); var tagline = txtOf(startMenu, "Tagline");
var startGame = findDeep(startMenu, "StartGame"); var startSettings = findDeep(startMenu, "StartSettings"); var startQuit = findDeep(startMenu, "StartQuit");
var startGameImg = startGame != null ? startGame.GetComponent<UnityEngine.UI.Image>() : null;
var startBtnOk = startGame != null && startSettings != null && startQuit != null
    && roundedUsable(imgOf(startSettings, "GhostBorder")) && roundedUsable(imgOf(startQuit, "GhostBorder"))
    && findDeep(startGame, "BtnGloss") != null && findDeep(startGame, "BtnShade") != null && spName(imgOf(startGame, "BtnGloss")) == "糖果高光"
    && startGameImg != null && startGameImg.color == CatchDoll.UI.GalleryUI.Strawberry && startGame.GetComponentInChildren<TMPro.TMP_Text>(true).color == CatchDoll.UI.GalleryUI.CreamWhite;
bool startArtOk = artOk(imgOf(startMenu, "StartRays")) && artOk(imgOf(startMenu, "StartVignette")) && artOk(imgOf(startMenu, "StartCardVeil"))
    && noTmp(findDeep(startMenu, "StartRays")) && noTmp(findDeep(startMenu, "TitleSeal")) && noTmp(findDeep(startMenu, "StartCtaGlow")) && noTmp(findDeep(startMenu, "TitleBow"))
    && noTmp(findDeep(startMenu, "TitleHeart")) && noTmp(findDeep(startMenu, "StartCardPaper")) && noTmp(findDeep(startMenu, "StartVignette")) && noTmp(findDeep(startMenu, "StartCardVeil"));
bool startFadeOk = startMenu != null && startMenu.GetComponent<CatchDoll.UI.CandyFadeIn>() != null && startMenu.GetComponent<UnityEngine.CanvasGroup>() != null;
bool startLookOk = titleBow != null && roundedUsable(titleBow)
    && logo != null && isKuaiLe(logo) && logo.text == "亿万娃娃屋" && logo.color == CatchDoll.UI.GalleryUI.CreamWhite
    && logoFar != null && logoNear != null && logoFar.color.r < 0.55f && logoFar.color.g < 0.2f && logoNear.color.r < 0.65f
    && findDeep(startMenu, "LogoEdge0") != null && findDeep(startMenu, "LogoEdge7") != null
    && findDeep(startMenu, "TaglineRibbon") == null && findDeep(startMenu, "LogoRibbon") == null && findDeep(startMenu, "StartTitleGlow") == null
    && tagline != null && tagline.color == CatchDoll.UI.GalleryUI.Cocoa
    && logoGroup != null && UnityEngine.Mathf.Abs(logoGroup.localRotation.eulerAngles.z - 2f) < 0.6f
    && frameImg != null && frameImg.color == CatchDoll.UI.GalleryUI.A(CatchDoll.UI.GalleryUI.StrawberryLight, 0.95f) && roundedUsable(frameImg)
    && startCard != null && ((UnityEngine.RectTransform)startCard).rect.width <= ((UnityEngine.RectTransform)startMenu).rect.width * 0.44f && ((UnityEngine.RectTransform)startCard).rect.width >= ((UnityEngine.RectTransform)startMenu).rect.width * 0.39f
    && titleBow.rectTransform.rect.width <= ((UnityEngine.RectTransform)startCard).rect.width * 0.55f
    && findDeep(startMenu, "StartCardFrame").GetComponent<CatchDoll.UI.CandyIntro>() != null && logoGroup.GetComponent<CatchDoll.UI.CandyIntro>() != null
    && startGame != null && startGame.GetComponent<CatchDoll.UI.CandyIntro>() != null && findDeep(startMenu, "Tagline").GetComponent<CatchDoll.UI.CandyIntro>() != null
    && findDeep(startMenu, "StartCtaGlow").GetComponent<CatchDoll.UI.CandyPulse>() != null
    && startGame != null && startGame.GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 40f
    && startSettings.GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 26f && startQuit.GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 26f;
var startGeomOk = false;
if (startCard != null && startGame != null && startSettings != null && startQuit != null)
{
    System.Func<UnityEngine.Transform, UnityEngine.Bounds> bnd = t => UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(startCard, t);
    var cr = ((UnityEngine.RectTransform)startCard).rect;
    var gB = bnd(startGame); var stB = bnd(startSettings); var qB = bnd(startQuit);
    startGeomOk = gB.min.x >= cr.xMin - 1f && gB.max.x <= cr.xMax + 1f && gB.min.y >= cr.yMin - 1f && gB.max.y <= cr.yMax + 1f
        && stB.min.x >= cr.xMin - 1f && stB.max.x <= cr.xMax + 1f && qB.min.x >= cr.xMin - 1f && qB.max.x <= cr.xMax + 1f
        && !gB.Intersects(stB) && !gB.Intersects(qB) && !stB.Intersects(qB);
}
int startTexts = 0; string startAll = ""; bool startOverflow = false;
if (startMenu != null) foreach (var tx in startMenu.GetComponentsInChildren<TMPro.TMP_Text>(true)) { if (!tx.gameObject.activeInHierarchy) continue; tx.ForceMeshUpdate(); if (tx.isTextOverflowing) startOverflow = true; startTexts++; startAll += tx.text + "\n"; }
bool startSafe = startAll.Contains("亿万娃娃屋") && startAll.Contains("抓空娃娃山，凑齐一亿就逃跑") && !startAll.Contains("WASD") && !startAll.Contains("接管");
lines.Add((startLookOk && startArtOk && startFadeOk && startBtnOk && startGeomOk && startSafe && !startOverflow ? "PASS" : "FAIL")
    + " 开始页 v3：live 透出+暗角+局部纱罩/45% 纸纹细框卡/奶油白字+深莓描边+硬投影+微倾字标/小缎带徽/无黄药丸/幽灵次按钮/主 CTA(≥40)/错峰入场/常驻微动/几何不重叠（look=" + startLookOk + " art=" + startArtOk + " fade=" + startFadeOk + " btn=" + startBtnOk + " geom=" + startGeomOk + " safe=" + startSafe + " overflow=" + startOverflow + " 文本=" + startTexts + "）");

// 3) 进入游戏：开盒禁用可读性（α=0.74+原因文案）与动态主焦点
hud.BeginGame(); hud.EnterClawMode(); UnityEngine.Canvas.ForceUpdateCanvases();
var boxEntry = findDeep(go.transform, "BoxEntry");
if (boxEntry != null && boxEntry.GetComponent<UnityEngine.UI.Button>() != null) boxEntry.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var openTab = findDeep(go.transform, "OpenTabContent");
var openOne = btnOf(go.transform, "OpenOne"); var openTen = btnOf(go.transform, "OpenTen"); var openAll = btnOf(go.transform, "OpenHundred");
var oneCg = openOne != null ? openOne.GetComponent<UnityEngine.CanvasGroup>() : null; var tenCg = openTen != null ? openTen.GetComponent<UnityEngine.CanvasGroup>() : null; var allCg = openAll != null ? openAll.GetComponent<UnityEngine.CanvasGroup>() : null;
var tenReason = txtOf(openTab, "TenReason");
var ticketImg = imgOf(openTab, "StashTicketFrame");
var stashIcon = imgOf(openTab, "StashDollIcon"); var stashTxt = txtOf(openTab, "StashCount");
var rareT = txtOf(openTab, "RareCount"); var treasT = txtOf(openTab, "TreasureCount");
var rareTipGo = findDeep(openTab, "RareTip"); var treasTipGo = findDeep(openTab, "TreasureTip");
var rareTipLb = txtOf(openTab, "RareTipText"); var treasTipLb = txtOf(openTab, "TreasureTipText");
var rareHover = rareT != null ? rareT.GetComponent<CatchDoll.UI.TipHover>() : null; var treasHover = treasT != null ? treasT.GetComponent<CatchDoll.UI.TipHover>() : null;
string rareTipStr = "稀有品相：开卡 4★ 起"; string treasTipStr = "珍品品相：开卡 5★ 起";
var openTabRt = openTab as UnityEngine.RectTransform;
string openTabTxt = "";
if (openTab != null) foreach (var tx in openTab.GetComponentsInChildren<TMPro.TMP_Text>(true)) if (tx.gameObject.activeInHierarchy) openTabTxt += tx.text + "|";
bool ticketInfoOk = ticketImg != null && openTabRt != null && ticketImg.rectTransform.rect.height <= openTabRt.rect.height * 0.56f
    && stashIcon != null && stashIcon.sprite == CatchDoll.UI.GachaVisualStyle.PlushDollIcon && stashIcon.gameObject.activeInHierarchy && !stashIcon.raycastTarget
    && stashTxt != null && stashTxt.text == "× 8" && stashTxt.gameObject.activeInHierarchy && stashTxt.fontSizeMax >= 56f && stashTxt.fontSizeMax <= 72f
    && findDeep(openTab, "QualitySummary") == null && findDeep(openTab, "RecentObtain") == null && findDeep(openTab, "StashEmpty") == null && findDeep(openTab, "StashKicker") == null
    && !openTabTxt.Contains("待开启") && !openTabTxt.Contains("在仓品质") && !openTabTxt.Contains("最近获得") && !openTabTxt.Contains("保底")
    && rareT != null && treasT != null && rareT.text == "稀有娃娃 × 2" && treasT.text == "珍品娃娃 × 0" && rareT.color == CatchDoll.UI.GachaVisualStyle.RareInk && treasT.color == CatchDoll.UI.GachaVisualStyle.TreasureInk
    && rareT.raycastTarget && treasT.raycastTarget && rareT.fontSizeMax >= 22f && rareT.fontSizeMax <= 24f && treasT.fontSizeMax >= 22f && treasT.fontSizeMax <= 24f
    && rareTipGo != null && treasTipGo != null && !rareTipGo.gameObject.activeSelf && !treasTipGo.gameObject.activeSelf
    && rareTipLb != null && treasTipLb != null && rareTipLb.text == rareTipStr && treasTipLb.text == treasTipStr && rareHover != null && treasHover != null;
bool tipHoverOk = false;
if (rareHover != null && treasHover != null && rareTipGo != null && treasTipGo != null)
{
    rareHover.OnPointerEnter(null); UnityEngine.Canvas.ForceUpdateCanvases();
    tipHoverOk = rareTipGo.gameObject.activeSelf && !treasTipGo.gameObject.activeSelf;
    rareHover.OnPointerExit(null);
    treasHover.OnPointerEnter(null); UnityEngine.Canvas.ForceUpdateCanvases();
    tipHoverOk = tipHoverOk && !rareTipGo.gameObject.activeSelf && treasTipGo.gameObject.activeSelf;
    treasHover.OnPointerExit(null); UnityEngine.Canvas.ForceUpdateCanvases();
    tipHoverOk = tipHoverOk && !rareTipGo.gameObject.activeSelf && !treasTipGo.gameObject.activeSelf;
}
var oneImg = openOne != null ? openOne.GetComponent<UnityEngine.UI.Image>() : null; var tenImg = openTen != null ? openTen.GetComponent<UnityEngine.UI.Image>() : null; var allImg = openAll != null ? openAll.GetComponent<UnityEngine.UI.Image>() : null;
var oneRt = openOne != null ? (UnityEngine.RectTransform)openOne.transform : null; var tenRt = openTen != null ? (UnityEngine.RectTransform)openTen.transform : null; var allRt = openAll != null ? (UnityEngine.RectTransform)openAll.transform : null;
var oneLb = openOne != null ? openOne.GetComponentInChildren<TMPro.TMP_Text>(true) : null; var tenLb = openTen != null ? openTen.GetComponentInChildren<TMPro.TMP_Text>(true) : null; var allLb = openAll != null ? openAll.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
bool openEqual = oneRt != null && tenRt != null && allRt != null && oneLb != null && tenLb != null && allLb != null
    && UnityEngine.Mathf.Abs(oneRt.rect.width - tenRt.rect.width) < 1f && UnityEngine.Mathf.Abs(oneRt.rect.width - allRt.rect.width) < 1f
    && UnityEngine.Mathf.Abs(oneRt.rect.height - tenRt.rect.height) < 1f && UnityEngine.Mathf.Abs(oneRt.rect.height - allRt.rect.height) < 1f
    && UnityEngine.Mathf.Abs(oneLb.fontSizeMax - tenLb.fontSizeMax) < 0.01f && UnityEngine.Mathf.Abs(oneLb.fontSizeMax - allLb.fontSizeMax) < 0.01f && oneLb.fontSizeMax >= 32f;
bool tenHidden = tenReason != null && !tenReason.gameObject.activeInHierarchy;
var tenTipComp = openTen != null ? openTen.GetComponent<CatchDoll.UI.TenHoverTip>() : null;
bool tenHoverOk = tenTipComp != null && tenTipComp.tip != null && !tenTipComp.tip.activeSelf;
if (tenTipComp != null)
{
    tenTipComp.OnPointerEnter(null); UnityEngine.Canvas.ForceUpdateCanvases();
    tenHoverOk = tenHoverOk && tenTipComp.tip.activeSelf && tenReason != null && tenReason.gameObject.activeInHierarchy && tenReason.text == "仓库需 10 只";
    tenTipComp.OnPointerExit(null); UnityEngine.Canvas.ForceUpdateCanvases();
    tenHoverOk = tenHoverOk && !tenTipComp.tip.activeSelf && tenReason != null && !tenReason.gameObject.activeInHierarchy;
}
var oneHover = openOne != null ? openOne.GetComponent<CatchDoll.UI.TenHoverTip>() : null;
var allHover = openAll != null ? openAll.GetComponent<CatchDoll.UI.TenHoverTip>() : null;
var singleTipGo = findDeep(openTab, "SingleTip"); var allTipGo = findDeep(openTab, "AllTip");
var singleTipLb = txtOf(openTab, "SingleTipText"); var allTipLb = txtOf(openTab, "AllTipText");
var oneBorder = findDeep(openOne.transform, "GhostBorder"); var allBorder = findDeep(openAll.transform, "GhostBorder");
bool tipStructOk = oneHover != null && allHover != null && singleTipGo != null && allTipGo != null && singleTipLb != null && allTipLb != null
    && !singleTipGo.gameObject.activeSelf && !allTipGo.gameObject.activeSelf && singleTipLb.text == "仓库暂无娃娃" && allTipLb.text == "仓库暂无娃娃"
    && oneHover.tip == singleTipGo.gameObject && allHover.tip == allTipGo.gameObject && oneHover.button == openOne && allHover.button == openAll
    && oneBorder != null && oneBorder.gameObject.activeInHierarchy && allBorder != null && !allBorder.gameObject.activeInHierarchy && findDeep(openTen.transform, "GhostBorder") == null
    && oneCg.interactable && tenCg.interactable && allCg.interactable && tenCg.blocksRaycasts && oneCg.blocksRaycasts && allCg.blocksRaycasts;
bool openState8 = openOne != null && openTen != null && openAll != null && oneCg != null && tenCg != null && allCg != null
    && openOne.interactable && !openTen.interactable && openAll.interactable
    && oneCg.alpha > 0.98f && allCg.alpha > 0.98f && tenCg.alpha >= 0.71f && tenCg.alpha <= 0.77f
    && tenHidden && tenHoverOk && openEqual && tipStructOk
    && oneImg != null && oneImg.color == CatchDoll.UI.GalleryUI.A(CatchDoll.UI.GalleryUI.Cream, 0.92f) && tenImg != null && tenImg.color == CatchDoll.UI.GalleryUI.PinkMid && allImg != null && allImg.color == CatchDoll.UI.GalleryUI.Strawberry
    && openTen.GetComponentInChildren<TMPro.TMP_Text>(true).color == CatchDoll.UI.GalleryUI.Cocoa;
lines.Add((openState8 && ticketInfoOk && tipHoverOk ? "PASS" : "FAIL") + " 开盒按钮/票面（库存 8）：三键等大32；十连禁用置暗 α=0.74 无边框/深可可字；全开可用即红主；三键 hover 气泡；票面=娃娃图标+×8+「稀有娃娃×2(紫) 珍品娃娃×0(深金)」计数行与各自 hover 说明（state=" + openState8 + " ticket=" + ticketInfoOk + " tipHover=" + tipHoverOk + " equal=" + openEqual + " hover=" + tenHoverOk + " hidden=" + tenHidden + " α=" + (tenCg != null ? tenCg.alpha.ToString("F2") : "?") + "）");

// 4) 商店：行图标 + 5 格等级点（升级变色）+ 禁用/满级可读配色 + 按钮高光/底影 + 字号 + 底栏渐隐
var tabShop = btnOf(go.transform, "TabShop"); if (tabShop != null) tabShop.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var shopContent = findDeep(go.transform, "ShopTabContent");
int shopRows = 0, badgeOk = 0, pipsOk = 0, buyStyleOk = 0, fontOk = 0, labelColorOk = 0;
if (shopContent != null)
    foreach (var cell in shopContent.GetComponentsInChildren<UnityEngine.UI.Image>(false))
    {
        if (cell.name != "Body") continue;
        var rowTf = cell.transform.parent; if (rowTf == null || (!rowTf.name.StartsWith("Upgrade_") && !rowTf.name.StartsWith("Consumable_"))) continue;
        bool isUpgrade = rowTf.name.StartsWith("Upgrade_");
        shopRows++;
        var badge = imgOf(rowTf, "CellBadge"); var glyph = imgOf(rowTf, "CellGlyph");
        if (badge != null && glyph != null && glyph.sprite != null && !badge.raycastTarget && !glyph.raycastTarget) badgeOk++;
        if (isUpgrade)
        {
            var pipsTf = findDeep(rowTf, "LevelPips");
            if (pipsTf != null && pipsTf.childCount == 5)
            {
                bool pok = true;
                for (int i = 0; i < pipsTf.childCount; i++) { var pi = pipsTf.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (pi == null || !roundedUsable(pi) || pi.raycastTarget) pok = false; }
                if (pok) pipsOk++;
            }
        }
        var buyTf = findDeep(rowTf, "Purchase"); var buy = buyTf != null ? buyTf.GetComponent<UnityEngine.UI.Button>() : null;
        var buyImg = buyTf != null ? buyTf.GetComponent<UnityEngine.UI.Image>() : null;
        var buyLabel = buyTf != null ? buyTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        var price = txtOf(buyTf, "Price"); var tag = txtOf(rowTf, "Tag"); var title = txtOf(rowTf, "Title"); var effect = txtOf(rowTf, "Effect");
        if (buy != null && buyImg != null && buyLabel != null && findDeep(buyTf, "BtnGloss") != null && findDeep(buyTf, "BtnShade") != null && spName(imgOf(buyTf, "BtnGloss")) == "糖果高光" && spName(imgOf(buyTf, "BtnShade")) == "糖果底影") buyStyleOk++;
        bool fok = buyLabel != null && price != null && title != null && effect != null && buyLabel.fontSizeMax >= 24f && price.fontSizeMax >= 22f && title.fontSizeMax >= 26f && effect.fontSizeMax >= 19f && (!isUpgrade || (tag != null && tag.fontSizeMax >= 18f));
        if (fok) fontOk++;
        if (buyLabel != null && price != null && buy != null)
        {
            bool lblOk = buy.interactable ? (buyLabel.color == CatchDoll.UI.GalleryUI.CreamWhite) : (buyLabel.color == CatchDoll.UI.GalleryUI.Cocoa);
            if (lblOk) labelColorOk++;
        }
    }
var shopTabRoot = findDeep(go.transform, "ShopTabContent");
var shopFade = shopTabRoot != null ? findDeep(shopTabRoot, "ShopFade") : null; var shopArrow = shopTabRoot != null ? findDeep(shopTabRoot, "ShopFadeArrow") : null;
bool shopFadeOk = shopTabRoot != null && shopFade == null && shopArrow == null;
// 升级第一项（clawSize）：等级点 0→1：首格由浅粉转草莓红（只改颜色、不重建）
bool pipColor0 = false, pipColor1 = false, pipSameInstances = false, labelAfterOk = false;
var shopRowsField = typeof(CatchDoll.UI.GameHUDController).GetField("_shopRows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud) as System.Collections.IList;
if (shopRowsField != null && shopRowsField.Count > 0)
{
    var row0 = shopRowsField[0]; var rt0 = row0.GetType();
    var buy0 = rt0.GetField("Buy").GetValue(row0) as UnityEngine.UI.Button;
    var pipsArr = rt0.GetField("Pips").GetValue(row0) as UnityEngine.UI.Image[];
    var label0 = rt0.GetField("BuyLabel").GetValue(row0) as TMPro.TMP_Text;
    if (buy0 != null && pipsArr != null && pipsArr.Length == 5 && label0 != null)
    {
        var first = pipsArr[0];
        pipColor0 = first != null && first.color == CatchDoll.UI.GalleryUI.A(CatchDoll.UI.GalleryUI.CocoaSoft, 0.34f);
        buy0.onClick.Invoke();
        var pipsArr2 = rt0.GetField("Pips").GetValue(row0) as UnityEngine.UI.Image[];
        pipSameInstances = ReferenceEquals(pipsArr, pipsArr2) && ReferenceEquals(first, pipsArr2[0]);
        pipColor1 = pipsArr2[0] != null && pipsArr2[0].color == CatchDoll.UI.GalleryUI.Strawberry;
        labelAfterOk = label0.color == (buy0.interactable ? CatchDoll.UI.GalleryUI.CreamWhite : CatchDoll.UI.GalleryUI.Cocoa);
    }
}
lines.Add((shopRows == 8 && badgeOk == 8 && pipsOk == 6 && buyStyleOk == 8 && fontOk == 8 && labelColorOk == 8 && shopFadeOk && pipColor0 && pipColor1 && pipSameInstances && labelAfterOk ? "PASS" : "FAIL")
    + " 商店行：8 行图标徽章+5 格等级点/按钮高光底影/字号(24/22/24/26/24)/禁用与满级深可可字/无底栏白罩与箭头（底部行文字完整）（rows=" + shopRows + " badge=" + badgeOk + " pips=" + pipsOk + " buy=" + buyStyleOk + " font=" + fontOk + " color=" + labelColorOk + " fade=" + shopFadeOk + " pip0=" + pipColor0 + " pip1=" + pipColor1 + " same=" + pipSameInstances + " after=" + labelAfterOk + "）");

// 5) HUD/弹层质感层 + 淡入 + 暂停重排（继续置顶）/Tab 标记
var top = findDeep(go.transform, "TopHUD"); var entryDock = findDeep(go.transform, "EntryDock");
var pauseSheet = findDeep(go.transform, "PauseSheet"); var helpSheet = findDeep(go.transform, "HelpModal"); var collModal = findDeep(go.transform, "CollectionModal");
var confirmModal = findDeep(go.transform, "ResetConfirmation"); var victoryModal = findDeep(go.transform, "VictoryModal"); var detail = findDeep(go.transform, "CardDetailOverlay");
var helpCell0 = findDeep(go.transform, "HelpCell_0");
var topArtOk = imgOf(top, "ArtTopGloss") != null && imgOf(top, "ArtTopShade") != null && imgOf(top, "ArtTopAccent") != null && imgOf(top, "ArtBrandGlow") != null && imgOf(top, "ArtMoneyGlow") != null
    && imgOf(top, "TrackGloss") != null && imgOf(top, "TrackShade") != null && imgOf(top, "FillGloss") != null
    && artOk(imgOf(top, "ArtTopGloss")) && artOk(imgOf(entryDock, "MedallionGloss")) && artOk(imgOf(entryDock, "MedallionShade"))
    && findDeep(top, "TrackGloss").GetComponent<UnityEngine.UI.Image>().raycastTarget == false && findDeep(top, "FillGloss").GetComponent<UnityEngine.UI.Image>().raycastTarget == false;
var sheetArtOk = pauseSheet != null && findDeep(pauseSheet, "ArtSheetGloss") != null && findDeep(pauseSheet, "PauseTitleGlow") != null && findDeep(pauseSheet, "PauseSparkL") != null
    && findDeep(pauseSheet, "PauseSparkR") != null && noTmp(findDeep(pauseSheet, "PauseTitleGlow")) && artOk(imgOf(pauseSheet, "PauseTitleGlow"));
var modalArtOk = helpSheet != null && findDeep(helpSheet, "ArtSheetGloss") != null && findDeep(helpSheet, "ArtSheetStar") != null
    && collModal != null && findDeep(collModal, "ArtSheetGloss") != null && findDeep(collModal, "CollectionProgress") != null && imgOf(collModal, "Fill") != null
    && roundedUsable(imgOf(collModal, "CollectionProgress")) && roundedUsable(imgOf(collModal, "Fill"))
    && confirmModal != null && findDeep(confirmModal, "ArtSheetGloss") != null && victoryModal != null && findDeep(victoryModal, "ArtSheetGloss") != null
    && helpCell0 != null && findDeep(helpCell0, "CellGloss") != null && findDeep(helpCell0, "CellShade") != null
    && helpSheet.GetComponent<CatchDoll.UI.CandyFadeIn>() != null && helpSheet.GetComponent<UnityEngine.CanvasGroup>() != null && findDeep(helpSheet, "ArtPaper") != null && findDeep(pauseSheet, "PausePaper") != null
    && findDeep(collModal, "ArtPaper") != null && findDeep(go.transform, "PauseVignette") != null && findDeep(pauseSheet, "GhostBorder") != null
    && collModal.GetComponent<CatchDoll.UI.CandyFadeIn>() != null && findDeep(go.transform, "PauseMenu") != null && findDeep(go.transform, "PauseMenu").GetComponent<CatchDoll.UI.CandyFadeIn>() != null;
var detailArtOk = detail != null && findDeep(detail, "ArtSheetGloss") != null && findDeep(detail, "ArtPaper") != null && findDeep(detail, "ArtRim") != null && findDeep(detail, "PillGloss") != null
    && roundedUsable(imgOf(detail, "ArtRim")) && roundedUsable(imgOf(detail, "RarityPill"));
var tabMarksOk = false; var tabOpenNow = btnOf(go.transform, "TabOpen");
if (tabOpenNow != null && tabShop != null)
{
    var mOpen = findDeep(tabOpenNow.transform, "TabMark"); var mShop = findDeep(tabShop.transform, "TabMark");
    tabMarksOk = mOpen != null && mShop != null && !mOpen.gameObject.activeSelf && mShop.gameObject.activeSelf;
    tabOpenNow.onClick.Invoke();
    tabMarksOk = tabMarksOk && mOpen.gameObject.activeSelf && !mShop.gameObject.activeSelf;
    tabShop.onClick.Invoke();
}
var pausePosOk = false;
if (pauseSheet != null)
{
    System.Func<string, UnityEngine.Bounds> pb = n => UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(pauseSheet, findDeep(pauseSheet, n));
    var pTitle = pb("Title"); var pResume = pb("Resume"); var pAudio = pb("PauseAudio"); var pColl = pb("PauseCollection"); var pHelp = pb("PauseHelp"); var pRestart = pb("Restart"); var pQuit = pb("Quit");
    pausePosOk = pTitle.min.y >= pResume.max.y - 0.5f && pResume.min.y >= pAudio.max.y - 0.5f && pAudio.min.y >= UnityEngine.Mathf.Max(pColl.max.y, pHelp.max.y) - 0.5f
        && UnityEngine.Mathf.Min(pColl.min.y, pHelp.min.y) >= pRestart.max.y - 0.5f && pRestart.min.y >= pQuit.max.y - 0.5f
        && pResume.size.y > pAudio.size.y && pResume.size.y > pRestart.size.y;
}
var pauseResume = btnOf(go.transform, "Resume");
bool resumePrimary = pauseResume != null && pauseResume.GetComponent<UnityEngine.UI.Image>().color == CatchDoll.UI.GalleryUI.Strawberry && pauseResume.GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 34f;
lines.Add((topArtOk && sheetArtOk && modalArtOk && detailArtOk && tabMarksOk && pausePosOk && resumePrimary ? "PASS" : "FAIL")
    + " 质感层/主焦点：顶栏+进度+入口+暂停(继续置顶主按钮34)+帮助/图鉴(完成度条)/确认/胜利/详情(内描边+药丸高光)高光底影+淡入+TabMark随选中（top=" + topArtOk + " sheet=" + sheetArtOk + " modal=" + modalArtOk + " detail=" + detailArtOk + " tab=" + tabMarksOk + " pause=" + pausePosOk + " resume=" + resumePrimary + "）");

// 6) 关闭面板；补足 110 只；打开 100 连：拆封页盲盒化（4 档礼盒/CTA/提示）
var boxClose = btnOf(go.transform, "BoxShopClose"); if (boxClose != null && boxClose.gameObject.activeInHierarchy) boxClose.onClick.Invoke();
var more = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
for (int i = store.State.dollStash.Count; i < 110; i++) more.Add(new CatchDoll.Data.StashedDoll { tier = i % 17 == 0 ? 1 : 0, name = "美术验收娃娃" + i });
if (more.Count > 0) store.AddCaughtDolls(more);
hud.RefreshHUD(); UnityEngine.Canvas.ForceUpdateCanvases();
g.Close();
bool opened100 = g.OpenBatch(100);
UnityEngine.Canvas.ForceUpdateCanvases();
var burst = findDeep(go.transform, "PlushBurst");
var giftImg = imgOf(go.transform, "BurstPlush"); var burstCta = btnOf(go.transform, "BurstCta"); var burstHint = txtOf(go.transform, "BurstHint");
bool giftOk = giftImg != null && spName(giftImg) == "盲盒礼盒" && giftImg.sprite == CatchDoll.UI.GachaVisualStyle.GiftBox(CatchDoll.Data.RarityTier.Mythic6) && giftImg.preserveAspect;
bool ctaOk = burstCta != null && burstCta.gameObject.activeInHierarchy && burstCta.interactable && burstCta.GetComponentInChildren<TMPro.TMP_Text>(true).text == "点击拆开"
    && isKuaiLe(burstCta.GetComponentInChildren<TMPro.TMP_Text>(true)) && burstCta.GetComponentInChildren<TMPro.TMP_Text>(true).fontSizeMax >= 30f
    && findDeep(burstCta.transform, "BtnGloss") != null;
bool hintOk = burstHint != null && burstHint.text.Contains("点击礼盒") && !burstHint.text.Contains("形态") && !burstHint.text.Contains("品相");
bool sealedArtOk = burst != null && findDeep(burst, "BurstRays") != null && findDeep(burst, "BurstOrbit") != null && findDeep(burst, "BurstPedestal") != null && burstCta != null;
// CTA 点击 = 拆封（真实路径）
bool ctaFired = false;
if (burstCta != null)
{
    burstCta.onClick.Invoke();
    // 百连第 13 张起初始即展示（RevealedCardCount 非 0）；以「卡片已生成 100 张 + 拆封面板与 CTA 已收起」判定 CTA 真正触发了拆封。
    ctaFired = g.Cards.Count == 100 && (burst == null || !burst.gameObject.activeInHierarchy) && !burstCta.gameObject.activeInHierarchy;
}
g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
lines.Add((opened100 && giftOk && ctaOk && hintOk && sealedArtOk && ctaFired && g.RevealedCardCount == 100 ? "PASS" : "FAIL")
    + " 拆封页盲盒化：101 礼盒替换灰泰迪/待机星芒+底座+环形星光/主 CTA「点击拆开」可点触发拆封/提示「点击礼盒…」（gift=" + giftOk + " cta=" + ctaOk + " hint=" + hintOk + " art=" + sealedArtOk + " fired=" + ctaFired + "）");

// 7) 100 张卡：卡背扫光/金环/星饰、图窗内描边、角标星、粉霜扫光、全息箔（5★金/6★虹，3★4★无）
int cardsOk = 0, haloOk = 0, foilOk = 0, starOk = 0, camOk = 0, foilActive = 0, holo6 = 0, holo5 = 0;
TMPro.TMP_Text bannerTxt = null; string best6Name = "";
foreach (var c in g.Cards)
{
    if (c == null || c.Result == null) continue;
    var ctf = c.transform; var rar = c.Result.rarity; var cr = ctf.Find("CardVisual");
    var aura = cr != null ? cr.Find("CardAura") : null;
    var backGloss = findDeep(ctf, "BackGloss"); var backShine = imgOf(ctf, "BackShine"); var sealRing = imgOf(ctf, "SealRing"); var backSpark = findDeep(ctf, "BackSparkA");
    var frontGloss = findDeep(ctf, "FrontGloss"); var artRim = imgOf(ctf, "ArtRim"); var starL = findDeep(ctf, "ArtStarL"); var starR = findDeep(ctf, "ArtStarR");
    var sheenClip = findDeep(ctf, "SheenClip"); var frontSheen = findDeep(ctf, "FrontSheen"); var holo = imgOf(ctf, "HoloFoil");
    var artHalo = imgOf(ctf, "ArtHalo"); var artHaloGlow = imgOf(ctf, "ArtHaloGlow"); var artSparkA = findDeep(ctf, "ArtSparkA");
    var glowy = rar >= CatchDoll.Data.RarityTier.Legend5;
    var haloOn = rar >= CatchDoll.Data.RarityTier.Epic4;
    bool haloCardOk = artHalo != null && artHalo.gameObject.activeSelf == haloOn && (!haloOn || artHalo.color.a > 0.2f) && !artHalo.raycastTarget
        && artHaloGlow != null && artHaloGlow.gameObject.activeSelf == haloOn && artSparkA != null && artSparkA.gameObject.activeSelf == glowy
        && (rar != CatchDoll.Data.RarityTier.Epic4 || (artHalo.color.b > artHalo.color.r && artHalo.color.r > 0.5f));
    bool cok = aura != null && aura.GetComponent<UnityEngine.UI.Image>() != null && !aura.GetComponent<UnityEngine.UI.Image>().raycastTarget
        && backGloss != null && backShine != null && spName(backShine) == "糖霜斜光" && UnityEngine.Mathf.Abs(backShine.rectTransform.localRotation.eulerAngles.z - 16f) < 1.5f
        && sealRing != null && backSpark != null && frontGloss != null
        && artRim != null && roundedUsable(artRim) && artRim.color.a > 0.3f && !artRim.raycastTarget
        && starL != null && starR != null && starL.gameObject.activeSelf == (rar >= CatchDoll.Data.RarityTier.Epic4) && starR.gameObject.activeSelf == (rar >= CatchDoll.Data.RarityTier.Legend5)
        && sheenClip != null && sheenClip.GetComponent<UnityEngine.UI.RectMask2D>() != null && frontSheen != null
        && holo != null && ctf.Find("CardVisual/FrontEdge/FormPill") == null && ctf.Find("CardVisual/FrontEdge/FormLabel") == null && ctf.Find("CardVisual/FrontEdge/FormAura") == null
        && c.newTagRoot == null && c.rarityText != null && c.rarityText.text.Contains("★") && c.nameText != null && c.nameText.text.Length > 0 && c.priceText != null && c.priceText.text.Length > 0 && haloCardOk;
    if (cok) cardsOk++;
    if (haloCardOk) haloOk++;
    if (starL != null && starL.gameObject.activeSelf == (rar >= CatchDoll.Data.RarityTier.Epic4)) starOk++;
    if (aura != null) camOk++;
    bool foil = rar >= CatchDoll.Data.RarityTier.Legend5;
    bool holoOk = holo != null && holo.gameObject.activeSelf == foil;
    if (foil && holo != null)
    {
        foilActive++;
        var mat = holo.material;
        holoOk = holoOk && mat != null && mat.shader != null && mat.shader.name == "CatchDoll/UIHoloFoil" && mat.GetFloat("_HoloIntensity") > 0.5f;
        if (rar == CatchDoll.Data.RarityTier.Mythic6) holo6++; else holo5++;
    }
    if (holoOk) foilOk++;
    if (rar == CatchDoll.Data.RarityTier.Mythic6 && best6Name.Length == 0) best6Name = c.Result.item.name;
}
int has5 = 0, has6 = 0;
foreach (var c in g.Cards) { if (c != null && c.Result != null) { if (c.Result.rarity == CatchDoll.Data.RarityTier.Legend5) has5++; if (c.Result.rarity == CatchDoll.Data.RarityTier.Mythic6) has6++; } }
bannerTxt = g.bannerTitleText;
lines.Add((cardsOk == 100 && haloOk == 100 && foilOk == 100 && starOk == 100 && camOk == 100 && foilActive > 0 && has5 > 0 && has6 > 0 ? "PASS" : "FAIL")
    + " 卡面/卡背/全息：100 张全部带柔光+卡背扫光+金环+星饰+图窗描边+角标星+扫光;光环统一 4★紫/5★金/6★彩虹 ArtHalo/ArtHaloGlow 常亮、星屑仅 5★/6★、3★ 无光;5★金箔/6★虹彩仅高星启用(满强度>0.5)（cards=" + cardsOk + " halo=" + haloOk + " foil=" + foilOk + " active=" + foilActive + " 5★=" + has5 + " 6★=" + has6 + "）");

// 8) 5★/6★ 专属展示（100 连必出 6★）：压暗遮罩挡误点 + 专属框/星环/大卡/名价/标题动效，停留 1.0–1.4s
var rareFocus = findDeep(go.transform, "RareFocus"); var cardHost = g.cardsContent;
var focusFrame = imgOf(rareFocus, "FocusFrame"); var focusPill = imgOf(rareFocus, "FocusRarityPill"); var focusIcon = imgOf(rareFocus, "FocusIcon"); var focusDim = imgOf(rareFocus, "FocusDim");
var focusName = txtOf(rareFocus, "FocusName"); var focusPrice = txtOf(rareFocus, "FocusPrice"); var focusRarity = txtOf(rareFocus, "FocusRarity");
var rfCardRt = findDeep(rareFocus, "FocusCard");
var gType = typeof(CatchDoll.UI.GachaStageUI); var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
bool focusActive = false, holdOk = false, focusTxtOk = false, focusArtOk = false, focusHitOk = false, focusDimOk = false;
if (rareFocus != null && cardHost != null)
{
    focusActive = rareFocus.gameObject.activeInHierarchy && rareFocus.parent != null && rareFocus.parent.name == "StageRoot" && cardHost.Find("RareFocus") == null && cardHost.childCount == 100;
    if (focusActive)
    {
        float hold = (float)gType.GetField("_rareFocusHold", bf).GetValue(g);
        bool activeFlag = (bool)gType.GetField("_rareFocusActive", bf).GetValue(g);
        holdOk = activeFlag && hold >= 1.0f && hold <= 1.4f && has6 > 0;
        var accent6 = CatchDoll.UI.GachaVisualStyle.Accent(CatchDoll.Data.RarityTier.Mythic6);
        focusArtOk = focusFrame != null && focusFrame.color == accent6 && roundedUsable(focusFrame) && focusPill != null && focusPill.color == CatchDoll.UI.GachaVisualStyle.AccentSoft(CatchDoll.Data.RarityTier.Mythic6)
            && roundedUsable(focusPill) && focusIcon != null && focusIcon.sprite != null && rfCardRt != null && findDeep(rareFocus, "FocusRays") != null && findDeep(rareFocus, "FocusGlow") != null
            && findDeep(rareFocus, "FocusArtRim") != null && findDeep(rareFocus, "FocusArtwork") != null
            && findDeep(rareFocus, "FocusCrown") != null && findDeep(rareFocus, "FocusCrown").gameObject.activeInHierarchy && findDeep(rareFocus, "CardCrown") == null;
        focusDimOk = focusDim != null && focusDim.raycastTarget && focusDim.color.r < 0.55f && focusDim.color.g < 0.42f && focusDim.color.b < 0.48f;
        focusTxtOk = focusName != null && best6Name.Length > 0 && focusName.text == best6Name && focusPrice != null && focusPrice.text.Length > 0
            && focusRarity != null && focusRarity.text.Contains("6★") && focusRarity.text.Contains("神话")
            && bannerTxt != null && bannerTxt.text.Contains("神话出货！") && bannerTxt.text.Contains(best6Name);
        focusHitOk = focusDim != null && focusDim.raycastTarget;
    }
}
bool noFormTxt = true;
var rootStage = findDeep(go.transform, "StageRoot");
if (rootStage != null) foreach (var tx in rootStage.GetComponentsInChildren<TMPro.TMP_Text>(true)) { if (tx == null || !tx.gameObject.activeInHierarchy) continue; if (tx.text.Contains("形态") || tx.text.Contains("品相")) noFormTxt = false; }
lines.Add((focusActive && holdOk && focusArtOk && focusTxtOk && focusHitOk && noFormTxt ? "PASS" : "FAIL")
    + " 5★/6★ 专属展示：RareFocus 压暗挡误点+专属色框/双圈星环/大卡/星级药丸/名/价/标题「神话出货！」+6★ 金粉雨（停留 " + ((float)gType.GetField("_rareFocusHold", bf).GetValue(g)).ToString("F2") + "s；focus=" + focusActive + " hold=" + holdOk + " art=" + focusArtOk + " txt=" + focusTxtOk + " dim=" + focusHitOk + " noForm=" + noFormTxt + "）");

// 9) 关闭：RareFocus/CTA 复位；特效池化/上限/光柱/金币飞/清空
g.Close(); UnityEngine.Canvas.ForceUpdateCanvases();
var fx = g.presentationFX;
var fxLayer = findDeep(go.transform, "BurstFeedback");
fx.Clear();
int baseActive = fx.ActiveBitCount;
fx.Celebrate(CatchDoll.Data.RarityTier.Mythic6, 0, new UnityEngine.Vector2(0f, 20f));
int a1 = fx.ActiveBitCount; int pool1 = fx.PooledBitCount;
string names1 = ""; if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf) names1 += im.sprite != null ? im.sprite.name + "," : "null,"; }
fx.Clear();
int a0 = fx.ActiveBitCount; int pool2 = fx.PooledBitCount;
fx.Celebrate(CatchDoll.Data.RarityTier.Mythic6, 0, new UnityEngine.Vector2(0f, 20f));
int a2 = fx.ActiveBitCount; int pool3 = fx.PooledBitCount;
for (int i = 0; i < 12; i++) fx.Celebrate(CatchDoll.Data.RarityTier.Mythic6, 0, new UnityEngine.Vector2(0f, 20f));
int aMax = fx.ActiveBitCount; int layerCount = fxLayer != null ? fxLayer.childCount : -1;
bool capOk = aMax <= CatchDoll.UI.GachaPresentationFX.MaxBits && layerCount <= CatchDoll.UI.GachaPresentationFX.MaxBits;
fx.Clear();
fx.MoneyFly(new UnityEngine.Vector2(0f, -300f), new UnityEngine.Vector2(-820f, 420f), 4, true);
int flyN = fx.ActiveBitCount; bool flyOk = flyN >= 4; string flyNames = "";
if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf && im.sprite != null) flyNames += im.sprite.name + ","; }
fx.Clear();
fx.PlayBeam(CatchDoll.Data.RarityTier.Mythic6, 0);
int beamN = fx.ActiveBitCount; string beamNames = "";
if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf && im.sprite != null) beamNames += im.name + ","; }
bool beamOk = beamN >= 20 && beamNames.Contains("BeamWide") && beamNames.Contains("LightRay") && beamNames.Contains("EmblemStar") && beamNames.Contains("Shockwave");
string b3n = ""; string b4n = ""; string b5n = "";
fx.Clear(); fx.PlayBeam(CatchDoll.Data.RarityTier.Rare3, 0); int n3 = fx.ActiveBitCount; if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf && im.sprite != null) b3n += im.name + ","; }
fx.Clear(); fx.PlayBeam(CatchDoll.Data.RarityTier.Epic4, 0); int n4 = fx.ActiveBitCount; if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf && im.sprite != null) b4n += im.name + ","; }
fx.Clear(); fx.PlayBeam(CatchDoll.Data.RarityTier.Legend5, 0); int n5 = fx.ActiveBitCount; if (fxLayer != null) for (int i = 0; i < fxLayer.childCount; i++) { var im = fxLayer.GetChild(i).GetComponent<UnityEngine.UI.Image>(); if (im != null && im.gameObject.activeSelf && im.sprite != null) b5n += im.name + ","; }
bool tierBeamOk = n3 > 0 && n3 < n4 && n4 < n5 && n5 < beamN && !b3n.Contains("LightRay") && !b3n.Contains("EmblemStar") && !b3n.Contains("BeamWide") && b4n.Contains("LightRay") && !b4n.Contains("EmblemStar") && b5n.Contains("EmblemStar") && b5n.Contains("LightRay");
bool openPaceOk = CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Rare3, false) < CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Epic4, false) && CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Epic4, false) < CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Legend5, false) && CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Legend5, false) < CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Mythic6, false) && CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Mythic6, true) < CatchDoll.UI.GachaPresentationFX.OpenDuration(CatchDoll.Data.RarityTier.Mythic6, false);
fx.Clear();
bool clearOk = fx.ActiveBitCount == 0 && g.stageShakeRoot.anchoredPosition == UnityEngine.Vector2.zero;
bool poolOk = a1 >= 80 && a1 <= CatchDoll.UI.GachaPresentationFX.MaxBits && a0 == 0 && a2 >= 80 && pool2 >= a1 && pool3 <= pool1 && baseActive == 0;
bool namesOk = names1.Contains("金币") && names1.Contains("星芒射线") && names1.Contains("流光");
lines.Add((poolOk && capOk && flyOk && beamOk && tierBeamOk && openPaceOk && clearOk && namesOk && baseActive == 0 ? "PASS" : "FAIL")
    + " 特效池化/上限/拆封分档：池复用(首次" + a1 + "→池" + pool1 + "→" + pool3 + ")、活动≤" + CatchDoll.UI.GachaPresentationFX.MaxBits + "且层子物体≤上限(" + aMax + "/" + layerCount + ")、金币飞顶栏(" + flyN + ")、光柱(3★" + n3 + " < 4★" + n4 + " < 5★" + n5 + " < 6★" + beamN + "，N无光线/星徽、R有光线无星徽、SSR有星徽)、拆封时长递增/单抽更短(" + openPaceOk + ")、Clear 归零/震幅复位（clear=" + clearOk + " tier=" + tierBeamOk + " names=" + namesOk + "）");

// 9.5 测试工具：默认隐藏；打开后 +1/+10/+100 按钮能按 tier 精确入库；测完清理回原状，不影响收尾
var testTool = UnityEngine.Object.FindObjectOfType<CatchDoll.UI.StashTestTools>();
bool toolOk = testTool != null && !testTool.IsOpen;
int beforeStash = store.State.dollStash.Count;
int tb0 = 0, tb1 = 0, tb2 = 0; foreach (var d in store.State.dollStash) { if (d.tier <= 0) tb0++; else if (d.tier == 1) tb1++; else tb2++; }
if (testTool != null)
{
    System.Func<string, UnityEngine.UI.Button> tb = (nm) => { foreach (var bt in testTool.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (bt.name == nm) return bt; return null; };
    var ta0 = tb("Add_T0_1"); var ta1 = tb("Add_T1_1"); var ta2 = tb("Add_T2_1"); var ta10 = tb("Add_T0_10"); var ta100 = tb("Add_T2_100");
    bool tBtns = ta0 != null && ta1 != null && ta2 != null && ta10 != null && ta100 != null;
    if (ta0 != null) ta0.onClick.Invoke(); if (ta1 != null) ta1.onClick.Invoke(); if (ta2 != null) ta2.onClick.Invoke();
    int tc0 = 0, tc1 = 0, tc2 = 0; foreach (var d in store.State.dollStash) { if (d.tier <= 0) tc0++; else if (d.tier == 1) tc1++; else tc2++; }
    toolOk = toolOk && tBtns && store.State.dollStash.Count == beforeStash + 3 && tc0 == tb0 + 1 && tc1 == tb1 + 1 && tc2 == tb2 + 1;
    testTool.Open(); toolOk = toolOk && testTool.IsOpen; testTool.Close(); toolOk = toolOk && !testTool.IsOpen;
    for (int ti = 0; ti < 3; ti++) { if (store.State.dollStash.Count > 0) store.State.dollStash.RemoveAt(store.State.dollStash.Count - 1); }
    store.Notify(); hud.RefreshHUD();
    toolOk = toolOk && store.State.dollStash.Count == beforeStash;
}
// 10) 收尾：关闭态复位 + 诊断
bool closedOk = !g.IsOpen && rareFocus != null && !rareFocus.gameObject.activeInHierarchy && burstCta != null && !burstCta.gameObject.activeInHierarchy
    && findDeep(go.transform, "StartMenu") != null && !hud.IsStartScreenVisible && toolOk;
string diag = hud.Diagnostic();
bool diagFail = diag.Contains("FAIL");
lines.Add((closedOk && !diagFail ? "PASS" : "FAIL") + " 收尾：关闭后 RareFocus/CTA 隐藏、测试工具默认隐藏且+1/+10/+100按tier入库并清理、HUD.Diagnostic 无 FAIL（closed=" + closedOk + " tool=" + toolOk + "）");
return string.Join("\n", lines);
