var originalRandom=UnityEngine.Random.state;
try{
int batch=100;
var b=CatchDoll.GameBootstrap.Instance;
var go=UnityEngine.GameObject.Find("UI最终验收");
CatchDoll.UI.GameHUDController hud;
CatchDoll.Data.GameStore store;
if(go==null){
b.HUD.gameObject.SetActive(false);go=new UnityEngine.GameObject("UI最终验收");hud=go.AddComponent<CatchDoll.UI.GameHUDController>();store=new CatchDoll.Data.GameStore("UIFinal_NoSave",false);
var dolls=new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();for(int i=0;i<111;i++)dolls.Add(new CatchDoll.Data.StashedDoll{tier=i%10==0?2:0,name="验收娃娃"});store.AddCaughtDolls(dolls);hud.Initialize(store,null,null,null);
}else{hud=go.GetComponent<CatchDoll.UI.GameHUDController>();store=(CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(hud);}
var g=hud.GachaStage;g.Close();int inventory=store.State.dollStash.Count;g.OpenBatch(batch);long money=store.State.money;g.OpenBatch(batch);bool once=money==store.State.money&&store.State.dollStash.Count==inventory-batch;
g.SkipPresentation();bool sorted=true;for(int i=1;i<g.Cards.Count;i++)if(g.Cards[i-1].Result.finalPrice<g.Cards[i].Result.finalPrice)sorted=false;
return "实际分辨率="+UnityEngine.Screen.width+"x"+UnityEngine.Screen.height+",一次结算="+once+",降序="+sorted+" | "+g.Diagnostic();
}finally{UnityEngine.Random.state=originalRandom;}
