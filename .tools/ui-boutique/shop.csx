// Tab 快捷键（HandleTabShortcut）打开共享双 Tab 面板并定位「能力强化」Tab，供截图（入口合并后不再有 ShopEntry）。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
UnityEngine.Canvas.ForceUpdateCanvases();
hud.HandleTabShortcut();
UnityEngine.Canvas.ForceUpdateCanvases();
return "面板打开=" + hud.IsBoxShopOpen + " Tab=" + (hud.BoxShopTab == 1 ? "能力强化" : "打开娃娃") + "（Tab 快捷键直达能力强化）\n" + hud.Diagnostic();
