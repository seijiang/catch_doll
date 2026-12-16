var originalRandom=UnityEngine.Random.state;
try{
var b=CatchDoll.GameBootstrap.Instance;var bf=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
b.HUD.gameObject.SetActive(false);
var go=new UnityEngine.GameObject("横幅验收");var hud=go.AddComponent<CatchDoll.UI.GameHUDController>();var store=new CatchDoll.Data.GameStore("RareBanner_NoSave",false);
var dolls=new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();for(int i=0;i<100;i++)dolls.Add(new CatchDoll.Data.StashedDoll{tier=i%10==0?2:0,name="横幅测试"});store.AddCaughtDolls(dolls);hud.Initialize(store,null,null,null);
var g=hud.GachaStage;g.OpenBatch(100);g.TriggerDollBurst();
var t=typeof(CatchDoll.UI.GachaStageUI);
t.GetMethod("StopPresentation",bf).Invoke(g,null);
var cardType=typeof(CatchDoll.UI.HoloCardItem);var resultField=cardType.GetField("<Result>k__BackingField",bf);
CatchDoll.Data.CollectibleDef item5=null,item6=null;foreach(var it in CatchDoll.Data.CollectibleDatabase.AllItems){if(item5==null&&it.rarity==CatchDoll.Data.RarityTier.Legend5)item5=it;if(item6==null&&it.rarity==CatchDoll.Data.RarityTier.Mythic6)item6=it;}
System.Func<CatchDoll.Data.RarityTier,CatchDoll.Data.PullResult> make=r=>new CatchDoll.Data.PullResult{item=r==CatchDoll.Data.RarityTier.Legend5?item5:item6,rarity=r,finalPrice=r==CatchDoll.Data.RarityTier.Legend5?1234567:7654321};
var c5=g.Cards[0];var c6=g.Cards[1];
resultField.SetValue(c5,make(CatchDoll.Data.RarityTier.Legend5));resultField.SetValue(c6,make(CatchDoll.Data.RarityTier.Mythic6));
var maxField=t.GetField("_max",bf);var celebratedField=t.GetField("_rareCelebrated",bf);var onRevealed=t.GetMethod("OnRevealed",bf);
string lines="";
// 本批最高为6★：先来5★不得占用横幅，随后6★必须出货。
maxField.SetValue(g,CatchDoll.Data.RarityTier.Mythic6);celebratedField.SetValue(g,false);g.bannerTitleText.text="INIT";
onRevealed.Invoke(g,new object[]{c5});bool fiveIgnored=g.bannerTitleText.text=="INIT";
onRevealed.Invoke(g,new object[]{c6});bool sixShown=g.bannerTitleText.text.Contains("神话")&&g.bannerTitleText.text.Contains("出货");
onRevealed.Invoke(g,new object[]{c5});bool staysSix=g.bannerTitleText.text.Contains("神话");
lines+="最高6★时先翻5★不抢横幅="+fiveIgnored+",随后6★出货="+sixShown+",再翻5★仍保持6★="+staysSix+"\n";
// 本批最高为5★：第一张5★应正常出货，再来5★不重复。
maxField.SetValue(g,CatchDoll.Data.RarityTier.Legend5);celebratedField.SetValue(g,false);g.bannerTitleText.text="INIT";
onRevealed.Invoke(g,new object[]{c5});bool fiveShown=g.bannerTitleText.text.Contains("传说")&&g.bannerTitleText.text.Contains("出货");
onRevealed.Invoke(g,new object[]{c5});bool staysFive=g.bannerTitleText.text.Contains("传说");
lines+="最高5★时5★出货="+fiveShown+",同品质不重复="+(staysFive&&(bool)celebratedField.GetValue(g))+"\n";
return lines+"PASS="+(fiveIgnored&&sixShown&&staysSix&&fiveShown&&staysFive);
}finally{UnityEngine.Random.state=originalRandom;}
