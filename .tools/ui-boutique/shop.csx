// 点击右下角入口 → 双 Tab 面板 → 切到「商店」Tab，供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.UI.Button entry = null, tabShop = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "BoxShopEntry" && b.gameObject.activeInHierarchy) entry = b;
    if (b.name == "TabShop") tabShop = b;
}
if (entry == null) return "未找到右下角入口 BoxShopEntry";
entry.onClick.Invoke();
if (hud.BoxShopTab != 0) return "入口打开后默认 Tab 不是「开盒」: " + hud.BoxShopTab;
if (tabShop == null) return "未找到 TabShop";
tabShop.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
return "面板打开=" + hud.IsBoxShopOpen + " Tab=" + (hud.BoxShopTab == 1 ? "商店" : "开盒") + "\n" + hud.Diagnostic();
