// 只读验收：下探中提前收爪后，爪体不能再继续下降。会短暂下探后立即停止，不改正式存档。
var b=CatchDoll.GameBootstrap.Instance;
if(b==null)return "等待Bootstrap";
if(b.Flow!=null)b.Flow.ForceStartClawForTests();
var crane=b.craneController;var room=b.dollRoom;
string reportPath=System.IO.Path.GetFullPath("docs/reports/stop-descent-check.txt");
string saveKey="BigCatchDoll_UnitySave_v1",worldKey="BigCatchDoll_PhysicalWorld_v2",genKey="BigCatchDoll_PhysicalWorld_v3_generated";
string saveRaw=UnityEngine.PlayerPrefs.GetString(saveKey,""),worldRaw=UnityEngine.PlayerPrefs.GetString(worldKey,""),genRaw=UnityEngine.PlayerPrefs.GetString(genKey,"");
bool genExisted=UnityEngine.PlayerPrefs.HasKey(genKey);
var lines=new System.Collections.Generic.List<string>();
lines.Add("提前收爪下落检查（真实物理爪；下探约0.35秒后停止；不改正式存档）");
UnityEngine.Time.timeScale=1f;
bool started=false,stopped=false,ascendingSeen=false;float stopAt=0,stopY=0,minY=999f,ascendingAt=0,startY=0;int stopState=-1;
UnityEditor.EditorApplication.CallbackFunction tick=null;
UnityEditor.EditorApplication.CallbackFunction finish=()=>{
 UnityEditor.EditorApplication.update-=tick;UnityEngine.Time.timeScale=1f;crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
 if(saveRaw.Length>0)UnityEngine.PlayerPrefs.SetString(saveKey,saveRaw);else UnityEngine.PlayerPrefs.DeleteKey(saveKey);
 if(worldRaw.Length>0)UnityEngine.PlayerPrefs.SetString(worldKey,worldRaw);else UnityEngine.PlayerPrefs.DeleteKey(worldKey);
 if(genExisted)UnityEngine.PlayerPrefs.SetString(genKey,genRaw);else UnityEngine.PlayerPrefs.DeleteKey(genKey);
 UnityEngine.PlayerPrefs.Save();if(b!=null&&b.Store!=null)b.Store.Load();
 lines.Add("DONE 已恢复正式存档。");System.IO.File.WriteAllLines(reportPath,lines);
};
tick=()=>{
 try{
  if(!UnityEngine.Application.isPlaying||b==null){finish();return;}
  if(room.IsSettling)return;
  if(!started){
   if(crane.CurrentState!=CatchDoll.World.CraneState.Idle)return;
   startY=crane.ClawWorldPosition.y;
   if(crane.TryStartDrop()){started=true;stopAt=UnityEngine.Time.time+0.35f;lines.Add("startY="+startY.ToString("F3")+", dropStart="+UnityEngine.Time.time.ToString("F2"));}
   return;
  }
  float y=crane.ClawWorldPosition.y;minY=UnityEngine.Mathf.Min(minY,y);
  if(!stopped&&UnityEngine.Time.time>=stopAt){
   stopState=(int)crane.CurrentState;stopY=y;
   bool stoppedNow=crane.TryStartDrop();
   stopped=true;lines.Add("stopY="+stopY.ToString("F3")+", stateBeforeStop="+stopState+", stopAccepted="+stoppedNow+", stopAt="+UnityEngine.Time.time.ToString("F2"));
   return;
  }
  if(stopped){
   if(crane.CurrentState==CatchDoll.World.CraneState.Ascending&&!ascendingSeen){ascendingSeen=true;ascendingAt=UnityEngine.Time.time;lines.Add("ascendingAt="+ascendingAt.ToString("F2")+", y="+y.ToString("F3"));}
   bool done=(ascendingSeen&&UnityEngine.Time.time-ascendingAt>0.55f)||(crane.CurrentState==CatchDoll.World.CraneState.Idle&&UnityEngine.Time.time-stopAt>1.2f);
   if(done){
    float drop=stopY-minY;
    lines.Add("minYAfterStop="+minY.ToString("F3")+", maxFurtherDrop="+drop.ToString("F3")+"m, stateEnd="+crane.CurrentState);
    lines.Add((drop<=0.08f?"PASS":"FAIL")+" 提前收爪后没有继续下探（阈值0.08m）；最终y="+y.ToString("F3"));
    finish();return;
   }
  }
  if(UnityEngine.Time.time-stopAt>12f){lines.Add("FAIL 超时，state="+crane.CurrentState+" y="+y.ToString("F3"));finish();}
 }catch(System.Exception e){lines.Add("ERROR "+e);finish();}
};
UnityEditor.EditorApplication.update+=tick;
return "已启动提前收爪检查，报告："+reportPath;
