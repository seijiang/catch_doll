// 打开单开并触发演出（不跳过），供 Lead 在 Play 中按时间截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
var g = hud.GachaStage;
g.Close();
bool opened = g.OpenBatch(1);
if (!opened) return "single-play 打开失败";
g.TriggerDollBurst();
return "single 演出开始：卡片=" + g.Cards.Count + "（0.12s 翻牌；截图后可用 SkipPresentation 或 single.csx 重开）";
