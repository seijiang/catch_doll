// F2 拆封页截图辅助（task-28）：前置 setup-100.csx；打开 10 连并停在「待拆封」画面（不自动拆）。
// 画面：四档奶油草莓盲盒礼盒（按本批最高星）+ 星芒/底座/环形星光 + 主 CTA「点击拆开」+ 提示。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
var g = hud.GachaStage;
g.Close();
bool opened = g.OpenBatch(10);
if (!opened) return "art-sealed 打开失败（待开启数=" + g.BatchCount + "）";
UnityEngine.Canvas.ForceUpdateCanvases();
return "F2 拆封页就绪：卡片=" + g.Cards.Count + "（最高星礼盒 + 「点击拆开」主 CTA；待机有呼吸弹跳/星芒慢转）。截图后可用 ten-play.csx / art-rare-play.csx 继续。\n" + g.Diagnostic();
