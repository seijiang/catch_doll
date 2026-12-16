// 点击右下角「商店」图标 ShopEntry，直接打开共享双 Tab 面板并定位到「商店」Tab，供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.UI.Button entry = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "ShopEntry" && b.gameObject.activeInHierarchy) { entry = b; break; }
if (entry == null) return "未找到右下角商店入口 ShopEntry";
entry.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
return "面板打开=" + hud.IsBoxShopOpen + " Tab=" + (hud.BoxShopTab == 1 ? "商店" : "开盒") + "（ShopEntry 直达商店）\n" + hud.Diagnostic();
