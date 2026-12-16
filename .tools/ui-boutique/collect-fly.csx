// 通过反射触发 HUD 的 OnDollsCollected（隔离 HUD，不改正式存档），验证入仓飞入 token / 徽标 / 脉冲；供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (hud.IsPaused) hud.ResumeGame();
var method = typeof(CatchDoll.UI.GameHUDController).GetMethod("OnDollsCollected", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (method == null) return "未找到 OnDollsCollected";
var dolls = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
dolls.Add(new CatchDoll.Data.StashedDoll { tier = 0, name = "入仓飞入验收一" });
dolls.Add(new CatchDoll.Data.StashedDoll { tier = 1, name = "入仓飞入验收二" });
method.Invoke(hud, new object[] { dolls });
UnityEngine.Canvas.ForceUpdateCanvases();
return "触发入仓 2 只：在飞 token=" + hud.PendingTokenCount + " 面板=" + hud.IsBoxShopOpen + "\n" + hud.Diagnostic();
