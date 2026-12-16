// 打开百连并触发演出（不跳过），供 Lead 在 Play 中按时间截图：0.3s 光柱 / 0.8s 百张飞入 / 1.5s 前12张逐张翻牌。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
var g = hud.GachaStage;
g.Close();
bool opened = g.OpenBatch(100);
if (!opened) return "hundred-play 打开失败（待开启数=" + hud.GachaStage.BatchCount + "）";
g.TriggerDollBurst();
return "hundred 演出开始：卡片=" + g.Cards.Count + "（0.3s beam / 0.8s fly-in / ~1.5s 起前12张 flip；截图后可用 SkipPresentation 或 setup-100.csx 重开）";
