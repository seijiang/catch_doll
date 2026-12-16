// 在隔离 HUD 上打开卡片详情（点击已翻开卡片的效果），供截图。前置：single.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/single.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
if (g.Cards.Count == 0) return "没有卡片，先运行 single.csx";
var card = g.Cards[0];
if (card.onDetailsRequested != null) card.onDetailsRequested(card);
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
// 形态/品相已移除：只回报类别；形态节点应为不存在。
var formNode = card.transform.Find("CardVisual/FrontEdge/FormPill");
return "详情打开=" + (detail != null) + " 卡片描述=" + (card.descText != null ? card.descText.text : "<null>") + " 类别=" + (card.conditionText != null ? card.conditionText.text : "<null>") + " 形态节点=" + (formNode != null);
