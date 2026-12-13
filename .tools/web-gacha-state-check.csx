var saved=UnityEngine.Random.state;try{
var h=UnityEngine.GameObject.Find("UI最终验收").GetComponent<CatchDoll.UI.GameHUDController>();var g=h.GachaStage;var store=(CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(h);
g.Close();var dolls=new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();for(int i=0;i<20;i++)dolls.Add(new CatchDoll.Data.StashedDoll{tier=0,name="隔离交互测试"});store.AddCaughtDolls(dolls);
int before=store.State.totalOpened;g.OpenBatch(10);long money=store.State.money;g.TriggerDollBurst();g.Close();g.Close();bool once=money==store.State.money&&store.State.totalOpened==before+10;
bool reopened=g.OpenBatch(1);g.TriggerDollBurst();g.SkipPresentation();
return "演出中关闭不重付="+once+",关闭后立即重入="+reopened+",无旧卡残留="+(g.Cards.Count==1&&g.cardsContent.childCount==1)+"\n"+g.Diagnostic();
}finally{UnityEngine.Random.state=saved;}
