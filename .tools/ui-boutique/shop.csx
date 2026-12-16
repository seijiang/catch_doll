// 点礼盒 BoxEntry 打开共享面板（「打开娃娃」Tab）再点 TabShop 定位「能力强化」Tab，供截图（Tab 快捷键为开关且默认打开「打开娃娃」，不再用于直达能力强化）。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.UI.Button boxEntryBtn = null, tabShopBtn = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "BoxEntry") boxEntryBtn = b;
    if (b.name == "TabShop") tabShopBtn = b;
}
if (boxEntryBtn != null) boxEntryBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
if (tabShopBtn != null) tabShopBtn.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
return "面板打开=" + hud.IsBoxShopOpen + " Tab=" + (hud.BoxShopTab == 1 ? "能力强化" : "打开娃娃") + "（礼盒→打开娃娃→点 TabShop 能力强化）\n" + hud.Diagnostic();
