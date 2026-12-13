var h=UnityEngine.GameObject.Find("UI最终验收").GetComponent<CatchDoll.UI.GameHUDController>();var g=h.GachaStage;
UnityEngine.Canvas.ForceUpdateCanvases();UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(g.cardsContent);
var store=(CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(h);
long money=store.State.money;int opened=store.State.totalOpened;
var bar=g.cardsScrollRect.verticalScrollbar;bar.value=1;UnityEngine.Canvas.ForceUpdateCanvases();
var rt=(UnityEngine.RectTransform)bar.transform;var start=UnityEngine.RectTransformUtility.WorldToScreenPoint(null,bar.handleRect.TransformPoint(bar.handleRect.rect.center));var end=UnityEngine.RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(new UnityEngine.Vector2(rt.rect.center.x,rt.rect.yMin+2)));
var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,position=start,pressPosition=start,eligibleForClick=true};
UnityEngine.EventSystems.ExecuteEvents.Execute(bar.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
UnityEngine.EventSystems.ExecuteEvents.Execute(bar.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
e.position=end;e.dragging=true;
UnityEngine.EventSystems.ExecuteEvents.Execute(bar.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.dragHandler);
UnityEngine.EventSystems.ExecuteEvents.Execute(bar.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
UnityEngine.Canvas.ForceUpdateCanvases();
var corners=new UnityEngine.Vector3[4];((UnityEngine.RectTransform)g.Cards[g.Cards.Count-1].transform).GetWorldCorners(corners);
float lastBottom=g.cardsScrollRect.viewport.InverseTransformPoint(corners[0]).y;float lastTop=g.cardsScrollRect.viewport.InverseTransformPoint(corners[2]).y;var view=g.cardsScrollRect.viewport.rect;
bool visible=lastBottom>=view.yMin-2&&lastTop<=view.yMax+2;
var overflow=new System.Collections.Generic.List<string>();foreach(var text in g.cardsPanel.GetComponentsInChildren<TMPro.TMP_Text>()){text.ForceMeshUpdate();if(text.isTextOverflowing)overflow.Add(text.name+":"+text.text);}
g.RevealAllCards();g.SkipPresentation();
return g.Diagnostic()+"\n真实滑块拖动到底="+(g.cardsScrollRect.verticalNormalizedPosition<.001f)+",拖条值="+bar.value+",最后一张完整可见="+visible+",最后卡bottom="+lastBottom+",top="+lastTop+",viewport="+view+"\n重复操作不重付="+(money==store.State.money&&opened==store.State.totalOpened)+",文字溢出="+overflow.Count+"\n"+string.Join("\n",overflow)+"\n金额="+g.totalMoneyText.text;
