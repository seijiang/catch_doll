// 空仓空态检查：独立临时 HUD（0 只娃娃），验证「开盒」空态小草莓 + 无大号 0 + 徽标隐藏 + 开盒按钮禁用；
// 再补 1 只娃娃验证切回数字/徽标/按钮。不写正式存档，结束后销毁临时 HUD。可独立运行（建议在 setup-100 之后或全新 Play）。
var go = UnityEngine.GameObject.Find("UI空仓验收");
if (go != null) UnityEngine.Object.Destroy(go);
var lines = new System.Collections.Generic.List<string>();
go = new UnityEngine.GameObject("UI空仓验收");
var hud = go.AddComponent<CatchDoll.UI.GameHUDController>();
var store = new CatchDoll.Data.GameStore("UIBoutique_EmptyCheck", false);
hud.Initialize(store, null, null, null);
UnityEngine.Canvas.ForceUpdateCanvases();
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
var safe = go.transform.Find("GalleryHUDCanvas/SafeArea");
UnityEngine.UI.Button boxEntry = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "BoxEntry") boxEntry = b;
if (boxEntry == null) { UnityEngine.Object.Destroy(go); return "FAIL 未找到 BoxEntry"; }
boxEntry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
var badge = findDeep(safe, "BoxBadge"); var badgeText = findDeep(safe, "BoxBadgeText");
var stashCount = findDeep(safe, "StashCount"); var stashEmpty = findDeep(safe, "StashEmpty"); var emptyText = findDeep(safe, "EmptyText");
UnityEngine.UI.Button openOne = null, openTen = null, openHundred = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "OpenOne") openOne = b;
    if (b.name == "OpenTen") openTen = b;
    if (b.name == "OpenHundred") openHundred = b;
}
System.Func<UnityEngine.UI.Button, UnityEngine.CanvasGroup, bool> dimOk = (b, cg) => b != null && cg != null && !b.interactable && cg.alpha >= 0.42f && cg.alpha <= 0.5f;
System.Func<UnityEngine.UI.Button, UnityEngine.CanvasGroup, bool> litOk = (b, cg) => b != null && cg != null && b.interactable && cg.alpha > 0.98f;
var oneCg = openOne != null ? openOne.GetComponent<UnityEngine.CanvasGroup>() : null;
var tenCg = openTen != null ? openTen.GetComponent<UnityEngine.CanvasGroup>() : null;
var allCg = openHundred != null ? openHundred.GetComponent<UnityEngine.CanvasGroup>() : null;
System.Func<UnityEngine.UI.Button, string> btnTxt = b => { var t = b != null ? b.GetComponentInChildren<TMPro.TMP_Text>(true) : null; return t != null ? t.text : ""; };
bool textsOk = openOne != null && btnTxt(openOne) == "单抽" && openTen != null && btnTxt(openTen) == "十连" && openHundred != null && btnTxt(openHundred) == "全开";
bool emptyOk = badge != null && !badge.gameObject.activeSelf
    && stashCount != null && !stashCount.gameObject.activeSelf
    && stashEmpty != null && stashEmpty.gameObject.activeSelf
    && emptyText != null && emptyText.GetComponent<TMPro.TMP_Text>().text == "还没有待开启的娃娃"
    && emptyText.GetComponent<TMPro.TMP_Text>().fontSizeMax >= 18f
    && findDeep(safe, "OpenHint") == null
    && textsOk && dimOk(openOne, oneCg) && dimOk(openTen, tenCg) && dimOk(openHundred, allCg);
lines.Add((emptyOk ? "PASS" : "FAIL") + " 0只空仓：无大号0/空态草莓显示「还没有待开启的娃娃」/徽标隐藏/单抽+十连+全开全禁用并变暗/无重复提示（徽标active=" + (badge != null && badge.gameObject.activeSelf) + " 数量active=" + (stashCount != null && stashCount.gameObject.activeSelf) + " 空态active=" + (stashEmpty != null && stashEmpty.gameObject.activeSelf) + " 空态字号=" + (emptyText != null ? emptyText.GetComponent<TMPro.TMP_Text>().fontSizeMax.ToString("F0") : "?") + " α=" + (oneCg != null ? oneCg.alpha.ToString("F2") : "?") + "/" + (tenCg != null ? tenCg.alpha.ToString("F2") : "?") + "/" + (allCg != null ? allCg.alpha.ToString("F2") : "?") + "）");
// 补 1 只娃娃 → 应切回数字/徽标；单抽/全开可用、十连不足 10 仍禁用变暗；空态隐藏
var dolls = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
dolls.Add(new CatchDoll.Data.StashedDoll { tier = 0, name = "空态切换验收" });
store.AddCaughtDolls(dolls);
UnityEngine.Canvas.ForceUpdateCanvases();
bool hotOk = badge != null && badge.gameObject.activeSelf && badgeText != null && badgeText.GetComponent<TMPro.TMP_Text>().text == "1"
    && stashCount != null && stashCount.gameObject.activeSelf && stashCount.GetComponent<TMPro.TMP_Text>().text.Contains("1")
    && stashEmpty != null && !stashEmpty.gameObject.activeSelf
    && textsOk && litOk(openOne, oneCg) && dimOk(openTen, tenCg) && litOk(openHundred, allCg)
    && store.State.dollStash.Count == 1;
lines.Add((hotOk ? "PASS" : "FAIL") + " 1只时：徽标=1显示/大号数量显示/空态隐藏/单抽+全开可用、十连（<10）禁用变暗（徽标active=" + (badge != null && badge.gameObject.activeSelf) + " 数量active=" + (stashCount != null && stashCount.gameObject.activeSelf) + " 空态active=" + (stashEmpty != null && stashEmpty.gameObject.activeSelf) + " 十连α=" + (tenCg != null ? tenCg.alpha.ToString("F2") : "?") + "）");
UnityEngine.Object.Destroy(go);
return string.Join("\n", lines);
