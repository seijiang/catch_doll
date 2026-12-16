// 打开单开大卡（400 宽）并揭晓，供截图。前置：setup-100.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
g.Close();
bool opened = g.OpenBatch(1);
g.TriggerDollBurst();
g.SkipPresentation();
UnityEngine.Canvas.ForceUpdateCanvases();
return "single opened=" + opened + " 卡片=" + g.Cards.Count + " 揭晓=" + g.RevealedCardCount + "\n" + g.Diagnostic();
