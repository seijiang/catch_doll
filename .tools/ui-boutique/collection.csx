// 关闭弹层 → ESC 暂停（PauseGame）→ 点击暂停菜单「图鉴」打开；暂停保持 timeScale=0，图鉴盖在暂停菜单上。供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
hud.GachaStage.Close();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (hud.IsPaused) hud.ResumeGame();
hud.PauseGame();
if (!hud.IsPaused) return "PauseGame 未生效（可能有弹层未关闭）";
UnityEngine.UI.Button col = null;
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "PauseCollection" && b.gameObject.activeInHierarchy) { col = b; break; }
if (col == null) return "暂停菜单未找到 PauseCollection（图鉴）按钮";
col.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
return "暂停=" + hud.IsPaused + " timeScale=" + UnityEngine.Time.timeScale + "\n" + hud.Diagnostic();
