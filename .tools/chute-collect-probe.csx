// 传送门方形区域收集判定检查：逻辑采样 + 在真实场景里把两只测试娃娃放到方形边框/墙顶，走 CollectAtExit 入仓路径。
// 不改用户可见进度：开始备份、结束恢复正式存档；测试后请立即退出 Play。
var b=CatchDoll.GameBootstrap.Instance;
if(b==null)return "尚无 Bootstrap";
var room=b.dollRoom; var crane=b.craneController; var store=b.Store;
string sk="BigCatchDoll_UnitySave_v1", wk="BigCatchDoll_PhysicalWorld_v2", gk="BigCatchDoll_PhysicalWorld_v3_generated";
string save0=UnityEngine.PlayerPrefs.GetString(sk,""), world0=UnityEngine.PlayerPrefs.GetString(wk,"");
bool genHad=UnityEngine.PlayerPrefs.HasKey(gk); string gen0=genHad?UnityEngine.PlayerPrefs.GetString(gk,""):"";
var report="docs/reports/chute-collect-check.txt";
var lines=new System.Collections.Generic.List<string>();
var c=CatchDoll.World.GiantDollRoom.ChuteCenter; float hw=CatchDoll.World.GiantDollRoom.ChuteWidth*0.5f;
lines.Add("传送门方形区域收集判定检查（真实场景 + CollectAtExit 入仓路径；结束恢复正式存档）");
lines.Add("旧判定：半宽3.0、y<=1.15；新判定：半宽3.7、y<=3.25（墙顶2.6+0.65）");
bool pInner=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(hw-0.06f,0.6f,0f));
bool pRim=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(hw-0.12f,CatchDoll.World.GiantDollRoom.ChuteRimHeight+0.2f,0f));
bool pCorner=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(hw-0.15f,0.7f,hw-0.15f));
bool pOut=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(hw+0.5f,0.6f,0f));
bool pAbove=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(0f,6f,0f));
bool pBelow=room.IsInsideChuteCollectZone(c+new UnityEngine.Vector3(0f,-5f,0f));
bool pFloor=room.IsInsideChuteCollectZone(new UnityEngine.Vector3(0f,0.1f,0f));
lines.Add("逻辑采样：边框内侧="+pInner+"，墙顶="+pRim+"，内角="+pCorner+"，方形外="+pOut+"，上方6m="+pAbove+"，下方-5m="+pBelow+"，房间地板="+pFloor);
lines.Add((pInner&&pRim&&pCorner&&!pOut&&!pAbove&&!pBelow&&!pFloor)?"PASS 方形区域/边框/墙顶都算入仓，区域外与悬空不算":"FAIL 判定采样不符预期");
int active0=room.ActiveDolls.Count, stash0=store.State.dollStash.Count, collected0=room.CollectedCount;
var d1=room.SpawnDoll(c+new UnityEngine.Vector3(hw-0.15f,0.65f,0f),UnityEngine.Quaternion.identity,0.62f,0,0,90001);
var d2=room.SpawnDoll(c+new UnityEngine.Vector3(hw-0.15f,CatchDoll.World.GiantDollRoom.ChuteRimHeight+0.35f,0.2f),UnityEngine.Quaternion.identity,0.62f,0,0,90002);
lines.Add("测试娃娃：边框内侧1只 + 墙顶1只；放置前 活跃="+active0+"，仓库="+stash0+"，已收集="+collected0);
int phase=0; float t0=UnityEngine.Time.realtimeSinceStartup;
UnityEditor.EditorApplication.CallbackFunction step=null;
step=()=>{
 if(phase==0){ if(UnityEngine.Time.realtimeSinceStartup-t0>0.35f){ phase=1; t0=UnityEngine.Time.realtimeSinceStartup; var mi=typeof(CatchDoll.World.CraneController).GetMethod("CollectAtExit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic); mi.Invoke(crane,null); } return; }
 if(phase==1){ if(UnityEngine.Time.realtimeSinceStartup-t0>0.3f){
   int active1=room.ActiveDolls.Count, stash1=store.State.dollStash.Count, collected1=room.CollectedCount;
   bool pass=active1==active0&&stash1==stash0+2&&collected1==collected0+2;
   lines.Add("入仓后：活跃="+active1+"（应="+active0+"），仓库="+stash1+"（应="+(stash0+2)+"），已收集="+collected1+"（应="+(collected0+2)+"）");
   lines.Add(pass?"PASS 边框内侧与墙顶的娃娃都通过真实 CollectAtExit 入仓":"FAIL 入仓数量不符");
   lines.Add("DONE 已恢复正式存档。");
   System.IO.File.WriteAllLines(report,lines,System.Text.Encoding.UTF8);
   UnityEngine.PlayerPrefs.SetString(sk,save0); UnityEngine.PlayerPrefs.SetString(wk,world0); if(genHad)UnityEngine.PlayerPrefs.SetString(gk,gen0); else UnityEngine.PlayerPrefs.DeleteKey(gk); UnityEngine.PlayerPrefs.Save();
   UnityEditor.EditorApplication.update-=step; phase=2; UnityEngine.Debug.Log("传送门方形区域收集检查完成："+report);
 } return; }
};
UnityEditor.EditorApplication.update+=step;
return "已启动传送门方形区域收集检查，报告："+report;
