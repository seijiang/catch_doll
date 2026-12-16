// 关闭商店/抽卡，打开图鉴，供截图。前置：setup-100.csx（已产生收藏记录）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "Close" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
}
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "Collection" && b.gameObject.activeInHierarchy && b.IsInteractable()) { b.onClick.Invoke(); break; }
}
UnityEngine.Canvas.ForceUpdateCanvases();
return hud.Diagnostic();
