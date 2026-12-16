// 关闭详情、关闭抽卡舞台，打开强化商店，供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
if (detail != null) { var db = detail.GetComponentInChildren<UnityEngine.UI.Button>(); if (db != null) db.onClick.Invoke(); }
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
{
    if (b.name == "Shop" && b.gameObject.activeInHierarchy && b.IsInteractable()) { b.onClick.Invoke(); break; }
}
UnityEngine.Canvas.ForceUpdateCanvases();
return hud.Diagnostic();
